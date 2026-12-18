using System.Globalization;
using System.Text.RegularExpressions;
using System.Xml.Linq;
using Microsoft.EntityFrameworkCore;
using TestDeIa.Application.Common;
using TestDeIa.Application.Modules.Financiero.Models;
using TestDeIa.Application.Modules.Financiero.Ports.In;
using TestDeIa.Application.Modules.Retenciones.Ports.In;
using TestDeIa.Application.Modules.XmlSri.Ports.In;
using TestDeIa.Domain.Modules.Compras.Entities;
using TestDeIa.Domain.Modules.Facturacion.Entities;
using TestDeIa.Domain.Modules.Financiero.Enums;
using TestDeIa.Domain.Modules.Retenciones.Enums;
using TestDeIa.Infrastructure.Persistence;
using TestDeIa.Infrastructure.Persistence.Entities;
using TestDeIa.Shared.Requests.XmlSri;
using TestDeIa.Shared.Responses.Common;
using TestDeIa.Shared.Responses.Financiero;
using TestDeIa.Shared.Responses.XmlSri;

namespace TestDeIa.Infrastructure.Adapters.Out.Financiero;

public sealed class SriRecibidosService(
    TestDeIaDbContext dbContext,
    ITenantContextAccessor tenantContextAccessor,
    IXmlSriParserService xmlSriParser,
    IRetencionService retencionService) : ISriRecibidosUseCase
{
    private const int MaxDocumentsPerBatch = 5_000;
    private static readonly Regex AccessKeyPattern = new("(?<!\\d)\\d{49}(?!\\d)", RegexOptions.Compiled | RegexOptions.CultureInvariant);

    public async Task<SriRecibidoImportResponse> ImportarAsync(
        IReadOnlyCollection<SriRecibidoArchivo> archivos,
        CancellationToken cancellationToken = default)
    {
        var empresaId = GetEmpresaId();
        if (archivos.Count is 0 or > 100)
            throw new InvalidOperationException("Selecciona entre 1 y 100 archivos TXT/XML.");

        var empresa = await dbContext.EmpresasEmisoras.AsNoTracking()
            .Where(current => current.Id == empresaId && current.IsActive)
            .Select(current => new { current.Ruc })
            .SingleOrDefaultAsync(cancellationToken)
            ?? throw new InvalidOperationException("La empresa activa no está disponible para esta sesión.");

        var lote = new SriRecibidoLoteEntity
        {
            Id = Guid.NewGuid(),
            EmpresaId = empresaId,
            NombreArchivo = archivos.Count == 1 ? SafeFileName(archivos.First().NombreArchivo) : $"Lote de {archivos.Count} archivos",
            FechaImportacion = DateTimeOffset.UtcNow,
            UsuarioImportacionId = tenantContextAccessor.UserId,
            CantidadArchivos = archivos.Count
        };
        var response = new SriRecibidoImportResponse { LoteId = lote.Id, ArchivosRecibidos = archivos.Count };
        var seenKeys = new HashSet<string>(StringComparer.Ordinal);
        var rows = new List<SriComprobanteRecibidoEntity>();

        foreach (var archivo in archivos)
        {
            cancellationToken.ThrowIfCancellationRequested();
            if (string.IsNullOrWhiteSpace(archivo.Contenido))
            {
                response.Errores++;
                AddMessage(response, $"{SafeFileName(archivo.NombreArchivo)}: el archivo está vacío.");
                continue;
            }

            try
            {
                var extension = Path.GetExtension(archivo.NombreArchivo);
                if (extension.Equals(".txt", StringComparison.OrdinalIgnoreCase))
                {
                    var keys = ParseAccessKeys(archivo.Contenido);
                    foreach (var key in keys)
                    {
                        if (!seenKeys.Add(key))
                        {
                            response.Duplicados++;
                            continue;
                        }
                        if (seenKeys.Count > MaxDocumentsPerBatch)
                            throw new InvalidOperationException($"El lote supera el máximo de {MaxDocumentsPerBatch} comprobantes.");

                        var row = BuildKeyOnlyRecord(key, empresaId, lote.Id);
                        rows.Add(row);
                    }
                }
                else if (extension.Equals(".xml", StringComparison.OrdinalIgnoreCase))
                {
                    var row = ParseXml(archivo.Contenido, empresaId, lote.Id, empresa.Ruc);
                    if (!seenKeys.Add(row.ClaveAcceso))
                    {
                        var previous = rows.FirstOrDefault(x => x.ClaveAcceso == row.ClaveAcceso);
                        if (previous is not null && string.IsNullOrWhiteSpace(previous.XmlContenido))
                        {
                            rows[rows.IndexOf(previous)] = row;
                            continue;
                        }
                        response.Duplicados++;
                        continue;
                    }

                    rows.Add(row);
                }
                else
                {
                    throw new InvalidOperationException("Formato no admitido. Usa TXT de claves de acceso o XML SRI.");
                }
            }
            catch (Exception exception) when (exception is InvalidOperationException or FormatException or System.Xml.XmlException)
            {
                response.Errores++;
                AddMessage(response, $"{SafeFileName(archivo.NombreArchivo)}: {exception.Message}");
            }
        }

        var importedKeys = rows.Select(current => current.ClaveAcceso).ToArray();
        var stored = new Dictionary<string, SriComprobanteRecibidoEntity>(StringComparer.Ordinal);
        foreach (var keyBatch in importedKeys.Chunk(800))
        {
            var matchingKeys = await dbContext.SriComprobantesRecibidos
                .Where(current => current.EmpresaId == empresaId && keyBatch.Contains(current.ClaveAcceso))
                .ToArrayAsync(cancellationToken);
            foreach (var match in matchingKeys) stored[match.ClaveAcceso] = match;
        }

        var updated = new List<SriComprobanteRecibidoEntity>();
        foreach (var row in rows.ToArray())
        {
            if (!stored.TryGetValue(row.ClaveAcceso, out var existing)) continue;
            rows.Remove(row);
            if (string.IsNullOrWhiteSpace(existing.XmlContenido) && !string.IsNullOrWhiteSpace(row.XmlContenido))
            {
                CopyXmlData(row, existing);
                updated.Add(existing);
            }
            else response.Duplicados++;
        }

        lote.ComprobantesProcesados = rows.Count + updated.Count;
        lote.Errores = response.Errores;
        foreach (var row in rows.Concat(updated))
            await ReconcileAsync(row, empresaId, cancellationToken);

        dbContext.SriRecibidoLotes.Add(lote);
        dbContext.SriComprobantesRecibidos.AddRange(rows);
        await dbContext.SaveChangesAsync(cancellationToken);
        response.ComprobantesInsertados = rows.Count;
        response.ComprobantesActualizados = updated.Count;
        return response;
    }

    private static void CopyXmlData(SriComprobanteRecibidoEntity source, SriComprobanteRecibidoEntity target)
    {
        target.XmlContenido = source.XmlContenido; target.NumeroAutorizacion = source.NumeroAutorizacion;
        target.RazonSocialEmisor = source.RazonSocialEmisor; target.RucReceptor = source.RucReceptor;
        target.NumeroDocumento = source.NumeroDocumento; target.NumeroDocumentoSustento = source.NumeroDocumentoSustento;
        target.FechaEmision = source.FechaEmision; target.BaseIva0 = source.BaseIva0; target.BaseIva5 = source.BaseIva5;
        target.BaseIva8 = source.BaseIva8; target.BaseIva15 = source.BaseIva15; target.IvaTotal = source.IvaTotal;
        target.Total = source.Total; target.RetencionRentaRecibida = source.RetencionRentaRecibida;
        target.RetencionIvaRecibida = source.RetencionIvaRecibida; target.EsAnulado = source.EsAnulado;
        target.UpdatedAt = DateTimeOffset.UtcNow;
    }

    public async Task<PagedResultResponse<SriComprobanteRecibidoResponse>> ConsultarAsync(
        int skip,
        int take,
        byte? estado,
        CancellationToken cancellationToken = default)
    {
        var empresaId = GetEmpresaId();
        skip = Math.Max(0, skip);
        take = Math.Clamp(take, 1, 100);
        var query = dbContext.SriComprobantesRecibidos.AsNoTracking()
            .Where(current => current.EmpresaId == empresaId);
        if (estado.HasValue && Enum.IsDefined(typeof(EstadoConciliacionSri), estado.Value))
            query = query.Where(current => (byte)current.EstadoConciliacion == estado.Value);

        var total = await query.CountAsync(cancellationToken);
        var rows = await query.OrderByDescending(current => current.FechaEmision).ThenBy(current => current.Id)
            .Skip(skip).Take(take).ToArrayAsync(cancellationToken);
        return new PagedResultResponse<SriComprobanteRecibidoResponse>
        {
            Items = rows.Select(Map).ToArray(), TotalCount = total, Skip = skip, Take = take
        };
    }

    public async Task<SriComprobanteRecibidoResponse> RegistrarCompraAsync(
        Guid comprobanteId,
        ConvertirXmlACompraRequest request,
        CancellationToken cancellationToken = default)
    {
        var empresaId = GetEmpresaId();
        var row = await GetRecordAsync(empresaId, comprobanteId, cancellationToken);
        if (row.TipoDocumento != TipoComprobanteRecibidoSri.FacturaProveedor || string.IsNullOrWhiteSpace(row.XmlContenido))
            throw new InvalidOperationException("El registro necesita el XML completo de una factura de proveedor; un TXT con claves no contiene el detalle de compra.");
        if (row.CompraId.HasValue)
            return Map(row);

        await xmlSriParser.ProcesarArchivosXmlMasivosAsync([row.XmlContenido], empresaId, cancellationToken);
        var xmlLog = await dbContext.FacturaCompraXmlLogs
            .SingleOrDefaultAsync(current => current.EmpresaId == empresaId && current.ClaveAcceso == row.ClaveAcceso, cancellationToken)
            ?? throw new InvalidOperationException("No se pudo preparar el XML para el flujo normal de registro de compras.");

        request.FacturaCompraXmlLogId = xmlLog.Id;
        var compra = await xmlSriParser.ConvertirXmlACompraAsync(request, cancellationToken);
        row.CompraId = compra.Id;
        row.UpdatedAt = DateTimeOffset.UtcNow;
        await ReconcileAsync(row, empresaId, cancellationToken);
        await dbContext.SaveChangesAsync(cancellationToken);
        return Map(row);
    }

    public async Task<XmlSriParserResultDto> ObtenerFacturaParseadaAsync(Guid comprobanteId, CancellationToken cancellationToken = default)
    {
        var empresaId = GetEmpresaId();
        var row = await GetRecordAsync(empresaId, comprobanteId, cancellationToken);
        if (row.TipoDocumento != TipoComprobanteRecibidoSri.FacturaProveedor || string.IsNullOrWhiteSpace(row.XmlContenido))
            throw new InvalidOperationException("El comprobante no contiene el XML completo de una factura de proveedor.");
        return xmlSriParser.ParsearXmlFacturaSri(row.XmlContenido);
    }

    public async Task<SriComprobanteRecibidoResponse> CrearBorradorRetencionAsync(
        Guid comprobanteId,
        CancellationToken cancellationToken = default)
    {
        var empresaId = GetEmpresaId();
        var row = await GetRecordAsync(empresaId, comprobanteId, cancellationToken);
        if (row.TipoDocumento != TipoComprobanteRecibidoSri.FacturaProveedor || !row.CompraId.HasValue)
            throw new InvalidOperationException("Primero registra la factura de proveedor en Compras.");

        var existing = await dbContext.ComprobantesRetencion
            .Where(current => current.EmpresaId == empresaId && current.CompraId == row.CompraId.Value)
            .OrderByDescending(current => current.CreatedAt)
            .FirstOrDefaultAsync(cancellationToken);
        if (existing is not null)
        {
            row.RetencionEmitidaId = existing.Id;
            row.EstadoConciliacion = existing.EstadoSRI == EstadoSriRetencion.Autorizado
                ? EstadoConciliacionSri.RegistradoEnCompras
                : EstadoConciliacionSri.RetencionGeneradaPendiente;
            row.UpdatedAt = DateTimeOffset.UtcNow;
            await dbContext.SaveChangesAsync(cancellationToken);
            return Map(row);
        }

        var retencion = await retencionService.CrearRetencionDesdeCompraAsync(row.CompraId.Value, cancellationToken);
        row.RetencionEmitidaId = retencion.Id;
        row.EstadoConciliacion = EstadoConciliacionSri.RetencionGeneradaPendiente;
        row.ObservacionConciliacion = "Borrador generado. Revisa y autoriza el comprobante desde Retenciones SRI.";
        row.UpdatedAt = DateTimeOffset.UtcNow;
        await dbContext.SaveChangesAsync(cancellationToken);
        return Map(row);
    }

    public async Task<PreliquidacionTributariaResponse> PreliquidarAsync(
        int mes,
        int anio,
        CancellationToken cancellationToken = default)
    {
        var empresaId = GetEmpresaId();
        if (mes is < 1 or > 12 || anio is < 2000 or > 2100)
            throw new InvalidOperationException("Selecciona un período fiscal válido.");

        var desde = new DateTimeOffset(anio, mes, 1, 0, 0, 0, TimeSpan.Zero);
        var hasta = desde.AddMonths(1);
        var sales = await dbContext.FacturaDetalles.AsNoTracking()
            .Where(line => line.Factura.EmpresaId == empresaId &&
                line.Factura.Estado == FacturaEstado.AUTORIZADO && line.Factura.FechaEmision >= desde && line.Factura.FechaEmision < hasta)
            .Select(line => new IvaLine(line.PorcentajeIva, line.Subtotal, line.IvaValor))
            .ToArrayAsync(cancellationToken);
        var creditNotes = await dbContext.ComprobanteDetalle.AsNoTracking()
            .Where(line => line.ComprobanteCabecera.EmpresaId == empresaId &&
                line.ComprobanteCabecera.TipoDocumentoId == "04" && line.ComprobanteCabecera.Estado == FacturaEstado.AUTORIZADO &&
                line.ComprobanteCabecera.FechaEmision >= desde && line.ComprobanteCabecera.FechaEmision < hasta)
            .Select(line => new IvaLine(line.PorcentajeIva, line.Subtotal, line.IvaValor))
            .ToArrayAsync(cancellationToken);
        var purchases = await dbContext.CompraDetalles.AsNoTracking()
            .Where(detail => detail.Compra.EmpresaId == empresaId && detail.Compra.EstadoCompra == EstadoCompra.Registrada.ToString() &&
                detail.Compra.FechaEmision >= desde && detail.Compra.FechaEmision < hasta)
            .Select(detail => new IvaLine(detail.PorcentajeIva, detail.CostoTotalSinImpuesto,
                detail.CostoTotalSinImpuesto * detail.PorcentajeIva / 100m))
            .ToArrayAsync(cancellationToken);
        var incomeWithholdings = await dbContext.ComprobanteRetencionDetalles.AsNoTracking()
            .Where(detail => detail.ComprobanteRetencion.EmpresaId == empresaId &&
                detail.ComprobanteRetencion.EstadoSRI == EstadoSriRetencion.Autorizado &&
                detail.ComprobanteRetencion.FechaEmision >= desde && detail.ComprobanteRetencion.FechaEmision < hasta &&
                detail.CodigoImpuesto == "1")
            .Select(detail => new { detail.CodigoRetencionSRI, detail.BaseImponible, detail.ValorRetenido })
            .ToArrayAsync(cancellationToken);
        var receivedWithholdings = await dbContext.SriComprobantesRecibidos.AsNoTracking()
            .Where(current => current.EmpresaId == empresaId && current.TipoDocumento == TipoComprobanteRecibidoSri.RetencionRecibida &&
                current.EstadoConciliacion == EstadoConciliacionSri.Conciliado && !current.EsAnulado &&
                current.FechaEmision >= desde && current.FechaEmision < hasta)
            .GroupBy(_ => 1)
            .Select(group => new
            {
                Renta = group.Sum(current => current.RetencionRentaRecibida),
                Iva = group.Sum(current => current.RetencionIvaRecibida)
            })
            .SingleOrDefaultAsync(cancellationToken);
        var receivedVatRetentions = receivedWithholdings?.Iva ?? 0m;
        var receivedIncomeTaxRetentions = receivedWithholdings?.Renta ?? 0m;

        var ventas = Summarize(sales);
        var notas = Summarize(creditNotes);
        var compras = Summarize(purchases);
        var ivaVentas = ventas.TotalIva - notas.TotalIva;
        var ivaCreditoCompras = compras.TotalIva;
        var retenciones103 = incomeWithholdings.GroupBy(current => current.CodigoRetencionSRI)
            .Select(group => new PreliquidacionRetencionRentaResponse
            {
                CodigoRetencion = group.Key,
                BaseImponible = Round(group.Sum(current => current.BaseImponible)),
                ValorRetenido = Round(group.Sum(current => current.ValorRetenido))
            }).OrderBy(current => current.CodigoRetencion).ToArray();

        return new PreliquidacionTributariaResponse
        {
            Mes = mes,
            Anio = anio,
            RetencionesRecibidas = new PreliquidacionRetencionesRecibidasResponse
            {
                Renta = Round(receivedIncomeTaxRetentions), Iva = Round(receivedVatRetentions)
            },
            Formulario104 = new PreliquidacionFormulario104Response
            {
                Ventas = ventas,
                NotasCredito = notas,
                Compras = compras,
                RetencionesIvaRecibidas = Round(receivedVatRetentions),
                DebitoIvaEstimado = Round(ivaVentas),
                CreditoIvaComprasEstimado = Round(ivaCreditoCompras),
                CreditoPorRetencionesRecibidas = Round(receivedVatRetentions),
                NetoEstimado = Round(ivaVentas - ivaCreditoCompras - receivedVatRetentions)
            },
            Formulario103 = new PreliquidacionFormulario103Response
            {
                Casilleros = retenciones103,
                TotalBaseRetenida = Round(retenciones103.Sum(current => current.BaseImponible)),
                TotalImpuestoRetenido = Round(retenciones103.Sum(current => current.ValorRetenido))
            }
        };
    }

    private async Task ReconcileAsync(SriComprobanteRecibidoEntity row, Guid empresaId, CancellationToken cancellationToken)
    {
        if (row.EsAnulado)
        {
            row.EstadoConciliacion = EstadoConciliacionSri.Anulado;
            row.ObservacionConciliacion = "El comprobante fue marcado como anulado en la autorización recibida.";
            return;
        }

        if (row.TipoDocumento == TipoComprobanteRecibidoSri.RetencionRecibida && string.IsNullOrWhiteSpace(row.XmlContenido))
        {
            row.EstadoConciliacion = EstadoConciliacionSri.PendienteDeXml;
            row.ObservacionConciliacion = "El TXT contiene la clave, pero se requiere el XML autorizado de retención para leer valores y conciliarla.";
            return;
        }

        if (row.TipoDocumento == TipoComprobanteRecibidoSri.RetencionRecibida)
        {
            if (HasMultipleSupportDocuments(row.XmlContenido))
            {
                row.EstadoConciliacion = EstadoConciliacionSri.Diferencia;
                row.ObservacionConciliacion = "La retención incluye varios documentos de sustento; el PoC conserva el XML y requiere conciliación manual para no asignar el total a una sola factura.";
                return;
            }

            var support = ParseSupportDocument(row.NumeroDocumentoSustento);
            var invoiceId = support is null ? null : await dbContext.Facturas.AsNoTracking()
                .Where(current => current.EmpresaId == empresaId && current.ClienteIdentificacion == row.RucEmisor &&
                    current.Establecimiento == support.Value.Establishment && current.PuntoEmision == support.Value.Point &&
                    current.Secuencial == support.Value.Sequence)
                .Select(current => (Guid?)current.Id)
                .FirstOrDefaultAsync(cancellationToken);
            row.FacturaId = invoiceId;
            row.EstadoConciliacion = invoiceId.HasValue
                ? EstadoConciliacionSri.Conciliado
                : EstadoConciliacionSri.PendienteDeRegistrar;
            row.ObservacionConciliacion = invoiceId.HasValue
                ? "Retención recibida conciliada con una factura emitida al cliente que la generó."
                : "No se encontró una factura emitida que coincida con el cliente emisor y el documento de sustento.";
            return;
        }

        var compra = await dbContext.Compras.Include(current => current.Proveedor).ThenInclude(current => current.Persona)
            .AsNoTracking()
            .Where(current => current.EmpresaId == empresaId &&
                ((row.TipoDocumento == TipoComprobanteRecibidoSri.FacturaProveedor &&
                    (current.ClaveAccesoProveedor == row.ClaveAcceso || current.NumeroAutorizacion == row.NumeroAutorizacion)) ||
                 (!string.IsNullOrWhiteSpace(row.NumeroDocumento) &&
                    current.Proveedor.Persona.Identificacion == row.RucEmisor &&
                    current.Establecimiento + "-" + current.PuntoEmision + "-" + current.Secuencial == row.NumeroDocumento)))
            .OrderByDescending(current => current.FechaEmision)
            .FirstOrDefaultAsync(cancellationToken);

        if (compra is null)
        {
            row.EstadoConciliacion = row.TipoDocumento == TipoComprobanteRecibidoSri.FacturaProveedor && string.IsNullOrWhiteSpace(row.XmlContenido)
                ? EstadoConciliacionSri.PendienteDeXml
                : EstadoConciliacionSri.PendienteDeRegistrar;
            row.ObservacionConciliacion = row.EstadoConciliacion == EstadoConciliacionSri.PendienteDeXml
                ? "El TXT contiene la clave de acceso, pero se requiere el XML para ver valores y registrar la compra."
                : "No se encontró una compra coincidente por clave de acceso o proveedor y documento de sustento.";
            return;
        }

        row.CompraId = compra.Id;
        if (row.TipoDocumento == TipoComprobanteRecibidoSri.FacturaProveedor &&
            row.Total > 0m && Math.Abs(row.Total - compra.ImporteTotal) > 0.01m)
        {
            row.EstadoConciliacion = EstadoConciliacionSri.Diferencia;
            row.ObservacionConciliacion = $"El total recibido ({row.Total:0.00}) difiere del registrado en Compras ({compra.ImporteTotal:0.00}).";
            return;
        }

        var withholding = await dbContext.ComprobantesRetencion.AsNoTracking()
            .Where(current => current.EmpresaId == empresaId && current.CompraId == compra.Id)
            .OrderByDescending(current => current.CreatedAt)
            .Select(current => new { current.Id, current.EstadoSRI })
            .FirstOrDefaultAsync(cancellationToken);
        if (withholding is not null)
        {
            row.RetencionEmitidaId = withholding.Id;
            row.EstadoConciliacion = withholding.EstadoSRI == EstadoSriRetencion.Autorizado
                ? EstadoConciliacionSri.RegistradoEnCompras
                : EstadoConciliacionSri.RetencionGeneradaPendiente;
            row.ObservacionConciliacion = "Compra conciliada; existe una retención emitida asociada.";
            return;
        }

        var requiresWithholding = !string.IsNullOrWhiteSpace(compra.Proveedor.CodigoRetencionRentaDefault) ||
                                  !string.IsNullOrWhiteSpace(compra.Proveedor.CodigoRetencionIvaDefault);
        row.EstadoConciliacion = row.TipoDocumento == TipoComprobanteRecibidoSri.FacturaProveedor && requiresWithholding
            ? EstadoConciliacionSri.SinRetencionEmitida
            : EstadoConciliacionSri.RegistradoEnCompras;
        row.ObservacionConciliacion = row.EstadoConciliacion == EstadoConciliacionSri.SinRetencionEmitida
            ? "La compra coincide; revisa si corresponde emitir la retención según el proveedor y la normativa aplicable."
            : "Comprobante conciliado con una compra existente.";
    }

    private async Task<SriComprobanteRecibidoEntity> GetRecordAsync(Guid empresaId, Guid id, CancellationToken cancellationToken) =>
        await dbContext.SriComprobantesRecibidos.SingleOrDefaultAsync(current => current.Id == id && current.EmpresaId == empresaId, cancellationToken)
        ?? throw new InvalidOperationException("El comprobante no existe o no pertenece a la empresa activa.");

    private Guid GetEmpresaId()
    {
        var empresaId = tenantContextAccessor.EmpresaId;
        return empresaId.HasValue && empresaId.Value != Guid.Empty
            ? empresaId.Value
            : throw new InvalidOperationException("Se requiere una empresa activa válida para consultar comprobantes recibidos.");
    }

    private SriComprobanteRecibidoEntity ParseXml(string xml, Guid empresaId, Guid loteId, string rucEmpresa)
    {
        var outer = XDocument.Parse(xml, LoadOptions.None);
        var estadoSri = FindValue(outer.Root, "estado");
        var autorizacion = FindValue(outer.Root, "numeroAutorizacion");
        var embedded = outer.Descendants().FirstOrDefault(current => current.Name.LocalName == "comprobante")?.Value;
        var document = !string.IsNullOrWhiteSpace(embedded) ? XDocument.Parse(embedded, LoadOptions.None) : outer;
        var root = document.Root ?? throw new InvalidOperationException("XML sin elemento raíz.");
        var info = root.Elements().FirstOrDefault(current => current.Name.LocalName == "infoTributaria")
            ?? throw new InvalidOperationException("No se encontró infoTributaria en el XML.");
        var codigo = Read(info, "codDoc");
        var accessKey = Read(info, "claveAcceso");
        if (!IsAccessKey(accessKey))
            throw new InvalidOperationException("El XML no contiene una clave de acceso SRI válida de 49 dígitos.");

        if (codigo == "01")
        {
            var parsed = xmlSriParser.ParsearXmlFacturaSri(xml);
            if (!string.Equals(parsed.RucComprador, rucEmpresa, StringComparison.Ordinal))
                throw new InvalidOperationException("El RUC receptor de la factura no corresponde a la empresa activa.");
            var row = new SriComprobanteRecibidoEntity
            {
                Id = Guid.NewGuid(), EmpresaId = empresaId, LoteId = loteId,
                TipoDocumento = TipoComprobanteRecibidoSri.FacturaProveedor,
                ClaveAcceso = parsed.ClaveAcceso, NumeroAutorizacion = string.IsNullOrWhiteSpace(autorizacion) ? parsed.ClaveAcceso : autorizacion,
                RucEmisor = parsed.RucEmisor, RazonSocialEmisor = parsed.RazonSocialEmisor, RucReceptor = parsed.RucComprador,
                CodigoDocumento = parsed.CodDoc, NumeroDocumento = parsed.EstabPuntoEmiSecuencial,
                FechaEmision = new DateTimeOffset(parsed.FechaEmision.Date, TimeSpan.Zero),
                BaseIva0 = TaxBase(parsed, 0m), BaseIva5 = TaxBase(parsed, 5m), BaseIva8 = TaxBase(parsed, 8m), BaseIva15 = TaxBase(parsed, 15m),
                IvaTotal = parsed.TotalConImpuestos.Where(current => current.Codigo == "2").Sum(current => current.Valor),
                Total = parsed.ImporteTotal, XmlContenido = xml,
                EsAnulado = string.Equals(estadoSri, "ANULADO", StringComparison.OrdinalIgnoreCase),
                CreatedAt = DateTimeOffset.UtcNow
            };
            return row;
        }

        if (codigo != "07")
            throw new InvalidOperationException($"Tipo de comprobante {codigo} no admitido; el PoC concilia facturas y retenciones recibidas.");

        var infoRetencion = root.Elements().FirstOrDefault(current => current.Name.LocalName == "infoCompRetencion")
            ?? throw new InvalidOperationException("No se encontró infoCompRetencion en el XML de retención.");
        var rucReceptor = Read(infoRetencion, "identificacionSujetoRetenido");
        if (!string.Equals(rucReceptor, rucEmpresa, StringComparison.Ordinal))
            throw new InvalidOperationException("El sujeto retenido del XML no corresponde a la empresa activa.");
        // SRI publishes both the flat <impuesto> layout and ATS 2.0 <retenciones><retencion> layout.
        var details = root.Descendants().Where(current => current.Name.LocalName is "impuesto" or "retencion").ToArray();
        var totalIncome = details.Where(current => Read(current, "codigo") == "1").Sum(current => Decimal(Read(current, "valorRetenido")));
        var totalVat = details.Where(current => Read(current, "codigo") == "2").Sum(current => Decimal(Read(current, "valorRetenido")));
        var support = root.Descendants().FirstOrDefault(current => current.Name.LocalName == "numDocSustento")?.Value?.Trim();
        return new SriComprobanteRecibidoEntity
        {
            Id = Guid.NewGuid(), EmpresaId = empresaId, LoteId = loteId,
            TipoDocumento = TipoComprobanteRecibidoSri.RetencionRecibida,
            ClaveAcceso = accessKey, NumeroAutorizacion = string.IsNullOrWhiteSpace(autorizacion) ? accessKey : autorizacion,
            RucEmisor = Read(info, "ruc"), RazonSocialEmisor = Read(info, "razonSocial"), RucReceptor = rucReceptor,
            CodigoDocumento = codigo, NumeroDocumento = $"{Read(info, "estab")}-{Read(info, "ptoEmi")}-{Read(info, "secuencial")}",
            NumeroDocumentoSustento = support,
            FechaEmision = ParseSriDate(Read(infoRetencion, "fechaEmision")),
            RetencionRentaRecibida = totalIncome, RetencionIvaRecibida = totalVat, Total = totalIncome + totalVat,
            XmlContenido = xml, EsAnulado = string.Equals(estadoSri, "ANULADO", StringComparison.OrdinalIgnoreCase),
            CreatedAt = DateTimeOffset.UtcNow
        };
    }

    private static IEnumerable<string> ParseAccessKeys(string content)
    {
        var matches = AccessKeyPattern.Matches(content.TrimStart('\uFEFF'));
        if (matches.Count == 0)
            throw new InvalidOperationException("El TXT no contiene claves SRI de 49 dígitos; se espera una clave por fila.");
        if (matches.Count > MaxDocumentsPerBatch)
            throw new InvalidOperationException($"El TXT supera el máximo de {MaxDocumentsPerBatch} comprobantes por lote.");
        return matches.Select(match => match.Value);
    }

    private static SriComprobanteRecibidoEntity BuildKeyOnlyRecord(string key, Guid empresaId, Guid loteId)
    {
        var code = key.Substring(8, 2);
        var date = ParseSriDate(key[..8]);
        return new SriComprobanteRecibidoEntity
        {
            Id = Guid.NewGuid(), EmpresaId = empresaId, LoteId = loteId,
            TipoDocumento = code == "07" ? TipoComprobanteRecibidoSri.RetencionRecibida : TipoComprobanteRecibidoSri.FacturaProveedor,
            EstadoConciliacion = EstadoConciliacionSri.PendienteDeXml,
            ClaveAcceso = key, NumeroAutorizacion = key, RucEmisor = key.Substring(10, 13), RazonSocialEmisor = "Pendiente de XML",
            RucReceptor = string.Empty, CodigoDocumento = code,
            NumeroDocumento = $"{key.Substring(23, 3)}-{key.Substring(26, 3)}-{key.Substring(29, 9)}",
            FechaEmision = date, CreatedAt = DateTimeOffset.UtcNow,
            ObservacionConciliacion = "TXT recibido: contiene claves de acceso, pero no importes ni XML; adjunta el XML correspondiente para conciliar y registrar."
        };
    }

    private static SriComprobanteRecibidoResponse Map(SriComprobanteRecibidoEntity row) => new()
    {
        Id = row.Id, LoteId = row.LoteId, TipoDocumento = (byte)row.TipoDocumento, TipoDocumentoNombre = row.TipoDocumento.ToString(),
        Estado = (byte)row.EstadoConciliacion, EstadoNombre = row.EstadoConciliacion.ToString(), ClaveAcceso = row.ClaveAcceso,
        NumeroAutorizacion = row.NumeroAutorizacion, RucEmisor = row.RucEmisor, RazonSocialEmisor = row.RazonSocialEmisor,
        RucReceptor = row.RucReceptor, NumeroDocumento = row.NumeroDocumento, NumeroDocumentoSustento = row.NumeroDocumentoSustento,
        FechaEmision = row.FechaEmision, BaseIva0 = row.BaseIva0, BaseIva5 = row.BaseIva5, BaseIva8 = row.BaseIva8,
        BaseIva15 = row.BaseIva15, IvaTotal = row.IvaTotal, Total = row.Total,
        RetencionRentaRecibida = row.RetencionRentaRecibida, RetencionIvaRecibida = row.RetencionIvaRecibida,
        CompraId = row.CompraId, FacturaId = row.FacturaId, RetencionEmitidaId = row.RetencionEmitidaId, ObservacionConciliacion = row.ObservacionConciliacion,
        PuedeRegistrarCompra = row.TipoDocumento == TipoComprobanteRecibidoSri.FacturaProveedor && row.CompraId is null && row.XmlContenido is not null && !row.EsAnulado,
        PuedeCrearRetencion = row.TipoDocumento == TipoComprobanteRecibidoSri.FacturaProveedor && row.CompraId.HasValue && row.RetencionEmitidaId is null && row.EstadoConciliacion == EstadoConciliacionSri.SinRetencionEmitida
    };

    private static PreliquidacionIvaRubrosResponse Summarize(IEnumerable<IvaLine> lines)
    {
        var rows = lines.ToArray();
        return new PreliquidacionIvaRubrosResponse
        {
            Base0 = Round(rows.Where(current => current.Rate == 0m).Sum(current => current.Base)),
            Base5 = Round(rows.Where(current => current.Rate == 5m).Sum(current => current.Base)),
            Base8 = Round(rows.Where(current => current.Rate == 8m).Sum(current => current.Base)),
            Base15 = Round(rows.Where(current => current.Rate == 15m).Sum(current => current.Base)),
            Iva5 = Round(rows.Where(current => current.Rate == 5m).Sum(current => current.Tax)),
            Iva8 = Round(rows.Where(current => current.Rate == 8m).Sum(current => current.Tax)),
            Iva15 = Round(rows.Where(current => current.Rate == 15m).Sum(current => current.Tax)),
            TarifasAdicionales = rows.Where(current => current.Rate != 0m && current.Rate != 5m && current.Rate != 8m && current.Rate != 15m)
                .GroupBy(current => current.Rate)
                .Select(group => new PreliquidacionIvaTarifaResponse
                {
                    Tarifa = group.Key, Base = Round(group.Sum(current => current.Base)), Iva = Round(group.Sum(current => current.Tax))
                }).OrderBy(current => current.Tarifa).ToArray()
        };
    }

    private static decimal TaxBase(XmlSriParserResultDto parsed, decimal rate) =>
        parsed.Detalles.SelectMany(current => current.Impuestos)
            .Where(current => current.Codigo == "2" && current.Tarifa == rate)
            .Sum(current => current.BaseImponible);

    private static bool IsAccessKey(string value) => value.Length == 49 && value.All(char.IsAsciiDigit);

    private static DateTimeOffset ParseSriDate(string value)
    {
        if (DateTime.TryParseExact(value, "ddMMyyyy", CultureInfo.InvariantCulture, DateTimeStyles.None, out var compact) ||
            DateTime.TryParseExact(value, "dd/MM/yyyy", CultureInfo.InvariantCulture, DateTimeStyles.None, out compact))
            return new DateTimeOffset(compact.Date, TimeSpan.Zero);
        throw new FormatException("La fecha no corresponde al formato SRI esperado.");
    }

    private static (string Establishment, string Point, long Sequence)? ParseSupportDocument(string? value)
    {
        var digits = new string((value ?? string.Empty).Where(char.IsAsciiDigit).ToArray());
        if (digits.Length is < 7 or > 15)
            return null;
        var sequence = digits[6..].PadLeft(9, '0');
        return (digits[..3], digits[3..6], long.TryParse(sequence, NumberStyles.None, CultureInfo.InvariantCulture, out var parsed) ? parsed : 0L);
    }

    private static bool HasMultipleSupportDocuments(string? xml)
    {
        if (string.IsNullOrWhiteSpace(xml)) return false;
        var outer = XDocument.Parse(xml, LoadOptions.None);
        var embedded = outer.Descendants().FirstOrDefault(current => current.Name.LocalName == "comprobante")?.Value;
        var document = string.IsNullOrWhiteSpace(embedded) ? outer : XDocument.Parse(embedded, LoadOptions.None);
        return document.Descendants().Count(current => current.Name.LocalName == "docSustento") > 1;
    }

    private static decimal Decimal(string value) => decimal.TryParse(value, NumberStyles.Number, CultureInfo.InvariantCulture, out var parsed) ? parsed : 0m;
    private static decimal Round(decimal value) => Math.Round(value, 2, MidpointRounding.AwayFromZero);
    private static string SafeFileName(string value) => Path.GetFileName(value).Trim();
    private static string Read(XElement parent, string localName) => parent.Elements().FirstOrDefault(current => current.Name.LocalName == localName)?.Value.Trim() ?? string.Empty;
    private static string FindValue(XElement? parent, string localName) => parent?.DescendantsAndSelf().FirstOrDefault(current => current.Name.LocalName == localName)?.Value.Trim() ?? string.Empty;
    private static void AddMessage(SriRecibidoImportResponse response, string message)
    {
        if (response.Mensajes.Count < 100)
            response.Mensajes = response.Mensajes.Append(message).ToArray();
    }

    private sealed record IvaLine(decimal Rate, decimal Base, decimal Tax);
}
