using System.ComponentModel.DataAnnotations;

namespace TestDeIa.Shared.Requests.Security;

public sealed class SecurityRoleRequest
{
    [Required(ErrorMessage = "El nombre del perfil es obligatorio.")]
    [StringLength(80, MinimumLength = 3, ErrorMessage = "El nombre debe tener entre 3 y 80 caracteres.")]
    public string Name { get; set; } = string.Empty;

    public IReadOnlyCollection<string> Permissions { get; set; } = [];
}
