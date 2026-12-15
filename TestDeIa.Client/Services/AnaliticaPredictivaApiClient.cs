using System.Net.Http.Json;
using TestDeIa.Shared.Responses.AnaliticaPredictiva;

namespace TestDeIa.Client.Services;

public sealed class AnaliticaPredictivaApiClient(HttpClient httpClient)
{
    public async Task<AnalisisPredictivoResponse?> ObtenerAnalisisAsync(
        int mesesHistoricos = 12,
        int limiteProductos = 20,
        Guid? bodegaId = null,
        CancellationToken cancellationToken = default)
    {
        var bodega = bodegaId.HasValue && bodegaId.Value != Guid.Empty
            ? $"&bodegaId={Uri.EscapeDataString(bodegaId.Value.ToString())}"
            : string.Empty;
        return await httpClient.GetFromJsonAsync<AnalisisPredictivoResponse>(
            $"api/analitica-predictiva/analisis?mesesHistoricos={mesesHistoricos}&limiteProductos={limiteProductos}{bodega}",
            cancellationToken);
    }
}
