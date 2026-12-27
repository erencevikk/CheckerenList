using System.IO;
using System.Net;
using System.Net.NetworkInformation;
using System.Net.Sockets;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using System.Windows;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using CheckerenList.Core;

namespace CheckerenList.App;

/// <summary>
/// User-mode local Wi-Fi HTTP server (built on TcpListener so Windows never requires administrator URLACL)
/// serving a touch-friendly EFB / kneeboard page for phones and tablets with QR-embedded token authentication.
/// </summary>
public sealed class KneeboardServer : IDisposable
{
    private readonly Func<string> buildStateJson;
    private readonly Func<string, string?, CancellationToken, Task<bool>> executeCommand;
    private readonly bool allowEfbClients;
    private readonly SemaphoreSlim clients = new(8);
    private TcpListener? listener;
    private TcpListener? loopbackListener;
    private CancellationTokenSource? cts;

    public string Token { get; private set; } = "";
    public int Port { get; private set; }
    public int LocalPort { get; private set; }
    public bool Running => listener is not null;
    public string LastError { get; private set; } = "";

    /// <param name="allowEfbClients">False for the copilot link: only the MSFS 2024 EFB bypass (loopback page, ping,
    /// X-CheckerenList-EFB header) should ever be open on this server; a copilot link must require its token.</param>
    public KneeboardServer(Func<string> buildStateJson, Func<string, string?, CancellationToken, Task<bool>> executeCommand, bool allowEfbClients = true)
    {
        this.buildStateJson = buildStateJson;
        this.executeCommand = executeCommand;
        this.allowEfbClients = allowEfbClients;
    }

    public bool Start(int port, IPAddress? address = null)
    {
        Stop();
        LastError = "";
        int safePort = port == 0 ? 0 : Math.Clamp(port, 1024, 65535);
        try
        {
            var tcp = new TcpListener(address ?? IPAddress.Loopback, safePort);
            tcp.Start();
            listener = tcp;
            Port = ((IPEndPoint)tcp.LocalEndpoint).Port;
            LocalPort = IPAddress.IsLoopback(((IPEndPoint)tcp.LocalEndpoint).Address) ? Port : 0;
            string token = Token = Convert.ToHexString(RandomNumberGenerator.GetBytes(16));
            cts = new CancellationTokenSource();
            var cancellation = cts.Token;
            _ = AcceptLoopAsync(tcp, token, cancellation);
            if (LocalPort == 0)
            {
                loopbackListener = TryStartLoopback(Port);
                if (loopbackListener is not null)
                {
                    LocalPort = ((IPEndPoint)loopbackListener.LocalEndpoint).Port;
                    _ = AcceptLoopAsync(loopbackListener, token, cancellation);
                }
            }
            return true;
        }
        catch (Exception e) when (e is SocketException or ObjectDisposedException)
        {
            LastError = e.Message;
            listener = null;
            return false;
        }
    }

    private static TcpListener? TryStartLoopback(int preferredPort)
    {
        foreach (int candidate in preferredPort > 0 ? new[] { preferredPort, 0 } : new[] { 0 })
        {
            TcpListener? local = null;
            try
            {
                local = new TcpListener(IPAddress.Loopback, candidate);
                local.Start();
                return local;
            }
            catch (Exception e) when (e is SocketException or ObjectDisposedException)
            {
                local?.Stop();
            }
        }
        return null;
    }

    public void Stop()
    {
        cts?.Cancel();
        listener?.Stop();
        loopbackListener?.Stop();
        cts?.Dispose();
        listener = null;
        loopbackListener = null;
        LocalPort = 0;
        cts = null;
    }

    public string PrimaryUrl(bool vr = false)
    {
        string host = (listener?.LocalEndpoint as IPEndPoint)?.Address.ToString() ?? "127.0.0.1";
        return $"http://{host}:{Port}/?k={Token}" + (vr ? "&vr=1" : "");
    }

    public string LocalUrl(bool vr = false) =>
        LocalPort > 0
            ? $"http://127.0.0.1:{LocalPort}/?k={Token}" + (vr ? "&vr=1" : "")
            : PrimaryUrl(vr);

    public static string? BestLanIp()
    {
        try
        {
            string? fallback = null;
            foreach (var ni in NetworkInterface.GetAllNetworkInterfaces())
            {
                if (ni.OperationalStatus != OperationalStatus.Up) continue;
                if (ni.NetworkInterfaceType is NetworkInterfaceType.Loopback or NetworkInterfaceType.Tunnel) continue;
                string desc = (ni.Name + " " + ni.Description).ToLowerInvariant();
                if (desc.Contains("virtual") || desc.Contains("vmware") || desc.Contains("vbox") || desc.Contains("wsl") || desc.Contains("hyper-v"))
                    continue;
                var props = ni.GetIPProperties();
                bool hasGateway = props.GatewayAddresses.Any(g => g.Address.AddressFamily == AddressFamily.InterNetwork && !IPAddress.IsLoopback(g.Address));
                foreach (var ua in props.UnicastAddresses)
                {
                    if (ua.Address.AddressFamily != AddressFamily.InterNetwork || IPAddress.IsLoopback(ua.Address)) continue;
                    byte[] b = ua.Address.GetAddressBytes();
                    if (!(b[0] == 10 || (b[0] == 172 && b[1] is >= 16 and <= 31) ||
                          (b[0] == 192 && b[1] == 168))) continue;
                    if (hasGateway) return ua.Address.ToString();
                    fallback ??= ua.Address.ToString();
                }
            }
            return fallback;
        }
        catch { return null; }
    }

    public static BitmapSource RenderQrBitmap(string url, int scale = 7, int quietZone = 3)
    {
        bool[,] grid = QrCodeEncoder.Encode(url);
        int n = grid.GetLength(0);
        int total = (n + quietZone * 2) * scale;
        int stride = total * 4;
        byte[] pixels = new byte[total * stride];
        for (int i = 0; i < pixels.Length; i += 4)
        {
            pixels[i] = 255; pixels[i + 1] = 255; pixels[i + 2] = 255; pixels[i + 3] = 255;
        }
        for (int r = 0; r < n; r++)
        {
            for (int c = 0; c < n; c++)
            {
                if (!grid[r, c]) continue;
                int py0 = (r + quietZone) * scale;
                int px0 = (c + quietZone) * scale;
                for (int dy = 0; dy < scale; dy++)
                {
                    int rowStart = (py0 + dy) * stride;
                    for (int dx = 0; dx < scale; dx++)
                    {
                        int idx = rowStart + (px0 + dx) * 4;
                        pixels[idx] = 12; pixels[idx + 1] = 16; pixels[idx + 2] = 22; pixels[idx + 3] = 255;
                    }
                }
            }
        }
        var bmp = BitmapSource.Create(total, total, 96, 96, PixelFormats.Bgra32, null, pixels, stride);
        bmp.Freeze();
        return bmp;
    }

