using System.Text.Json;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.DataProtection;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using TestDeIa.Application.Common;
using TestDeIa.Api.Security;
using TestDeIa.Infrastructure.Persistence;
using TestDeIa.Infrastructure.Persistence.Entities;
using TestDeIa.Shared.Requests.Integraciones;
using TestDeIa.Shared.Responses.Integraciones;
using TestDeIa.Shared.Security;

namespace TestDeIa.Api.Controllers;

[ApiController, Authorize(Policy = SecurityPolicyNames.ConfiguracionAccess), Route("api/integraciones")]
public sealed class IntegracionesAdminController(TestDeIaDbContext db, ITenantContextAccessor tenant, IDataProtectionProvider protection) : ControllerBase
{
    private static readonly string[] ValidScopes = ["catalog:read", "orders:write"];
    private static readonly string[] ValidEvents = ["stock.changed", "invoice.authorized"];
    private readonly IDataProtector protector = protection.CreateProtector("EasyMarket.Webhook.Secrets.v1");

    [HttpGet("api-keys")]
    public async Task<IActionResult> GetKeys(CancellationToken ct)
    {
        if (!TryTenant(out var empresaId)) return Forbid();
        var rows = await db.ApiKeys.AsNoTracking().Where(x => x.EmpresaId == empresaId).OrderByDescending(x => x.CreatedAt).ToListAsync(ct);
        return Ok(rows.Select(x => new ApiKeyResponse(x.Id, x.Nombre, x.PrefijoVisible, Deserialize(x.ScopesJson), x.ExpiraAt, x.IsActive, x.CreatedAt)));
    }

    [HttpPost("api-keys")]
    public async Task<IActionResult> CreateKey([FromBody] ApiKeyCreateRequest request, CancellationToken ct)
    {
        if (!TryTenant(out var empresaId)) return Forbid();
        var name = request.Nombre.Trim();
        var scopes = request.Scopes.Distinct(StringComparer.OrdinalIgnoreCase).ToArray();
        if (name.Length is < 2 or > 100 || scopes.Length == 0 || scopes.Any(x => !ValidScopes.Contains(x, StringComparer.OrdinalIgnoreCase)) || request.ExpiraAt <= DateTimeOffset.UtcNow)
            return BadRequest(new { message = "Nombre, scopes válidos y expiración futura son obligatorios." });
        var secret = Convert.ToBase64String(System.Security.Cryptography.RandomNumberGenerator.GetBytes(32)).TrimEnd('=').Replace('+', '-').Replace('/', '_');
        var raw = $"emk_{Guid.NewGuid():N}"[..16] + "_" + secret;
        var prefix = raw[..12];
        var entity = new ApiKeyEntity { Id = Guid.NewGuid(), EmpresaId = empresaId, Nombre = name, HashLlave = ApiKeyCredentialHash.Compute(raw), PrefijoVisible = prefix, ScopesJson = JsonSerializer.Serialize(scopes), ExpiraAt = request.ExpiraAt, IsActive = true, CreatedAt = DateTimeOffset.UtcNow };
        db.ApiKeys.Add(entity); await db.SaveChangesAsync(ct);
        return CreatedAtAction(nameof(GetKeys), new ApiKeyResponse(entity.Id, entity.Nombre, entity.PrefijoVisible, scopes, entity.ExpiraAt, entity.IsActive, entity.CreatedAt, raw));
    }

    [HttpDelete("api-keys/{id:guid}")]
    public async Task<IActionResult> RevokeKey(Guid id, CancellationToken ct)
    {
        if (!TryTenant(out var empresaId)) return Forbid();
        var row = await db.ApiKeys.SingleOrDefaultAsync(x => x.Id == id && x.EmpresaId == empresaId, ct);
        if (row is null) return NotFound();
        row.IsActive = false; row.RevocadaAt = DateTimeOffset.UtcNow; await db.SaveChangesAsync(ct); return NoContent();
    }

    [HttpGet("webhooks")]
    public async Task<IActionResult> GetWebhooks(CancellationToken ct)
    {
        if (!TryTenant(out var empresaId)) return Forbid();
        var rows = await db.WebhookSubscriptions.AsNoTracking().Where(x => x.EmpresaId == empresaId).OrderByDescending(x => x.CreatedAt).ToListAsync(ct);
        return Ok(rows.Select(ToResponse));
    }

    [HttpPost("webhooks")]
    public async Task<IActionResult> CreateWebhook([FromBody] WebhookSubscriptionRequest request, CancellationToken ct)
    {
        if (!TryTenant(out var empresaId)) return Forbid();
        if (!ValidateWebhookRequest(request, out var name, out var url, out var events, out var error)) return BadRequest(new { message = error });
        var secret = string.IsNullOrWhiteSpace(request.Secreto) ? Convert.ToBase64String(System.Security.Cryptography.RandomNumberGenerator.GetBytes(32)) : request.Secreto.Trim();
        if (secret.Length < 24) return BadRequest(new { message = "El secreto HMAC debe tener al menos 24 caracteres." });
        var row = new WebhookSubscriptionEntity { Id = Guid.NewGuid(), EmpresaId = empresaId, Nombre = name, UrlDestino = url, SecretoProtegido = protector.Protect(secret), EventosJson = JsonSerializer.Serialize(events), IsActive = request.IsActive, CreatedAt = DateTimeOffset.UtcNow };
        db.WebhookSubscriptions.Add(row); await db.SaveChangesAsync(ct);
        return CreatedAtAction(nameof(GetWebhooks), new { id = row.Id }, new { subscription = ToResponse(row), secret });
    }

