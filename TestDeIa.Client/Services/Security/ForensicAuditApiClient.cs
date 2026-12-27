using System.Net.Http.Json;
using TestDeIa.Shared.Requests.Auditoria;
using TestDeIa.Shared.Responses.Auditoria;
using TestDeIa.Shared.Security;

namespace TestDeIa.Client.Services.Security;

public sealed class ForensicAuditApiClient(HttpClient http)
{
    public async Task<IReadOnlyList<ContextualPinResponse>> GetIssuedPinsAsync(CancellationToken ct = default) =>
        await http.GetFromJsonAsync<List<ContextualPinResponse>>("api/forensic-audit/contextual-pins/issued", ct) ?? [];
    public async Task RevokePinAsync(Guid id, CancellationToken ct = default)
    {
        using var response = await http.DeleteAsync($"api/forensic-audit/contextual-pins/{id}", ct);
        response.EnsureSuccessStatusCode();
    }
    public async Task<IReadOnlyList<ContextualPinRecipient>> GetPinRecipientsAsync(CancellationToken ct = default) =>
        await http.GetFromJsonAsync<List<ContextualPinRecipient>>("api/forensic-audit/contextual-pins/recipients", ct) ?? [];
    public async Task<IReadOnlyList<ContextualPinResponse>> GetContextualPinsAsync(string purpose, CancellationToken ct = default) =>
        await http.GetFromJsonAsync<List<ContextualPinResponse>>($"api/forensic-audit/contextual-pins?purpose={Uri.EscapeDataString(purpose)}", ct) ?? [];
    public async Task<ContextualPinResponse> CreateContextualPinAsync(CreateContextualPinRequest request, CancellationToken ct = default)
    {
        using var response = await http.PostAsJsonAsync("api/forensic-audit/contextual-pins", request, ct);
        response.EnsureSuccessStatusCode();
        return await response.Content.ReadFromJsonAsync<ContextualPinResponse>(cancellationToken: ct)
            ?? throw new HttpRequestException("No se recibió la autorización.");
    }
    public async Task<AuditoriaConfiguracionResponse> GetConfigurationAsync(CancellationToken ct = default) =>
        await http.GetFromJsonAsync<AuditoriaConfiguracionResponse>("api/forensic-audit/configuration", ct)
        ?? new(10m, true, true, true, false);

    public async Task SaveConfigurationAsync(AuditoriaConfiguracionRequest request, CancellationToken ct = default)
    {
        using var response = await http.PutAsJsonAsync("api/forensic-audit/configuration", request, ct);
        response.EnsureSuccessStatusCode();
    }

    public async Task<IReadOnlyList<SupervisorResponse>> GetSupervisorsAsync(CancellationToken ct = default) =>
        await http.GetFromJsonAsync<List<SupervisorResponse>>("api/forensic-audit/supervisors", ct) ?? [];

    public async Task<IReadOnlyList<AuditoriaForenseResponse>> GetAuditAsync(string query, CancellationToken ct = default) =>
        await http.GetFromJsonAsync<List<AuditoriaForenseResponse>>($"api/forensic-audit{query}", ct) ?? [];
}
