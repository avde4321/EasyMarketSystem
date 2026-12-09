using System.ComponentModel.DataAnnotations;
using System.Globalization;
using TestDeIa.Shared.Requests.Inventario;
using TestDeIa.Shared.Requests.Pricing;

namespace TestDeIa.Tests.Pricing;

public sealed class DecimalRangeCultureTests
{
    [Fact]
    public void DecimalRangeLimitsAreParsedInvariantlyUnderSpanishCulture()
    {
        var originalCulture = CultureInfo.CurrentCulture;
        var originalUiCulture = CultureInfo.CurrentUICulture;

        try
        {
            var spanishCulture = CultureInfo.GetCultureInfo("es-EC");
            CultureInfo.CurrentCulture = spanishCulture;
            CultureInfo.CurrentUICulture = spanishCulture;

            object[] requests =
            [
                new PriceCartLineRequest { ProductoId = Guid.NewGuid(), Cantidad = 0.0001m },
                new SavePriceRuleRequest { ProductoId = Guid.NewGuid(), CantidadMinima = 0.0001m, PrecioUnitario = 0m },
                new SavePromotionLineRequest { ProductoId = Guid.NewGuid(), CantidadRequerida = 0.0001m },
                new CrearOrdenCompraBorradorItemRequest { ProductoId = Guid.NewGuid(), Cantidad = 0.0001m }
            ];

            foreach (var request in requests)
            {
                var results = new List<ValidationResult>();
                var isValid = Validator.TryValidateObject(request, new ValidationContext(request), results, validateAllProperties: true);

                Assert.True(isValid, $"{request.GetType().Name}: {string.Join("; ", results.Select(result => result.ErrorMessage))}");
            }
        }
        finally
        {
            CultureInfo.CurrentCulture = originalCulture;
            CultureInfo.CurrentUICulture = originalUiCulture;
        }
    }
}
