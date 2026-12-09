using System.Net;
using System.Net.Sockets;

namespace TestDeIa.Api.Messaging;

/// <summary>Resolves and pins webhook connections to public addresses, preventing redirects and DNS-rebinding SSRF.</summary>
public static class WebhookNetworkGuard
{
    public static async Task<IPAddress[]> ResolvePublicAddressesAsync(Uri uri, CancellationToken ct)
    {
        if (uri.Scheme != Uri.UriSchemeHttps || uri.IsLoopback || uri.Host.Equals("localhost", StringComparison.OrdinalIgnoreCase))
            throw new InvalidOperationException("Webhook requiere HTTPS público.");
        var addresses = IPAddress.TryParse(uri.Host, out var literal) ? [literal] : await Dns.GetHostAddressesAsync(uri.Host, ct);
        if (addresses.Length == 0 || addresses.Any(IsNonPublic))
            throw new InvalidOperationException("El destino Webhook resuelve a una dirección de red privada o reservada.");
        return addresses;
    }

    public static async ValueTask<Stream> ConnectAsync(SocketsHttpConnectionContext context, CancellationToken ct)
    {
        var addresses = await Dns.GetHostAddressesAsync(context.DnsEndPoint.Host, ct);
        if (addresses.Length == 0 || addresses.Any(IsNonPublic))
            throw new InvalidOperationException("El destino Webhook resuelve a una dirección de red privada o reservada.");
        Exception? lastError = null;
        foreach (var address in addresses)
        {
            var socket = new Socket(address.AddressFamily, SocketType.Stream, ProtocolType.Tcp);
            try
            {
                await socket.ConnectAsync(new IPEndPoint(address, context.DnsEndPoint.Port), ct);
                return new NetworkStream(socket, ownsSocket: true);
            }
            catch (Exception ex) when (ex is SocketException or OperationCanceledException)
            {
                socket.Dispose(); lastError = ex;
                if (ex is OperationCanceledException) throw;
            }
        }
        throw new HttpRequestException("No se pudo conectar al destino HTTPS público del Webhook.", lastError);
    }

    private static bool IsNonPublic(IPAddress address)
    {
        if (IPAddress.IsLoopback(address) || address.IsIPv6LinkLocal || address.IsIPv6SiteLocal || address.IsIPv6Multicast) return true;
        if (address.AddressFamily == AddressFamily.InterNetworkV6)
        {
            if (address.IsIPv4MappedToIPv6) return IsNonPublic(address.MapToIPv4());
            return address.Equals(IPAddress.IPv6Any) || address.Equals(IPAddress.IPv6None) || (address.GetAddressBytes()[0] & 0xFE) == 0xFC;
        }
        var b = address.GetAddressBytes();
        return b[0] == 0 || b[0] == 10 || b[0] == 127 || (b[0] == 100 && b[1] is >= 64 and <= 127) ||
            (b[0] == 169 && b[1] == 254) || (b[0] == 172 && b[1] is >= 16 and <= 31) ||
            (b[0] == 192 && (b[1] == 168 || (b[1] == 0 && b[2] == 0) || (b[1] == 0 && b[2] == 2))) ||
            (b[0] == 198 && (b[1] == 18 || b[1] == 19 || (b[1] == 51 && b[2] == 100))) ||
            (b[0] == 203 && b[1] == 0 && b[2] == 113) || b[0] >= 224;
    }
}