    [HttpPut("webhooks/{id:guid}")]
    public async Task<IActionResult> UpdateWebhook(Guid id, [FromBody] WebhookSubscriptionRequest request, CancellationToken ct)
    {
        if (!TryTenant(out var empresaId)) return Forbid();
        var row = await db.WebhookSubscriptions.SingleOrDefaultAsync(x => x.Id == id && x.EmpresaId == empresaId, ct);
        if (row is null) return NotFound();
        if (!ValidateWebhookRequest(request, out var name, out var url, out var events, out var error)) return BadRequest(new { message = error });
        row.Nombre = name; row.UrlDestino = url; row.EventosJson = JsonSerializer.Serialize(events); row.IsActive = request.IsActive; row.UpdatedAt = DateTimeOffset.UtcNow;
        if (!string.IsNullOrWhiteSpace(request.Secreto))
        {
            if (request.Secreto.Trim().Length < 24) return BadRequest(new { message = "El secreto HMAC debe tener al menos 24 caracteres." });
            row.SecretoProtegido = protector.Protect(request.Secreto.Trim());
        }
        await db.SaveChangesAsync(ct); return Ok(ToResponse(row));
    }

    [HttpDelete("webhooks/{id:guid}")]
    public async Task<IActionResult> DeleteWebhook(Guid id, CancellationToken ct)
    {
        if (!TryTenant(out var empresaId)) return Forbid();
        var row = await db.WebhookSubscriptions.SingleOrDefaultAsync(x => x.Id == id && x.EmpresaId == empresaId, ct);
        if (row is null) return NotFound(); row.IsActive = false; row.UpdatedAt = DateTimeOffset.UtcNow; await db.SaveChangesAsync(ct); return NoContent();
    }

    [HttpGet("webhooks/{id:guid}/deliveries")]
    public async Task<IActionResult> GetDeliveries(Guid id, [FromQuery] int skip = 0, [FromQuery] int take = 50, CancellationToken ct = default)
    {
        if (!TryTenant(out var empresaId)) return Forbid();
        if (!await db.WebhookSubscriptions.AnyAsync(x => x.Id == id && x.EmpresaId == empresaId, ct)) return NotFound();
        skip = Math.Max(0, skip); take = Math.Clamp(take, 1, 100);
        var rows = await db.WebhookDeliveries.AsNoTracking().Where(x => x.SubscriptionId == id && x.EmpresaId == empresaId).OrderByDescending(x => x.CreatedAt).Skip(skip).Take(take).ToListAsync(ct);
        return Ok(rows.Select(x => new WebhookDeliveryResponse(x.Id, x.Evento, x.Estado, x.Intentos, x.ProximoIntentoAt, x.EntregadoAt, x.RespuestaHttp, x.RespuestaResumen, x.CreatedAt)));
    }

    [HttpPost("webhooks/deliveries/{id:guid}/retry")]
    public async Task<IActionResult> Retry(Guid id, CancellationToken ct)
    {
        if (!TryTenant(out var empresaId)) return Forbid();
        var row = await db.WebhookDeliveries.SingleOrDefaultAsync(x => x.Id == id && x.EmpresaId == empresaId, ct);
        if (row is null) return NotFound();
        if (row.Estado == "Entregado") return Conflict(new { message = "La entrega ya fue completada." });
        row.Estado = "Pendiente"; row.ProximoIntentoAt = DateTimeOffset.UtcNow; await db.SaveChangesAsync(ct); return Accepted();
    }

    private bool TryTenant(out Guid empresaId) { empresaId = tenant.EmpresaId ?? Guid.Empty; return empresaId != Guid.Empty; }
    private static string[] Deserialize(string json) { try { return JsonSerializer.Deserialize<string[]>(json) ?? []; } catch (JsonException) { return []; } }
    private static WebhookSubscriptionResponse ToResponse(WebhookSubscriptionEntity row) => new(row.Id, row.Nombre, row.UrlDestino, Deserialize(row.EventosJson), row.IsActive, row.CreatedAt);
    private static bool ValidateWebhookRequest(WebhookSubscriptionRequest request, out string name, out string url, out string[] events, out string? error)
    {
        name = request.Nombre.Trim(); url = request.UrlDestino.Trim(); events = request.Eventos.Distinct(StringComparer.OrdinalIgnoreCase).ToArray(); error = null;
        if (name.Length is < 2 or > 100) error = "El nombre debe tener entre 2 y 100 caracteres.";
        else if (!Uri.TryCreate(url, UriKind.Absolute, out var uri) || uri.Scheme != Uri.UriSchemeHttps || !string.IsNullOrEmpty(uri.UserInfo) || uri.IsLoopback || uri.Host.Equals("localhost", StringComparison.OrdinalIgnoreCase)) error = "La URL debe ser HTTPS pública, sin credenciales embebidas ni localhost.";
        else if (events.Length == 0 || events.Any(x => !ValidEvents.Contains(x, StringComparer.OrdinalIgnoreCase))) error = "Selecciona al menos un evento válido.";
        return error is null;
    }
}
