using System.Net.Http.Headers;
using System.Text;
using System.Xml.Linq;
using Microsoft.Extensions.Logging;

namespace TestDeIa.Infrastructure.Adapters.Out.Facturacion;

public sealed class SriSoapClient
{
    private static readonly XNamespace SoapEnvelopeNamespace = "http://schemas.xmlsoap.org/soap/envelope/";
    private static readonly XNamespace RecepcionNamespace = "http://ec.gob.sri.ws.recepcion";
    private static readonly XNamespace AutorizacionNamespace = "http://ec.gob.sri.ws.autorizacion";

    private readonly HttpClient httpClient;
    private readonly SriUrlResolverService urlResolverService;
    private readonly SriResponseParser responseParser;
    private readonly ILogger<SriSoapClient> logger;

    public SriSoapClient(
        HttpClient httpClient,
        SriUrlResolverService urlResolverService,
        SriResponseParser responseParser,
        ILogger<SriSoapClient> logger)
    {
        this.httpClient = httpClient;
        this.urlResolverService = urlResolverService;
        this.responseParser = responseParser;
        this.logger = logger;
    }

    internal async Task<SriRecepcionSoapResponse> ValidarComprobanteAsync(
        string ambienteSri,
        byte[] xmlBytes,
        CancellationToken cancellationToken = default)
    {
        ValidateEnvironment(ambienteSri, xmlBytes);
        var endpoint = urlResolverService.Resolve(ambienteSri).RecepcionUrl;

        var body = new XElement(
            RecepcionNamespace + "validarComprobante",
            new XElement("xml", Convert.ToBase64String(xmlBytes)));

        var responseContent = await SendSoapAsync(endpoint, body, cancellationToken);
        return responseParser.ParseRecepcion(responseContent);
    }

    internal async Task<SriAutorizacionSoapResponse> ConsultarAutorizacionAsync(
        string ambienteSri,
        string claveAcceso,
        CancellationToken cancellationToken = default)
    {
        ValidateAccessKeyEnvironment(ambienteSri, claveAcceso);
        var endpoint = urlResolverService.Resolve(ambienteSri).AutorizacionUrl;

        var body = new XElement(
            AutorizacionNamespace + "autorizacionComprobante",
            new XElement("claveAccesoComprobante", claveAcceso));

        var responseContent = await SendSoapAsync(endpoint, body, cancellationToken);
        return responseParser.ParseAutorizacion(responseContent);
    }

    private async Task<string> SendSoapAsync(string endpoint, XElement bodyContent, CancellationToken cancellationToken)
    {
        var envelope = new XDocument(
            new XDeclaration("1.0", "utf-8", null),
            new XElement(
                SoapEnvelopeNamespace + "Envelope",
                new XAttribute(XNamespace.Xmlns + "soapenv", SoapEnvelopeNamespace),
                new XElement(SoapEnvelopeNamespace + "Header"),
                new XElement(SoapEnvelopeNamespace + "Body", bodyContent)));

        using var request = new HttpRequestMessage(HttpMethod.Post, endpoint)
        {
            Content = new StringContent(envelope.ToString(SaveOptions.DisableFormatting), Encoding.UTF8, "text/xml")
        };

        request.Headers.Accept.Clear();
        request.Headers.Accept.Add(new MediaTypeWithQualityHeaderValue("text/xml"));

        return await SendWithRetryAsync(endpoint, request, cancellationToken);
    }

    public static void ValidateEnvironment(string ambienteSri, byte[] xmlBytes)
    {
        using var stream = new MemoryStream(xmlBytes);
        using var reader = System.Xml.XmlReader.Create(stream, new System.Xml.XmlReaderSettings
        { DtdProcessing = System.Xml.DtdProcessing.Prohibit, XmlResolver = null });
        var document = XDocument.Load(reader);
        var tributaria = document.Root?.Element("infoTributaria")
            ?? throw new InvalidOperationException("El XML no contiene infoTributaria para comprobar su ambiente.");
        if (tributaria.Element("ambiente")?.Value != ambienteSri)
            throw new InvalidOperationException("El ambiente del XML no coincide con el ambiente del envío. No se envió el comprobante.");
        ValidateAccessKeyEnvironment(ambienteSri, tributaria.Element("claveAcceso")?.Value ?? string.Empty);
    }

    private static void ValidateAccessKeyEnvironment(string ambienteSri, string claveAcceso)
    {
        if (ambienteSri is not ("1" or "2") || claveAcceso.Length != 49 || !claveAcceso.All(char.IsDigit) ||
            claveAcceso[23].ToString() != ambienteSri)
            throw new InvalidOperationException("La clave de acceso y el ambiente del envío no coinciden o no son válidos. No se consultó ni envió al SRI.");
    }

    private async Task<string> SendWithRetryAsync(string endpoint, HttpRequestMessage request, CancellationToken cancellationToken)
    {
        const int maxAttempts = 3;
        Exception? lastException = null;

        for (var attempt = 1; attempt <= maxAttempts; attempt++)
        {
            try
            {
                logger.LogInformation("Intento {Attempt}/{MaxAttempts} hacia Web Service SRI {Endpoint}.", attempt, maxAttempts, endpoint);
                using var attemptRequest = await CloneRequestAsync(request, cancellationToken);
                using var response = await httpClient.SendAsync(attemptRequest, HttpCompletionOption.ResponseHeadersRead, cancellationToken);
                var content = await response.Content.ReadAsStringAsync(cancellationToken);

                if (response.IsSuccessStatusCode)
                {
                    logger.LogInformation("Respuesta HTTP {StatusCode} recibida desde SRI en intento {Attempt}.", (int)response.StatusCode, attempt);
                    return content;
                }

                lastException = new HttpRequestException($"SRI devolvio HTTP {(int)response.StatusCode}: {response.ReasonPhrase}. {content}");
            }
            catch (Exception exception) when (!cancellationToken.IsCancellationRequested && exception is HttpRequestException or TaskCanceledException)
            {
                lastException = exception;
                logger.LogWarning(exception, "Fallo temporal al consumir SRI en intento {Attempt}/{MaxAttempts}.", attempt, maxAttempts);
            }

            if (attempt < maxAttempts)
            {
                var delay = TimeSpan.FromMilliseconds(350 * attempt * attempt);
                await Task.Delay(delay, cancellationToken);
            }
        }

        logger.LogError(lastException, "Se agotaron los reintentos contra el Web Service SRI {Endpoint}.", endpoint);
        throw lastException ?? new HttpRequestException("No fue posible consumir el Web Service del SRI.");
    }

    private static async Task<HttpRequestMessage> CloneRequestAsync(HttpRequestMessage source, CancellationToken cancellationToken)
    {
        var clone = new HttpRequestMessage(source.Method, source.RequestUri);
        foreach (var header in source.Headers)
        {
            clone.Headers.TryAddWithoutValidation(header.Key, header.Value);
        }

        if (source.Content is not null)
        {
            var content = await source.Content.ReadAsByteArrayAsync(cancellationToken);
            clone.Content = new ByteArrayContent(content);
            foreach (var header in source.Content.Headers)
                clone.Content.Headers.TryAddWithoutValidation(header.Key, header.Value);
        }

        return clone;
    }
}
