using System.Net.Http.Json;
using TestDeIa.Shared.Requests.Pricing;
using TestDeIa.Shared.Responses.Pricing;

namespace TestDeIa.Client.Services.Facturacion;

public sealed record PricingProductOption(Guid ProductoId, string Codigo, string Nombre, decimal PrecioVenta);

public sealed class PricingManagementApiClient(HttpClient http)
{
    public async Task<IReadOnlyList<PriceListResponse>> GetListsAsync(CancellationToken ct = default) =>
        await http.GetFromJsonAsync<IReadOnlyList<PriceListResponse>>("api/precios/listas", ct) ?? [];
    public async Task SaveListAsync(SavePriceListRequest request, CancellationToken ct = default) =>
        await SendAsync("api/precios/listas", HttpMethod.Post, JsonContent.Create(request), ct);
    public async Task DeleteListAsync(Guid id, CancellationToken ct = default) =>
        await SendAsync($"api/precios/listas/{id}", HttpMethod.Delete, null, ct);
    public async Task<IReadOnlyList<PromotionResponse>> GetPromotionsAsync(CancellationToken ct = default) =>
        await http.GetFromJsonAsync<IReadOnlyList<PromotionResponse>>("api/precios/promociones", ct) ?? [];
    public async Task SavePromotionAsync(SavePromotionRequest request, CancellationToken ct = default) =>
        await SendAsync("api/precios/promociones", HttpMethod.Post, JsonContent.Create(request), ct);
    public async Task DeletePromotionAsync(Guid id, CancellationToken ct = default) =>
        await SendAsync($"api/precios/promociones/{id}", HttpMethod.Delete, null, ct);
    public async Task<IReadOnlyList<PricingProductOption>> SearchProductsAsync(string term, CancellationToken ct = default) =>
        await http.GetFromJsonAsync<IReadOnlyList<PricingProductOption>>($"api/precios/productos?term={Uri.EscapeDataString(term)}", ct) ?? [];

    private async Task SendAsync(string uri, HttpMethod method, HttpContent? content, CancellationToken ct)
    {
        using var message = new HttpRequestMessage(method, uri);
        message.Content = content;
        using var response = await http.SendAsync(message, ct);
        if (!response.IsSuccessStatusCode)
        {
            var error = await response.Content.ReadFromJsonAsync<Dictionary<string, string>>(cancellationToken: ct);
            throw new HttpRequestException(error?.GetValueOrDefault("message") ?? "No se pudo guardar la configuración de precios.");
        }
    }
}
