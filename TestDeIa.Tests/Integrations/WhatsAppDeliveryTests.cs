using System.Net;
using System.Net.Http;
using System.Text;
using System.Text.Json;
using Microsoft.AspNetCore.DataProtection;
using Microsoft.AspNetCore.WebUtilities;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Options;
using TestDeIa.Domain.Modules.Facturacion.Entities;
using TestDeIa.Domain.Modules.Integraciones.Enums;
using TestDeIa.Domain.Modules.Proformas.Enums;
using TestDeIa.Api.Reporting;
using TestDeIa.Infrastructure.Adapters.Out.Integraciones;
using TestDeIa.Infrastructure.Options;
using TestDeIa.Infrastructure.Persistence;
using TestDeIa.Infrastructure.Persistence.Entities;
using TestDeIa.Infrastructure.Persistence.Tenancy;
using TestDeIa.Shared.Requests.Integraciones;

namespace TestDeIa.Tests.Integrations;

public sealed class WhatsAppDeliveryTests
{
    [Fact]
    public async Task ProformaWhatsAppLinkIsHttpsTenantBoundAndServesNamedRidePdf()
    {
        var empresaId = Guid.NewGuid();
        var proformaId = Guid.NewGuid();
        var customerId = Guid.NewGuid();
        var warehouseId = Guid.NewGuid();
        var productId = Guid.NewGuid();
        var tenant = new TenantContextAccessor { EmpresaId = empresaId, IsSystemContext = true };
        var dbOptions = new DbContextOptionsBuilder<TestDeIaDbContext>()
            .UseInMemoryDatabase($"whatsapp-proforma-{Guid.NewGuid():N}").Options;
        var dataProtection = new EphemeralDataProtectionProvider();
        var protector = dataProtection.CreateProtector("EasyMarket.WhatsApp.CloudApiToken.v1");
        var config = new IntegracionesOptions();
        config.WhatsApp.PublicDocumentBaseUrl = "https://api.example.test/";
        var handler = new MetaSuccessHandler();

        await using var db = new TestDeIaDbContext(dbOptions, tenant);
        db.EmpresasEmisoras.Add(new EmpresaEmisoraEntity
        {
            Id = empresaId, OwnerUserId = Guid.NewGuid(), Ruc = "0990000000001", RazonSocial = "Empresa de prueba", DireccionMatriz = "Guayaquil"
        });
        db.EmpresaConfiguracionServicios.Add(new EmpresaConfiguracionServiciosEntity
        {
            Id = Guid.NewGuid(), EmpresaId = empresaId, WhatsAppApiToken = "dp:v1:" + protector.Protect("test-token"),
            WhatsAppPhoneId = "123456", WhatsAppHabilitado = true, WhatsAppComprobanteTemplateName = "proforma_compartida",
            CreatedAt = DateTimeOffset.UtcNow
        });
        var customer = new PersonaEntity
        {
            Id = customerId, EmpresaId = empresaId, TipoIdentificacion = "05", Identificacion = "0920000000",
            RazonSocialONombresCompletos = "Cliente de prueba", DireccionPrincipal = "Guayaquil", IsActive = true, CreatedAt = DateTimeOffset.UtcNow
        };
        db.Personas.Add(customer);
        db.Clientes.Add(new ClienteEntity
        {
            PersonaId = customerId, EmpresaId = empresaId, Persona = customer, TipoCliente = "Natural", EstadoCredito = "Activo",
            IsActive = true, CreatedAt = DateTimeOffset.UtcNow, UsuarioCreacionId = Guid.NewGuid()
        });
        db.Bodegas.Add(new BodegaEntity
        {
            Id = warehouseId, EmpresaId = empresaId, Codigo = "001", Nombre = "Bodega Central", IsActive = true, CreatedAt = DateTimeOffset.UtcNow
        });
        db.Productos.Add(new ProductoEntity
        {
            Id = productId, EmpresaId = empresaId, Codigo = "SKU-1", Nombre = "Producto de prueba", UnidadMedida = "Unidad", CodigoIva = "4",
            PorcentajeIva = 15, PrecioVenta = 12, IsActive = true, ControlaStock = false, CreatedAt = DateTimeOffset.UtcNow
        });
        db.Proformas.Add(new ProformaEntity
        {
            Id = proformaId, EmpresaId = empresaId, ClienteId = customerId, UsuarioId = Guid.NewGuid(), BodegaId = warehouseId,
            Secuencial = "000000123", FechaEmision = DateTimeOffset.UtcNow, Estado = EstadoProforma.Pendiente,
            SubtotalSinImpuestos = 12, SubtotalIVA = 1.8m, Total = 13.8m, CreatedAt = DateTimeOffset.UtcNow,
            Detalles = [new ProformaDetalleEntity
            {
                Id = Guid.NewGuid(), ProductoId = productId, Cantidad = 1, PrecioUnitario = 12, Subtotal = 12, TarifaIVA = 15, ValorIVA = 1.8m
            }]
        });
        await db.SaveChangesAsync();

        var whatsApp = new WhatsAppService(new HttpClient(handler), db, Options.Create(config),
            NullLogger<WhatsAppService>.Instance, dataProtection);
        var sendResult = await whatsApp.EnviarComprobanteWhatsAppAsync(new EnviarWhatsAppDto
        {
            DocumentoId = proformaId, NumeroTelefono = "0991234567", NombreCliente = "Cliente de prueba", TipoDoc = "Proforma"
        }, empresaId);

        Assert.True(sendResult.Succeeded);
        var payload = JsonDocument.Parse(handler.LastPayload!);
        var parameters = payload.RootElement.GetProperty("template").GetProperty("components")[0].GetProperty("parameters");
        var link = new Uri(parameters[2].GetProperty("text").GetString()!);
        Assert.Equal(Uri.UriSchemeHttps, link.Scheme);
        Assert.Equal("No disponible", parameters[3].GetProperty("text").GetString());

        var token = link.Segments[^1].Trim('/');
        var protectedPayload = Encoding.UTF8.GetString(WebEncoders.Base64UrlDecode(token));
        var document = JsonSerializer.Deserialize<WhatsAppPublicDocumentToken>(protector.Unprotect(protectedPayload))!;
        Assert.Equal(empresaId, document.EmpresaId);
        Assert.Equal(proformaId, document.DocumentoId);
        Assert.Equal("proforma-pdf", document.Formato);

        var ride = await new ProformaRidePdfService(db, new SimpleRidePdfRenderer())
            .RenderAsync(empresaId, proformaId, CancellationToken.None);
        Assert.NotNull(ride);
        var pdfText = Encoding.ASCII.GetString(ride.Content);
        Assert.Contains("Cliente de prueba", pdfText);
        Assert.Contains("Bodega Central", pdfText);
        Assert.Contains("Producto de prueba", pdfText);
        Assert.DoesNotContain(customerId.ToString(), pdfText);
        Assert.DoesNotContain(warehouseId.ToString(), pdfText);
        Assert.DoesNotContain(productId.ToString(), pdfText);
    }

