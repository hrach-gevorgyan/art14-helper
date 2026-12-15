using System.Collections.Concurrent;
using System.Net;
using System.Net.NetworkInformation;
using System.Net.Sockets;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;

namespace Art14Helper;

/// <summary>A file the laptop offers to the phone.</summary>
internal sealed record SharedFile(string Id, string Path, string Name, long Size, DateTime Added);

/// <summary>
/// A small web server for one phone transfer, alive only while its window is open. It
/// answers only under a secret, random path (in the QR code) on this Wi-Fi or network:
/// the page, uploads from the phone, and the files the laptop offers. Plain HTTP over the
/// local network, one request per connection; nothing goes over the internet.
/// </summary>
internal sealed class PhoneTransferServer : IDisposable
{
    private const int MaxHeaderBytes = 16 * 1024;
    private const int MaxBadRequests = 200;   // someone guessing: the server stops
    private const int MaxConnections = 8;

    private readonly TcpListener _listener;
    private readonly string _token;
    private readonly CancellationTokenSource _stop = new();
    private readonly SemaphoreSlim _slots = new(MaxConnections);
    private readonly ConcurrentDictionary<string, SharedFile> _outbox = new();
    private int _badRequests;

    /// <summary>The link for the QR code.</summary>
    internal string Url { get; }

    /// <summary>Where files from the phone are saved.</summary>
    internal string ReceiveFolder { get; }

    /// <summary>A file arrived (raised on a worker thread).</summary>
    internal event Action<string>? Received;

    /// <summary>The phone opened the page (raised on a worker thread).</summary>
    internal event Action? PageOpened;

    /// <summary>The phone downloaded an offered file to the end (raised on a worker thread).</summary>
    internal event Action<string>? Downloaded;

    private PhoneTransferServer(IPAddress address, string receiveFolder)
    {
        _token = Convert.ToHexString(RandomNumberGenerator.GetBytes(16)).ToLowerInvariant();
        _listener = new TcpListener(IPAddress.Any, 0);
        _listener.Start();
        var port = ((IPEndPoint)_listener.LocalEndpoint).Port;
        Url = $"http://{address}:{port}/t/{_token}/";
        ReceiveFolder = receiveFolder;
        _ = Task.Run(AcceptLoopAsync);
        Log.Info($"Phone transfer: listening on {address}:{port}");
    }

    /// <summary>Starts a server on this computer's local network address; null with the reason when there is none.</summary>
    /// <summary>For the tests: a server whose link uses <paramref name="address"/>.</summary>
    internal static PhoneTransferServer StartAt(IPAddress address, string receiveFolder) => new(address, receiveFolder);

    internal static PhoneTransferServer? Start(string receiveFolder, out string? problem)
    {
        problem = null;
        if (LocalAddress() is not { } address)
        {
            problem = T("Connect the laptop to Wi-Fi first: the phone reaches it over the same network.");
            return null;
        }
        try
        {
            return new PhoneTransferServer(address, receiveFolder);
        }
        catch (SocketException exception)
        {
            Log.Error("Phone transfer: server not started", exception);
            problem = T("The transfer couldn't start: {0}", exception.Message);
            return null;
        }
    }

    /// <summary>
    /// The IPv4 address a phone on the same network can reach: an up Wi-Fi or Ethernet
    /// adapter with a gateway (so not a VPN or virtual switch), Wi-Fi first.
    /// </summary>
    internal static IPAddress? LocalAddress()
    {
        try
        {
            return NetworkInterface.GetAllNetworkInterfaces()
                .Where(adapter => adapter.OperationalStatus == OperationalStatus.Up
                    && adapter.NetworkInterfaceType is NetworkInterfaceType.Wireless80211 or NetworkInterfaceType.Ethernet
                    && !adapter.Description.Contains("Virtual", StringComparison.OrdinalIgnoreCase))
                .Select(adapter => (adapter, properties: adapter.GetIPProperties()))
                .Where(pair => pair.properties.GatewayAddresses.Any(gateway => gateway.Address.AddressFamily == AddressFamily.InterNetwork))
                .OrderBy(pair => pair.adapter.NetworkInterfaceType == NetworkInterfaceType.Wireless80211 ? 0 : 1)
                .SelectMany(pair => pair.properties.UnicastAddresses.Select(unicast => unicast.Address))
                .FirstOrDefault(address => address.AddressFamily == AddressFamily.InterNetwork && !IsLinkLocal(address));
        }
        catch (NetworkInformationException exception)
        {
            Log.Error("Phone transfer: network adapters unreadable", exception);
            return null;
        }
    }

