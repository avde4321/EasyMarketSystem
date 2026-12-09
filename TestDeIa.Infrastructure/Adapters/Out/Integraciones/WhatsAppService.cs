using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text.Json;
using System.Text;
using System.Security.Cryptography;
using Microsoft.AspNetCore.DataProtection;
using Microsoft.AspNetCore.WebUtilities;
using System.Text.RegularExpressions;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using TestDeIa.Application.Modules.Integraciones.Ports.In;
using TestDeIa.Domain.Modules.Integraciones.Enums;
using TestDeIa.Infrastructure.Options;
using TestDeIa.Infrastructure.Persistence;
using TestDeIa.Infrastructure.Persistence.Entities;
using TestDeIa.Shared.Requests.Integraciones;
using TestDeIa.Shared.Responses.Integraciones;

namespace TestDeIa.Infrastructure.Adapters.Out.Integraciones;

public sealed class WhatsAppService(
    HttpClient httpClient,
    TestDeIaDbContext dbContext,
    IOptions<IntegracionesOptions> options,
    ILogger<WhatsAppService> logger,
    IDataProtectionProvider protectionProvider) : IWhatsAppService
{
    private readonly WhatsAppCloudApiOptions whatsAppOptions = options.Value.WhatsApp;
    private readonly IDataProtector tokenProtector = protectionProvider.CreateProtector("EasyMarket.WhatsApp.CloudApiToken.v1");

    public async Task<WhatsAppConfiguracionPruebaResponse> ProbarConfiguracionAsync(Guid empresaId, CancellationToken cancellationToken = default)
    {
        var config = await GetConfigAsync(empresaId, cancellationToken);
        var token = ReadToken(config.WhatsAppApiToken);
        if (string.IsNullOrWhiteSpace(token) || string.IsNullOrWhiteSpace(config.WhatsAppPhoneId))
            throw new InvalidOperationException("La empresa debe guardar el token y Phone Number ID antes de probar la conexión.");

        var url = $"{whatsAppOptions.GraphBaseUrl.TrimEnd('/')}/{whatsAppOptions.ApiVersion}/{Uri.EscapeDataString(config.WhatsAppPhoneId)}?fields=id,verified_name,display_phone_number";
        using var request = new HttpRequestMessage(HttpMethod.Get, url);
        request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", token);
        using var response = await httpClient.SendAsync(request, cancellationToken);
        if (!response.IsSuccessStatusCode)
        {
            var details = SanitizeError(await response.Content.ReadAsStringAsync(cancellationToken), token);
            logger.LogWarning("Falló la validación de credenciales WhatsApp. EmpresaId={EmpresaId}; HttpStatus={Status}; Error={Error}", empresaId, (int)response.StatusCode, details);
            throw new InvalidOperationException($"Meta rechazó la configuración ({(int)response.StatusCode}): {details}");
        }
        using var metadata = JsonDocument.Parse(await response.Content.ReadAsStringAsync(cancellationToken));
        var root = metadata.RootElement;
        var verifiedName = root.TryGetProperty("verified_name", out var verifiedNameElement)
            ? verifiedNameElement.GetString()
            : null;
        var displayPhoneNumber = root.TryGetProperty("display_phone_number", out var displayPhoneElement)
            ? displayPhoneElement.GetString()
            : null;

        if (!string.IsNullOrWhiteSpace(displayPhoneNumber) &&
            !string.Equals(config.WhatsAppDisplayPhoneNumber, displayPhoneNumber, StringComparison.Ordinal))
        {
            config.WhatsAppDisplayPhoneNumber = displayPhoneNumber.Trim();
            config.UpdatedAt = DateTimeOffset.UtcNow;
            await dbContext.SaveChangesAsync(cancellationToken);
        }

        logger.LogInformation("Configuración WhatsApp validada con Meta. EmpresaId={EmpresaId}; PhoneNumberId={PhoneNumberId}; DisplayPhoneNumberAvailable={DisplayPhoneNumberAvailable}",
            empresaId, config.WhatsAppPhoneId, !string.IsNullOrWhiteSpace(displayPhoneNumber));
        return new WhatsAppConfiguracionPruebaResponse
        {
            Message = "Meta validó las credenciales del número.",
            PhoneNumberId = config.WhatsAppPhoneId,
            DisplayPhoneNumber = displayPhoneNumber,
            VerifiedName = verifiedName
        };
    }

    public async Task<WhatsAppEnvioResponseDto> EnviarComprobanteWhatsAppAsync(
        EnviarWhatsAppDto dto,
        Guid empresaId,
        CancellationToken cancellationToken = default)
    {
        var phone = NormalizePhone(dto.NumeroTelefono);
        var log = await PrepareLogAsync(empresaId, phone, dto.TipoDoc, dto.DocumentoId ?? Guid.Empty,
            dto.IdempotencyKey, cancellationToken);
        if (log is null)
        {
            var prior = await FindLogAsync(empresaId, dto.IdempotencyKey!, cancellationToken);
            return new WhatsAppEnvioResponseDto
            {
                LogId = prior?.Id ?? Guid.Empty,
                Succeeded = prior?.EstadoEnvio == EstadoEnvioWhatsApp.Enviado,
                Estado = prior?.EstadoEnvio.ToString() ?? EstadoEnvioWhatsApp.EnProceso.ToString(),
                Mensaje = "Este envío automático ya está registrado o en proceso; no se duplicó el mensaje."
            };
        }

        try
        {
            var config = await GetConfigAsync(empresaId, cancellationToken);
            EnsureEnabled(config);
            var publicLinks = await ResolveDocumentLinksAsync(dto, empresaId, cancellationToken);
            var payload = BuildTemplatePayload(
                phone,
                config.WhatsAppComprobanteTemplateName ?? whatsAppOptions.ComprobanteTemplateName,
                [
                    dto.NombreCliente,
                    dto.TipoDoc,
                    publicLinks.Pdf ?? "No disponible",
                    publicLinks.Xml ?? "No disponible",
                    dto.MensajePersonalizado ?? "Gracias por su compra."
                ]);

            var providerId = await SendToMetaAsync(config, payload, cancellationToken);
            log.EstadoEnvio = EstadoEnvioWhatsApp.Enviado;
            await dbContext.SaveChangesAsync(cancellationToken);

            logger.LogInformation(
                "WhatsApp comprobante enviado. Empresa={EmpresaId}; Destino={Destino}; Tipo={TipoDocumento}; ProviderId={ProviderId}.",
                empresaId,
                phone,
                dto.TipoDoc,
                providerId);

            return new WhatsAppEnvioResponseDto
            {
                LogId = log.Id,
                Succeeded = true,
                Estado = log.EstadoEnvio.ToString(),
                ProviderMessageId = providerId,
                Mensaje = "Comprobante enviado por WhatsApp."
            };
        }
        catch (Exception exception)
        {
            log.EstadoEnvio = EstadoEnvioWhatsApp.Fallido;
            log.MensajeError = SanitizeError(exception.Message);
            await dbContext.SaveChangesAsync(cancellationToken);
            logger.LogWarning("No se pudo enviar comprobante por WhatsApp. EmpresaId={EmpresaId}, Tipo={TipoDocumento}, ErrorType={ErrorType}, Error={Error}", empresaId, dto.TipoDoc, exception.GetType().Name, log.MensajeError);

            return new WhatsAppEnvioResponseDto
            {
                LogId = log.Id,
                Succeeded = false,
                Estado = log.EstadoEnvio.ToString(),
                Mensaje = log.MensajeError
            };
        }
    }

    public async Task<WhatsAppEnvioResponseDto> EnviarRecordatorioPagoAsync(
        EnviarRecordatorioPagoDto dto,
        Guid empresaId,
        CancellationToken cancellationToken = default)
    {
        var phone = NormalizePhone(dto.NumeroTelefono);
        var log = await PrepareLogAsync(empresaId, phone, "RecordatorioPago", dto.DocumentoId ?? Guid.Empty,
            dto.IdempotencyKey, cancellationToken);
        if (log is null)
        {
            var prior = await FindLogAsync(empresaId, dto.IdempotencyKey!, cancellationToken);
            return new WhatsAppEnvioResponseDto
            {
                LogId = prior?.Id ?? Guid.Empty,
                Succeeded = prior?.EstadoEnvio == EstadoEnvioWhatsApp.Enviado,
                Estado = prior?.EstadoEnvio.ToString() ?? EstadoEnvioWhatsApp.EnProceso.ToString(),
                Mensaje = "Este recordatorio ya está registrado o en proceso; no se duplicó el mensaje."
            };
        }

        try
        {
            var config = await GetConfigAsync(empresaId, cancellationToken);
            EnsureEnabled(config);
            if (!config.WhatsAppPermitirRecordatoriosCobro)
                throw new InvalidOperationException("Los recordatorios de cobro están desactivados para esta empresa.");
            var paymentLink = ValidatePublicHttpsLink(dto.LinkPago);
            var payload = BuildTemplatePayload(
                phone,
                config.WhatsAppRecordatorioTemplateName ?? whatsAppOptions.RecordatorioPagoTemplateName,
                [
                    dto.NombreCliente,
                    dto.SaldoPendiente.ToString("0.00"),
                    paymentLink ?? "No disponible",
                    dto.MensajePersonalizado ?? "Tiene un saldo pendiente por cancelar."
                ]);

            var providerId = await SendToMetaAsync(config, payload, cancellationToken);
            log.EstadoEnvio = EstadoEnvioWhatsApp.Enviado;
            await dbContext.SaveChangesAsync(cancellationToken);

            logger.LogInformation(
                "WhatsApp recordatorio de cobro enviado. Empresa={EmpresaId}; Destino={Destino}; ProviderId={ProviderId}.",
                empresaId,
                phone,
                providerId);

            return new WhatsAppEnvioResponseDto
            {
                LogId = log.Id,
                Succeeded = true,
                Estado = log.EstadoEnvio.ToString(),
                ProviderMessageId = providerId,
                Mensaje = "Recordatorio enviado por WhatsApp."
            };
        }
        catch (Exception exception)
        {
            log.EstadoEnvio = EstadoEnvioWhatsApp.Fallido;
            log.MensajeError = SanitizeError(exception.Message);
            await dbContext.SaveChangesAsync(cancellationToken);
            logger.LogWarning("No se pudo enviar recordatorio de cobro por WhatsApp. EmpresaId={EmpresaId}, ErrorType={ErrorType}, Error={Error}", empresaId, exception.GetType().Name, log.MensajeError);

            return new WhatsAppEnvioResponseDto
            {
                LogId = log.Id,
                Succeeded = false,
                Estado = log.EstadoEnvio.ToString(),
                Mensaje = log.MensajeError
            };
        }
    }

    private async Task<string?> SendToMetaAsync(
        EmpresaConfiguracionServiciosEntity config,
        object payload,
        CancellationToken cancellationToken)
    {
        var accessToken = ReadToken(config.WhatsAppApiToken);
        if (string.IsNullOrWhiteSpace(accessToken) ||
            string.IsNullOrWhiteSpace(config.WhatsAppPhoneId))
        {
            throw new InvalidOperationException("La empresa no tiene configurada la API de WhatsApp Business.");
        }

        var url = $"{whatsAppOptions.GraphBaseUrl.TrimEnd('/')}/{whatsAppOptions.ApiVersion}/{config.WhatsAppPhoneId}/messages";
        using var request = new HttpRequestMessage(HttpMethod.Post, url)
        {
            Content = JsonContent.Create(payload)
        };

        request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", accessToken);
        using var response = await httpClient.SendAsync(request, cancellationToken);
        var content = await response.Content.ReadAsStringAsync(cancellationToken);

        if (!response.IsSuccessStatusCode)
        {
            throw new InvalidOperationException($"WhatsApp API rechazo el envio: {(int)response.StatusCode} - {SanitizeError(content, accessToken)}");
        }

        using var document = JsonDocument.Parse(content);
        return document.RootElement
            .GetProperty("messages")
            .EnumerateArray()
            .FirstOrDefault()
            .TryGetProperty("id", out var id)
            ? id.GetString()
            : null;
    }

    /// <summary>Obtiene la configuración del tenant indicado. Se desactiva el filtro global solo para procesamiento integrado; EmpresaId se filtra explícitamente.</summary>
    private async Task<EmpresaConfiguracionServiciosEntity> GetConfigAsync(Guid empresaId, CancellationToken cancellationToken)
    {
        var config = await dbContext.EmpresaConfiguracionServicios
            .IgnoreQueryFilters()
            .FirstOrDefaultAsync(current => current.EmpresaId == empresaId, cancellationToken)
            ?? throw new InvalidOperationException("La empresa no tiene configurados servicios de integracion.");

        if (!string.IsNullOrWhiteSpace(config.WhatsAppApiToken) && !config.WhatsAppApiToken.StartsWith("dp:v1:", StringComparison.Ordinal))
        {
            config.WhatsAppApiToken = ProtectToken(config.WhatsAppApiToken.Trim());
            config.UpdatedAt = DateTimeOffset.UtcNow;
            await dbContext.SaveChangesAsync(cancellationToken);
            logger.LogWarning("Se cifró una credencial WhatsApp heredada durante su lectura. EmpresaId={EmpresaId}", empresaId);
        }
        return config;
    }

    internal string ProtectToken(string token) => "dp:v1:" + tokenProtector.Protect(token.Trim());

    private string? ReadToken(string? storedToken)
    {
        if (string.IsNullOrWhiteSpace(storedToken)) return null;
        if (!storedToken.StartsWith("dp:v1:", StringComparison.Ordinal)) return storedToken.Trim();
        try { return tokenProtector.Unprotect(storedToken[6..]); }
        catch (CryptographicException exception)
        {
            logger.LogError(exception, "No se pudo descifrar el token WhatsApp. Verifica las claves persistentes de Data Protection.");
            throw new InvalidOperationException("No se pudo descifrar la credencial de WhatsApp. Vuelve a ingresarla en Configuración.", exception);
        }
    }

    private static string Limit(string value) => value.Length <= 1200 ? value : value[..1200];

    private async Task<(string? Pdf, string? Xml)> ResolveDocumentLinksAsync(EnviarWhatsAppDto dto, Guid empresaId, CancellationToken cancellationToken)
    {
        if (string.Equals(dto.TipoDoc, "Proforma", StringComparison.OrdinalIgnoreCase))
        {
            if (dto.DocumentoId is null) throw new InvalidOperationException("No se identificó la proforma que se quiere compartir.");
            var proformaExists = await dbContext.Proformas.IgnoreQueryFilters().AsNoTracking()
                .AnyAsync(item => item.Id == dto.DocumentoId && item.EmpresaId == empresaId, cancellationToken);
            if (!proformaExists) throw new InvalidOperationException("No se encontró la proforma para esta empresa.");
            var baseUri = GetPublicDocumentBaseUri();
            return (BuildPublicDocumentUrl(baseUri, empresaId, dto.DocumentoId.Value, "proforma-pdf"), null);
        }

        if (!string.Equals(dto.TipoDoc, "Factura", StringComparison.OrdinalIgnoreCase) || dto.DocumentoId is null)
        {
            return (ValidatePublicHttpsLink(dto.LinkPdfRide), ValidatePublicHttpsLink(dto.LinkXml));
        }

        var factura = await dbContext.Facturas.IgnoreQueryFilters().AsNoTracking()
            .FirstOrDefaultAsync(current => current.Id == dto.DocumentoId && current.EmpresaId == empresaId, cancellationToken)
            ?? throw new InvalidOperationException("No se encontró la factura para esta empresa.");
        if (factura.Estado != Domain.Modules.Facturacion.Entities.FacturaEstado.AUTORIZADO || string.IsNullOrWhiteSpace(factura.XmlFirmado))
            throw new InvalidOperationException("Solo se puede compartir por WhatsApp una factura autorizada por el SRI.");

        var publicBaseUri = GetPublicDocumentBaseUri();

        return (BuildPublicDocumentUrl(publicBaseUri, empresaId, factura.Id, "pdf"), BuildPublicDocumentUrl(publicBaseUri, empresaId, factura.Id, "xml"));
    }

    private Uri GetPublicDocumentBaseUri() =>
        Uri.TryCreate(whatsAppOptions.PublicDocumentBaseUrl, UriKind.Absolute, out var baseUri) &&
        baseUri.Scheme == Uri.UriSchemeHttps && !baseUri.IsLoopback
            ? baseUri
            : throw new InvalidOperationException("Configura Integraciones:WhatsApp:PublicDocumentBaseUrl con el origen HTTPS público de la API.");

    private string BuildPublicDocumentUrl(Uri baseUri, Guid empresaId, Guid documentoId, string format)
    {
        var payload = JsonSerializer.Serialize(new WhatsAppPublicDocumentToken(empresaId, documentoId, format, DateTimeOffset.UtcNow.AddDays(7)));
        var token = WebEncoders.Base64UrlEncode(Encoding.UTF8.GetBytes(tokenProtector.Protect(payload)));
        return new Uri(baseUri, $"api/whatsapp/documentos/{Uri.EscapeDataString(token)}").AbsoluteUri;
    }

    private static string? ValidatePublicHttpsLink(string? value)
    {
        if (string.IsNullOrWhiteSpace(value)) return null;
        if (!Uri.TryCreate(value, UriKind.Absolute, out var uri) || uri.Scheme != Uri.UriSchemeHttps || uri.IsLoopback)
            throw new InvalidOperationException("Los enlaces de WhatsApp deben ser URLs públicas HTTPS.");
        return uri.AbsoluteUri;
    }

    private static void EnsureEnabled(EmpresaConfiguracionServiciosEntity config)
    {
        if (!config.WhatsAppHabilitado)
            throw new InvalidOperationException("WhatsApp Business está deshabilitado para esta empresa. Actívalo en Configuración.");
    }

    private static string SanitizeError(string error, string? secret = null)
    {
        if (!string.IsNullOrEmpty(secret)) error = error.Replace(secret, "[REDACTED]", StringComparison.Ordinal);
        var safe = Regex.Replace(error, "(?i)Bearer\\s+[A-Za-z0-9._~-]+", "Bearer [REDACTED]", RegexOptions.CultureInvariant);
        safe = Regex.Replace(safe, "(?<![A-Za-z0-9])[A-Za-z0-9_-]{80,}(?![A-Za-z0-9])", "[REDACTED]", RegexOptions.CultureInvariant);
        return Limit(safe);
    }

    private object BuildTemplatePayload(string phone, string templateName, IReadOnlyCollection<string> parameters)
    {
        return new
        {
            messaging_product = "whatsapp",
            to = phone,
            type = "template",
            template = new
            {
                name = templateName,
                language = new { code = whatsAppOptions.LanguageCode },
                components = new[]
                {
                    new
                    {
                        type = "body",
                        parameters = parameters.Select(value => new { type = "text", text = value }).ToArray()
                    }
                }
            }
        };
    }

    private string NormalizePhone(string phone)
    {
        var digits = new string(phone.Where(char.IsDigit).ToArray());
        if (digits.StartsWith("00", StringComparison.Ordinal))
        {
            digits = digits[2..];
        }

        if (digits.StartsWith("0", StringComparison.Ordinal))
        {
            digits = $"{whatsAppOptions.DefaultCountryCode}{digits[1..]}";
        }

        if (!digits.StartsWith(whatsAppOptions.DefaultCountryCode, StringComparison.Ordinal) && digits.Length <= 10)
        {
            digits = $"{whatsAppOptions.DefaultCountryCode}{digits}";
        }

        return digits;
    }

    private static WhatsAppNotificacionLogEntity BuildLog(Guid empresaId, string numero, string tipoDocumento, Guid documentoId)
    {
        return new WhatsAppNotificacionLogEntity
        {
            Id = Guid.NewGuid(),
            EmpresaId = empresaId,
            NumeroDestino = numero,
            TipoDocumento = tipoDocumento,
            DocumentoId = documentoId,
            EstadoEnvio = EstadoEnvioWhatsApp.Pendiente,
            FechaEnvio = DateTimeOffset.UtcNow,
            CreatedAt = DateTimeOffset.UtcNow
        };
    }

    private async Task<WhatsAppNotificacionLogEntity?> PrepareLogAsync(
        Guid empresaId, string phone, string type, Guid documentId, string? idempotencyKey, CancellationToken cancellationToken)
    {
        WhatsAppNotificacionLogEntity? log = null;
        if (!string.IsNullOrWhiteSpace(idempotencyKey))
        {
            var facturaKey = string.Equals(idempotencyKey, $"FACTURA:{documentId:N}", StringComparison.OrdinalIgnoreCase);
            var cobranzaKey = idempotencyKey.StartsWith($"COBRANZA:{documentId:N}:", StringComparison.OrdinalIgnoreCase);
            if (!facturaKey && !cobranzaKey)
                throw new InvalidOperationException("La clave de idempotencia del envío automático no es válida.");
            // Global filters are bypassed only for the worker flow; the tenant and key are mandatory in this lookup.
            log = await dbContext.WhatsAppNotificacionesLog.IgnoreQueryFilters()
                .SingleOrDefaultAsync(x => x.EmpresaId == empresaId && x.IdempotencyKey == idempotencyKey, cancellationToken);
            if (log?.EstadoEnvio is EstadoEnvioWhatsApp.Enviado or EstadoEnvioWhatsApp.EnProceso) return null;
        }

        log ??= BuildLog(empresaId, phone, type, documentId);
        log.NumeroDestino = phone;
        log.TipoDocumento = type;
        log.IdempotencyKey = idempotencyKey;
        log.Intentos++;
        log.EstadoEnvio = EstadoEnvioWhatsApp.EnProceso;
        log.FechaEnvio = DateTimeOffset.UtcNow;
        if (dbContext.Entry(log).State == EntityState.Detached) dbContext.WhatsAppNotificacionesLog.Add(log);
        await dbContext.SaveChangesAsync(cancellationToken);
        return log;
    }

    private Task<WhatsAppNotificacionLogEntity?> FindLogAsync(Guid empresaId, string idempotencyKey, CancellationToken cancellationToken) =>
        dbContext.WhatsAppNotificacionesLog.IgnoreQueryFilters()
            .SingleOrDefaultAsync(x => x.EmpresaId == empresaId && x.IdempotencyKey == idempotencyKey, cancellationToken);
}
