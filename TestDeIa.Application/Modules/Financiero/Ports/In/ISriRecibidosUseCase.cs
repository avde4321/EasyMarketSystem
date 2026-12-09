using TestDeIa.Application.Modules.Financiero.Models;
using TestDeIa.Shared.Requests.XmlSri;
using TestDeIa.Shared.Responses.Common;
using TestDeIa.Shared.Responses.Financiero;
using TestDeIa.Shared.Responses.XmlSri;

namespace TestDeIa.Application.Modules.Financiero.Ports.In;

public interface ISriRecibidosUseCase
{
    Task<SriRecibidoImportResponse> ImportarAsync(IReadOnlyCollection<SriRecibidoArchivo> archivos, CancellationToken cancellationToken = default);
    Task<PagedResultResponse<SriComprobanteRecibidoResponse>> ConsultarAsync(int skip, int take, byte? estado, CancellationToken cancellationToken = default);
    Task<SriComprobanteRecibidoResponse> RegistrarCompraAsync(Guid comprobanteId, ConvertirXmlACompraRequest request, CancellationToken cancellationToken = default);
    Task<XmlSriParserResultDto> ObtenerFacturaParseadaAsync(Guid comprobanteId, CancellationToken cancellationToken = default);
    Task<SriComprobanteRecibidoResponse> CrearBorradorRetencionAsync(Guid comprobanteId, CancellationToken cancellationToken = default);
    Task<PreliquidacionTributariaResponse> PreliquidarAsync(int mes, int anio, CancellationToken cancellationToken = default);
}