    private async Task AcceptLoopAsync(TcpListener tcp, string token, CancellationToken ct)
    {
        while (!ct.IsCancellationRequested)
        {
            try
            {
                var client = await tcp.AcceptTcpClientAsync(ct).ConfigureAwait(false);
                if (clients.Wait(0)) _ = HandleClientAsync(client, token, ct);
                else client.Dispose();
            }
            catch (Exception e) when (e is SocketException or ObjectDisposedException or OperationCanceledException)
            {
                if (!ct.IsCancellationRequested) Log.Write("mobile checklist listener", e);
                break;
            }
        }
    }

    private async Task HandleClientAsync(TcpClient client, string token, CancellationToken stopping)
    {
        using (client)
        using (var deadline = CancellationTokenSource.CreateLinkedTokenSource(stopping))
        {
            deadline.CancelAfter(TimeSpan.FromSeconds(4));
            var ct = deadline.Token;
            try
            {
                using var stream = client.GetStream();
                byte[] request = new byte[8192];
                int count = 0, headerEnd = -1;
                while (count < request.Length && headerEnd < 0)
                {
                    int read = await stream.ReadAsync(request.AsMemory(count), ct).ConfigureAwait(false);
                    if (read == 0) return;
                    int from = Math.Max(0, count - 3);
                    count += read;
                    int separator = request.AsSpan(from, count - from).IndexOf("\r\n\r\n"u8);
                    if (separator >= 0) headerEnd = from + separator;
                }
                if (headerEnd < 0)
                {
                    await WriteResponseAsync(stream, "431 Request Header Fields Too Large", "text/plain", "", ct);
                    return;
                }
                string[] headers = Encoding.ASCII.GetString(request, 0, headerEnd).Split("\r\n");
                var parts = headers[0].Split(' ', 3);
                if (parts.Length != 3 || !parts[2].StartsWith("HTTP/1.", StringComparison.Ordinal)) return;
                string method = parts[0], rawTarget = parts[1];

                int qIdx = rawTarget.IndexOf('?');
                string path = qIdx >= 0 ? rawTarget[..qIdx] : rawTarget;
                string query = qIdx >= 0 ? rawTarget[(qIdx + 1)..] : "";
                string? providedKey = ExtractParam(query, "k");
                bool loopback = client.Client.RemoteEndPoint is IPEndPoint remote && IPAddress.IsLoopback(remote.Address);
                // DNS rebinding defence: a page on another domain that resolves to 127.0.0.1 would be "same origin"
                // for its own Host name. Only accept our loopback host names on the EFB shortcut paths.
                int localPort = (client.Client.LocalEndPoint as IPEndPoint)?.Port ?? 0;
                string[] hostLines = headers.Skip(1)
                    .Where(line => line.StartsWith("Host:", StringComparison.OrdinalIgnoreCase)).ToArray();
                string host = hostLines.Length == 1 ? hostLines[0][5..].Trim() : "";
                bool localHost = localPort > 0 && (host.Equals($"127.0.0.1:{localPort}", StringComparison.OrdinalIgnoreCase) ||
                                                   host.Equals($"localhost:{localPort}", StringComparison.OrdinalIgnoreCase) ||
                                                   host.Equals($"[::1]:{localPort}", StringComparison.OrdinalIgnoreCase));
                bool loopbackEfb = allowEfbClients && loopback && localHost;

                // EFB app (MSFS 2024) reads its page and API from this PC only: no QR token, but the
                // page's XHRs must carry a custom header (browsers cannot add it cross-site without
                // a CORS preflight, which this server never grants).
                if (method == "GET" && path == "/efb/ping" && loopbackEfb)
                {
                    await WriteResponseAsync(stream, "200 OK", "text/plain; charset=utf-8", "ok", ct,
                        "Access-Control-Allow-Origin: *\r\n");
                    return;
                }
                if (method == "OPTIONS" && path == "/efb/ping" && loopbackEfb)
                {
                    await WriteResponseAsync(stream, "204 No Content", "text/plain", "", ct,
                        "Access-Control-Allow-Origin: *\r\nAccess-Control-Allow-Methods: GET\r\n" +
                        "Access-Control-Allow-Headers: *\r\nAccess-Control-Allow-Private-Network: true\r\n");
                    return;
                }
                bool efbClient = loopbackEfb && HasEfbHeader(headers);
                bool efbPage = loopbackEfb && method == "GET" && path == "/efb";
                if (!CryptographicOperations.FixedTimeEquals(
                        Encoding.UTF8.GetBytes(providedKey ?? ""),
                        Encoding.UTF8.GetBytes(token)) && !efbClient && !efbPage)
                {
                    await WriteResponseAsync(stream, "403 Forbidden", "text/plain; charset=utf-8",
                        "CheckerenList Mobil Checklist: QR kodu okutarak acin (gecersiz anahtar).", ct);
                    return;
                }

                if (method == "GET" && (path == "/" || path == "/index.html"))
                {
                    await WriteResponseAsync(stream, "200 OK", "text/html; charset=utf-8", HtmlPage, ct,
                        "X-Frame-Options: DENY\r\n");
                    return;
                }
                if (method == "GET" && path == "/efb")
                {
                    await WriteResponseAsync(stream, "200 OK", "text/html; charset=utf-8", EfbPage, ct);
                    return;
                }
                if (method == "GET" && path == "/api/state")
                {
                    string json = buildStateJson();
                    await WriteResponseAsync(stream, "200 OK", "application/json; charset=utf-8", json, ct);
                    return;
                }
                if (method == "POST" && path == "/api/cmd")
                {
                    string[] lengths = headers.Skip(1)
                        .Where(line => line.StartsWith("Content-Length:", StringComparison.OrdinalIgnoreCase)).ToArray();
                    if (lengths.Length != 1 || !int.TryParse(lengths[0].AsSpan(15), out int length) ||
                        length is <= 0 or > 4096 ||
                        headers.Skip(1).Any(line => line.StartsWith("Transfer-Encoding:", StringComparison.OrdinalIgnoreCase)))
                    {
                        await WriteResponseAsync(stream, "400 Bad Request", "application/json", """{"ok":false}""", ct);
                        return;
                    }
                    int bodyStart = headerEnd + 4;
                    byte[] body = new byte[length];
                    int buffered = Math.Min(length, count - bodyStart);
                    request.AsSpan(bodyStart, buffered).CopyTo(body);
                    await stream.ReadExactlyAsync(body.AsMemory(buffered), ct).ConfigureAwait(false);
                    var command = ParseCommand(body);
                    if (command is not { } parsed)
                    {
                        await WriteResponseAsync(stream, "400 Bad Request", "application/json", """{"ok":false}""", ct);
                        return;
                    }
                    bool applied = await executeCommand(parsed.Action, parsed.Id, ct).ConfigureAwait(false);
                    await WriteResponseAsync(stream, applied ? "200 OK" : "409 Conflict", "application/json; charset=utf-8",
                        applied ? """{"ok":true}""" : """{"ok":false}""", ct);
                    return;
                }
                await WriteResponseAsync(stream, "404 Not Found", "text/plain; charset=utf-8", "Not found", ct);
            }
            catch (Exception e) when (e is IOException or ObjectDisposedException or OperationCanceledException or UriFormatException) { }
            finally { clients.Release(); }
        }
    }

