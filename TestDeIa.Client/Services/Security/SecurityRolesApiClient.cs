using System.Net.Http.Json;
using TestDeIa.Shared.Requests.Security;
using TestDeIa.Shared.Responses.Security;
using TestDeIa.Shared.Security;

namespace TestDeIa.Client.Services.Security;

public sealed class SecurityRolesApiClient(HttpClient httpClient)
{
    public async Task<IReadOnlyCollection<SecurityRoleResponse>> GetRolesAsync(CancellationToken cancellationToken = default) =>
        await httpClient.GetFromJsonAsync<IReadOnlyCollection<SecurityRoleResponse>>("api/security/roles/administracion", cancellationToken) ?? [];

    public async Task<IReadOnlyCollection<SecurityPermissionDefinition>> GetPermissionsAsync(CancellationToken cancellationToken = default) =>
        await httpClient.GetFromJsonAsync<IReadOnlyCollection<SecurityPermissionDefinition>>("api/security/roles/permisos", cancellationToken) ?? [];

    public Task<HttpResponseMessage> CreateAsync(SecurityRoleRequest request, CancellationToken cancellationToken = default) =>
        httpClient.PostAsJsonAsync("api/security/roles", request, cancellationToken);

    public Task<HttpResponseMessage> UpdateAsync(Guid id, SecurityRoleRequest request, CancellationToken cancellationToken = default) =>
        httpClient.PutAsJsonAsync($"api/security/roles/{id}", request, cancellationToken);

    public Task<HttpResponseMessage> SetActiveAsync(Guid id, bool isActive, CancellationToken cancellationToken = default) =>
        httpClient.PutAsJsonAsync($"api/security/roles/{id}/estado", new SecurityRoleEstadoRequest { IsActive = isActive }, cancellationToken);
}
