using System.Net.Http.Json;
using TestDeIa.Shared.Requests.Pricing;
using TestDeIa.Shared.Responses.Pricing;

namespace TestDeIa.Client.Services.Facturacion;

public sealed class PricingApiClient(HttpClient http)
{
    public async Task<PriceCartResponse> ResolveAsync(PriceCartRequest request, CancellationToken ct = default)
    {
        using var response = await http.PostAsJsonAsync("api/precios/resolver", request, ct);
        if (!response.IsSuccessStatusCode) throw new HttpRequestException(await ReadErrorAsync(response));
        return await response.Content.ReadFromJsonAsync<PriceCartResponse>(cancellationToken: ct)
            ?? new PriceCartResponse(Array.Empty<PriceCartLineResponse>(), 0m);
    }

    public async Task<SaldoFavorResponse> GetWalletAsync(Guid clienteId, CancellationToken ct = default) =>
        await http.GetFromJsonAsync<SaldoFavorResponse>($"api/precios/saldo-favor/{clienteId}", ct)
            ?? new SaldoFavorResponse(clienteId, 0m, Array.Empty<SaldoFavorMovimientoResponse>());

    private static async Task<string> ReadErrorAsync(HttpResponseMessage response)
    {
        try { var error = await response.Content.ReadFromJsonAsync<Dictionary<string, string>>(); if (error?.TryGetValue("message", out var message) == true) return message; }
        catch (System.Text.Json.JsonException) { }
        return "No se pudo resolver el precio o consultar el saldo a favor.";
    }
}
