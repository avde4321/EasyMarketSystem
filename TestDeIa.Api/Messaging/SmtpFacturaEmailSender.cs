using System.Net;
using System.Globalization;
using System.Text;
using MailKit.Security;
using MimeKit;
using MimeKit.Text;
using Microsoft.AspNetCore.Hosting;
using MailKit;
using TestDeIa.Api.Reporting;
using TestDeIa.Application.Modules.Empresa.Ports.In;

namespace TestDeIa.Api.Messaging;

public sealed class SmtpFacturaEmailSender(
    IEmpresaSmtpCredentialProvider credentialProvider,
    ILogger<SmtpFacturaEmailSender> logger,
    IConfiguration configuration,
    IWebHostEnvironment environment)
{
    private static readonly object DailySmtpLogLock = new();

    public async Task SendFacturaAsync(
        FacturaEmailNotificationDocument document,
        byte[] ridePdfBytes,
        CancellationToken cancellationToken)
    {
        var credentials = await GetCredentialsAsync(document.EmpresaId, requireEnabled: true, cancellationToken);
        var message = CreateMessage(credentials, document.DestinatarioEmail, document.DestinatarioNombre,
            $"Factura electrónica {document.NumeroComprobante}");
        var body = new BodyBuilder { HtmlBody = BuildHtmlBody(document) };
        body.Attachments.Add($"FACTURA-{document.NumeroComprobante}.xml",
            Encoding.UTF8.GetBytes(document.XmlAutorizado), ContentType.Parse("application/xml"));
        body.Attachments.Add($"RIDE-{document.NumeroComprobante}.pdf", ridePdfBytes,
            ContentType.Parse("application/pdf"));
        message.Body = body.ToMessageBody();
        await SendAsync(credentials, message, cancellationToken, enableProtocolTrace: false);
    }

    public async Task SendTestAsync(Guid empresaId, string destinatario, CancellationToken cancellationToken)
    {
        var credentials = await GetCredentialsAsync(empresaId, requireEnabled: false, cancellationToken);
        var message = CreateMessage(credentials, destinatario, null,
            "Prueba de configuración SMTP - EasyMarket Systems");
        message.Body = new TextPart(TextFormat.Html)
        {
            Text = "<p>La configuración SMTP de su empresa está operativa.</p>"
        };
        await SendAsync(credentials, message, cancellationToken, enableProtocolTrace: true);
    }

    public async Task SendCobranzaReminderAsync(Guid empresaId, string destinatario, string nombreCliente,
        string numeroComprobante, decimal saldoPendiente, string? portalUrl, CancellationToken cancellationToken)
    {
        if (!string.IsNullOrWhiteSpace(portalUrl) &&
            (!Uri.TryCreate(portalUrl, UriKind.Absolute, out var link) || link.Scheme != Uri.UriSchemeHttps || link.IsLoopback))
            throw new InvalidOperationException("El enlace del portal de clientes debe ser HTTPS público.");
        var credentials = await GetCredentialsAsync(empresaId, requireEnabled: true, cancellationToken);
        var message = CreateMessage(credentials, destinatario, nombreCliente, $"Estado de cuenta pendiente {numeroComprobante}");
        var safeName = WebUtility.HtmlEncode(nombreCliente);
        var safeInvoice = WebUtility.HtmlEncode(numeroComprobante);
        var linkHtml = string.IsNullOrWhiteSpace(portalUrl) ? string.Empty
            : $"<p>Consulta tu estado de cuenta aquí: <a href=\"{WebUtility.HtmlEncode(portalUrl)}\">Abrir estado de cuenta</a></p>";
        message.Body = new BodyBuilder
        {
            HtmlBody = $"<p>Hola {safeName},</p><p>Registramos un saldo pendiente de <strong>{saldoPendiente.ToString("C2", CultureInfo.GetCultureInfo("es-EC"))}</strong> en el comprobante {safeInvoice}.</p>{linkHtml}<p>Si ya realizaste el pago, puedes ignorar este aviso.</p>"
        }.ToMessageBody();
        await SendAsync(credentials, message, cancellationToken, enableProtocolTrace: false);
    }

    private static MimeMessage CreateMessage(
        EmpresaSmtpCredentials credentials,
        string recipient,
        string? recipientName,
        string subject)
    {
        var message = new MimeMessage
        {
            Subject = subject
        };
        message.From.Add(new MailboxAddress(credentials.NombreRemitente, credentials.CorreoRemitente));
        message.To.Add(string.IsNullOrWhiteSpace(recipientName)
            ? MailboxAddress.Parse(recipient)
            : new MailboxAddress(recipientName, recipient));
        return message;
    }

    private async Task<EmpresaSmtpCredentials> GetCredentialsAsync(Guid empresaId, bool requireEnabled, CancellationToken cancellationToken)
    {
        var credentials = await credentialProvider.ObtenerCredencialesAsync(empresaId, cancellationToken);
        if (credentials is null || (requireEnabled && !credentials.Habilitado))
            throw new InvalidOperationException(requireEnabled
                ? "La empresa no tiene habilitado su servidor SMTP."
                : "Guarda primero la configuración SMTP de esta empresa.");
        if (IsGmailHost(credentials.Host) && credentials.RequiereAutenticacion &&
            !string.Equals(credentials.Usuario?.Trim(), credentials.CorreoRemitente.Trim(), StringComparison.OrdinalIgnoreCase))
        {
            throw new InvalidOperationException(
                "Para Gmail, el correo remitente debe coincidir con el usuario autenticado. Actualiza la configuración SMTP antes de enviar.");
        }
        if (credentials.RequiereAutenticacion &&
            (string.IsNullOrWhiteSpace(credentials.Usuario) || string.IsNullOrEmpty(credentials.Contrasena)))
            throw new InvalidOperationException("La configuración SMTP requiere usuario y contraseña.");
        return credentials;
    }

    private async Task SendAsync(
        EmpresaSmtpCredentials credentials,
        MimeMessage message,
        CancellationToken cancellationToken,
        bool enableProtocolTrace)
    {
        var isGmail = credentials.Host.Equals("smtp.gmail.com", StringComparison.OrdinalIgnoreCase)
            || credentials.Host.Equals("smtp.googlemail.com", StringComparison.OrdinalIgnoreCase);
        if ((credentials.Puerto is 587 or 465) && !credentials.UsarSsl)
            throw new InvalidOperationException("Los puertos SMTP 587 y 465 requieren SSL/TLS activado.");
        if (isGmail && credentials.Puerto is not (587 or 465))
            throw new InvalidOperationException(
                "Para Gmail configura smtp.gmail.com con puerto 587 (STARTTLS) o 465 (SSL/TLS implícito), y utiliza una contraseña de aplicación de Google.");

        var socketOptions = credentials.UsarSsl
            ? credentials.Puerto switch
            {
                587 => SecureSocketOptions.StartTls,
                465 => SecureSocketOptions.SslOnConnect,
                _ => SecureSocketOptions.StartTls
            }
            : SecureSocketOptions.None;

        var protocolLogger = enableProtocolTrace ? TryCreateProtocolLogger(credentials.EmpresaId) : null;
        using var smtpClient = protocolLogger is null
            ? new MailKit.Net.Smtp.SmtpClient()
            : new MailKit.Net.Smtp.SmtpClient(protocolLogger);
        try
        {
            await ExecuteStageAsync("ConnectAsync", () =>
                smtpClient.ConnectAsync(credentials.Host, credentials.Puerto, socketOptions, cancellationToken));
            if (credentials.RequiereAutenticacion)
            {
                var password = NormalizePassword(credentials.Contrasena);
                if (string.IsNullOrWhiteSpace(password))
                {
                    logger.LogWarning(
                        "No se intentará AUTH SMTP porque la contraseña quedó vacía después de limpiar. EmpresaId: {EmpresaId}, UsuarioSMTP: {SmtpUser}, OrigenContrasena: {PasswordSource}, LongitudAntesDeLimpiar: {PasswordLengthBeforeCleaning}, LongitudDespuesDeLimpiar: 0, ConteniaEspacios: {PasswordContainedWhitespace}, Host: {Host}, Puerto: {Port}, SecureSocketOptions: {SocketOptions}",
                        credentials.EmpresaId,
                        credentials.Usuario,
                        credentials.PasswordSource,
                        credentials.PasswordLengthBeforeCleaning,
                        credentials.PasswordContainedWhitespace,
                        credentials.Host,
                        credentials.Puerto,
                        socketOptions);
                    throw new InvalidOperationException("La contraseña SMTP descifrada no tiene contenido después de limpiar espacios.");
                }

                var smtpUser = credentials.Usuario!;
                var userNameHasLeadingOrTrailingWhitespace = !string.Equals(
                    smtpUser, smtpUser.Trim(), StringComparison.Ordinal);
                var userNameContainsWhitespace = smtpUser.Any(char.IsWhiteSpace);
                var userNameContainsInvisibleCharacters = smtpUser.Any(character =>
                    char.IsControl(character) || char.GetUnicodeCategory(character) == UnicodeCategory.Format);
                logger.LogInformation(
                    "Diagnóstico AUTH SMTP previo a AuthenticateAsync. EmpresaId: {EmpresaId}, UserNameExacto: {SmtpUser}, UserNameTieneEspacioInicialFinal: {UserNameHasLeadingOrTrailingWhitespace}, UserNameContieneEspacios: {UserNameContainsWhitespace}, UserNameContieneCaracteresInvisibles: {UserNameContainsInvisibleCharacters}, OrigenContrasena: {PasswordSource}, LongitudAntesDeLimpiar: {PasswordLengthBeforeCleaning}, LongitudDespuesDeLimpiar: {PasswordLengthAfterCleaning}, ConteniaEspacios: {PasswordContainedWhitespace}, Host: {Host}, Puerto: {Port}, SecureSocketOptions: {SocketOptions}",
                    credentials.EmpresaId,
                    smtpUser,
                    userNameHasLeadingOrTrailingWhitespace,
                    userNameContainsWhitespace,
                    userNameContainsInvisibleCharacters,
                    credentials.PasswordSource,
                    credentials.PasswordLengthBeforeCleaning ?? password.Length,
                    password.Length,
                    credentials.PasswordContainedWhitespace,
                    credentials.Host,
                    credentials.Puerto,
                    socketOptions);
                await ExecuteStageAsync("AuthenticateAsync", () =>
                    smtpClient.AuthenticateAsync(smtpUser, password, cancellationToken));
            }

            await ExecuteStageAsync("SendAsync", async () =>
                await smtpClient.SendAsync(FormatOptions.Default, new MailKit.Net.Smtp.SmtpSendRequest(message), cancellationToken));
            await ExecuteStageAsync("DisconnectAsync", () => smtpClient.DisconnectAsync(true, cancellationToken));
        }
        catch (SmtpOperationException exception)
        {
            var protocolTraceEnabled = protocolLogger is not null;
            if (protocolLogger is not null)
            {
                try
                {
                    protocolLogger.Dispose();
                }
                catch (Exception disposeException)
                {
                    logger.LogWarning(disposeException,
                        "No se pudo cerrar la traza SMTP antes de registrar el error. EmpresaId: {EmpresaId}",
                        credentials.EmpresaId);
                }

                protocolLogger = null;
            }

            AppendFailureToDailyLog(credentials, exception);
            logger.LogError(exception,
                "Falló el envío SMTP en la etapa {SmtpStage}. EmpresaId: {EmpresaId}, Host: {Host}, Puerto: {Puerto}, SSL/TLS: {UsarSsl}, Autenticación: {RequiereAutenticacion}, DominioRemitente: {DominioRemitente}, DominioDestinatario: {DominioDestinatario}, TrazaProtocolo: {ProtocolTraceEnabled}",
                exception.Stage,
                credentials.EmpresaId,
                credentials.Host,
                credentials.Puerto,
                credentials.UsarSsl,
                credentials.RequiereAutenticacion,
                GetDomain(message.From.Mailboxes.FirstOrDefault()?.Address),
                GetDomain(message.To.Mailboxes.FirstOrDefault()?.Address),
                protocolTraceEnabled);
            throw;
        }
        finally
        {
            protocolLogger?.Dispose();
        }
    }

    private IProtocolLogger? TryCreateProtocolLogger(Guid empresaId)
    {
        var enabled = configuration.GetValue<bool>("SmtpDiagnostics:EnableProtocolLogging");
        if (!enabled && !environment.IsDevelopment())
            return null;

        try
        {
            var logPath = GetDailySmtpLogPath();
            Directory.CreateDirectory(Path.GetDirectoryName(logPath)!);
            // Mantiene una sola traza por día y agrega cada sesión SMTP al final del archivo.
            // El identificador de empresa se conserva en ILogger para correlación sin multiplicar archivos.
            var logger = new ProtocolLogger(logPath, append: true)
            {
                RedactSecrets = true
            };
            logger.LogTimestamps = true;
            return logger;
        }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException or ArgumentException)
        {
            logger.LogWarning(exception,
                "No se pudo habilitar la traza de protocolo SMTP. EmpresaId: {EmpresaId}; se continuará sin traza.", empresaId);
            return null;
        }
    }

    private void AppendFailureToDailyLog(EmpresaSmtpCredentials credentials, SmtpOperationException exception)
    {
        try
        {
            var logPath = GetDailySmtpLogPath();
            Directory.CreateDirectory(Path.GetDirectoryName(logPath)!);
            var error = exception.InnerException?.Message ?? exception.Message;
            if (!string.IsNullOrEmpty(credentials.Contrasena))
                error = error.Replace(credentials.Contrasena, "[REDACTED]", StringComparison.Ordinal);

            var entry = System.Text.Json.JsonSerializer.Serialize(new
            {
                Timestamp = DateTimeOffset.Now,
                Level = "Error",
                credentials.EmpresaId,
                credentials.Usuario,
                credentials.Host,
                credentials.Puerto,
                Stage = exception.Stage,
                ErrorType = exception.InnerException?.GetType().Name ?? exception.GetType().Name,
                Error = error
            }) + Environment.NewLine;

            lock (DailySmtpLogLock)
                File.AppendAllText(logPath, entry, Encoding.UTF8);
        }
        catch (Exception logException) when (logException is IOException or UnauthorizedAccessException or ArgumentException)
        {
            logger.LogWarning(logException,
                "No se pudo anexar el error SMTP al archivo diario. EmpresaId: {EmpresaId}", credentials.EmpresaId);
        }
    }

    private string GetDailySmtpLogPath()
    {
        var configuredPath = configuration["SmtpDiagnostics:ProtocolLogDirectory"];
        var directory = string.IsNullOrWhiteSpace(configuredPath)
            ? Path.Combine(environment.ContentRootPath, "App_Data", "SmtpProtocolLogs")
            : configuredPath;
        return Path.Combine(directory, $"smtp-{DateTime.Now:yyyyMMdd}.log");
    }

    private static async Task ExecuteStageAsync(string stage, Func<Task> operation)
    {
        try
        {
            await operation();
        }
        catch (Exception exception) when (exception is not OperationCanceledException)
        {
            throw new SmtpOperationException(stage, exception);
        }
    }

    private static string? NormalizePassword(string? value) => string.IsNullOrWhiteSpace(value)
        ? null
        : string.Concat(value.Where(character => !char.IsWhiteSpace(character))).Trim();

    private static bool IsGmailHost(string host) =>
        host.Equals("smtp.gmail.com", StringComparison.OrdinalIgnoreCase) ||
        host.Equals("smtp.googlemail.com", StringComparison.OrdinalIgnoreCase);

    private static string? GetDomain(string? address)
    {
        if (string.IsNullOrWhiteSpace(address))
            return null;

        var separator = address.LastIndexOf('@');
        return separator >= 0 && separator < address.Length - 1 ? address[(separator + 1)..] : null;
    }

    private static string BuildHtmlBody(FacturaEmailNotificationDocument document)
    {
        var total = document.Total.ToString("0.00");
        var fecha = document.FechaEmision.LocalDateTime.ToString("dd/MM/yyyy HH:mm");
        var emisor = WebUtility.HtmlEncode(document.Ride.EmisorNombreComercial);
        var cliente = WebUtility.HtmlEncode(document.DestinatarioNombre);
        var comprobante = WebUtility.HtmlEncode(document.NumeroComprobante);

        return $"""
<!DOCTYPE html>
<html lang="es"><body style="margin:0;padding:24px;background:#eef6fb;font-family:Segoe UI,Arial,sans-serif;color:#1f3b57;">
  <div style="max-width:640px;margin:0 auto;background:#ffffff;border:1px solid #d7e7f3;border-radius:18px;overflow:hidden;">
    <div style="padding:24px 28px;background:#f7fbff;border-bottom:1px solid #d7e7f3;">
      <div style="font-size:22px;font-weight:700;color:#124a7b;">{emisor}</div>
      <div style="margin-top:6px;font-size:14px;color:#64829c;">Factura electrónica autorizada</div>
    </div>
    <div style="padding:28px;">
      <p style="margin:0 0 18px 0;font-size:15px;">Hola {cliente},</p>
      <p style="margin:0 0 20px 0;font-size:15px;line-height:1.6;">Adjuntamos tu comprobante electrónico autorizado junto con su RIDE en PDF.</p>
      <div style="background:#f3fbf8;border:1px solid #c9e7dc;border-radius:14px;padding:18px 20px;">
        <div style="margin-bottom:10px;font-size:14px;"><strong>Comprobante:</strong> {comprobante}</div>
        <div style="margin-bottom:10px;font-size:14px;"><strong>Fecha:</strong> {fecha}</div>
        <div style="font-size:14px;"><strong>Importe total:</strong> ${total}</div>
      </div>
      <p style="margin:20px 0 0 0;font-size:13px;color:#6b8398;line-height:1.6;">Este correo incluye el XML autorizado y el PDF del RIDE para tus respaldos.</p>
    </div>
  </div>
</body></html>
""";
    }
}

public sealed class SmtpOperationException(string stage, Exception innerException)
    : Exception($"Falló la operación SMTP {stage}: {innerException.GetType().Name}: {innerException.Message}", innerException)
{
    public string Stage { get; } = stage;
}
