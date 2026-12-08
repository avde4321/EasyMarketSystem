using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.DataProtection;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.WebUtilities;
using Microsoft.EntityFrameworkCore;
using System.Text;
using System.Text.Json;
using TestDeIa.Application.Common;
using TestDeIa.Application.Modules.Integraciones.Ports.In;
using TestDeIa.Api.Reporting;
using TestDeIa.Domain.Modules.Facturacion.Entities;
using TestDeIa.Infrastructure.Persistence;
using TestDeIa.Shared.Requests.Integraciones;
using TestDeIa.Shared.Security;

namespace TestDeIa.Api.Controllers;

[ApiController]
[Authorize]
[Route("api/whatsapp")]
public sealed class WhatsAppController(
    IWhatsAppService whatsAppService,
    ITenantContextAccessor tenantContextAccessor,
    IDataProtectionProvider dataProtectionProvider,
    TestDeIaDbContext db,
    FacturaDocumentQueryService documentQuery,
    FacturaRideRdlcRenderer rideRenderer,
    ProformaRidePdfService proformaRidePdfService) : ControllerBase
{
    private readonly IDataProtector publicLinkProtector = dataProtectionProvider.CreateProtector("EasyMarket.WhatsApp.CloudApiToken.v1");

    [AllowAnonymous]
    [HttpGet("documentos/{token}")]
    public async Task<IActionResult> ObtenerDocumentoCompartido(string token, CancellationToken cancellationToken)
    {
        WhatsAppPublicDocumentToken? link;
        try
        {
            var protectedPayload = Encoding.UTF8.GetString(WebEncoders.Base64UrlDecode(token));
            link = JsonSerializer.Deserialize<WhatsAppPublicDocumentToken>(publicLinkProtector.Unprotect(protectedPayload));
        }
        catch (Exception exception) when (exception is System.Security.Cryptography.CryptographicException or JsonException or ArgumentException or FormatException)
        { return NotFound(); }

        if (link is null || link.EmpresaId == Guid.Empty || link.DocumentoId == Guid.Empty || link.ExpiraUtc <= DateTimeOffset.UtcNow ||
            link.Formato is not ("pdf" or "xml" or "proforma-pdf")) return NotFound();

        Response.Headers.CacheControl = "private, no-store";
        if (link.Formato == "proforma-pdf")
        {
            var proformaRide = await proformaRidePdfService.RenderAsync(link.EmpresaId, link.DocumentoId, cancellationToken);
            return proformaRide is null ? NotFound() : File(proformaRide.Content, "application/pdf", proformaRide.FileName);
        }

        tenantContextAccessor.EmpresaId = link.EmpresaId;
        try
        {
            var factura = await db.Facturas.IgnoreQueryFilters().AsNoTracking()
                .FirstOrDefaultAsync(item => item.Id == link.DocumentoId && item.EmpresaId == link.EmpresaId, cancellationToken);
            if (factura is null || factura.Estado != FacturaEstado.AUTORIZADO || string.IsNullOrWhiteSpace(factura.XmlFirmado))
                return NotFound();

            if (link.Formato == "xml")
                return File(System.Text.Encoding.UTF8.GetBytes(factura.XmlFirmado), "application/xml", $"FACTURA-{factura.Id:N}.xml");

            var ride = await documentQuery.GetFacturaRideAsync(factura.Id, cancellationToken);
            if (ride is null) return NotFound();
            var pdf = await rideRenderer.RenderAsync(ride, cancellationToken);
            return File(pdf, "application/pdf", $"RIDE-{ride.NumeroComprobante}.pdf");
        }
        finally
        {
            tenantContextAccessor.EmpresaId = null;
            tenantContextAccessor.UserId = null;
        }
    }

    [HttpPost("enviar-comprobante")]
    [Authorize(Policy = SecurityPolicyNames.FacturacionMonitor)]
    public async Task<IActionResult> EnviarComprobante(
        [FromBody] EnviarWhatsAppDto request,
        CancellationToken cancellationToken)
    {
        try
        {
            var empresaId = ResolveEmpresaId();
            return Ok(await whatsAppService.EnviarComprobanteWhatsAppAsync(request, empresaId, cancellationToken));
        }
        catch (InvalidOperationException exception)
        {
            return Conflict(new { message = exception.Message });
        }
    }

    [HttpPost("recordatorio-cobro")]
    [Authorize(Policy = SecurityPolicyNames.FacturacionMonitor)]
    public async Task<IActionResult> EnviarRecordatorioCobro(
        [FromBody] EnviarRecordatorioPagoDto request,
        CancellationToken cancellationToken)
    {
        try
        {
            var empresaId = ResolveEmpresaId();
            if (request.DocumentoId is { } facturaId)
            {
                var invoice = await db.Facturas.IgnoreQueryFilters().AsNoTracking()
                    .FirstOrDefaultAsync(item => item.Id == facturaId && item.EmpresaId == empresaId, cancellationToken);
                if (invoice is null || invoice.Estado != FacturaEstado.AUTORIZADO) return NotFound(new { message = "No se encontró una factura autorizada en la empresa activa." });
                var paid = await db.FacturaPagos.IgnoreQueryFilters().Where(item => item.EmpresaId == empresaId && item.FacturaId == facturaId)
                    .SumAsync(item => (decimal?)item.Monto, cancellationToken) ?? 0m;
                request.SaldoPendiente = Math.Max(0m, invoice.Total - paid);
                request.NombreCliente = invoice.ClienteNombre;
                request.NumeroTelefono = string.IsNullOrWhiteSpace(request.NumeroTelefono) ? invoice.ClienteTelefono ?? string.Empty : request.NumeroTelefono;
                if (request.SaldoPendiente <= 0m) return Conflict(new { message = "La factura no tiene saldo pendiente según los pagos registrados." });
                if (string.IsNullOrWhiteSpace(request.NumeroTelefono)) return BadRequest(new { message = "La factura no tiene un teléfono de cliente registrado." });
            }
            return Ok(await whatsAppService.EnviarRecordatorioPagoAsync(request, empresaId, cancellationToken));
        }
        catch (InvalidOperationException exception)
        {
            return Conflict(new { message = exception.Message });
        }
    }

    private Guid ResolveEmpresaId()
    {
        return tenantContextAccessor.EmpresaId
            ?? throw new InvalidOperationException("No existe una empresa activa para ejecutar la integracion de WhatsApp.");
    }
}