    private static bool IsLinkLocal(IPAddress address) => address.GetAddressBytes() is [169, 254, ..];

    /// <summary>Offers files to the phone; they appear on its page.</summary>
    internal void Offer(IEnumerable<string> paths)
    {
        foreach (var path in paths)
        {
            var info = new FileInfo(path);
            if (!info.Exists)
                continue;
            var id = Convert.ToHexString(RandomNumberGenerator.GetBytes(6)).ToLowerInvariant();
            _outbox[id] = new SharedFile(id, info.FullName, info.Name, info.Length, DateTime.UtcNow);
        }
    }

    internal IReadOnlyList<SharedFile> Offered => [.. _outbox.Values.OrderBy(file => file.Added)];

    // ---- Connections ----

    private async Task AcceptLoopAsync()
    {
        while (!_stop.IsCancellationRequested)
        {
            TcpClient client;
            try
            {
                client = await _listener.AcceptTcpClientAsync(_stop.Token);
            }
            catch (Exception exception) when (exception is OperationCanceledException or ObjectDisposedException or SocketException)
            {
                return;
            }
            if (!await _slots.WaitAsync(0))
            {
                client.Dispose();   // busy: the phone retries
                continue;
            }
            _ = Task.Run(async () =>
            {
                try
                {
                    using (client)
                        await HandleAsync(client);
                }
                catch (Exception exception) when (exception is IOException or SocketException or OperationCanceledException or ObjectDisposedException)
                {
                    // The phone went away or the window closed.
                }
                catch (Exception exception)
                {
                    Log.Error("Phone transfer: request failed", exception);
                }
                finally
                {
                    _slots.Release();
                }
            });
        }
    }

    private sealed record Request(string Method, string Path, string Query, long ContentLength, byte[] Leftover);

    private async Task HandleAsync(TcpClient client)
    {
        client.NoDelay = true;
        using var timeout = CancellationTokenSource.CreateLinkedTokenSource(_stop.Token);
        timeout.CancelAfter(TimeSpan.FromSeconds(60));   // a stuck header; long transfers extend it below
        var stream = client.GetStream();
        if (await ReadRequestAsync(stream, timeout.Token) is not { } request)
        {
            await RespondAsync(stream, 400, "text/plain", "Bad request"u8.ToArray(), timeout.Token);
            return;
        }

        // Everything lives under /t/<token>/; anything else is a stranger.
        var prefix = $"/t/{_token}";
        if (!request.Path.StartsWith(prefix, StringComparison.Ordinal)
            || !CryptographicOperations.FixedTimeEquals(Encoding.ASCII.GetBytes(request.Path[..prefix.Length]), Encoding.ASCII.GetBytes(prefix)))
        {
            if (Interlocked.Increment(ref _badRequests) > MaxBadRequests)
            {
                Log.Info("Phone transfer: too many wrong requests, stopping");
                _stop.Cancel();
            }
            await RespondAsync(stream, 404, "text/plain", "Not found"u8.ToArray(), timeout.Token);
            return;
        }

        var route = request.Path[prefix.Length..];
        timeout.CancelAfter(Timeout.InfiniteTimeSpan);   // a big file may take minutes; the window's close still stops it
        switch (request.Method, route)
        {
            case ("GET", ""):
                await RespondAsync(stream, 302, "text/plain", [], _stop.Token, $"Location: {prefix}/\r\n");
                break;
            case ("GET", "/"):
                PageOpened?.Invoke();
                await RespondAsync(stream, 200, "text/html; charset=utf-8", Encoding.UTF8.GetBytes(PhoneTransferPage.Html()), _stop.Token);
                break;
            case ("GET", "/list"):
                await RespondAsync(stream, 200, "application/json", ListJson(), _stop.Token);
                break;
            case ("PUT", "/up") or ("POST", "/up"):
                await ReceiveAsync(stream, request, _stop.Token);
                break;
            case ("GET", _) when route.StartsWith("/f/", StringComparison.Ordinal) && _outbox.TryGetValue(route[3..], out var file):
                await SendFileAsync(stream, file, preview: request.Query == "view", _stop.Token);
                break;
            default:
                await RespondAsync(stream, 404, "text/plain", "Not found"u8.ToArray(), _stop.Token);
                break;
        }
    }

