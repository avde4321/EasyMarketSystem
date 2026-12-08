using System.Net.Http.Json;
using TestDeIa.Shared.Requests.Integraciones;
using TestDeIa.Shared.Responses.Integraciones;

namespace TestDeIa.Client.Services.Integraciones;

public sealed class WhatsAppConfiguracionApiClient(HttpClient httpClient)
{
    public async Task<WhatsAppConfiguracionResponse?> ObtenerAsync(CancellationToken cancellationToken = default) =>
        await httpClient.GetFromJsonAsync<WhatsAppConfiguracionResponse?>("api/empresa/whatsapp", cancellationToken);

    public async Task<IReadOnlyCollection<WhatsAppConfiguracionResponse>> ObtenerAsignadasAsync(CancellationToken cancellationToken = default) =>
        await httpClient.GetFromJsonAsync<IReadOnlyCollection<WhatsAppConfiguracionResponse>>("api/empresa/whatsapp/consulta", cancellationToken) ?? [];

    public async Task<WhatsAppConfiguracionResponse> GuardarAsync(WhatsAppConfiguracionRequest request, CancellationToken cancellationToken = default)
    {
        using var response = await httpClient.PutAsJsonAsync("api/empresa/whatsapp", request, cancellationToken);
        if (response.IsSuccessStatusCode)
            return await response.Content.ReadFromJsonAsync<WhatsAppConfiguracionResponse>(cancellationToken: cancellationToken)
                ?? throw new InvalidOperationException("El servidor guardó la configuración pero no devolvió los datos.");
        var detail = await response.Content.ReadAsStringAsync(cancellationToken);
        throw new HttpRequestException(string.IsNullOrWhiteSpace(detail) ? "No se pudo guardar la configuración de WhatsApp." : detail, null, response.StatusCode);
    }

    public async Task<WhatsAppConfiguracionPruebaResponse> ProbarAsync(CancellationToken cancellationToken = default)
    {
        using var response = await httpClient.PostAsync("api/empresa/whatsapp/probar", null, cancellationToken);
        if (response.IsSuccessStatusCode)
            return await response.Content.ReadFromJsonAsync<WhatsAppConfiguracionPruebaResponse>(cancellationToken: cancellationToken)
                ?? throw new InvalidOperationException("Meta validó el número, pero no se recibió su información.");
        var detail = await response.Content.ReadAsStringAsync(cancellationToken);
        throw new HttpRequestException(string.IsNullOrWhiteSpace(detail) ? "No se pudo probar la conexión con Meta." : detail, null, response.StatusCode);
    }
}
