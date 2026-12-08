using System.Xml.Linq;

namespace TestDeIa.Infrastructure.Adapters.Out.Sri;

internal static class SriSoftwareProviderFieldValidator
{
    private const string FieldName = "RUC Proveedor";

    public static void Validate(string xml, string documentName)
    {
        XDocument document;
        try
        {
            document = XDocument.Parse(xml, LoadOptions.None);
        }
        catch (System.Xml.XmlException exception)
        {
            throw new InvalidOperationException($"El XML de {documentName} no es válido y no se transmitirá al SRI.", exception);
        }

        var ruc = document.Root?
            .Element("infoAdicional")?
            .Elements("campoAdicional")
            .FirstOrDefault(field => string.Equals((string?)field.Attribute("nombre"), FieldName, StringComparison.Ordinal))?
            .Value.Trim();

        if (ruc is null || ruc.Length != 13 || ruc.Any(character => character is < '0' or > '9'))
        {
            throw new InvalidOperationException(
                $"El XML de {documentName} no incluye el campo adicional obligatorio '{FieldName}' con un RUC de 13 dígitos. El comprobante no se transmitió; regenérelo con la configuración actual del proveedor de software.");
        }
    }
}
