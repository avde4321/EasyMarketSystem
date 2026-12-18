using System.Net.Http.Json;
using TestDeIa.Shared.Requests.Auditoria;
using TestDeIa.Shared.Responses.Auditoria;

namespace TestDeIa.Client.Services.Security;

public sealed class ForensicAuditApiClient(HttpClient http)
{
    private sealed record GeneratedPin(string Pin);

    public async Task<string> GeneratePinAsync(CancellationToken ct = default)
    {
        using var response = await http.PostAsync("api/forensic-audit/supervisor-pin/generate", null, ct);
        response.EnsureSuccessStatusCode();
        return (await response.Content.ReadFromJsonAsync<GeneratedPin>(cancellationToken: ct))?.Pin
            ?? throw new HttpRequestException("No se recibió el PIN.");
    }
    public async Task<AuditoriaConfiguracionResponse> GetConfigurationAsync(CancellationToken ct = default) =>
        await http.GetFromJsonAsync<AuditoriaConfiguracionResponse>("api/forensic-audit/configuration", ct)
        ?? new(10m, true, true, true, false);

    public async Task SaveConfigurationAsync(AuditoriaConfiguracionRequest request, CancellationToken ct = default)
    {
        using var response = await http.PutAsJsonAsync("api/forensic-audit/configuration", request, ct);
        response.EnsureSuccessStatusCode();
    }

    public async Task SetPinAsync(string pin, CancellationToken ct = default)
    {
        using var response = await http.PutAsJsonAsync("api/forensic-audit/supervisor-pin", new SupervisorPinRequest { Pin = pin }, ct);
        response.EnsureSuccessStatusCode();
    }

    public async Task<IReadOnlyList<SupervisorResponse>> GetSupervisorsAsync(CancellationToken ct = default) =>
        await http.GetFromJsonAsync<List<SupervisorResponse>>("api/forensic-audit/supervisors", ct) ?? [];

    public async Task ValidatePinAsync(AutorizarAccionRequest request, CancellationToken ct = default)
    {
        using var response = await http.PostAsJsonAsync("api/forensic-audit/validate-pin", request, ct);
        response.EnsureSuccessStatusCode();
    }

    public async Task<IReadOnlyList<AuditoriaForenseResponse>> GetAuditAsync(string query, CancellationToken ct = default) =>
        await http.GetFromJsonAsync<List<AuditoriaForenseResponse>>($"api/forensic-audit{query}", ct) ?? [];
}