    private static async Task<Request?> ReadRequestAsync(NetworkStream stream, CancellationToken token)
    {
        var buffer = new byte[MaxHeaderBytes];
        var length = 0;
        int end;
        while ((end = HeaderEnd(buffer.AsSpan(0, length))) < 0)
        {
            if (length == buffer.Length)
                return null;
            var read = await stream.ReadAsync(buffer.AsMemory(length), token);
            if (read == 0)
                return null;
            length += read;
        }

        var lines = Encoding.ASCII.GetString(buffer, 0, end).Split("\r\n");
        var parts = lines[0].Split(' ');
        if (parts.Length < 3)
            return null;
        var target = parts[1];
        var question = target.IndexOf('?');
        var path = question >= 0 ? target[..question] : target;
        var query = question >= 0 ? target[(question + 1)..] : "";
        long contentLength = 0;
        foreach (var line in lines.Skip(1))
        {
            var colon = line.IndexOf(':');
            if (colon > 0 && line[..colon].Trim().Equals("Content-Length", StringComparison.OrdinalIgnoreCase)
                && !long.TryParse(line[(colon + 1)..].Trim(), out contentLength))
                return null;
        }
        return new Request(parts[0], path, query, contentLength, buffer.AsSpan(end + 4, length - end - 4).ToArray());
    }

    private static int HeaderEnd(ReadOnlySpan<byte> data) => data.IndexOf("\r\n\r\n"u8);

    // ---- Phone to laptop ----

    private async Task ReceiveAsync(NetworkStream stream, Request request, CancellationToken token)
    {
        var name = SafeName(Uri.UnescapeDataString(QueryValue(request.Query, "name") ?? ""), DateTime.Now);
        Directory.CreateDirectory(ReceiveFolder);
        var target = FreeName(ReceiveFolder, name);
        var partial = target + ".part";
        try
        {
            await using (var file = new FileStream(partial, FileMode.CreateNew, FileAccess.Write, FileShare.None, 1 << 16, useAsync: true))
            {
                await file.WriteAsync(request.Leftover.AsMemory(0, (int)Math.Min(request.Leftover.Length, request.ContentLength)), token);
                var remaining = request.ContentLength - Math.Min(request.Leftover.Length, request.ContentLength);
                var chunk = new byte[1 << 16];
                while (remaining > 0)
                {
                    var read = await stream.ReadAsync(chunk.AsMemory(0, (int)Math.Min(chunk.Length, remaining)), token);
                    if (read == 0)
                        throw new IOException("The phone stopped sending.");
                    await file.WriteAsync(chunk.AsMemory(0, read), token);
                    remaining -= read;
                }
            }
            File.Move(partial, target);
        }
        catch
        {
            TryDelete(partial);
            throw;
        }
        Log.Info($"Phone transfer: received {request.ContentLength} bytes");
        Received?.Invoke(target);
        await RespondAsync(stream, 200, "application/json", "{\"ok\":true}"u8.ToArray(), token);
    }

    private static string? QueryValue(string query, string key)
    {
        foreach (var pair in query.Split('&'))
        {
            var equals = pair.IndexOf('=');
            if (equals > 0 && pair[..equals] == key)
                return pair[(equals + 1)..];
        }
        return null;
    }

    private static readonly string[] DeviceNames =
        ["CON", "PRN", "AUX", "NUL", "COM1", "COM2", "COM3", "COM4", "COM5", "COM6", "COM7", "COM8", "COM9",
         "LPT1", "LPT2", "LPT3", "LPT4", "LPT5", "LPT6", "LPT7", "LPT8", "LPT9"];

    /// <summary>
    /// The phone's file name made safe for this folder: no path parts or invalid characters,
    /// no trailing dots or spaces, no device names, at most 150 characters; a dated name when
    /// nothing usable is left.
    /// </summary>
    internal static string SafeName(string name, DateTime now)
    {
        var chars = name.Select(c => char.IsControl(c) || Path.GetInvalidFileNameChars().Contains(c) ? '_' : c).ToArray();
        var safe = new string(chars).Trim().TrimEnd('.', ' ');
        if (safe.Length > 150)
        {
            var extension = Path.GetExtension(safe) is { Length: <= 16 } tail ? tail : "";
            safe = safe[..(150 - extension.Length)].TrimEnd('.', ' ') + extension;
        }
        if (safe.Trim('.', '_', ' ').Length == 0)
            return $"From phone {now:yyyy-MM-dd HHmmss}";
        var stem = Path.GetFileNameWithoutExtension(safe);
        return DeviceNames.Contains(stem, StringComparer.OrdinalIgnoreCase) ? "_" + safe : safe;
    }

