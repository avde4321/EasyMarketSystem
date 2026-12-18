using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging.Abstractions;
using TestDeIa.Application.Common;
using TestDeIa.Application.Modules.Financiero.Models;
using TestDeIa.Application.Modules.Retenciones.Ports.In;
using TestDeIa.Application.Modules.XmlSri.Ports.In;
using TestDeIa.Domain.Modules.Financiero.Enums;
using TestDeIa.Domain.Modules.Facturacion.Entities;
using TestDeIa.Domain.Modules.Retenciones.Enums;
using TestDeIa.Infrastructure.Adapters.Out.Financiero;
using TestDeIa.Infrastructure.Adapters.Out.XmlSri;
using TestDeIa.Infrastructure.Persistence;
using TestDeIa.Infrastructure.Persistence.Entities;
using TestDeIa.Infrastructure.Persistence.Tenancy;
using TestDeIa.Shared.Requests.Retenciones;
using TestDeIa.Shared.Requests.XmlSri;
using TestDeIa.Shared.Responses.Common;
using TestDeIa.Shared.Responses.Compras;
using TestDeIa.Shared.Responses.Retenciones;
using TestDeIa.Shared.Responses.XmlSri;

namespace TestDeIa.Tests.Financiero;

public sealed class SriRecibidosTests
{
    [Fact]
    public async Task ImportTxtExtractsSRIKeyAndKeepsTenantIsolation()
    {
        var tenant = new TenantContextAccessor { EmpresaId = Guid.NewGuid(), UserId = Guid.NewGuid(), IsSystemContext = true };
        var options = new DbContextOptionsBuilder<TestDeIaDbContext>().UseInMemoryDatabase(Guid.NewGuid().ToString("N")).Options;
        await using var context = new TestDeIaDbContext(options, tenant);
        var empresaA = tenant.EmpresaId!.Value;
        var empresaB = Guid.NewGuid();
        const string ruc = "0991234567001";
        context.EmpresasEmisoras.Add(new EmpresaEmisoraEntity { Id = empresaA, Ruc = ruc, IsActive = true });
        context.EmpresasEmisoras.Add(new EmpresaEmisoraEntity { Id = empresaB, Ruc = "0997654321001", IsActive = true });
        await context.SaveChangesAsync();

        var service = new SriRecibidosService(context, tenant, new XmlParserStub(), new RetencionStub());
        var keyA = BuildKey(ruc, '1');
        var imported = await service.ImportarAsync([new SriRecibidoArchivo("sri.txt", $"{keyA}\r\n{keyA}")]);

        Assert.Equal(1, imported.ComprobantesInsertados);
        Assert.Equal(1, imported.Duplicados);
        var repeatedImport = await service.ImportarAsync([new SriRecibidoArchivo("sri.txt", keyA)]);
        Assert.Equal(0, repeatedImport.ComprobantesInsertados);
        Assert.Equal(1, repeatedImport.Duplicados);
        var importedRow = await context.SriComprobantesRecibidos.IgnoreQueryFilters().SingleAsync(row => row.EmpresaId == empresaA);
        Assert.Equal(keyA, importedRow.ClaveAcceso);
        Assert.Equal(EstadoConciliacionSri.PendienteDeXml, importedRow.EstadoConciliacion);

        var otherTenantLote = new SriRecibidoLoteEntity { Id = Guid.NewGuid(), EmpresaId = empresaB, NombreArchivo = "otro.txt", FechaImportacion = DateTimeOffset.UtcNow };
        context.SriRecibidoLotes.Add(otherTenantLote);
        context.SriComprobantesRecibidos.Add(new SriComprobanteRecibidoEntity
        {
            Id = Guid.NewGuid(), EmpresaId = empresaB, LoteId = otherTenantLote.Id,
            ClaveAcceso = BuildKey("0997654321001", '2'), RucEmisor = "0997654321001", RazonSocialEmisor = "Otra empresa",
            RucReceptor = string.Empty, CodigoDocumento = "01", NumeroDocumento = "001-001-000000001",
            FechaEmision = DateTimeOffset.UtcNow, CreatedAt = DateTimeOffset.UtcNow
        });
        await context.SaveChangesAsync();

        tenant.IsSystemContext = false;
        tenant.EmpresaId = empresaA;
        var visible = await context.SriComprobantesRecibidos.AsNoTracking().ToArrayAsync();
        Assert.Single(visible);
        Assert.All(visible, row => Assert.Equal(empresaA, row.EmpresaId));
        var page = await service.ConsultarAsync(0, 20, null);
        Assert.Single(page.Items);
    }

