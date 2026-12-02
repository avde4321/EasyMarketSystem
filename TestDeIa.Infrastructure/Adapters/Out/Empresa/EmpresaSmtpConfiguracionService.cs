using System.Net.Mail;
using System.Security.Cryptography;
using Microsoft.AspNetCore.DataProtection;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;
using TestDeIa.Application.Common;
using TestDeIa.Application.Modules.Empresa.Ports.In;
using TestDeIa.Infrastructure.Persistence;
using TestDeIa.Infrastructure.Persistence.Entities;
using TestDeIa.Shared.Requests.Empresa;
using TestDeIa.Shared.Responses.Empresa;

namespace TestDeIa.Infrastructure.Adapters.Out.Empresa;

public sealed class EmpresaSmtpConfiguracionService(
    TestDeIaDbContext db,
    ITenantContextAccessor tenant,
    IDataProtectionProvider protectionProvider,
    ILogger<EmpresaSmtpConfiguracionService> logger) : IEmpresaSmtpConfiguracionService, IEmpresaSmtpCredentialProvider
{
    private readonly IDataProtector passwordProtector = protectionProvider.CreateProtector("EasyMarket.EmpresaSmtp.Password.v1");

    public async Task<EmpresaSmtpConfiguracionResponse?> ObtenerAsync(CancellationToken cancellationToken)
    {
        var empresaId = GetEmpresaId();
        var entity = await db.EmpresaSmtpConfiguraciones.AsNoTracking()
            .SingleOrDefaultAsync(item => item.EmpresaId == empresaId, cancellationToken);
        return entity is null ? null : Map(entity);
    }

    public async Task<EmpresaSmtpConfiguracionResponse> GuardarAsync(
        EmpresaSmtpConfiguracionRequest request,
        CancellationToken cancellationToken)
    {
        var empresaId = GetEmpresaId();
        var host = request.Host.Trim();
        var sender = request.CorreoRemitente.Trim();
        var userName = string.IsNullOrWhiteSpace(request.Usuario) ? null : request.Usuario.Trim();
        var isGmail = IsGmailHost(host);
        if (host.Contains(';') || host.Contains('\\') || host.Contains('/') || host.Any(char.IsControl))
            throw new InvalidOperationException("El servidor SMTP no tiene un formato válido.");

        try
        {
            _ = new MailAddress(sender);
        }
        catch (FormatException)
        {
            throw new InvalidOperationException("El correo remitente no tiene un formato válido.");
        }

        if (request.RequiereAutenticacion && string.IsNullOrWhiteSpace(userName))
            throw new InvalidOperationException("Indica el usuario SMTP o desactiva la autenticación si el servidor no la requiere.");
        if (isGmail && request.RequiereAutenticacion &&
            !string.Equals(sender, userName, StringComparison.OrdinalIgnoreCase))
        {
            throw new InvalidOperationException(
                "Para Gmail, el correo remitente debe coincidir con el usuario autenticado. Los alias autorizados no se pueden validar desde esta configuración.");
        }

        var entity = await db.EmpresaSmtpConfiguraciones
            .SingleOrDefaultAsync(item => item.EmpresaId == empresaId, cancellationToken);
        var isNew = entity is null;
        var previousUserName = entity?.Usuario;
        var hadStoredPassword = !string.IsNullOrWhiteSpace(entity?.ContrasenaProtegida);
        entity ??= new EmpresaSmtpConfiguracionEntity
        {
            Id = Guid.NewGuid(),
            EmpresaId = empresaId,
            CreatedAt = DateTimeOffset.UtcNow
        };

        entity.Host = host;
        entity.Puerto = request.Puerto;
        entity.UsarSsl = request.UsarSsl;
        entity.RequiereAutenticacion = request.RequiereAutenticacion;
        entity.Usuario = userName;
        entity.CorreoRemitente = sender;
        entity.NombreRemitente = request.NombreRemitente.Trim();
        entity.Habilitado = request.Habilitado;
        entity.UpdatedAt = DateTimeOffset.UtcNow;

        var passwordToSave = NormalizePassword(request.Contrasena);
        var passwordProvidedByForm = !string.IsNullOrWhiteSpace(passwordToSave);
        var passwordLengthBeforeCleaning = request.Contrasena?.Length;
        var passwordContainedWhitespace = request.Contrasena?.Any(char.IsWhiteSpace) == true;
        if (request.RequiereAutenticacion && hadStoredPassword && !passwordProvidedByForm &&
            !string.Equals(previousUserName, userName, StringComparison.Ordinal))
        {
            throw new InvalidOperationException(
                "Al cambiar el usuario SMTP debes ingresar también la contraseña correspondiente. La contraseña anterior se conserva y no se puede asociar automáticamente a otra cuenta.");
        }

        if (!string.IsNullOrWhiteSpace(passwordToSave))
            entity.ContrasenaProtegida = passwordProtector.Protect(passwordToSave);

        if (request.RequiereAutenticacion && string.IsNullOrWhiteSpace(entity.ContrasenaProtegida))
            throw new InvalidOperationException("Configura la contraseña SMTP antes de habilitar el envío autenticado.");

        if (isNew)
            db.EmpresaSmtpConfiguraciones.Add(entity);

        await db.SaveChangesAsync(cancellationToken);
        logger.LogInformation(
            "Configuración SMTP guardada. EmpresaId: {EmpresaId}, UsuarioId: {UsuarioId}, UsuarioSMTP: {SmtpUser}, OrigenContrasena: {PasswordSource}, LongitudAntesDeLimpiar: {PasswordLengthBeforeCleaning}, LongitudDespuesDeLimpiar: {PasswordLengthAfterCleaning}, ConteniaEspacios: {PasswordContainedWhitespace}, RequiereAutenticacion: {RequiresAuthentication}",
            empresaId,
            tenant.UserId,
            userName,
            passwordProvidedByForm ? "FormInput" : hadStoredPassword ? "StoredPreserved" : "Empty/Missing",
            passwordLengthBeforeCleaning,
            passwordProvidedByForm ? passwordToSave!.Length : hadStoredPassword ? null : 0,
            passwordContainedWhitespace,
            request.RequiereAutenticacion);
        return Map(entity);
    }

    public async Task<EmpresaSmtpCredentials?> ObtenerCredencialesAsync(Guid empresaId, CancellationToken cancellationToken)
    {
        var entity = await db.EmpresaSmtpConfiguraciones.AsNoTracking()
            .SingleOrDefaultAsync(item => item.EmpresaId == empresaId, cancellationToken);
        if (entity is null)
            return null;

        string? password = null;
        int? passwordLengthBeforeCleaning = null;
        var passwordContainedWhitespace = false;
        var passwordSource = "Empty/Missing";
        if (!string.IsNullOrWhiteSpace(entity.ContrasenaProtegida))
        {
            try
            {
                var decryptedPassword = passwordProtector.Unprotect(entity.ContrasenaProtegida);
                passwordLengthBeforeCleaning = decryptedPassword.Length;
                passwordContainedWhitespace = decryptedPassword.Any(char.IsWhiteSpace);
                password = NormalizePassword(decryptedPassword);
                passwordSource = "StoredDecrypted";
            }
            catch (Exception exception) when (exception is CryptographicException or FormatException)
            {
                logger.LogError(exception,
                    "No se pudo descifrar la contraseña SMTP almacenada. EmpresaId: {EmpresaId}, UsuarioSMTP: {SmtpUser}, OrigenContrasena: StoredEncrypted",
                    empresaId, entity.Usuario);
                throw new InvalidOperationException("No se pudo descifrar la contraseña SMTP. Reingrésala en la configuración de correo.", exception);
            }
        }

        if (entity.RequiereAutenticacion && string.IsNullOrWhiteSpace(password))
        {
            logger.LogWarning(
                "La configuración SMTP no produjo una contraseña utilizable al descifrar. EmpresaId: {EmpresaId}, UsuarioSMTP: {SmtpUser}, OrigenContrasena: StoredDecrypted, LongitudAntesDeLimpiar: {PasswordLengthBeforeCleaning}, LongitudDespuesDeLimpiar: {PasswordLengthAfterCleaning}, ConteniaEspacios: {PasswordContainedWhitespace}",
                empresaId, entity.Usuario, passwordLengthBeforeCleaning, password?.Length ?? 0, passwordContainedWhitespace);
            throw new InvalidOperationException(
                "La contraseña SMTP guardada está vacía después de descifrarla. Ingresa nuevamente la contraseña de aplicación y guarda la configuración.");
        }

        logger.LogDebug(
            "Credenciales SMTP leídas. EmpresaId: {EmpresaId}, UsuarioSMTP: {SmtpUser}, OrigenContrasena: {PasswordSource}, LongitudAntesDeLimpiar: {PasswordLengthBeforeCleaning}, LongitudDespuesDeLimpiar: {PasswordLengthAfterCleaning}, ConteniaEspacios: {PasswordContainedWhitespace}, RequiereAutenticacion: {RequiresAuthentication}",
            empresaId,
            entity.Usuario,
            passwordSource,
            passwordLengthBeforeCleaning,
            password?.Length ?? 0,
            passwordContainedWhitespace,
            entity.RequiereAutenticacion);

        return new EmpresaSmtpCredentials(
            entity.EmpresaId, entity.Host, entity.Puerto, entity.UsarSsl,
            entity.RequiereAutenticacion, entity.Usuario, password,
            entity.CorreoRemitente, entity.NombreRemitente, entity.Habilitado,
            passwordSource, passwordLengthBeforeCleaning, passwordContainedWhitespace);
    }

    private Guid GetEmpresaId() => tenant.EmpresaId is { } id && id != Guid.Empty
        ? id
        : throw new UnauthorizedAccessException("Seleccione una empresa para configurar su correo SMTP.");

    // Google muestra las contraseñas de aplicación agrupadas visualmente; SMTP debe recibirlas sin espacios.
    private static string? NormalizePassword(string? value) => string.IsNullOrWhiteSpace(value)
        ? null
        : string.Concat(value.Where(character => !char.IsWhiteSpace(character)));

    private static bool IsGmailHost(string host) =>
        host.Equals("smtp.gmail.com", StringComparison.OrdinalIgnoreCase) ||
        host.Equals("smtp.googlemail.com", StringComparison.OrdinalIgnoreCase);

    private static EmpresaSmtpConfiguracionResponse Map(EmpresaSmtpConfiguracionEntity entity) => new()
    {
        EmpresaId = entity.EmpresaId,
        Host = entity.Host,
        Puerto = entity.Puerto,
        UsarSsl = entity.UsarSsl,
        RequiereAutenticacion = entity.RequiereAutenticacion,
        Usuario = entity.Usuario,
        ContrasenaConfigurada = !string.IsNullOrWhiteSpace(entity.ContrasenaProtegida),
        CorreoRemitente = entity.CorreoRemitente,
        NombreRemitente = entity.NombreRemitente,
        Habilitado = entity.Habilitado,
        Actualizado = entity.UpdatedAt
    };
}