    /// <summary>"photo.jpg", or "photo (2).jpg" when that is taken.</summary>
    internal static string FreeName(string folder, string name, Func<string, bool>? exists = null)
    {
        exists ??= path => File.Exists(path) || File.Exists(path + ".part");
        var path = Path.Combine(folder, name);
        var stem = Path.GetFileNameWithoutExtension(name);
        var extension = Path.GetExtension(name);
        for (var copy = 2; exists(path); copy++)
            path = Path.Combine(folder, $"{stem} ({copy}){extension}");
        return path;
    }

    private static void TryDelete(string path)
    {
        try
        {
            File.Delete(path);
        }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException)
        {
            Log.Error("Phone transfer: partial file not removed", exception);
        }
    }

    // ---- Laptop to phone ----

    private byte[] ListJson()
    {
        using var buffer = new MemoryStream();
        using (var json = new Utf8JsonWriter(buffer))
        {
            json.WriteStartObject();
            json.WriteNumber("now", DateTimeOffset.UtcNow.ToUnixTimeMilliseconds());   // the phone lines its clock up with this
            json.WriteStartArray("files");
            foreach (var file in Offered)
            {
                json.WriteStartObject();
                json.WriteString("id", file.Id);
                json.WriteString("name", file.Name);
                json.WriteNumber("size", file.Size);
                json.WriteNumber("t", new DateTimeOffset(file.Added).ToUnixTimeMilliseconds());
                json.WriteEndObject();
            }
            json.WriteEndArray();
            json.WriteEndObject();
        }
        return buffer.ToArray();
    }

    private async Task SendFileAsync(NetworkStream stream, SharedFile shared, bool preview, CancellationToken token)
    {
        FileStream file;
        try
        {
            file = new FileStream(shared.Path, FileMode.Open, FileAccess.Read, FileShare.ReadWrite, 1 << 16, useAsync: true);
        }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException)
        {
            await RespondAsync(stream, 410, "text/plain", "Gone"u8.ToArray(), token);
            return;
        }
        await using (file)
        {
            var ascii = new string(shared.Name.Select(c => c is >= ' ' and < (char)127 and not '"' and not '\\' ? c : '_').ToArray());
            var disposition = $"Content-Disposition: {(preview ? "inline" : "attachment")}; filename=\"{ascii}\"; filename*=UTF-8''{Uri.EscapeDataString(shared.Name)}\r\n";
            await WriteHeadAsync(stream, 200, ContentType(shared.Name), file.Length, token, disposition);
            await file.CopyToAsync(stream, 1 << 16, token);
            if (!preview)
                Downloaded?.Invoke(shared.Name);   // a preview (the phone page's thumbnail) isn't a download
        }
    }

    /// <summary>The type phones know a file by (pictures show as previews); anything else is just bytes.</summary>
    internal static string ContentType(string name) => Path.GetExtension(name).ToLowerInvariant() switch
    {
        ".jpg" or ".jpeg" => "image/jpeg",
        ".png" => "image/png",
        ".gif" => "image/gif",
        ".webp" => "image/webp",
        ".bmp" => "image/bmp",
        ".avif" => "image/avif",
        ".heic" => "image/heic",
        ".mp4" => "video/mp4",
        ".mov" => "video/quicktime",
        ".mp3" => "audio/mpeg",
        ".pdf" => "application/pdf",
        ".txt" => "text/plain; charset=utf-8",
        ".zip" => "application/zip",
        _ => "application/octet-stream"
    };

    // ---- Responses ----

    private static async Task RespondAsync(NetworkStream stream, int status, string type, byte[] body, CancellationToken token, string extra = "")
    {
        await WriteHeadAsync(stream, status, type, body.Length, token, extra);
        await stream.WriteAsync(body, token);
    }

    private static async Task WriteHeadAsync(NetworkStream stream, int status, string type, long length, CancellationToken token, string extra = "")
    {
        var reason = status switch { 200 => "OK", 302 => "Found", 400 => "Bad Request", 404 => "Not Found", 410 => "Gone", _ => "Error" };
        var head = $"HTTP/1.1 {status} {reason}\r\nContent-Type: {type}\r\nContent-Length: {length}\r\nCache-Control: no-store\r\n"
                   + $"X-Content-Type-Options: nosniff\r\nReferrer-Policy: no-referrer\r\nConnection: close\r\n{extra}\r\n";
        await stream.WriteAsync(Encoding.ASCII.GetBytes(head), token);
    }

    public void Dispose()
    {
        _stop.Cancel();
        _listener.Stop();
        Log.Info("Phone transfer: stopped");
    }
}
