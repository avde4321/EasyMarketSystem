using System.Net.Http.Json;
using TestDeIa.Shared.Requests.Cobranza;
using TestDeIa.Shared.Responses.Cobranza;

namespace TestDeIa.Client.Services.Cobranza;

public sealed class CobranzaApiClient(HttpClient http)
{
    public async Task<CobranzaConfiguracionResponse> ObtenerConfiguracionAsync(CancellationToken ct = default) =>
        await http.GetFromJsonAsync<CobranzaConfiguracionResponse>("api/cobranza/configuracion", ct) ?? new(false, 3, 7, 0, 30, true, true);
    public async Task GuardarConfiguracionAsync(GuardarCobranzaConfiguracionRequest request, CancellationToken ct = default)
    { using var response = await http.PutAsJsonAsync("api/cobranza/configuracion", request, ct); response.EnsureSuccessStatusCode(); }
    public async Task<IReadOnlyList<CobranzaFacturaResponse>> ObtenerCarteraAsync(string? term, CancellationToken ct = default) =>
        await http.GetFromJsonAsync<List<CobranzaFacturaResponse>>($"api/cobranza/cartera?termino={Uri.EscapeDataString(term ?? string.Empty)}", ct) ?? [];
    public async Task<IReadOnlyList<CobranzaGestionResponse>> ObtenerGestionesAsync(Guid? facturaId, CancellationToken ct = default) =>
        await http.GetFromJsonAsync<List<CobranzaGestionResponse>>($"api/cobranza/gestiones{(facturaId.HasValue ? $"?facturaId={facturaId}" : string.Empty)}", ct) ?? [];
    public async Task<string> CrearEnlaceAsync(Guid clienteId, CancellationToken ct = default)
    { using var response = await http.PostAsync($"api/cobranza/clientes/{clienteId}/portal", null, ct); response.EnsureSuccessStatusCode(); var value = await response.Content.ReadFromJsonAsync<PortalLink>(cancellationToken: ct); return value?.Url ?? throw new InvalidOperationException("El servidor no devolvió el enlace público."); }
    public async Task RevocarEnlacesAsync(Guid clienteId, CancellationToken ct = default)
    { using var response = await http.DeleteAsync($"api/cobranza/clientes/{clienteId}/portal", ct); response.EnsureSuccessStatusCode(); }
    public async Task<bool> EnviarRecordatorioAsync(Guid facturaId, CancellationToken ct = default)
    { using var response = await http.PostAsync($"api/cobranza/facturas/{facturaId}/recordatorio", null, ct); response.EnsureSuccessStatusCode(); var value = await response.Content.ReadFromJsonAsync<ReminderResult>(cancellationToken: ct); return value?.Enviado == true; }
    public async Task RegistrarPromesaAsync(RegistrarPromesaPagoRequest request, CancellationToken ct = default)
    { using var response = await http.PostAsJsonAsync("api/cobranza/promesas", request, ct); response.EnsureSuccessStatusCode(); }
    private sealed record PortalLink(string Url, DateTimeOffset ExpiraAt);
    private sealed record ReminderResult(bool Enviado);
}