    private static (string Action, string? Id)? ParseCommand(byte[] body)
    {
        try
        {
            using var doc = JsonDocument.Parse(body);
            var root = doc.RootElement;
            if (root.ValueKind != JsonValueKind.Object || !root.TryGetProperty("action", out var value) ||
                value.ValueKind != JsonValueKind.String) return null;
            string? action = value.GetString();
            if (action is "confirm" or "hold" or "repeat" or "undo" or "skip" or "turnaround" or "goaround") return (action, null);
            if (action == "start" && root.TryGetProperty("id", out var id) &&
                id.ValueKind == JsonValueKind.String && id.GetString() is { Length: > 0 and <= 128 } checklist)
                return (action, checklist);
            return null;
        }
        catch (JsonException) { return null; }
    }

    private static string? HeaderValue(string[] headers, string name)
    {
        foreach (string line in headers.Skip(1))
        {
            int colon = line.IndexOf(':');
            if (colon > 0 && line.AsSpan(0, colon).Trim().Equals(name, StringComparison.OrdinalIgnoreCase))
                return line[(colon + 1)..].Trim();
        }
        return null;
    }

    private static bool HasEfbHeader(string[] headers) => HeaderValue(headers, "X-CheckerenList-EFB") == "1";

    private static string? ExtractParam(string query, string name)
    {
        foreach (var pair in query.Split('&', StringSplitOptions.RemoveEmptyEntries))
        {
            int eq = pair.IndexOf('=');
            if (eq <= 0) continue;
            if (pair[..eq].Equals(name, StringComparison.OrdinalIgnoreCase))
                return Uri.UnescapeDataString(pair[(eq + 1)..]);
        }
        return null;
    }

    private static async Task WriteResponseAsync(NetworkStream stream, string status, string contentType, string content, CancellationToken ct, string extraHeaders = "")
    {
        byte[] payload = Encoding.UTF8.GetBytes(content);
        string headers = $"HTTP/1.1 {status}\r\nContent-Type: {contentType}\r\nContent-Length: {payload.Length}\r\n{extraHeaders}Cache-Control: no-store\r\nReferrer-Policy: no-referrer\r\nX-Content-Type-Options: nosniff\r\nConnection: close\r\n\r\n";
        byte[] hdrBytes = Encoding.ASCII.GetBytes(headers);
        await stream.WriteAsync(hdrBytes, ct);
        await stream.WriteAsync(payload, ct);
    }

    public void Dispose() => Stop();

