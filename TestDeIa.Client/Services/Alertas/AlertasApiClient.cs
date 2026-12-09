using System.Net.Http.Json;
using TestDeIa.Shared.Responses.Alertas;

namespace TestDeIa.Client.Services.Alertas;

public sealed class AlertasApiClient(HttpClient http)
{
    public async Task<AlertaResumenResponse> ObtenerResumenAsync(CancellationToken cancellationToken = default) =>
        await http.GetFromJsonAsync<AlertaResumenResponse>("api/alertas/resumen", cancellationToken) ?? new(0, 0, 0, 0, DateTimeOffset.UtcNow);

    public async Task<IReadOnlyList<AlertaResponse>> ListarAsync(bool incluirRevisadas = false, CancellationToken cancellationToken = default) =>
        await http.GetFromJsonAsync<List<AlertaResponse>>($"api/alertas?incluirRevisadas={incluirRevisadas}", cancellationToken) ?? [];

    public async Task MarcarRevisadaAsync(Guid id, CancellationToken cancellationToken = default)
    {
        using var response = await http.PostAsync($"api/alertas/{id}/revisar", content: null, cancellationToken);
        response.EnsureSuccessStatusCode();
    }

    public async Task<AlertaConfiguracionResponse> ObtenerConfiguracionAsync(CancellationToken cancellationToken = default) =>
        await http.GetFromJsonAsync<AlertaConfiguracionResponse>("api/alertas/configuracion", cancellationToken) ?? new(30, 2, 5);

    public async Task GuardarConfiguracionAsync(AlertaConfiguracionResponse config, CancellationToken cancellationToken = default)
    {
        using var response = await http.PutAsJsonAsync("api/alertas/configuracion", config, cancellationToken);
        response.EnsureSuccessStatusCode();
    }
}
