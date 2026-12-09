using System.Text;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.RateLimiting;
using Microsoft.EntityFrameworkCore;
using TestDeIa.Api.Reporting;
using TestDeIa.Application.Common;
using TestDeIa.Application.Modules.Cobranza.Ports.In;
using TestDeIa.Domain.Modules.Facturacion.Entities;
using TestDeIa.Infrastructure.Persistence;
using TestDeIa.Infrastructure.Persistence.Entities;

namespace TestDeIa.Api.Controllers;

[ApiController]
[AllowAnonymous]
[EnableRateLimiting("public-client-portal")]
[Route("api/portal-cliente")]
public sealed class PortalClienteController(ICobranzaService cobranza, TestDeIaDbContext db, ITenantContextAccessor tenant,
    FacturaDocumentQueryService documents, FacturaRideRdlcRenderer rideRenderer) : ControllerBase
{
    [HttpGet("{token}")]
    public async Task<IActionResult> EstadoCuenta(string token, CancellationToken cancellationToken)
    {
        ApplyNoCacheHeaders();
        var statement = await cobranza.ObtenerEstadoCuentaPublicoAsync(token, cancellationToken);
        return statement is null ? NotFound() : Ok(statement);
    }

    [HttpGet("{token}/facturas/{facturaId:guid}/xml")]
    public async Task<IActionResult> Xml(string token, Guid facturaId, CancellationToken cancellationToken)
    {
        ApplyNoCacheHeaders();
        var access = await cobranza.ValidarTokenPublicoAsync(token, cancellationToken);
        if (access is null) return NotFound();
        var factura = await FindAuthorizedInvoice(access.EmpresaId, access.ClienteId, facturaId, cancellationToken);
        return factura is null || string.IsNullOrWhiteSpace(factura.XmlFirmado)
            ? NotFound()
            : File(Encoding.UTF8.GetBytes(factura.XmlFirmado), "application/xml", $"FACTURA-{factura.Establecimiento}-{factura.PuntoEmision}-{factura.Secuencial:000000000}.xml");
    }

    [HttpGet("{token}/facturas/{facturaId:guid}/ride")]
    public async Task<IActionResult> Ride(string token, Guid facturaId, CancellationToken cancellationToken)
    {
        ApplyNoCacheHeaders();
        var access = await cobranza.ValidarTokenPublicoAsync(token, cancellationToken);
        if (access is null) return NotFound();
        var factura = await FindAuthorizedInvoice(access.EmpresaId, access.ClienteId, facturaId, cancellationToken);
        if (factura is null || string.IsNullOrWhiteSpace(factura.XmlFirmado)) return NotFound();
        var previousEmpresa = tenant.EmpresaId;
        var previousUser = tenant.UserId;
        var previousSystem = tenant.IsSystemContext;
        tenant.EmpresaId = access.EmpresaId;
        tenant.UserId = null;
        tenant.IsSystemContext = false;
        try
        {
            var ride = await documents.GetFacturaRideAsync(facturaId, access.EmpresaId, cancellationToken);
            if (ride is null) return NotFound();
            var pdf = await rideRenderer.RenderAsync(ride, cancellationToken);
            return File(pdf, "application/pdf", $"RIDE-{ride.NumeroComprobante}.pdf");
        }
        finally
        {
            tenant.EmpresaId = previousEmpresa;
            tenant.UserId = previousUser;
            tenant.IsSystemContext = previousSystem;
        }
    }

    private Task<FacturaEntity?> FindAuthorizedInvoice(Guid empresaId, Guid clienteId, Guid facturaId, CancellationToken cancellationToken) =>
        // Se omite el filtro global por ser una ruta anónima, pero las tres llaves se comparan de forma obligatoria.
        db.Facturas.IgnoreQueryFilters().AsNoTracking().SingleOrDefaultAsync(x => x.EmpresaId == empresaId && x.ClienteId == clienteId &&
            x.Id == facturaId && x.Estado == FacturaEstado.AUTORIZADO, cancellationToken);

    private void ApplyNoCacheHeaders()
    {
        Response.Headers.CacheControl = "private, no-store, no-cache, must-revalidate";
        Response.Headers.Pragma = "no-cache";
        Response.Headers["X-Robots-Tag"] = "noindex, nofollow, noarchive";
        Response.Headers["Referrer-Policy"] = "no-referrer";
    }
}