    private const string HtmlPage = """
<!DOCTYPE html>
<html lang="en">
<head>
<meta charset="utf-8"/>
<meta name="viewport" content="width=device-width,initial-scale=1,maximum-scale=1,user-scalable=no"/>
<meta name="apple-mobile-web-app-capable" content="yes"/>
<title>CheckerenList · Mobile Checklist</title>
<style>
:root{--bg:#0b0f17;--surf:#141b26;--surf2:#1c2636;--bdr:#28354a;--txt:#ecf2fa;--dim:#8ea0b8;--acc:#38bdf8;--ok:#22c55e;--warn:#f59e0b}
*{box-sizing:border-box;-webkit-tap-highlight-color:transparent}
body{margin:0;padding:10px;background:var(--bg);color:var(--txt);font-family:-apple-system,BlinkMacSystemFont,"Segoe UI",Roboto,sans-serif}
.hdr{display:flex;flex-wrap:wrap;gap:6px;align-items:center;margin-bottom:8px}
.badge{background:var(--surf);border:1px solid var(--bdr);padding:5px 10px;border-radius:8px;font-size:13px;font-weight:600}
.sub{font-size:12px;color:var(--dim);margin-bottom:8px;line-height:1.4}
.ofp{background:#112236;border:1px solid #1e3a5f;color:#bae6fd;padding:7px 10px;border-radius:8px;font-size:12px;margin-bottom:8px;display:none}
.tabs{display:flex;gap:6px;margin-bottom:10px}
.tab{flex:1;padding:9px;text-align:center;background:var(--surf);border:1px solid var(--bdr);border-radius:8px;font-weight:600;color:var(--dim);cursor:pointer}
.tab.on{background:var(--surf2);color:var(--acc);border-color:var(--acc)}
.offer{background:#132a20;border:1px solid var(--ok);padding:12px;border-radius:10px;margin-bottom:10px;display:none;align-items:center;justify-content:space-between;gap:8px}
.hero{background:var(--surf);border:1px solid var(--bdr);border-radius:12px;padding:14px;margin-bottom:10px}
.ltitle{font-size:13px;color:var(--dim);text-transform:uppercase;letter-spacing:.5px}
.chal{font-size:27px;font-weight:800;margin:4px 0}
.resp{font-size:29px;font-weight:800;color:var(--acc);margin-bottom:6px}
.read{font-size:14px;color:var(--txt);margin-bottom:4px}
.hint{font-size:13px;padding:6px 9px;border-radius:6px;margin-top:6px;display:none}
.btns{display:grid;grid-template-columns:repeat(2,1fr);gap:8px;margin-top:12px}
button{border:1px solid var(--bdr);background:var(--surf2);color:var(--txt);padding:13px 10px;border-radius:10px;font-size:15px;font-weight:700;cursor:pointer}
button:active{transform:scale(.98)}
.btn-ok{background:var(--ok);color:#051b0d;border-color:var(--ok);grid-column:span 2;font-size:17px}
.lists{display:flex;overflow-x:auto;gap:6px;padding-bottom:6px;margin-bottom:10px}
.lchip{flex:0 0 auto;padding:8px 12px;border-radius:8px;background:var(--surf);border:1px solid var(--bdr);font-size:13px;font-weight:600;color:var(--txt)}
.lchip.cur{border-color:var(--acc);background:var(--surf2)}
.lchip.done{color:var(--ok)}
.items,.cardView{background:var(--surf);border:1px solid var(--bdr);border-radius:10px;padding:8px}
.row{display:flex;justify-content:space-between;gap:8px;padding:8px 6px;border-bottom:1px solid #1d2736;font-size:14px}
.row:last-child{border-bottom:none}
.row.cur{background:#18283d;border-radius:6px;font-weight:700}
.csec{margin-bottom:12px;border:1px solid var(--bdr);border-radius:8px;padding:8px;background:var(--bg)}
.csec h4{margin:0 0 6px 0;color:var(--acc);font-size:14px;display:flex;justify-content:space-between;align-items:center}
.vr-btn{margin-left:auto;background:#102338;border:1px solid var(--acc);color:#bae6fd;padding:5px 11px;border-radius:8px;font-size:13px;font-weight:700;cursor:pointer}
#vVr{display:none}
body.vr{padding:12px;height:100vh;width:100vw;overflow:hidden;background:#000;color:#fff;display:flex;flex-direction:column;gap:10px}
body.vr #vPhone{display:none}
body.vr #vVr{display:flex;flex-direction:column;gap:10px;flex:1;min-height:0;overflow:hidden}
.vr-top{display:flex;align-items:center;gap:8px;flex-wrap:nowrap;overflow:hidden;flex:0 0 auto}
.vr-pill{background:#0d1117;border:2px solid #475569;color:#fff;padding:5px 11px;border-radius:8px;font-size:clamp(13px,min(2.1vw,2.6vh),18px);font-weight:700;white-space:nowrap}
.vr-pill.ok{border-color:#22c55e;color:#4ade80}
.vr-pill.atc{border-color:#facc15;background:#291f00;color:#fde047;display:none}
.vr-pill.hold{border-color:#f59e0b;background:#3b1e00;color:#fde047;display:none}
.vr-ac{color:#cbd5e1;font-size:clamp(13px,min(2vw,2.4vh),17px);font-weight:600;white-space:nowrap;overflow:hidden;text-overflow:ellipsis;min-width:0;flex:1}
.vr-exit{background:#111827;border:2px solid #64748b;color:#e2e8f0;padding:5px 12px;border-radius:8px;font-size:clamp(12px,min(1.9vw,2.3vh),16px);font-weight:700;flex:0 0 auto}
.vr-offer{display:none;align-items:center;justify-content:space-between;gap:12px;background:#052e16;border:3px solid #22c55e;border-radius:12px;padding:10px 14px;flex:0 0 auto}
.vr-offer-txt{font-size:clamp(18px,min(3.4vw,3.8vh),30px);font-weight:800;color:#dcfce7;overflow:hidden;text-overflow:ellipsis;white-space:nowrap}
.vr-offer-btn{background:#22c55e;color:#021409;border:none;border-radius:10px;padding:8px 18px;font-size:clamp(16px,min(2.8vw,3.2vh),24px);font-weight:800;flex:0 0 auto}
.vr-main{background:#090d14;border:3px solid #38bdf8;border-radius:14px;padding:clamp(12px,2.2vh,22px) clamp(14px,2.4vw,26px);display:flex;flex-direction:column;justify-content:center;flex:1 1 auto;min-height:0;overflow:hidden}
.vr-list-row{display:flex;justify-content:space-between;align-items:baseline;gap:10px;margin-bottom:4px}
.vr-list{font-size:clamp(16px,min(3vw,3.4vh),28px);font-weight:800;color:#7dd3fc;text-transform:uppercase;letter-spacing:.8px;white-space:nowrap;overflow:hidden;text-overflow:ellipsis}
.vr-prog{font-size:clamp(16px,min(2.8vw,3.2vh),26px);font-weight:800;color:#94a3b8;flex:0 0 auto}
.vr-chal{font-size:clamp(28px,min(6.4vw,8.2vh),64px);font-weight:900;color:#fff;line-height:1.1;margin:4px 0;overflow:hidden;display:-webkit-box;-webkit-line-clamp:2;-webkit-box-orient:vertical}
.vr-resp{font-size:clamp(30px,min(6.8vw,8.6vh),68px);font-weight:900;color:#fde047;line-height:1.1;margin:4px 0;overflow:hidden;display:-webkit-box;-webkit-line-clamp:2;-webkit-box-orient:vertical}
.vr-read{font-size:clamp(15px,min(2.6vw,3.2vh),24px);font-weight:600;color:#e2e8f0;margin-top:6px;white-space:nowrap;overflow:hidden;text-overflow:ellipsis}
.vr-hint{display:none;margin-top:8px;padding:7px 12px;border-radius:8px;font-size:clamp(15px,min(2.5vw,3vh),22px);font-weight:700;border:2px solid transparent;white-space:nowrap;overflow:hidden;text-overflow:ellipsis}
.vr-next{background:#090d14;border:2px solid #334155;border-radius:12px;padding:10px 14px;flex:0 0 auto;display:none;flex-direction:column;gap:6px;overflow:hidden}
.vr-next-hdr{font-size:clamp(12px,min(1.9vw,2.2vh),16px);font-weight:800;color:#94a3b8;text-transform:uppercase;letter-spacing:1px}
.vr-nrow{display:flex;justify-content:space-between;align-items:baseline;gap:14px;padding:5px 0;border-top:1px solid #1e293b;font-size:clamp(18px,min(3.3vw,3.9vh),32px);font-weight:700;line-height:1.15}
.vr-nrow:first-of-type{border-top:none;padding-top:2px}
.vr-nchal{color:#f8fafc;white-space:nowrap;overflow:hidden;text-overflow:ellipsis;min-width:0}
.vr-nans{color:#7dd3fc;font-weight:800;white-space:nowrap;flex:0 0 auto;max-width:48%;overflow:hidden;text-overflow:ellipsis}
.vr-bar{display:grid;grid-template-columns:2fr 1fr 1fr 1fr;gap:8px;flex:0 0 auto}
.vr-bar button{border:2px solid #475569;background:#111827;color:#fff;padding:clamp(9px,1.7vh,16px) 8px;border-radius:10px;font-size:clamp(14px,min(2.4vw,2.8vh),22px);font-weight:800;white-space:nowrap;overflow:hidden;text-overflow:ellipsis}
.vr-bar .vr-ok{background:#22c55e;border-color:#4ade80;color:#021409}
.vr-err{color:#fca5a5;font-size:clamp(12px,min(1.9vw,2.2vh),16px);font-weight:700;display:none;flex:0 0 auto}
</style>
</head>
<body>
<div id="vPhone">
<div class="hdr">
  <span id="sim" class="badge">○ Waiting</span>
  <span id="phase" class="badge">—</span>
  <span id="atc" class="badge" style="display:none;border-color:#f59e0b;color:#fcd34d">ATC</span>
  <button id="vrBtn" class="vr-btn" onclick="setVr(true)">VR View</button>
</div>
<div id="ac" class="sub">CheckerenList · Mobile Checklist</div>
<div id="ofp" class="ofp"></div>
<div id="ldg" class="ofp" style="border-color:#22c55e;color:#bbf7d0"></div>
<div id="commandStatus" class="sub" role="status"></div>

<div class="tabs">
  <div id="tLive" class="tab on" onclick="setTab(0)">Live Checklist</div>
  <div id="tCard" class="tab" onclick="setTab(1)">Checklist Card</div>
</div>

<div id="vLive">
  <div id="offer" class="offer">
    <div id="offerTxt" style="font-weight:700;font-size:16px"></div>
    <button id="offerStartBtn" style="background:var(--ok);color:#051b0d;border:none;padding:10px 16px" onclick="cmd('confirm')">Start</button>
  </div>
  <div class="lists" id="lists"></div>
  <div class="hero">
    <div id="lt" class="ltitle">—</div>
    <div id="ch" class="chal">Ready</div>
    <div id="re" class="resp"></div>
    <div id="rd" class="read"></div>
    <div id="sbHint" class="hint"></div>
    <div class="btns">
      <button id="confirmBtn" class="btn-ok" onclick="cmd('confirm')">✓ Confirm / Start</button>
      <button id="holdBtn" onclick="cmd('hold')">⏸ Hold</button>
      <button id="repeatBtn" onclick="cmd('repeat')">↺ Repeat</button>
      <button id="undoBtn" onclick="cmd('undo')">↶ Undo</button>
      <button id="skipBtn" onclick="cmd('skip')">» Skip</button>
      <button id="turnaroundBtn" style="grid-column:span 2" onclick="cmd('turnaround')">New leg (Turnaround)</button>
    </div>
  </div>
  <div class="items" id="items"></div>
</div>

<div id="vCard" class="cardView" style="display:none"></div>
</div>

<div id="vVr">
  <div class="vr-top">
    <span id="vrSim" class="vr-pill">○ Waiting</span>
    <span id="vrPhase" class="vr-pill">—</span>
    <span id="vrHoldBadge" class="vr-pill hold">HOLDING</span>
    <span id="vrAtc" class="vr-pill atc">ATC</span>
    <span id="vrAc" class="vr-ac">CheckerenList</span>
    <button id="vrExitBtn" class="vr-exit" onclick="setVr(false)">Normal View</button>
  </div>
  <div id="vrErr" class="vr-err" role="status"></div>
  <div id="vrOffer" class="vr-offer">
    <div id="vrOfferTxt" class="vr-offer-txt"></div>
    <button id="vrOfferStartBtn" class="vr-offer-btn" onclick="cmd('confirm')">Start</button>
  </div>
  <div class="vr-main">
    <div class="vr-list-row">
      <div id="vrLt" class="vr-list">—</div>
      <div id="vrProg" class="vr-prog"></div>
    </div>
    <div id="vrCh" class="vr-chal">Ready</div>
    <div id="vrRe" class="vr-resp"></div>
    <div id="vrRd" class="vr-read"></div>
    <div id="vrHint" class="vr-hint"></div>
  </div>
  <div id="vrNext" class="vr-next">
    <div id="vrNextHdr" class="vr-next-hdr">Up next</div>
    <div id="vrNextList"></div>
  </div>
  <div class="vr-bar">
    <button id="vrConfirmBtn" class="vr-ok" onclick="cmd('confirm')">✓ Confirm / Start</button>
    <button id="vrHoldBtn" onclick="cmd('hold')">⏸ Hold</button>
    <button id="vrRepeatBtn" onclick="cmd('repeat')">↺ Repeat</button>
    <button id="vrSkipBtn" onclick="cmd('skip')">» Skip</button>
  </div>
</div>

<script>
const params = new URLSearchParams(location.search);
const key = params.get('k') || '';
let tab = 0;
let vrMode = params.get('vr') === '1' || params.get('vr') === 'true';
let ui = {
  title:'CheckerenList · Mobile Checklist', tabLive:'Live Checklist', tabCard:'Checklist Card',
  start:'Start', confirm:'✓ Confirm / Start', hold:'⏸ Hold', resume:'▶ Resume',
  repeat:'↺ Repeat', undo:'↶ Undo', skip:'» Skip', turnaround:'New leg (Turnaround)',
  empty:'No active checklist — pick one above or wait for auto-trigger.',
  errConflict:'Action unavailable right now. Finish the open checklist or switch on desktop.',
  errCmd:'Command failed. Rescan the QR code.',
  errLost:'Desktop connection lost.',
  landingPrefix:'🛬 Landing · ',
  radioFallback:'Radio / ATC',
  vrMode:'VR View',
  normalMode:'Normal View',
  vrNext:'Up next',
  vrHolding:'HOLDING',
  vrIdle:'No active checklist — start by voice or wait for auto-trigger.'
};
function setVr(on){
  vrMode = !!on;
  document.body.classList.toggle('vr', vrMode);
  try{
    const u = new URL(location.href);
    if(vrMode) u.searchParams.set('vr', '1');
    else u.searchParams.delete('vr');
    history.replaceState(null, '', u.toString());
  }catch(e){}
}
setVr(vrMode);
function setTab(n){
  tab = n;
  document.getElementById('tLive').className = 'tab' + (n===0?' on':'');
  document.getElementById('tCard').className = 'tab' + (n===1?' on':'');
  document.getElementById('vLive').style.display = n===0 ? 'block' : 'none';
  document.getElementById('vCard').style.display = n===1 ? 'block' : 'none';
}
function setStatusMsg(msg){
  document.getElementById('commandStatus').textContent = msg;
  const ve = document.getElementById('vrErr');
  ve.textContent = msg;
  ve.style.display = msg ? 'block' : 'none';
}
async function cmd(action, id){
  try{
    const response = await fetch('/api/cmd?k='+encodeURIComponent(key), {
      method:'POST', headers:{'Content-Type':'application/json'},
      body:JSON.stringify({action, id: id||''})
    });
    setStatusMsg(response.ok ? '' : response.status === 409 ? ui.errConflict : ui.errCmd);
    if(response.ok && action === 'start') setTab(0);
    poll();
  }catch(e){ setStatusMsg(ui.errLost); }
}
document.addEventListener('click', event => {
  const button = event.target.closest('button[data-checklist]');
  if(button) cmd('start', button.dataset.checklist);
});
function esc(s){return (s||'').replace(/[&<>"]/g,c=>({'&':'&amp;','<':'&lt;','>':'&gt;','"':'&quot;'}[c]));}
async function poll(){
  try{
    const r = await fetch('/api/state?k='+encodeURIComponent(key));
    if(!r.ok) return;
    const s = await r.json();
    if(s.ui){
      ui = Object.assign(ui, s.ui);
      document.title = ui.title;
      document.getElementById('tLive').textContent = ui.tabLive;
      document.getElementById('tCard').textContent = ui.tabCard;
      document.getElementById('offerStartBtn').textContent = ui.start;
      document.getElementById('vrOfferStartBtn').textContent = ui.start;
      document.getElementById('confirmBtn').textContent = ui.confirm;
      document.getElementById('vrConfirmBtn').textContent = ui.confirm;
      document.getElementById('repeatBtn').textContent = ui.repeat;
      document.getElementById('vrRepeatBtn').textContent = ui.repeat;
      document.getElementById('undoBtn').textContent = ui.undo;
      document.getElementById('skipBtn').textContent = ui.skip;
      document.getElementById('vrSkipBtn').textContent = ui.skip;
      document.getElementById('turnaroundBtn').textContent = ui.turnaround;
      document.getElementById('vrBtn').textContent = ui.vrMode;
      document.getElementById('vrExitBtn').textContent = ui.normalMode;
      document.getElementById('vrNextHdr').textContent = ui.vrNext;
      document.getElementById('vrHoldBadge').textContent = ui.vrHolding;
    }
    const sim = document.getElementById('sim');
    sim.textContent = s.simText || '';
    sim.style.color = s.connected ? '#22c55e' : '#8ea0b8';
    const vrSim = document.getElementById('vrSim');
    vrSim.textContent = s.simText || '';
    vrSim.className = 'vr-pill' + (s.connected ? ' ok' : '');

    document.getElementById('phase').textContent = s.phase || '—';
    document.getElementById('vrPhase').textContent = s.phase || '—';
    const atc = document.getElementById('atc');
    const vrAtc = document.getElementById('vrAtc');
    if(s.radioBusy){
      const lbl = s.radioLabel || ui.radioFallback;
      atc.style.display='inline-block'; atc.textContent = lbl;
      vrAtc.style.display='inline-block'; vrAtc.textContent = lbl;
    } else {
      atc.style.display='none';
      vrAtc.style.display='none';
    }
    document.getElementById('vrHoldBadge').style.display = s.holding ? 'inline-block' : 'none';
    document.getElementById('ac').textContent = s.aircraft || '';
    document.getElementById('vrAc').textContent = s.aircraft || '';
    const ofp = document.getElementById('ofp');
    if(s.ofpSummary){ ofp.style.display='block'; ofp.textContent = '✈ SimBrief · ' + s.ofpSummary; }
    else ofp.style.display='none';
    const ldg = document.getElementById('ldg');
    if(s.landingSummary){ ldg.style.display='block'; ldg.textContent = ui.landingPrefix + s.landingSummary; }
    else ldg.style.display='none';

    const offer = document.getElementById('offer');
    const vrOffer = document.getElementById('vrOffer');
    if(s.offer){
      offer.style.display='flex'; document.getElementById('offerTxt').textContent = s.offer;
      vrOffer.style.display='flex'; document.getElementById('vrOfferTxt').textContent = s.offer;
    } else {
      offer.style.display='none';
      vrOffer.style.display='none';
    }

    document.getElementById('lt').textContent = s.listTitle || '';
    document.getElementById('ch').textContent = s.challenge || '';
    document.getElementById('re').textContent = s.response || '';
    document.getElementById('rd').textContent = s.reading || '';
    const holdLabel = s.holding ? ui.resume : ui.hold;
    document.getElementById('holdBtn').textContent = holdLabel;
    document.getElementById('vrHoldBtn').textContent = holdLabel;

    const items = s.items || [];
    const curIdx = items.findIndex(it => it.current);
    document.getElementById('vrLt').textContent = s.listTitle || ui.title;
    document.getElementById('vrProg').textContent = curIdx >= 0 ? `${curIdx + 1}/${items.length}` : '';
    document.getElementById('vrCh').textContent = s.challenge || ui.vrIdle;
    document.getElementById('vrRe').textContent = s.response || '';
    document.getElementById('vrRd').textContent = s.reading || (!items.length && !s.response ? ui.vrIdle : '');

    const sb = document.getElementById('sbHint');
    const vrHint = document.getElementById('vrHint');
    if(s.itemHint){
      sb.style.display='block';
      sb.textContent = s.itemHint;
      sb.style.background = s.itemHintWarn ? '#3b2109' : '#112638';
      sb.style.color = s.itemHintWarn ? '#fcd34d' : '#7dd3fc';
      vrHint.style.display='block';
      vrHint.textContent = s.itemHint;
      vrHint.style.background = s.itemHintWarn ? '#3b1e00' : '#0b253a';
      vrHint.style.borderColor = s.itemHintWarn ? '#f59e0b' : '#38bdf8';
      vrHint.style.color = s.itemHintWarn ? '#fde047' : '#bae6fd';
    } else {
      sb.style.display='none';
      vrHint.style.display='none';
    }

    const upcoming = curIdx >= 0 ? items.slice(curIdx + 1, curIdx + 4) : [];
    const vrNext = document.getElementById('vrNext');
    if(upcoming.length > 0){
      vrNext.style.display = 'flex';
      document.getElementById('vrNextList').innerHTML = upcoming.map(it =>
        `<div class="vr-nrow"><span class="vr-nchal">${esc(it.challenge)}</span><span class="vr-nans">${esc(it.answer)}</span></div>`
      ).join('');
    } else {
      vrNext.style.display = 'none';
      document.getElementById('vrNextList').innerHTML = '';
    }

    document.getElementById('lists').innerHTML = (s.lists||[]).map(l =>
      `<button class="lchip ${l.current?'cur':''} ${l.done?'done':''}" data-checklist="${esc(l.id)}">${l.done?'✓ ':''}${esc(l.title)}</button>`
    ).join('');

    document.getElementById('items').innerHTML = items.map(it =>
      `<div class="row ${it.current?'cur':''}"><span>${esc(it.mark)} ${esc(it.challenge)}</span><span style="color:var(--acc)">${esc(it.answer)}</span></div>`
    ).join('') || `<div class="sub" style="padding:6px">${esc(ui.empty)}</div>`;

    if(tab === 1 && !vrMode){
      document.getElementById('vCard').innerHTML = (s.card||[]).map(c =>
        `<div class="csec"><h4><span>${esc(c.title)}</span><button style="padding:5px 10px;font-size:12px" data-checklist="${esc(c.id)}">${esc(ui.start)}</button></h4>` +
        c.items.map(i => `<div class="row"><span>${esc(i.c)}</span><span style="color:var(--dim)">${esc(i.r)}</span></div>`).join('') +
        `</div>`
      ).join('');
    }
  }catch(e){}
}
setInterval(poll, 600);
poll();
</script>
</body>
</html>
""";

