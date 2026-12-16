namespace TestDeIa.Client.Options;

public sealed class ApiOptions
{
    /// <summary>
    /// Optional API origin. When omitted, the client uses its own origin so the UI and API
    /// can be published behind the same HTTPS reverse proxy without embedding a host name.
    /// </summary>
    public string BaseUrl { get; set; } = string.Empty;

    public Uri ResolveBaseAddress(string hostBaseAddress, bool isDevelopment)
    {
        if (!Uri.TryCreate(hostBaseAddress, UriKind.Absolute, out var hostUri))
        {
            throw new InvalidOperationException("La dirección base del cliente no es una URL absoluta válida.");
        }

        var selectedUri = hostUri;
        if (!string.IsNullOrWhiteSpace(BaseUrl))
        {
            if (!Uri.TryCreate(BaseUrl.Trim(), UriKind.Absolute, out selectedUri)
                || selectedUri.AbsolutePath != "/"
                || !string.IsNullOrEmpty(selectedUri.Query)
                || !string.IsNullOrEmpty(selectedUri.Fragment))
            {
                throw new InvalidOperationException("Api:BaseUrl debe ser un origen absoluto sin rutas, consulta ni fragmento.");
            }
        }

        // An implicit loopback origin is used for on-server IIS diagnostics only.
        var localSameOrigin = string.IsNullOrWhiteSpace(BaseUrl) && hostUri.IsLoopback && hostUri.Scheme == Uri.UriSchemeHttp;
        if (!isDevelopment && !localSameOrigin && (selectedUri.Scheme != Uri.UriSchemeHttps || selectedUri.IsLoopback))
        {
            throw new InvalidOperationException("Api:BaseUrl debe usar HTTPS y un dominio público fuera de Development.");
        }

        return selectedUri;
    }
}
