namespace TestDeIa.Shared.Responses.Security;

public sealed class SecurityRoleResponse
{
    public Guid Id { get; set; }

    public string Name { get; set; } = string.Empty;

    public Guid? EmpresaId { get; set; }

    public bool IsSystem { get; set; }

    public bool IsActive { get; set; }

    public IReadOnlyCollection<string> Permissions { get; set; } = [];
}