    /// <summary>
    /// Large, conservative (ES5/CSS without variables or grid) view for the MSFS 2024 EFB app. The page is
    /// served on loopback only and talks to the same state/command API with the X-CheckerenList-EFB header.
    /// </summary>
    private const string EfbPage = """
<!DOCTYPE html>
<html lang="en">
<head>
<meta charset="utf-8"/>
<title>CheckerenList</title>
<style>
*{box-sizing:border-box}
html,body{margin:0;padding:0;width:100%;height:100%;background:#000;color:#fff;overflow:hidden;font-family:"Segoe UI",Arial,sans-serif;-webkit-user-select:none;user-select:none}
#root{position:absolute;left:0;top:0;right:0;bottom:0;display:flex;flex-direction:column;padding:8px;background:#000}
#top{flex:0 0 auto;display:flex;flex-direction:row;align-items:center;margin-bottom:6px}
.pill{background:#0d1117;border:2px solid #475569;color:#fff;padding:4px 9px;border-radius:8px;font-size:15px;font-weight:700;white-space:nowrap;margin-right:6px}
.pill.ok{border-color:#22c55e;color:#4ade80}
.pill.atc{border-color:#facc15;color:#fde047;background:#291f00}
.pill.hold{border-color:#f59e0b;color:#fde047;background:#3b1e00}
#ac{color:#cbd5e1;font-size:14px;font-weight:600;white-space:nowrap;overflow:hidden;text-overflow:ellipsis;flex:1 1 auto;min-width:0;text-align:right}
#err{display:none;flex:0 0 auto;color:#fca5a5;font-size:14px;font-weight:700;margin-bottom:4px}
#offer{display:none;flex:0 0 auto;flex-direction:row;align-items:center;background:#052e16;border:3px solid #22c55e;border-radius:10px;padding:6px 10px;margin-bottom:6px}
#offerTxt{flex:1 1 auto;font-size:22px;font-weight:800;color:#dcfce7;white-space:nowrap;overflow:hidden;text-overflow:ellipsis;margin-right:8px}
#offerBtn{flex:0 0 auto;background:#22c55e;color:#021409;border:none;border-radius:8px;padding:6px 14px;font-size:20px;font-weight:800;font-family:inherit}
#main{flex:1 1 auto;min-height:0;overflow:hidden;background:#090d14;border:3px solid #38bdf8;border-radius:12px;padding:10px 14px;display:flex;flex-direction:column;justify-content:center}
#lrow{display:flex;flex-direction:row;justify-content:space-between;align-items:baseline;margin-bottom:4px}
#lt{font-size:20px;font-weight:800;color:#7dd3fc;text-transform:uppercase;letter-spacing:.5px;white-space:nowrap;overflow:hidden;text-overflow:ellipsis}
#prog{font-size:18px;font-weight:800;color:#94a3b8;margin-left:8px;white-space:nowrap}
#ch{font-size:40px;font-weight:900;color:#fff;line-height:1.1;margin:2px 0;overflow:hidden}
#re{font-size:42px;font-weight:900;color:#fde047;line-height:1.1;margin:2px 0;overflow:hidden}
#rd{font-size:18px;font-weight:600;color:#e2e8f0;margin-top:4px;white-space:nowrap;overflow:hidden;text-overflow:ellipsis}
#hint{display:none;margin-top:6px;padding:5px 10px;border-radius:8px;font-size:17px;font-weight:700;border:2px solid #38bdf8;background:#0b253a;color:#bae6fd;white-space:nowrap;overflow:hidden;text-overflow:ellipsis}
#next{display:none;flex:0 0 auto;background:#090d14;border:2px solid #334155;border-radius:10px;padding:6px 12px;margin-top:6px}
#nextHdr{font-size:12px;font-weight:800;color:#94a3b8;text-transform:uppercase;letter-spacing:1px;margin-bottom:2px}
.nrow{display:flex;flex-direction:row;justify-content:space-between;align-items:baseline;padding:2px 0;font-size:20px;font-weight:700}
.nchal{color:#f8fafc;white-space:nowrap;overflow:hidden;text-overflow:ellipsis;margin-right:10px}
.nans{color:#7dd3fc;font-weight:800;white-space:nowrap}
#bar{flex:0 0 auto;display:flex;flex-direction:row;margin-top:6px}
#bar button{flex:1 1 0;border:2px solid #475569;background:#111827;color:#fff;padding:10px 4px;margin-right:6px;border-radius:10px;font-size:19px;font-weight:800;white-space:nowrap;overflow:hidden;text-overflow:ellipsis;font-family:inherit}
#bar button:last-child{margin-right:0}
#bar button.ok{flex:2 1 0;background:#22c55e;border-color:#4ade80;color:#021409}
</style>
</head>
<body>
<div id="root">
  <div id="top">
    <span id="sim" class="pill">...</span>
    <span id="phase" class="pill" style="display:none"></span>
    <span id="holdBadge" class="pill hold" style="display:none"></span>
    <span id="atc" class="pill atc" style="display:none"></span>
    <span id="ac"></span>
  </div>
  <div id="err"></div>
  <div id="offer">
    <div id="offerTxt"></div>
    <button id="offerBtn" type="button">Start</button>
  </div>
  <div id="main">
    <div id="lrow"><div id="lt">CheckerenList</div><div id="prog"></div></div>
    <div id="ch">Ready</div>
    <div id="re"></div>
    <div id="rd"></div>
    <div id="hint"></div>
  </div>
  <div id="next">
    <div id="nextHdr">Up next</div>
    <div id="nextList"></div>
  </div>
  <div id="bar">
    <button id="bOk" class="ok" type="button">Confirm</button>
    <button id="bHold" type="button">Hold</button>
    <button id="bRepeat" type="button">Repeat</button>
    <button id="bSkip" type="button">Skip</button>
  </div>
</div>
<script>
(function(){
  'use strict';
  var ui = {
    title:'CheckerenList', start:'Start', confirm:'Confirm', hold:'Hold', resume:'Resume',
    repeat:'Repeat', skip:'Skip',
    errConflict:'Action unavailable right now. Finish the open checklist or switch on desktop.',
    errLost:'Desktop connection lost.', radioFallback:'Radio / ATC', vrNext:'Up next', vrHolding:'HOLDING',
    vrIdle:'No active checklist - start by voice or wait for auto-trigger.'
  };
  function byId(id){ return document.getElementById(id); }
  function setText(id, value){
    var el = byId(id);
    if (el) el.textContent = value === null || value === undefined ? '' : String(value);
  }
  function setShow(id, on, display){
    var el = byId(id);
    if (el) el.style.display = on ? (display || 'block') : 'none';
  }
  var statusLost = false;
  function setStatus(message){
    var el = byId('err');
    el.textContent = message || '';
    el.style.display = message ? 'block' : 'none';
  }
  function request(method, url, body, done){
    var x = new XMLHttpRequest();
    try {
      x.open(method, url, true);
      x.timeout = 4000;
      x.setRequestHeader('X-CheckerenList-EFB', '1');
      if (body) x.setRequestHeader('Content-Type', 'application/json');
      x.onreadystatechange = function(){
        if (x.readyState !== 4) return;
        var data = null;
        if (x.status) { try { data = JSON.parse(x.responseText); } catch (e) { data = null; } }
        done(x.status || 0, data);
      };
      x.send(body || null);
    } catch (e) { done(0, null); }
  }
  function cmd(action){
    request('POST', '/api/cmd', '{"action":"' + action + '"}', function(code){
      if (code === 409) setStatus(ui.errConflict);
      else if (code >= 200 && code < 300) { statusLost = false; setStatus(''); }
      else if (code === 0) { statusLost = true; setStatus(ui.errLost); }
      poll();
    });
  }
  function esc(s){
    return (s || '').replace(/[&<>"]/g, function(c){
      return {'&':'&amp;','<':'&lt;','>':'&gt;','"':'&quot;'}[c];
    });
  }
  var pending = false;
  function poll(){
    if (pending) return;
    pending = true;
    request('GET', '/api/state', null, function(code, s){
      pending = false;
      if (!s || code !== 200) {
        if (code === 0) { statusLost = true; setStatus(ui.errLost); }
        return;
      }
      if (statusLost) { statusLost = false; setStatus(''); }
      var k, i;
      if (s.ui) {
        for (k in s.ui) {
          if (Object.prototype.hasOwnProperty.call(s.ui, k) && s.ui[k] !== null && s.ui[k] !== undefined) ui[k] = s.ui[k];
        }
      }
      setText('offerBtn', ui.start);
      setText('bOk', ui.confirm);
      setText('bHold', s.holding ? ui.resume : ui.hold);
      setText('bRepeat', ui.repeat);
      setText('bSkip', ui.skip);
      setText('nextHdr', ui.vrNext);
      setText('holdBadge', ui.vrHolding);

      var sim = byId('sim');
      sim.textContent = s.simText || '';
      sim.className = 'pill' + (s.connected ? ' ok' : '');
      setShow('phase', !!s.phase, 'inline-block');
      setText('phase', s.phase || '');
      setShow('holdBadge', !!s.holding, 'inline-block');
      if (s.radioBusy) {
        setShow('atc', true, 'inline-block');
        setText('atc', s.radioLabel || ui.radioFallback);
      } else {
        setShow('atc', false);
      }
      setText('ac', s.aircraft || '');

      if (s.offer) {
        setShow('offer', true, 'flex');
        setText('offerTxt', s.offer);
      } else {
        setShow('offer', false);
      }

      var items = s.items || [];
      var cur = -1;
      for (i = 0; i < items.length; i++) {
        if (items[i].current) { cur = i; break; }
      }
      setText('lt', s.listTitle || ui.title);
      setText('prog', cur >= 0 ? (cur + 1) + '/' + items.length : '');
      setText('ch', s.challenge || ui.vrIdle);
      setText('re', s.response || '');
      setText('rd', s.reading || (!items.length && !s.response ? ui.vrIdle : ''));

      var hint = byId('hint');
      if (s.itemHint) {
        hint.style.display = 'block';
        hint.textContent = s.itemHint;
        hint.style.background = s.itemHintWarn ? '#3b1e00' : '#0b253a';
        hint.style.borderColor = s.itemHintWarn ? '#f59e0b' : '#38bdf8';
        hint.style.color = s.itemHintWarn ? '#fde047' : '#bae6fd';
      } else {
        hint.style.display = 'none';
      }

      var up = [];
      if (cur >= 0) {
        for (i = cur + 1; i < items.length && up.length < 3; i++) up.push(items[i]);
      }
      if (up.length > 0) {
        byId('next').style.display = 'block';
        var html = '';
        for (i = 0; i < up.length; i++) {
          html += '<div class="nrow"><span class="nchal">' + esc(up[i].challenge) +
            '</span><span class="nans">' + esc(up[i].answer) + '</span></div>';
        }
        byId('nextList').innerHTML = html;
      } else {
        byId('next').style.display = 'none';
        byId('nextList').innerHTML = '';
      }
    });
  }
  function bind(id, action) {
    var el = byId(id);
    if (el && el.addEventListener) el.addEventListener('click', function(){ cmd(action); });
  }
  bind('bOk', 'confirm');
  bind('offerBtn', 'confirm');
  bind('bHold', 'hold');
  bind('bRepeat', 'repeat');
  bind('bSkip', 'skip');
  setInterval(poll, 600);
  poll();
})();
</script>
</body>
</html>
""";
}
