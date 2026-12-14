using System.Net;
using System.Net.Sockets;

namespace MeuralManager.Core.Hosting;

public static class NetworkTargets
{
    public static bool TryFrameAddress(string? value, out IPAddress address)
    {
        address = IPAddress.None;
        if (!IPAddress.TryParse(value, out var parsed) || !IsPrivateV4(parsed))
            return false;

        address = parsed;
        return string.Equals(parsed.ToString(), value, StringComparison.Ordinal);
    }

    public static bool IsPrivateV4(IPAddress address)
    {
        if (address.AddressFamily != AddressFamily.InterNetwork)
            return false;

        var bytes = address.GetAddressBytes();
        return bytes[0] == 10 ||
               (bytes[0] == 172 && bytes[1] is >= 16 and <= 31) ||
               (bytes[0] == 192 && bytes[1] == 168);
    }

    private static bool IsPublicV4(IPAddress ip)
    {
        if (ip.IsIPv4MappedToIPv6)
            ip = ip.MapToIPv4();
        if (ip.AddressFamily != AddressFamily.InterNetwork || IsPrivateV4(ip))
            return false;

        var b = ip.GetAddressBytes();
        return b[0] is > 0 and < 224 and not 127 &&
            !(b[0] == 169 && b[1] == 254) &&
            !(b[0] == 100 && b[1] is >= 64 and <= 127) &&
            !(b[0] == 198 && b[1] is 18 or 19);
    }

    public static SocketsHttpHandler DirectHandler(bool allowPrivate = false) => new()
    {
        AllowAutoRedirect = false,
        UseProxy = false,
        ConnectCallback = async (context, ct) =>
        {
            var addresses = await Dns.GetHostAddressesAsync(context.DnsEndPoint.Host, ct);
            foreach (var address in addresses)
            {
                if (!IsPublicV4(address) && !(allowPrivate && IsPrivateV4(address)))
                    continue;
                var socket = new Socket(address.AddressFamily, SocketType.Stream, ProtocolType.Tcp);
                try
                {
                    await socket.ConnectAsync(address, context.DnsEndPoint.Port, ct);
                    return new NetworkStream(socket, ownsSocket: true);
                }
                catch (SocketException)
                {
                    socket.Dispose();
                }
                catch
                {
                    socket.Dispose();
                    throw;
                }
            }

            throw new HttpRequestException("No permitted IPv4 endpoint was reachable.");
        }
    };

    // User-configured local model endpoints must not become a way for a web host to call
    // cloud metadata or other public services. Resolve and pin the connection to loopback or
    // a private LAN address, disable proxies and redirects, and allow normal Ollama localhost use.
    public static SocketsHttpHandler LocalServiceHandler() => new()
    {
        AllowAutoRedirect = false,
        UseProxy = false,
        ConnectCallback = async (context, ct) =>
        {
            var addresses = await Dns.GetHostAddressesAsync(context.DnsEndPoint.Host, ct);
            foreach (var address in addresses)
            {
                if (!IsLocalServiceAddress(address))
                    continue;
                var socket = new Socket(address.AddressFamily, SocketType.Stream, ProtocolType.Tcp);
                try
                {
                    await socket.ConnectAsync(address, context.DnsEndPoint.Port, ct);
                    return new NetworkStream(socket, ownsSocket: true);
                }
                catch (SocketException)
                {
                    socket.Dispose();
                }
                catch
                {
                    socket.Dispose();
                    throw;
                }
            }

            throw new HttpRequestException("The Ollama server must resolve to localhost or a private network address.");
        }
    };

    private static bool IsLocalServiceAddress(IPAddress address)
    {
        if (address.IsIPv4MappedToIPv6)
            address = address.MapToIPv4();
        if (IPAddress.IsLoopback(address) || IsPrivateV4(address) || address.IsIPv6LinkLocal)
            return true;
        var bytes = address.GetAddressBytes();
        return address.AddressFamily == AddressFamily.InterNetworkV6 && (bytes[0] & 0xfe) == 0xfc;
    }

    public static Uri PhotoSourceUri(string normalizedUrl)
    {
        if (!Uri.TryCreate(normalizedUrl, UriKind.Absolute, out var uri) ||
            uri.Scheme is not ("http" or "https") || uri.UserInfo.Length != 0 ||
            uri.Query.Length != 0 || uri.Fragment.Length != 0 || uri.IsLoopback)
            throw new UriFormatException("Enter an HTTP or HTTPS photo library URL without credentials, query, or fragment.");

        return uri;
    }
}
