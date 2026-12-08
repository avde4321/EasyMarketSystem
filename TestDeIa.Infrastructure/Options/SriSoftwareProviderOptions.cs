namespace TestDeIa.Infrastructure.Options;

/// <summary>
/// Identidad tributaria de EasyMarket Systems como proveedor del software de facturación.
/// Es distinta al RUC emisor de cada empresa cliente.
/// </summary>
public sealed class SriSoftwareProviderOptions
{
    public const string SectionName = "SriSoftwareProvider";
    public string Ruc { get; set; } = string.Empty;

    public string RequireValidRuc()
    {
        var ruc = Ruc?.Trim();
        if (ruc is null || ruc.Length != 13 || ruc.Any(character => character is < '0' or > '9'))
        {
            throw new InvalidOperationException(
                "Configure SriSoftwareProvider:Ruc con el RUC ecuatoriano de EasyMarket Systems (13 dígitos) antes de generar documentos electrónicos.");
        }

        return ruc;
    }
}
