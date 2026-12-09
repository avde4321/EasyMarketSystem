using System.Net.Http.Json;
using TestDeIa.Shared.Responses.Contabilidad;

namespace TestDeIa.Client.Services.Security;

public sealed class EstudioContableApiClient(HttpClient http)
{
    public async Task<IReadOnlyList<EstudioContableEmpresaResponse>> ObtenerEmpresasAsync(CancellationToken ct = default) =>
        await http.GetFromJsonAsync<List<EstudioContableEmpresaResponse>>("api/estudio-contable/dashboard", ct) ?? [];
}
