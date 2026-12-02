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
