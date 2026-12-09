using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using Microsoft.AspNetCore.DataProtection;
using Microsoft.AspNetCore.WebUtilities;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using TestDeIa.Application.Common;
using TestDeIa.Application.Modules.Cobranza.Models;
using TestDeIa.Application.Modules.Cobranza.Ports.In;
using TestDeIa.Domain.Modules.Cobranza;
using TestDeIa.Domain.Modules.Facturacion.Entities;
using TestDeIa.Infrastructure.Options;
using TestDeIa.Infrastructure.Persistence;
using TestDeIa.Infrastructure.Persistence.Entities;
using TestDeIa.Shared.Requests.Cobranza;
using TestDeIa.Shared.Responses.Cobranza;

namespace TestDeIa.Infrastructure.Adapters.Out.Cobranza;

public sealed class CobranzaService(
    TestDeIaDbContext db,
    ITenantContextAccessor tenant,
    IDataProtectionProvider protectionProvider,
    IOptions<IntegracionesOptions> integrationOptions,
    ICobranzaAvisoSender avisoSender,
    ILogger<CobranzaService> logger) : ICobranzaService
{
    private readonly IDataProtector tokenProtector = protectionProvider.CreateProtector("EasyMarket.Cobranza.PortalCliente.Token.v1");
    private readonly IDataProtector tokenStorageProtector = protectionProvider.CreateProtector("EasyMarket.Cobranza.PortalCliente.Storage.v1");
    private static readonly JsonSerializerOptions JsonOptions = new(JsonSerializerDefaults.Web);

    private sealed record PublicTokenPayload(Guid TokenId, Guid EmpresaId, Guid ClienteId, DateTimeOffset ExpiraAt);

    public async Task<CobranzaConfiguracionResponse> ObtenerConfiguracionAsync(CancellationToken cancellationToken)
    {
        var empresaId = RequireEmpresa();
        var entity = await db.EmpresaCobranzaConfiguraciones.AsNoTracking().SingleOrDefaultAsync(x => x.EmpresaId == empresaId, cancellationToken);
        return entity is null ? DefaultConfiguration() : Map(entity);
    }

    public async Task GuardarConfiguracionAsync(GuardarCobranzaConfiguracionRequest request, CancellationToken cancellationToken)
    {
        var empresaId = RequireEmpresa();
        if (request.DiasAvisoPrevio is < 1 or > 30 || request.DiasFrecuenciaMora is < 1 or > 90 ||
            request.DiasCreditoPorDefecto is < 0 or > 365 || request.DiasVigenciaToken is < 1 or > 90)
            throw new InvalidOperationException("Revisa los umbrales: aviso previo 1–30 días, mora 1–90, crédito 0–365 y token 1–90 días.");

        var entity = await db.EmpresaCobranzaConfiguraciones.SingleOrDefaultAsync(x => x.EmpresaId == empresaId, cancellationToken);
        if (entity is null)
        {
            entity = new EmpresaCobranzaConfiguracionEntity { EmpresaId = empresaId };
            db.EmpresaCobranzaConfiguraciones.Add(entity);
        }
        entity.AutomatizacionHabilitada = request.AutomatizacionHabilitada;
        entity.DiasAvisoPrevio = request.DiasAvisoPrevio;
        entity.DiasFrecuenciaMora = request.DiasFrecuenciaMora;
        entity.DiasCreditoPorDefecto = request.DiasCreditoPorDefecto;
        entity.DiasVigenciaToken = request.DiasVigenciaToken;
        entity.EnviarEmail = request.EnviarEmail;
        entity.EnviarWhatsApp = request.EnviarWhatsApp;
        entity.UpdatedAt = DateTimeOffset.UtcNow;
        await db.SaveChangesAsync(cancellationToken);
    }

    public async Task<IReadOnlyList<CobranzaFacturaResponse>> ObtenerCarteraAsync(string? termino, CancellationToken cancellationToken)
    {
        var empresaId = RequireEmpresa();
        var config = await GetConfigurationEntityAsync(empresaId, cancellationToken);
        var invoices = await QueryCartera(empresaId, config.DiasCreditoPorDefecto)
            .OrderBy(x => x.FechaVence).ThenBy(x => x.NumeroComprobante)
            .Take(2000).ToListAsync(cancellationToken);
        if (!string.IsNullOrWhiteSpace(termino))
        {
            var search = termino.Trim();
            invoices = invoices.Where(x => x.ClienteNombre.Contains(search, StringComparison.OrdinalIgnoreCase)
                || x.NumeroComprobante.Contains(search, StringComparison.OrdinalIgnoreCase)).ToList();
        }
        return invoices;
    }

    public async Task<IReadOnlyList<CobranzaGestionResponse>> ObtenerGestionesAsync(Guid? facturaId, CancellationToken cancellationToken)
    {
        var empresaId = RequireEmpresa();
        var query = db.CobranzaGestiones.AsNoTracking().Where(x => x.EmpresaId == empresaId);
        if (facturaId.HasValue) query = query.Where(x => x.FacturaId == facturaId.Value);
        return await query.OrderByDescending(x => x.FechaGestion).Take(500)
            .Select(x => new CobranzaGestionResponse(x.Id, x.ClienteId, x.FacturaId, x.TipoGestion, x.Etapa, x.Canal,
                x.Estado, x.Resultado, x.FechaGestion, x.PromesaFechaPago, x.PromesaMonto, x.Observacion))
            .ToListAsync(cancellationToken);
    }

    public async Task RegistrarPromesaAsync(RegistrarPromesaPagoRequest request, Guid? usuarioId, CancellationToken cancellationToken)
    {
        var empresaId = RequireEmpresa();
        var config = await GetConfigurationEntityAsync(empresaId, cancellationToken);
        var invoice = await QueryCartera(empresaId, config.DiasCreditoPorDefecto)
            .SingleOrDefaultAsync(x => x.FacturaId == request.FacturaId, cancellationToken)
            ?? throw new InvalidOperationException("No existe saldo pendiente para esa factura en la empresa activa.");
        if (request.FechaPrometida <= EcuadorToday() || request.MontoPrometido > invoice.SaldoActual)
            throw new InvalidOperationException("La fecha prometida debe ser futura y el monto no puede superar el saldo pendiente.");
        db.CobranzaGestiones.Add(new CobranzaGestionEntity
        {
            EmpresaId = empresaId,
            ClienteId = invoice.ClienteId,
            FacturaId = invoice.FacturaId,
            TipoGestion = "PromesaPago",
            Estado = "Pendiente",
            FechaGestion = DateTimeOffset.UtcNow,
            PromesaFechaPago = request.FechaPrometida,
            PromesaMonto = request.MontoPrometido,
            Observacion = request.Observacion?.Trim(),
            UsuarioId = usuarioId
        });
        await db.SaveChangesAsync(cancellationToken);
    }

    public async Task<CobranzaPortalLinkResponse> CrearEnlacePortalAsync(Guid clienteId, Guid? usuarioId, CancellationToken cancellationToken)
    {
        var empresaId = RequireEmpresa();
        if (clienteId == Guid.Empty || !await db.Clientes.AsNoTracking().AnyAsync(x => x.EmpresaId == empresaId && x.PersonaId == clienteId && x.IsActive, cancellationToken))
            throw new InvalidOperationException("El cliente no existe o no pertenece a la empresa activa.");
        var config = await GetConfigurationEntityAsync(empresaId, cancellationToken);
        return await CrearEnlacePortalInternoAsync(empresaId, clienteId, config, cancellationToken, usuarioId);
    }

    public async Task RevocarEnlacesPortalAsync(Guid clienteId, CancellationToken cancellationToken)
    {
        var empresaId = RequireEmpresa();
        if (clienteId == Guid.Empty) throw new InvalidOperationException("Selecciona un cliente válido.");
        var tokens = await db.PortalClienteTokens
            .Where(x => x.EmpresaId == empresaId && x.ClienteId == clienteId && x.RevocadoAt == null)
            .ToListAsync(cancellationToken);
        foreach (var token in tokens) token.RevocadoAt = DateTimeOffset.UtcNow;
        await db.SaveChangesAsync(cancellationToken);
    }

    public async Task<PortalClienteAccess?> ValidarTokenPublicoAsync(string token, CancellationToken cancellationToken)
    {
        var access = TryReadToken(token);
        if (access is null || !CobranzaRules.TokenValido(access.EmpresaId, access.ClienteId, access.ExpiraAt, DateTimeOffset.UtcNow)) return null;
        // El endpoint es anónimo: se omite el filtro solo al validar el token y la búsqueda queda acotada por los 3 IDs firmados.
        var record = await db.PortalClienteTokens.IgnoreQueryFilters().AsNoTracking()
            .SingleOrDefaultAsync(x => x.Id == access.TokenId && x.EmpresaId == access.EmpresaId && x.ClienteId == access.ClienteId &&
                x.RevocadoAt == null && x.ExpiraAt > DateTimeOffset.UtcNow, cancellationToken);
        return record is not null && CobranzaRules.TokenValido(access.EmpresaId, access.ClienteId,
            record.EmpresaId, record.ClienteId, access.ExpiraAt, DateTimeOffset.UtcNow) ? access : null;
    }

    public async Task<CobranzaEstadoCuentaResponse?> ObtenerEstadoCuentaPublicoAsync(string token, CancellationToken cancellationToken)
    {
        var access = await ValidarTokenPublicoAsync(token, cancellationToken);
        if (access is null) return null;
        var previousEmpresa = tenant.EmpresaId;
        var previousUser = tenant.UserId;
        var previousSystem = tenant.IsSystemContext;
        tenant.EmpresaId = access.EmpresaId;
        tenant.UserId = null;
        tenant.IsSystemContext = false;
        try
        {
            var companyName = await db.EmpresasEmisoras.IgnoreQueryFilters().AsNoTracking()
                .Where(x => x.Id == access.EmpresaId).Select(x => x.NombreComercial ?? x.RazonSocial).SingleOrDefaultAsync(cancellationToken);
            var customerName = await db.Personas.AsNoTracking().Where(x => x.EmpresaId == access.EmpresaId && x.Id == access.ClienteId)
                .Select(x => x.RazonSocialONombresCompletos).SingleOrDefaultAsync(cancellationToken);
            if (customerName is null) return null;
            var config = await GetConfigurationEntityAsync(access.EmpresaId, cancellationToken);
            var invoices = await QueryCartera(access.EmpresaId, config.DiasCreditoPorDefecto)
                .Where(x => x.ClienteId == access.ClienteId)
                .OrderByDescending(x => x.FechaEmision).Take(500).ToListAsync(cancellationToken);
            return new(customerName, companyName ?? "Empresa", DateTimeOffset.UtcNow, invoices);
        }
        finally
        {
            tenant.EmpresaId = previousEmpresa;
            tenant.UserId = previousUser;
            tenant.IsSystemContext = previousSystem;
        }
    }

    public async Task<bool> EnviarRecordatorioManualAsync(Guid facturaId, Guid? usuarioId, CancellationToken cancellationToken)
    {
        var empresaId = RequireEmpresa();
        var config = await GetConfigurationEntityAsync(empresaId, cancellationToken);
        var invoice = await QueryCartera(empresaId, config.DiasCreditoPorDefecto)
            .SingleOrDefaultAsync(x => x.FacturaId == facturaId, cancellationToken)
            ?? throw new InvalidOperationException("La factura no tiene saldo pendiente en la empresa activa.");
        var key = $"COBRANZA:{invoice.FacturaId:N}:MANUAL:{Guid.NewGuid():N}";
        var link = await GetPortalUrlAsync(empresaId, invoice.ClienteId, config, cancellationToken);
        var management = new CobranzaGestionEntity
        {
            EmpresaId = empresaId, ClienteId = invoice.ClienteId, FacturaId = facturaId, TipoGestion = "RecordatorioManual",
            Etapa = "Manual", ClaveIdempotencia = key, Estado = "EnProceso",
            UsuarioId = usuarioId, FechaGestion = DateTimeOffset.UtcNow
        };
        db.CobranzaGestiones.Add(management);
        await db.SaveChangesAsync(cancellationToken);
        var result = await avisoSender.EnviarAsync(new(empresaId, facturaId, invoice.ClienteNombre, invoice.ClienteEmail,
            invoice.ClienteTelefono, invoice.NumeroComprobante, invoice.SaldoActual, "Manual", key, link,
            config.EnviarEmail, config.EnviarWhatsApp), cancellationToken);
        management.Canal = result.Canal;
        management.Estado = result.Estado;
        management.Resultado = result.Resultado;
        await db.SaveChangesAsync(cancellationToken);
        return result.Estado is "Enviado" or "Parcial";
    }

    public async Task EvaluarEmpresaAsync(Guid empresaId, CancellationToken cancellationToken)
    {
        EnsureEmpresa(empresaId);
        var config = await GetConfigurationEntityAsync(empresaId, cancellationToken);
        if (!config.AutomatizacionHabilitada) return;
        var today = EcuadorToday();
        var invoices = await QueryCartera(empresaId, config.DiasCreditoPorDefecto)
            .OrderBy(x => x.FechaVence).Take(2000).ToListAsync(cancellationToken);
        foreach (var invoice in invoices)
        {
            var dueDate = DateOnly.FromDateTime(TimeZoneInfo.ConvertTime(invoice.FechaVence, EcuadorTimeZone()).DateTime);
            var stage = CobranzaRules.ObtenerEtapa(dueDate, today, config.DiasAvisoPrevio, config.DiasFrecuenciaMora);
            if (stage is null) continue;
            var currentStage = stage.Value;
            var promise = await db.CobranzaGestiones.AsNoTracking().AnyAsync(x => x.EmpresaId == empresaId && x.FacturaId == invoice.FacturaId
                && x.TipoGestion == "PromesaPago" && x.Estado == "Pendiente" && x.PromesaFechaPago >= today, cancellationToken);
            if (promise) continue;
            var keyDate = currentStage == CobranzaEtapa.Mora ? today : DateOnly.FromDateTime(invoice.FechaVence.DateTime).AddDays(-(currentStage == CobranzaEtapa.PreVencimiento ? config.DiasAvisoPrevio : 0));
            var key = $"COBRANZA:{invoice.FacturaId:N}:{currentStage}:{keyDate:yyyyMMdd}";
            if (await db.CobranzaGestiones.AnyAsync(x => x.EmpresaId == empresaId && x.ClaveIdempotencia == key, cancellationToken)) continue;

            var link = await GetPortalUrlAsync(empresaId, invoice.ClienteId, config, cancellationToken);
            var management = new CobranzaGestionEntity
            {
                EmpresaId = empresaId, ClienteId = invoice.ClienteId, FacturaId = invoice.FacturaId,
                TipoGestion = "RecordatorioAutomatico", Etapa = currentStage.ToString(),
                ClaveIdempotencia = key, Estado = "EnProceso", FechaGestion = DateTimeOffset.UtcNow
            };
            db.CobranzaGestiones.Add(management);
            try { await db.SaveChangesAsync(cancellationToken); }
            catch (DbUpdateException)
            {
                // Una instancia concurrente ganó la clave única; no se repite el envío en el mismo periodo.
                db.ChangeTracker.Clear();
                if (await db.CobranzaGestiones.IgnoreQueryFilters().AnyAsync(x => x.EmpresaId == empresaId && x.ClaveIdempotencia == key, cancellationToken))
                    continue;
                throw;
            }

            CobranzaAvisoResultado result;
            try
            {
                result = await avisoSender.EnviarAsync(new(empresaId, invoice.FacturaId, invoice.ClienteNombre, invoice.ClienteEmail,
                    invoice.ClienteTelefono, invoice.NumeroComprobante, invoice.SaldoActual, currentStage.ToString(), key, link,
                    config.EnviarEmail, config.EnviarWhatsApp), cancellationToken);
            }
            catch (Exception exception) when (exception is not OperationCanceledException)
            {
                result = new("Error", "Ninguno", exception.GetType().Name);
            }
            management.Canal = result.Canal;
            management.Estado = result.Estado;
            management.Resultado = result.Resultado;
            try { await db.SaveChangesAsync(cancellationToken); }
            catch (DbUpdateException exception)
            {
                logger.LogError(exception, "No se pudo actualizar la bitácora tras enviar cobranza. EmpresaId={EmpresaId}, FacturaId={FacturaId}.", empresaId, invoice.FacturaId);
                throw;
            }
        }
    }

    private async Task<string?> GetPortalUrlAsync(Guid empresaId, Guid clienteId, EmpresaCobranzaConfiguracionEntity config, CancellationToken cancellationToken)
    {
        var baseUrl = integrationOptions.Value.WhatsApp.PublicClientPortalBaseUrl;
        if (!Uri.TryCreate(baseUrl, UriKind.Absolute, out var baseUri) || baseUri.Scheme != Uri.UriSchemeHttps || baseUri.IsLoopback)
            return null;
        var active = await db.PortalClienteTokens.SingleOrDefaultAsync(x => x.EmpresaId == empresaId && x.ClienteId == clienteId && x.RevocadoAt == null && x.ExpiraAt > DateTimeOffset.UtcNow, cancellationToken);
        string token;
        if (active is not null)
        {
            try { token = tokenStorageProtector.Unprotect(active.TokenProtegido); }
            catch (CryptographicException) { active.RevocadoAt = DateTimeOffset.UtcNow; active = null; token = string.Empty; }
        }
        else token = string.Empty;
        if (string.IsNullOrEmpty(token))
        {
            var expired = await db.PortalClienteTokens.Where(x => x.EmpresaId == empresaId && x.ClienteId == clienteId && x.RevocadoAt == null).ToListAsync(cancellationToken);
            foreach (var previous in expired) previous.RevocadoAt = DateTimeOffset.UtcNow;
            var link = await CrearEnlacePortalInternoAsync(empresaId, clienteId, config, cancellationToken);
            token = link.Token;
        }
        return new Uri(baseUri, $"estado-cuenta/{Uri.EscapeDataString(token)}").AbsoluteUri;
    }

    private async Task<CobranzaPortalLinkResponse> CrearEnlacePortalInternoAsync(Guid empresaId, Guid clienteId,
        EmpresaCobranzaConfiguracionEntity config, CancellationToken cancellationToken, Guid? usuarioId = null)
    {
        var id = Guid.NewGuid();
        var expires = DateTimeOffset.UtcNow.AddDays(Math.Clamp(config.DiasVigenciaToken, 1, 90));
        var token = WebEncoders.Base64UrlEncode(Encoding.UTF8.GetBytes(tokenProtector.Protect(JsonSerializer.Serialize(new PublicTokenPayload(id, empresaId, clienteId, expires), JsonOptions))));
        await using var transaction = await db.Database.BeginTransactionAsync(cancellationToken);
        var activeTokens = await db.PortalClienteTokens.Where(x => x.EmpresaId == empresaId && x.ClienteId == clienteId && x.RevocadoAt == null).ToListAsync(cancellationToken);
        foreach (var active in activeTokens) active.RevocadoAt = DateTimeOffset.UtcNow;
        // Actualiza primero el índice único de tokens activos para que el reemplazo funcione bajo concurrencia.
        await db.SaveChangesAsync(cancellationToken);
        db.PortalClienteTokens.Add(new PortalClienteTokenEntity
        {
            Id = id, EmpresaId = empresaId, ClienteId = clienteId, TokenProtegido = tokenStorageProtector.Protect(token),
            CreadoAt = DateTimeOffset.UtcNow, ExpiraAt = expires, UsuarioCreacionId = usuarioId
        });
        await db.SaveChangesAsync(cancellationToken);
        await transaction.CommitAsync(cancellationToken);
        return new(token, expires);
    }

    private PortalClienteAccess? TryReadToken(string token)
    {
        try
        {
            var protectedValue = Encoding.UTF8.GetString(WebEncoders.Base64UrlDecode(token));
            var payload = JsonSerializer.Deserialize<PublicTokenPayload>(tokenProtector.Unprotect(protectedValue), JsonOptions);
            return payload is null ? null : new(payload.TokenId, payload.EmpresaId, payload.ClienteId, payload.ExpiraAt);
        }
        catch (Exception exception) when (exception is CryptographicException or JsonException or ArgumentException or FormatException)
        {
            return null;
        }
    }

    private async Task<EmpresaCobranzaConfiguracionEntity> GetConfigurationEntityAsync(Guid empresaId, CancellationToken cancellationToken)
    {
        var entity = await db.EmpresaCobranzaConfiguraciones.SingleOrDefaultAsync(x => x.EmpresaId == empresaId, cancellationToken);
        return entity ?? new EmpresaCobranzaConfiguracionEntity { EmpresaId = empresaId };
    }

    private IQueryable<CobranzaFacturaResponse> QueryCartera(Guid empresaId, int diasCreditoDefault)
    {
        var authorized = db.Facturas.AsNoTracking().Where(f => f.EmpresaId == empresaId && f.Estado == FacturaEstado.AUTORIZADO);
        var totals = authorized.Select(f => new
        {
            Factura = f,
            DiasCredito = db.Clientes.Where(c => c.EmpresaId == empresaId && c.PersonaId == f.ClienteId)
                .Select(c => (int?)c.DiasCreditoMaximo).FirstOrDefault() ?? diasCreditoDefault,
            Pagado = db.FacturaPagos.Where(p => p.EmpresaId == empresaId && p.FacturaId == f.Id)
                .Where(p => !p.EsCredito)
                .Sum(p => (decimal?)p.Monto) ?? 0m
        });
        return totals.Select(x => new CobranzaFacturaResponse(
                x.Factura.Id, x.Factura.ClienteId, x.Factura.ClienteNombre, x.Factura.ClienteEmail, x.Factura.ClienteTelefono,
                x.Factura.Establecimiento + "-" + x.Factura.PuntoEmision + "-" + x.Factura.Secuencial,
                x.Factura.FechaEmision, x.Factura.FechaEmision.AddDays(x.DiasCredito), x.Factura.Total,
                x.Factura.Total > x.Pagado ? x.Factura.Total - x.Pagado : 0m, x.Factura.Estado.ToString()))
            .Where(x => x.SaldoActual > 0m);
    }

    private Guid RequireEmpresa() => tenant.EmpresaId is { } id && id != Guid.Empty
        ? id : throw new UnauthorizedAccessException("Seleccione una empresa activa válida.");

    private void EnsureEmpresa(Guid empresaId)
    {
        if (empresaId == Guid.Empty || (!tenant.IsSystemContext && tenant.EmpresaId != empresaId))
            throw new UnauthorizedAccessException("La operación de cobranza no corresponde a la empresa activa.");
    }

    private static DateOnly EcuadorToday()
    {
        return DateOnly.FromDateTime(TimeZoneInfo.ConvertTime(DateTimeOffset.UtcNow, EcuadorTimeZone()).DateTime);
    }

    private static TimeZoneInfo EcuadorTimeZone()
    {
        try { return TimeZoneInfo.FindSystemTimeZoneById("America/Guayaquil"); }
        catch (TimeZoneNotFoundException) { return TimeZoneInfo.FindSystemTimeZoneById("SA Pacific Standard Time"); }
    }

    private static CobranzaConfiguracionResponse DefaultConfiguration() => new(false, 3, 7, 0, 30, true, true);

    private static CobranzaConfiguracionResponse Map(EmpresaCobranzaConfiguracionEntity x) =>
        new(x.AutomatizacionHabilitada, x.DiasAvisoPrevio, x.DiasFrecuenciaMora, x.DiasCreditoPorDefecto, x.DiasVigenciaToken, x.EnviarEmail, x.EnviarWhatsApp);
}
