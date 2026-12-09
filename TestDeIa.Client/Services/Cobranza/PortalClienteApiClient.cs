using System.Net;
using System.Net.Http.Json;
using TestDeIa.Shared.Responses.Cobranza;

namespace TestDeIa.Client.Services.Cobranza;

public sealed class PortalClienteApiClient(HttpClient http)
{
    public Uri BaseAddress => http.BaseAddress ?? throw new InvalidOperationException("No está configurada la dirección de la API.");
    public async Task<CobranzaEstadoCuentaResponse?> ObtenerEstadoAsync(string token, CancellationToken ct = default)
    {
        using var response = await http.GetAsync($"api/portal-cliente/{Uri.EscapeDataString(token)}", ct);
        if (response.StatusCode == HttpStatusCode.NotFound) return null;
        response.EnsureSuccessStatusCode();
        return await response.Content.ReadFromJsonAsync<CobranzaEstadoCuentaResponse>(cancellationToken: ct);
    }
    public string DescargarRideUrl(string token, Guid facturaId) => $"api/portal-cliente/{Uri.EscapeDataString(token)}/facturas/{facturaId}/ride";
    public string DescargarXmlUrl(string token, Guid facturaId) => $"api/portal-cliente/{Uri.EscapeDataString(token)}/facturas/{facturaId}/xml";
}
