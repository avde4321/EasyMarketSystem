using System.Net.Http.Json;
using Microsoft.JSInterop;

namespace TestDeIa.Client.Services;

public sealed class LandingMetricsClient(HttpClient http, IJSRuntime js)
{
    public async Task RecordAsync(string evento)
    {
        try
        {
            using var timeout = new CancellationTokenSource(TimeSpan.FromSeconds(2));
            using var response = await http.PostAsJsonAsync("api/public/landing-events", new { evento }, timeout.Token);
        }
        catch (Exception ex) when (ex is HttpRequestException or OperationCanceledException) { }
    }

    public async Task SetAttributionAsync(bool enabled)
    {
        try { await js.InvokeVoidAsync("sessionStorage.setItem", "landing-attribution", enabled ? "1" : "0"); }
        catch (JSException) { }
    }

    public async Task RegistrationCompletedAsync()
    {
        try
        {
            if (await js.InvokeAsync<string?>("sessionStorage.getItem", "landing-attribution") != "1") return;
            await js.InvokeVoidAsync("sessionStorage.removeItem", "landing-attribution");
            await RecordAsync("registro_completado");
        }
        catch (JSException) { }
    }
}