    [Fact]
    public async Task AuthorizedInvoiceSendsHttpsProtectedLinksAndPersistsDeliveryHistory()
    {
        var empresaId = Guid.NewGuid();
        var facturaId = Guid.NewGuid();
        var tenant = new TenantContextAccessor { EmpresaId = empresaId, IsSystemContext = true };
        var dbOptions = new DbContextOptionsBuilder<TestDeIaDbContext>()
            .UseInMemoryDatabase($"whatsapp-delivery-{Guid.NewGuid():N}").Options;
        var dataProtection = new EphemeralDataProtectionProvider();
        var protector = dataProtection.CreateProtector("EasyMarket.WhatsApp.CloudApiToken.v1");
        var config = new IntegracionesOptions();
        config.WhatsApp.PublicDocumentBaseUrl = "https://api.example.test/";
        var handler = new MetaSuccessHandler();

        await using var db = new TestDeIaDbContext(dbOptions, tenant);
        db.EmpresasEmisoras.Add(new EmpresaEmisoraEntity
        {
            Id = empresaId, OwnerUserId = Guid.NewGuid(), Ruc = "0990000000001", RazonSocial = "Empresa prueba"
        });
        db.EmpresaConfiguracionServicios.Add(new EmpresaConfiguracionServiciosEntity
        {
            Id = Guid.NewGuid(), EmpresaId = empresaId, WhatsAppApiToken = "dp:v1:" + protector.Protect("test-token"),
            WhatsAppPhoneId = "123456", WhatsAppHabilitado = true, WhatsAppComprobanteTemplateName = "factura_aprobada",
            CreatedAt = DateTimeOffset.UtcNow
        });
        db.Facturas.Add(new FacturaEntity
        {
            Id = facturaId, EmpresaId = empresaId, Secuencial = 1, Establecimiento = "001", PuntoEmision = "001",
            ClienteId = Guid.NewGuid(), BodegaId = Guid.NewGuid(), UsuarioId = Guid.NewGuid(), RucEmisor = "0990000000001",
            RazonSocialEmisor = "Empresa prueba", DireccionMatrizEmisor = "Guayaquil", AmbienteSri = "PRUEBAS",
            TipoEmision = "NORMAL", ClienteTipoIdentificacion = "05", ClienteIdentificacion = "0920000000",
            ClienteNombre = "Cliente prueba", ClienteTelefono = "0991234567", FormaPago = "Efectivo", FormaPagoSriCodigo = "01",
            Estado = FacturaEstado.AUTORIZADO, ClaveAcceso = new string('1', 49), XmlFirmado = "<factura/>",
            FechaEmision = DateTimeOffset.UtcNow, FechaAutorizacion = DateTimeOffset.UtcNow, CreatedAt = DateTimeOffset.UtcNow
        });
        await db.SaveChangesAsync();

        var service = new WhatsAppService(new HttpClient(handler), db, Options.Create(config),
            NullLogger<WhatsAppService>.Instance, dataProtection);
        var result = await service.EnviarComprobanteWhatsAppAsync(new EnviarWhatsAppDto
        {
            DocumentoId = facturaId, NumeroTelefono = "0991234567", NombreCliente = "Cliente prueba", TipoDoc = "Factura"
        }, empresaId);

        Assert.True(result.Succeeded);
        Assert.Equal("Enviado", result.Estado);
        var history = await db.WhatsAppNotificacionesLog.SingleAsync();
        Assert.Equal("593991234567", history.NumeroDestino);
        Assert.Equal("Factura", history.TipoDocumento);
        Assert.Equal(facturaId, history.DocumentoId);
        Assert.Equal(EstadoEnvioWhatsApp.Enviado, history.EstadoEnvio);

        var payload = JsonDocument.Parse(handler.LastPayload!);
        var parameters = payload.RootElement.GetProperty("template").GetProperty("components")[0].GetProperty("parameters");
        foreach (var index in new[] { 2, 3 })
        {
            var link = new Uri(parameters[index].GetProperty("text").GetString()!);
            Assert.Equal(Uri.UriSchemeHttps, link.Scheme);
            Assert.Equal("api.example.test", link.Host);
            var token = link.Segments[^1].Trim('/');
            var protectedPayload = Encoding.UTF8.GetString(WebEncoders.Base64UrlDecode(token));
            var document = JsonSerializer.Deserialize<WhatsAppPublicDocumentToken>(protector.Unprotect(protectedPayload))!;
            Assert.Equal(empresaId, document.EmpresaId);
            Assert.Equal(facturaId, document.DocumentoId);
            Assert.Equal(index == 2 ? "pdf" : "xml", document.Formato);
            Assert.True(document.ExpiraUtc > DateTimeOffset.UtcNow);
        }
    }

    private sealed class MetaSuccessHandler : HttpMessageHandler
    {
        public string? LastPayload { get; private set; }

        protected override async Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
        {
            LastPayload = await request.Content!.ReadAsStringAsync(cancellationToken);
            return new HttpResponseMessage(HttpStatusCode.OK)
            {
                Content = new StringContent("{\"messages\":[{\"id\":\"wamid.test\"}]}", Encoding.UTF8, "application/json")
            };
        }
    }
}
