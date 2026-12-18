using System.ComponentModel.DataAnnotations;

namespace TestDeIa.Shared.Requests.Security;

public sealed class SecurityUserAdminRequest : IValidatableObject
{
    [Required(ErrorMessage = "El tipo de identificacion es obligatorio.")]
    [StringLength(30, ErrorMessage = "El tipo de identificacion no puede superar 30 caracteres.")]
    public string TipoIdentificacion { get; set; } = "05";

    [Required(ErrorMessage = "La identificacion es obligatoria.")]
    [StringLength(30, ErrorMessage = "La identificacion no puede superar 30 caracteres.")]
    public string Identificacion { get; set; } = string.Empty;

    [Required(ErrorMessage = "Los nombres son obligatorios.")]
    [StringLength(120, ErrorMessage = "Los nombres no pueden superar 120 caracteres.")]
    public string Nombres { get; set; } = string.Empty;

    [Required(ErrorMessage = "Los apellidos son obligatorios.")]
    [StringLength(120, ErrorMessage = "Los apellidos no pueden superar 120 caracteres.")]
    public string Apellidos { get; set; } = string.Empty;

    [EmailAddress(ErrorMessage = "El correo no tiene un formato valido.")]
    [StringLength(180, ErrorMessage = "El correo no puede superar 180 caracteres.")]
    public string? Email { get; set; }

    [StringLength(40, ErrorMessage = "El celular no puede superar 40 caracteres.")]
    public string? Telefono { get; set; }

    [StringLength(250, ErrorMessage = "La direccion no puede superar 250 caracteres.")]
    public string? Direccion { get; set; }

    [Required(ErrorMessage = "El usuario es obligatorio.")]
    [StringLength(180, ErrorMessage = "El usuario no puede superar 180 caracteres.")]
    public string UserName { get; set; } = string.Empty;

    [StringLength(80, ErrorMessage = "La clave no puede superar 80 caracteres.")]
    public string? Password { get; set; }

    public string? SupervisorPin { get; set; }
    // Solo ayuda a validar el formulario; el servidor verifica la identidad existente al actualizar.
    public bool EditandoIdentidadInterna { get; set; }

    [Required(ErrorMessage = "Debe seleccionar al menos un rol.")]
    public IReadOnlyCollection<string> Roles { get; set; } = [];

    public IReadOnlyCollection<Guid> PuntoEmisionIds { get; set; } = [];

    public bool IsActive { get; set; } = true;

    public IEnumerable<ValidationResult> Validate(ValidationContext validationContext)
    {
        var tipo = TestDeIa.Shared.Sri.SriCatalogCodes.NormalizeTipoIdentificacionCode(TipoIdentificacion);
        var numero = Identificacion?.Trim() ?? string.Empty;
        // El backend solo acepta conservar ADMIN en la cuenta interna histórica; nunca para crear usuarios.
        if (tipo is "04" or "05" && !(EditandoIdentidadInterna && tipo == "05" && numero == "ADMIN") &&
            (numero.Length != (tipo == "04" ? 13 : 10) || numero.Any(c => c is < '0' or > '9')))
        {
            yield return new ValidationResult(
                tipo == "04" ? "El RUC debe tener 13 dígitos sin letras ni separadores."
                             : "La cédula debe tener 10 dígitos sin letras ni separadores.",
                [nameof(Identificacion)]);
        }
        if (tipo == "06" && numero.Length < 3)
            yield return new ValidationResult("El pasaporte debe tener al menos 3 caracteres.", [nameof(Identificacion)]);
    }
}