    [Fact]
    public async Task PreliquidationUsesPeriodAndReturnsDraftTotalsWithoutCrossCompanyData()
    {
        var tenant = new TenantContextAccessor { EmpresaId = Guid.NewGuid(), UserId = Guid.NewGuid(), IsSystemContext = true };
        var options = new DbContextOptionsBuilder<TestDeIaDbContext>().UseInMemoryDatabase(Guid.NewGuid().ToString("N")).Options;
        await using var context = new TestDeIaDbContext(options, tenant);
        context.EmpresasEmisoras.Add(new EmpresaEmisoraEntity { Id = tenant.EmpresaId!.Value, Ruc = "0991234567001", IsActive = true });
        var empresaB = Guid.NewGuid();
        context.EmpresasEmisoras.Add(new EmpresaEmisoraEntity { Id = empresaB, Ruc = "0997654321001", IsActive = true });
        var periodStart = new DateTimeOffset(2026, 12, 10, 12, 0, 0, TimeSpan.Zero);
        var invoice = new FacturaEntity
        {
            Id = Guid.NewGuid(), EmpresaId = tenant.EmpresaId.Value, FechaEmision = periodStart,
            Estado = FacturaEstado.AUTORIZADO, ClienteIdentificacion = "0911111111", Establecimiento = "001", PuntoEmision = "001", Secuencial = 1
        };
        invoice.Detalles.Add(new FacturaDetalleEntity
        {
            Id = Guid.NewGuid(), FacturaId = invoice.Id, Factura = invoice, PorcentajeIva = 15m, Subtotal = 100m, IvaValor = 15m
        });
        var creditNote = new ComprobanteCabeceraEntity
        {
            Id = Guid.NewGuid(), EmpresaId = tenant.EmpresaId.Value, TipoDocumentoId = "04", Estado = FacturaEstado.AUTORIZADO,
            FechaEmision = periodStart, Establecimiento = "001", PuntoEmision = "001", ClienteIdentificacion = "0911111111"
        };
        creditNote.Detalles.Add(new ComprobanteDetalleEntity
        {
            Id = Guid.NewGuid(), ComprobanteCabeceraId = creditNote.Id, ComprobanteCabecera = creditNote,
            PorcentajeIva = 15m, Subtotal = 20m, IvaValor = 3m
        });
        var purchase = new CompraEntity
        {
            Id = Guid.NewGuid(), EmpresaId = tenant.EmpresaId.Value, EstadoCompra = "Registrada", FechaEmision = periodStart,
            Establecimiento = "001", PuntoEmision = "001", Secuencial = "000000001"
        };
        purchase.Detalles.Add(new CompraDetalleEntity
        {
            Id = Guid.NewGuid(), EmpresaId = tenant.EmpresaId.Value, CompraId = purchase.Id, Compra = purchase,
            PorcentajeIva = 15m, CostoTotalSinImpuesto = 200m
        });
        purchase.Detalles.Add(new CompraDetalleEntity
        {
            Id = Guid.NewGuid(), EmpresaId = tenant.EmpresaId.Value, CompraId = purchase.Id, Compra = purchase,
            PorcentajeIva = 12m, CostoTotalSinImpuesto = 50m
        });
        var issuedWithholding = new ComprobanteRetencionEntity
        {
            Id = Guid.NewGuid(), EmpresaId = tenant.EmpresaId.Value, ProveedorId = Guid.NewGuid(),
            FechaEmision = periodStart, EstadoSRI = EstadoSriRetencion.Autorizado
        };
        issuedWithholding.Detalles.Add(new ComprobanteRetencionDetalleEntity
        {
            Id = Guid.NewGuid(), ComprobanteRetencionId = issuedWithholding.Id, ComprobanteRetencion = issuedWithholding,
            CodigoImpuesto = "1", CodigoRetencionSRI = "303", BaseImponible = 100m, ValorRetenido = 10m
        });
        var receivedBatch = new SriRecibidoLoteEntity
        {
            Id = Guid.NewGuid(), EmpresaId = tenant.EmpresaId.Value, NombreArchivo = "retenciones.xml", FechaImportacion = periodStart
        };
        var receivedWithholding = new SriComprobanteRecibidoEntity
        {
            Id = Guid.NewGuid(), EmpresaId = tenant.EmpresaId.Value, LoteId = receivedBatch.Id, Lote = receivedBatch,
            TipoDocumento = TipoComprobanteRecibidoSri.RetencionRecibida, EstadoConciliacion = EstadoConciliacionSri.Conciliado,
            ClaveAcceso = BuildKey("0995555555001", '5', "07"), RucEmisor = "0995555555001", RazonSocialEmisor = "Cliente",
            RucReceptor = "0991234567001", CodigoDocumento = "07", NumeroDocumento = "001-001-000000001",
            FechaEmision = periodStart, RetencionRentaRecibida = 20m, RetencionIvaRecibida = 15m, CreatedAt = periodStart
        };
        receivedBatch.Comprobantes.Add(receivedWithholding);
        var foreignBatch = new SriRecibidoLoteEntity
        {
            Id = Guid.NewGuid(), EmpresaId = empresaB, NombreArchivo = "retenciones-b.xml", FechaImportacion = periodStart
        };
        foreignBatch.Comprobantes.Add(new SriComprobanteRecibidoEntity
        {
            Id = Guid.NewGuid(), EmpresaId = empresaB, LoteId = foreignBatch.Id, Lote = foreignBatch,
            TipoDocumento = TipoComprobanteRecibidoSri.RetencionRecibida, EstadoConciliacion = EstadoConciliacionSri.Conciliado,
            ClaveAcceso = BuildKey("0997654321001", '6', "07"), RucEmisor = "0997654321001", RazonSocialEmisor = "Otra empresa",
            RucReceptor = "0997654321001", CodigoDocumento = "07", NumeroDocumento = "001-001-000000002",
            FechaEmision = periodStart, RetencionIvaRecibida = 500m, CreatedAt = periodStart
        });
        context.Facturas.Add(invoice);
        context.ComprobanteCabecera.Add(creditNote);
        context.Compras.Add(purchase);
        context.ComprobantesRetencion.Add(issuedWithholding);
        context.SriRecibidoLotes.AddRange(receivedBatch, foreignBatch);
        await context.SaveChangesAsync();
        var service = new SriRecibidosService(context, tenant, new XmlParserStub(), new RetencionStub());

        var result = await service.PreliquidarAsync(12, 2026);

        Assert.Equal(12, result.Mes);
        Assert.Equal(2026, result.Anio);
        Assert.Equal(12m, result.Formulario104.DebitoIvaEstimado);
        Assert.Equal(36m, result.Formulario104.CreditoIvaComprasEstimado);
        Assert.Equal(6m, Assert.Single(result.Formulario104.Compras.TarifasAdicionales).Iva);
        Assert.Equal(15m, result.Formulario104.CreditoPorRetencionesRecibidas);
        Assert.Equal(20m, result.RetencionesRecibidas.Renta);
        Assert.Equal(15m, result.RetencionesRecibidas.Iva);
        Assert.Equal(-39m, result.Formulario104.NetoEstimado);
        Assert.Equal(10m, result.Formulario103.TotalImpuestoRetenido);
        Assert.Equal("303", Assert.Single(result.Formulario103.Casilleros).CodigoRetencion);
        await Assert.ThrowsAsync<InvalidOperationException>(() => service.PreliquidarAsync(13, 2026));
    }

