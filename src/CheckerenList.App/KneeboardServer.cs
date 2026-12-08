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
    private readonly SemaphoreSlim clients = new(8);
    private TcpListener? listener;
    private CancellationTokenSource? cts;

    public string Token { get; private set; } = "";
    public int Port { get; private set; }
    public bool Running => listener is not null;
    public string LastError { get; private set; } = "";

    public KneeboardServer(Func<string> buildStateJson, Func<string, string?, CancellationToken, Task<bool>> executeCommand)
    {
        this.buildStateJson = buildStateJson;
        this.executeCommand = executeCommand;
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
            string token = Token = Convert.ToHexString(RandomNumberGenerator.GetBytes(16));
            cts = new CancellationTokenSource();
            var cancellation = cts.Token;
            _ = AcceptLoopAsync(tcp, token, cancellation);
            return true;
        }
        catch (Exception e) when (e is SocketException or ObjectDisposedException)
        {
            LastError = e.Message;
            listener = null;
            return false;
        }
    }

    public void Stop()
    {
        cts?.Cancel();
        listener?.Stop();
        cts?.Dispose();
        listener = null;
        cts = null;
    }

    public string PrimaryUrl()
    {
        string host = (listener?.LocalEndpoint as IPEndPoint)?.Address.ToString() ?? "127.0.0.1";
        return $"http://{host}:{Port}/?k={Token}";
    }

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

                if (!CryptographicOperations.FixedTimeEquals(
                        Encoding.UTF8.GetBytes(providedKey ?? ""),
                        Encoding.UTF8.GetBytes(token)))
                {
                    await WriteResponseAsync(stream, "403 Forbidden", "text/plain; charset=utf-8",
                        "CheckerenList Mobil Checklist: QR kodu okutarak acin (gecersiz anahtar).", ct);
                    return;
                }

                if (method == "GET" && (path == "/" || path == "/index.html"))
                {
                    await WriteResponseAsync(stream, "200 OK", "text/html; charset=utf-8", HtmlPage, ct);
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

    private static async Task WriteResponseAsync(NetworkStream stream, string status, string contentType, string content, CancellationToken ct)
    {
        byte[] payload = Encoding.UTF8.GetBytes(content);
        string headers = $"HTTP/1.1 {status}\r\nContent-Type: {contentType}\r\nContent-Length: {payload.Length}\r\nCache-Control: no-store\r\nReferrer-Policy: no-referrer\r\nX-Content-Type-Options: nosniff\r\nConnection: close\r\n\r\n";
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
</style>
</head>
<body>
<div class="hdr">
  <span id="sim" class="badge">○ Waiting</span>
  <span id="phase" class="badge">—</span>
  <span id="atc" class="badge" style="display:none;border-color:#f59e0b;color:#fcd34d">ATC</span>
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

<script>
const key = new URLSearchParams(location.search).get('k') || '';
let tab = 0;
let ui = {
  title:'CheckerenList · Mobile Checklist', tabLive:'Live Checklist', tabCard:'Checklist Card',
  start:'Start', confirm:'✓ Confirm / Start', hold:'⏸ Hold', resume:'▶ Resume',
  repeat:'↺ Repeat', undo:'↶ Undo', skip:'» Skip', turnaround:'New leg (Turnaround)',
  empty:'No active checklist — pick one above or wait for auto-trigger.',
  errConflict:'Action unavailable right now. Finish the open checklist or switch on desktop.',
  errCmd:'Command failed. Rescan the QR code.',
  errLost:'Desktop connection lost.',
  landingPrefix:'🛬 Landing · ',
  radioFallback:'Radio / ATC'
};
function setTab(n){
  tab = n;
  document.getElementById('tLive').className = 'tab' + (n===0?' on':'');
  document.getElementById('tCard').className = 'tab' + (n===1?' on':'');
  document.getElementById('vLive').style.display = n===0 ? 'block' : 'none';
  document.getElementById('vCard').style.display = n===1 ? 'block' : 'none';
}
async function cmd(action, id){
  const status = document.getElementById('commandStatus');
  try{
    const response = await fetch('/api/cmd?k='+encodeURIComponent(key), {
      method:'POST', headers:{'Content-Type':'application/json'},
      body:JSON.stringify({action, id: id||''})
    });
    status.textContent = response.ok ? '' : response.status === 409 ? ui.errConflict : ui.errCmd;
    if(response.ok && action === 'start') setTab(0);
    poll();
  }catch(e){ status.textContent = ui.errLost; }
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
      document.getElementById('confirmBtn').textContent = ui.confirm;
      document.getElementById('repeatBtn').textContent = ui.repeat;
      document.getElementById('undoBtn').textContent = ui.undo;
      document.getElementById('skipBtn').textContent = ui.skip;
      document.getElementById('turnaroundBtn').textContent = ui.turnaround;
    }
    const sim = document.getElementById('sim');
    sim.textContent = s.simText || '';
    sim.style.color = s.connected ? '#22c55e' : '#8ea0b8';
    document.getElementById('phase').textContent = s.phase || '—';
    const atc = document.getElementById('atc');
    if(s.radioBusy){ atc.style.display='inline-block'; atc.textContent = s.radioLabel || ui.radioFallback; }
    else atc.style.display='none';
    document.getElementById('ac').textContent = s.aircraft || '';
    const ofp = document.getElementById('ofp');
    if(s.ofpSummary){ ofp.style.display='block'; ofp.textContent = '✈ SimBrief · ' + s.ofpSummary; }
    else ofp.style.display='none';
    const ldg = document.getElementById('ldg');
    if(s.landingSummary){ ldg.style.display='block'; ldg.textContent = ui.landingPrefix + s.landingSummary; }
    else ldg.style.display='none';

    const offer = document.getElementById('offer');
    if(s.offer){ offer.style.display='flex'; document.getElementById('offerTxt').textContent = s.offer; }
    else offer.style.display='none';

    document.getElementById('lt').textContent = s.listTitle || '';
    document.getElementById('ch').textContent = s.challenge || '';
    document.getElementById('re').textContent = s.response || '';
    document.getElementById('rd').textContent = s.reading || '';
    document.getElementById('holdBtn').textContent = s.holding ? ui.resume : ui.hold;

    const sb = document.getElementById('sbHint');
    if(s.itemHint){
      sb.style.display='block';
      sb.textContent = s.itemHint;
      sb.style.background = s.itemHintWarn ? '#3b2109' : '#112638';
      sb.style.color = s.itemHintWarn ? '#fcd34d' : '#7dd3fc';
    } else sb.style.display='none';

    document.getElementById('lists').innerHTML = (s.lists||[]).map(l =>
      `<button class="lchip ${l.current?'cur':''} ${l.done?'done':''}" data-checklist="${esc(l.id)}">${l.done?'✓ ':''}${esc(l.title)}</button>`
    ).join('');

    document.getElementById('items').innerHTML = (s.items||[]).map(it =>
      `<div class="row ${it.current?'cur':''}"><span>${esc(it.mark)} ${esc(it.challenge)}</span><span style="color:var(--acc)">${esc(it.answer)}</span></div>`
    ).join('') || `<div class="sub" style="padding:6px">${esc(ui.empty)}</div>`;

    if(tab === 1){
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
}
