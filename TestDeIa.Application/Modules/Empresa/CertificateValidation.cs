using System.Formats.Asn1;
using System.Security.Cryptography.X509Certificates;
using System.Text.RegularExpressions;

namespace TestDeIa.Application.Modules.Empresa;

public static class CertificateValidation
{
    public static void EnsureValid(X509Certificate2 certificate, string ruc, DateTimeOffset now)
    {
        if (!certificate.HasPrivateKey)
            throw new InvalidOperationException("El certificado no contiene una clave privada para firmar.");
        if (now.UtcDateTime < certificate.NotBefore.ToUniversalTime() || now.UtcDateTime > certificate.NotAfter.ToUniversalTime())
            throw new InvalidOperationException("El certificado no está vigente.");
        if (ruc.Length != 13 || !ruc.All(char.IsAsciiDigit) || !SubjectRucs(certificate).Contains(ruc))
            throw new InvalidOperationException("No se pudo verificar que el RUC del certificado corresponda a la empresa.");
    }

    public static IReadOnlyCollection<string> SubjectRucs(X509Certificate2 certificate)
    {
        var result = new HashSet<string>(StringComparer.Ordinal);
        var reader = new AsnReader(certificate.SubjectName.RawData, AsnEncodingRules.DER);
        var sequence = reader.ReadSequence();
        while (sequence.HasData)
        {
            var set = sequence.ReadSetOf();
            while (set.HasData)
            {
                var attribute = set.ReadSequence();
                var oid = attribute.ReadObjectIdentifier();
                var tag = attribute.PeekTag();
                if (tag.TagClass != TagClass.Universal || tag.TagValue is not (12 or 19 or 22 or 30)) continue;
                var value = attribute.ReadCharacterString((UniversalTagNumber)tag.TagValue).Trim();
                if (oid is "2.5.4.5" or "2.5.4.97" && value.Length == 13 && value.All(char.IsAsciiDigit))
                    result.Add(value);
                else if (oid is "2.5.4.3" or "2.5.4.5" or "2.5.4.97")
                {
                    var match = Regex.Match(value, @"^RUC\s*[:=]?\s*([0-9]{13})$", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant);
                    if (match.Success) result.Add(match.Groups[1].Value);
                }
            }
        }
        return result;
    }
}