    [Fact]
    public async Task ImportXmlReadsInvoiceAmountsAndReceivedWithholdingTaxSeparately()
    {
        var tenant = new TenantContextAccessor { EmpresaId = Guid.NewGuid(), UserId = Guid.NewGuid(), IsSystemContext = true };
        var options = new DbContextOptionsBuilder<TestDeIaDbContext>().UseInMemoryDatabase(Guid.NewGuid().ToString("N")).Options;
        await using var context = new TestDeIaDbContext(options, tenant);
        const string companyRuc = "0991234567001";
        context.EmpresasEmisoras.Add(new EmpresaEmisoraEntity { Id = tenant.EmpresaId!.Value, Ruc = companyRuc, IsActive = true });
        await context.SaveChangesAsync();
        var invoiceKey = BuildKey("0995555555001", '3');
        var invoiceXml = $"<factura><infoTributaria><ambiente>1</ambiente><tipoEmision>1</tipoEmision><razonSocial>Proveedor de prueba</razonSocial><ruc>0995555555001</ruc><claveAcceso>{invoiceKey}</claveAcceso><codDoc>01</codDoc><estab>001</estab><ptoEmi>002</ptoEmi><secuencial>000000003</secuencial><dirMatriz>Guayaquil</dirMatriz></infoTributaria><infoFactura><fechaEmision>08/12/2026</fechaEmision><dirEstablecimiento>Guayaquil</dirEstablecimiento><tipoIdentificacionComprador>04</tipoIdentificacionComprador><razonSocialComprador>Empresa activa</razonSocialComprador><identificacionComprador>{companyRuc}</identificacionComprador><totalSinImpuestos>100.00</totalSinImpuestos><totalDescuento>0.00</totalDescuento><propina>0.00</propina><importeTotal>115.00</importeTotal><moneda>DOLAR</moneda><totalConImpuestos><totalImpuesto><codigo>2</codigo><codigoPorcentaje>4</codigoPorcentaje><baseImponible>100.00</baseImponible><valor>15.00</valor></totalImpuesto></totalConImpuestos></infoFactura><detalles><detalle><codigoPrincipal>P-1</codigoPrincipal><descripcion>Producto de prueba</descripcion><cantidad>1.00</cantidad><precioUnitario>100.00</precioUnitario><descuento>0.00</descuento><precioTotalSinImpuesto>100.00</precioTotalSinImpuesto><impuestos><impuesto><codigo>2</codigo><codigoPorcentaje>4</codigoPorcentaje><tarifa>15.00</tarifa><baseImponible>100.00</baseImponible><valor>15.00</valor></impuesto></impuestos></detalle></detalles></factura>";
        var xmlParser = new XmlSriParserService(context, tenant, null!, null!, NullLogger<XmlSriParserService>.Instance);
        var parsed = xmlParser.ParsearXmlFacturaSri(invoiceXml);
        var parser = new XmlParserStub { Parsed = parsed };
        var service = new SriRecibidosService(context, tenant, parser, new RetencionStub());
        await service.ImportarAsync([new SriRecibidoArchivo("claves.txt", invoiceKey)]);
        var originalId = (await context.SriComprobantesRecibidos.SingleAsync(row => row.ClaveAcceso == invoiceKey)).Id;
        var imported = await service.ImportarAsync([new SriRecibidoArchivo("factura.xml", invoiceXml)]);
        Assert.Equal(1, imported.ComprobantesActualizados);
        Assert.Equal(originalId, (await context.SriComprobantesRecibidos.SingleAsync(row => row.ClaveAcceso == invoiceKey)).Id);
        var duplicate = await service.ImportarAsync([new SriRecibidoArchivo("factura.xml", invoiceXml)]);
        Assert.Equal(1, duplicate.Duplicados);
        var invoice = await context.SriComprobantesRecibidos.SingleAsync(row => row.ClaveAcceso == invoiceKey);
        Assert.Equal(115m, invoice.Total);
        Assert.Equal(100m, invoice.BaseIva15);
        Assert.Equal(15m, invoice.IvaTotal);

        var retentionKey = BuildKey("0995555555001", '4', "07");
        var retentionXml = $"<autorizacion><estado>AUTORIZADO</estado><numeroAutorizacion>{retentionKey}</numeroAutorizacion><comprobante><![CDATA[<comprobanteRetencion><infoTributaria><codDoc>07</codDoc><claveAcceso>{retentionKey}</claveAcceso><ruc>0995555555001</ruc><razonSocial>Cliente retenedor</razonSocial><estab>001</estab><ptoEmi>001</ptoEmi><secuencial>000000009</secuencial></infoTributaria><infoCompRetencion><fechaEmision>08/12/2026</fechaEmision><identificacionSujetoRetenido>{companyRuc}</identificacionSujetoRetenido></infoCompRetencion><docsSustento><docSustento><numDocSustento>001002000000003</numDocSustento><retenciones><retencion><codigo>1</codigo><codigoRetencion>303</codigoRetencion><baseImponible>100</baseImponible><valorRetenido>2</valorRetenido></retencion><retencion><codigo>2</codigo><codigoRetencion>1</codigoRetencion><baseImponible>100</baseImponible><valorRetenido>15</valorRetenido></retencion></retenciones></docSustento></docsSustento></comprobanteRetencion>]]></comprobante></autorizacion>";
        await service.ImportarAsync([new SriRecibidoArchivo("retencion.xml", retentionXml)]);
        var retention = await context.SriComprobantesRecibidos.SingleAsync(row => row.ClaveAcceso == retentionKey);
        Assert.Equal(2m, retention.RetencionRentaRecibida);
        Assert.Equal(15m, retention.RetencionIvaRecibida);
        Assert.Equal(17m, retention.Total);
    }

