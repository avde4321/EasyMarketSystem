using System.Text.RegularExpressions;
using TestDeIa.Client.Layout;

namespace TestDeIa.Tests.Client;

public sealed class NavMenuRoutesTests
{
    [Theory]
    [InlineData("seguridad/roles", "seguridad", "seguridad/roles")]
    [InlineData("seguridad/roles?tab=permisos", "seguridad", "seguridad/roles")]
    [InlineData("retenciones/aplicar/123#detalle", "compras", "retenciones/aplicar")]
    [InlineData("empresa/whatsapp", "configuracion", "empresa/whatsapp")]
    [InlineData("reporteria/analitica-predictiva", "reporteria", "reporteria/analitica-predictiva")]
    [InlineData("seguridad/auditoria-forense", "seguridad", "seguridad/auditoria-forense")]
    [InlineData("", null, null)]
    public void ResolvesTheMostSpecificMenuRoute(string path, string? group, string? match)
    {
        Assert.Equal(group, NavMenuRoutes.GroupFor(path));
        Assert.Equal(match, NavMenuRoutes.MatchPath(path));
    }

    [Fact]
    public void EverySublinkHasARouteMapping()
    {
        using var stream = typeof(NavMenuRoutesTests).Assembly.GetManifestResourceStream("NavMenuMarkup")!;
        using var reader = new StreamReader(stream);
        var links = Regex.Matches(reader.ReadToEnd(), @"<NavLink[^>]+href=""([^""]+)""[^>]*>");
        var sublinks = links.Where(match => match.Value.Contains("nav-sublink", StringComparison.Ordinal)
            || match.Value.Contains("SubLinkClass", StringComparison.Ordinal)).ToArray();
        Assert.NotEmpty(sublinks);
        foreach (var link in sublinks)
        {
            Assert.Contains("SubLinkClass", link.Value);
            var path = link.Groups[1].Value;
            Assert.Equal(path, NavMenuRoutes.MatchPath(path));
            Assert.NotNull(NavMenuRoutes.GroupFor(path));
        }
    }
}
