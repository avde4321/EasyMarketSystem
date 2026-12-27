using System.ComponentModel.DataAnnotations;
using TestDeIa.Shared.Requests.Saas;

namespace TestDeIa.Tests.Saas;

public sealed class PublicTenantPlanValidationTests
{
    [Theory]
    [InlineData(true, 0, true)]
    [InlineData(true, 1, true)]
    [InlineData(false, 0, false)]
    [InlineData(false, 1, true)]
    [InlineData(false, 2, true)]
    [InlineData(true, -1, false)]
    public void PlanSelectionDependsOnSubscriptionMode(bool demo, int planId, bool valid)
    {
        var dto = new PublicTenantRegisterDto
        {
            EsDemo = demo, PlanId = planId, NombreCompleto = "Prueba Admin", Email = "admin@example.invalid",
            Password = "Registro-Seguro123!", Telefono = "+593991234567", Ruc = "1234567890001",
            RazonSocial = "Empresa prueba", Direccion = "Dirección prueba"
        };
        var results = new List<ValidationResult>();
        Assert.Equal(valid, Validator.TryValidateObject(dto, new ValidationContext(dto), results, true) && !dto.Validate(new ValidationContext(dto)).Any());
        Assert.Equal(valid, !dto.Validate(new ValidationContext(dto)).Any());
    }
}