    private static string BuildKey(string ruc, char suffix, string documentCode = "01") => $"01012026" + documentCode + ruc + new string(suffix, 26);

    private sealed class XmlParserStub : IXmlSriParserService
    {
        public XmlSriParserResultDto Parsed { get; init; } = new();
        public XmlSriParserResultDto ParsearXmlFacturaSri(string xmlContent) => Parsed;
        public Task<XmlSriCargaMasivaResponse> ProcesarArchivosXmlMasivosAsync(IReadOnlyCollection<string> xmlsContent, Guid empresaId, CancellationToken cancellationToken = default) => throw new NotSupportedException();
        public Task<PagedResultResponse<FacturaCompraXmlLogResponse>> GetPendientesAsync(int skip, int take, CancellationToken cancellationToken = default) => throw new NotSupportedException();
        public Task<XmlSriParserResultDto> GetParsedAsync(Guid id, CancellationToken cancellationToken = default) => throw new NotSupportedException();
        public Task<string> GetXmlOriginalAsync(Guid id, CancellationToken cancellationToken = default) => throw new NotSupportedException();
        public Task<CompraResponse> ConvertirXmlACompraAsync(ConvertirXmlACompraRequest request, CancellationToken cancellationToken = default) => throw new NotSupportedException();
    }

    private sealed class RetencionStub : IRetencionService
    {
        public Task<PagedResultResponse<CompraPendienteRetencionResponse>> GetComprasPendientesRetencionAsync(string? term, int skip, int take, CancellationToken cancellationToken = default) => throw new NotSupportedException();
        public Task ActualizarParteRelacionadaAsync(Guid id, bool parteRelacionada, CancellationToken cancellationToken = default) => throw new NotSupportedException();
        public Task<PagedResultResponse<ComprobanteRetencionResponse>> GetPagedAsync(string? term, DateTimeOffset fechaDesde, DateTimeOffset fechaHasta, int skip, int take, CancellationToken cancellationToken = default) => throw new NotSupportedException();
        public Task<ComprobanteRetencionResponse?> GetByIdAsync(Guid id, CancellationToken cancellationToken = default) => throw new NotSupportedException();
        public Task<ComprobanteRetencionResponse> CreateAsync(ComprobanteRetencionRequest request, CancellationToken cancellationToken = default) => throw new NotSupportedException();
        public Task<ComprobanteRetencionResponse> CrearRetencionDesdeCompraAsync(Guid compraId, CancellationToken cancellationToken = default) => throw new NotSupportedException();
        public Task<ComprobanteRetencionResponse> ProcesarRetencionSRIAsync(Guid id, CancellationToken cancellationToken = default) => throw new NotSupportedException();
    }
}
