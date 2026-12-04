using System.Net;
using System.Net.NetworkInformation;
using System.Net.Sockets;
using System.Security.Cryptography;
using System.Text;

namespace MonnyNotch;

/// <summary>
/// "To phone": a tiny web page on the home network, only while the person has it open. The address carries a
/// fresh random secret, it listens on a private network address only, and it stops after ten quiet minutes.
/// The phone can fetch shelf files, send files back, and press a few media and slide keys. It is plain HTTP,
/// so it is meant for a network you trust.
/// </summary>
internal sealed class PhoneServer : IDisposable
{
    const long MaxUpload = 500L * 1024 * 1024;
    readonly TcpListener listener;
    readonly string secret = Convert.ToHexString(RandomNumberGenerator.GetBytes(10)).ToLowerInvariant();
    readonly Func<IReadOnlyList<string>> files;
    readonly Action<string> received;
    readonly Action<string> press;
    readonly string inbox;
    volatile bool open = true;
    public DateTime LastSeen { get; private set; } = DateTime.Now;
    public string Address { get; }

    PhoneServer(IPAddress ip, Func<IReadOnlyList<string>> files, Action<string> received, Action<string> press, string inbox)
    {
        this.files = files; this.received = received; this.press = press; this.inbox = inbox;
        listener = new TcpListener(ip, 0);
        listener.Start();
        Address = $"http://{ip}:{((IPEndPoint)listener.LocalEndpoint).Port}/{secret}/";
        _ = Accept();
    }

    public static IPAddress? HomeAddress()
    {
        foreach (var n in NetworkInterface.GetAllNetworkInterfaces()
                     .Where(n => n.OperationalStatus == OperationalStatus.Up && n.GetIPProperties().GatewayAddresses.Count > 0)
                     .OrderBy(n => n.NetworkInterfaceType == NetworkInterfaceType.Wireless80211 ? 0 : 1))
            foreach (var a in n.GetIPProperties().UnicastAddresses)
            {
                if (a.Address.AddressFamily != AddressFamily.InterNetwork) continue;
                var b = a.Address.GetAddressBytes();
                if (b[0] == 10 || (b[0] == 172 && b[1] is >= 16 and <= 31) || (b[0] == 192 && b[1] == 168)) return a.Address;
            }
        return null;
    }

    public static PhoneServer? Start(Func<IReadOnlyList<string>> files, Action<string> received, Action<string> press, string inbox, IPAddress? ip = null)
    {
        ip ??= HomeAddress();
        if (ip == null) return null;
        try { return new PhoneServer(ip, files, received, press, inbox); } catch { return null; }
    }

    async Task Accept()
    {
        while (open)
        {
            try { _ = Serve(await listener.AcceptTcpClientAsync()); }
            catch { if (!open) return; await Task.Delay(300); }
        }
    }

    async Task Serve(TcpClient client)
    {
        using (client)
        {
            try
            {
                using var patience = new CancellationTokenSource(TimeSpan.FromMinutes(5));
                var stream = client.GetStream();
                var head = new List<byte>(1024);
                var one = new byte[1];
                while (head.Count < 8192)
                {
                    if (await stream.ReadAsync(one, patience.Token) == 0) return;
                    head.Add(one[0]);
                    int c = head.Count;
                    if (c >= 4 && head[c - 1] == 10 && head[c - 2] == 13 && head[c - 3] == 10 && head[c - 4] == 13) break;
                }
                var lines = Encoding.ASCII.GetString(head.ToArray()).Split("\r\n");
                var request = lines[0].Split(' ');
                if (request.Length < 2) return;
                long length = 0;
                foreach (var l in lines) if (l.StartsWith("Content-Length:", StringComparison.OrdinalIgnoreCase)) long.TryParse(l[15..].Trim(), out length);
                var target = request[1];
                var prefix = "/" + secret + "/";
                if (!target.StartsWith(prefix, StringComparison.Ordinal)) { await Reply(stream, 404, "text/plain", "Not found"u8.ToArray()); return; }
                LastSeen = DateTime.Now;
                var path = target[prefix.Length..];
                var shelf = files();

                if (request[0] == "GET" && path == "") await Reply(stream, 200, "text/html; charset=utf-8", Encoding.UTF8.GetBytes(Page(shelf)));
                else if (request[0] == "GET" && path.StartsWith("f/") && int.TryParse(path[2..], out int i) && i >= 0 && i < shelf.Count && File.Exists(shelf[i]))
                {
                    await using var file = File.OpenRead(shelf[i]);
                    var name = Uri.EscapeDataString(System.IO.Path.GetFileName(shelf[i]));
                    var h = $"HTTP/1.1 200 OK\r\nContent-Type: application/octet-stream\r\nContent-Disposition: attachment; filename*=UTF-8''{name}\r\nContent-Length: {file.Length}\r\nConnection: close\r\n\r\n";
                    await stream.WriteAsync(Encoding.ASCII.GetBytes(h), patience.Token);
                    await file.CopyToAsync(stream, patience.Token);
                }
                else if (request[0] == "POST" && path.StartsWith("key/"))
                {
                    press(path[4..]);
                    await Reply(stream, 200, "text/plain", "ok"u8.ToArray());
                }
                else if (request[0] == "POST" && path.StartsWith("up/") && length > 0 && length <= MaxUpload)
                {
                    var name = System.IO.Path.GetFileName(Uri.UnescapeDataString(path[3..]));
                    foreach (var bad in System.IO.Path.GetInvalidFileNameChars()) name = name.Replace(bad, '_');
                    if (name.Trim('.', ' ').Length == 0) name = "from-phone";
                    Directory.CreateDirectory(inbox);
                    var to = System.IO.Path.Combine(inbox, name);
                    for (int n = 2; File.Exists(to); n++) to = System.IO.Path.Combine(inbox, $"{System.IO.Path.GetFileNameWithoutExtension(name)} ({n}){System.IO.Path.GetExtension(name)}");
                    long left = length;
                    var buffer = new byte[81920];
                    await using (var file = File.Create(to))
                        while (left > 0)
                        {
                            int n = await stream.ReadAsync(buffer.AsMemory(0, (int)Math.Min(buffer.Length, left)), patience.Token);
                            if (n == 0) break;
                            await file.WriteAsync(buffer.AsMemory(0, n), patience.Token);
                            left -= n;
                            LastSeen = DateTime.Now;
                        }
                    if (left > 0) { File.Delete(to); return; }
                    received(to);
                    await Reply(stream, 200, "text/plain", "ok"u8.ToArray());
                }
                else await Reply(stream, 404, "text/plain", "Not found"u8.ToArray());
            }
            catch { }
        }
    }

    static async Task Reply(NetworkStream s, int status, string type, byte[] body)
    {
        var h = $"HTTP/1.1 {status} {(status == 200 ? "OK" : "No")}\r\nContent-Type: {type}\r\nContent-Length: {body.Length}\r\nCache-Control: no-store\r\nConnection: close\r\n\r\n";
        await s.WriteAsync(Encoding.ASCII.GetBytes(h));
        await s.WriteAsync(body);
    }

    static string Page(IReadOnlyList<string> shelf)
    {
        var list = new StringBuilder();
        for (int i = 0; i < shelf.Count; i++)
            if (File.Exists(shelf[i])) list.Append($"<a class=f href=\"f/{i}\">{WebUtility.HtmlEncode(System.IO.Path.GetFileName(shelf[i]))}</a>");
        if (list.Length == 0) list.Append("<p>Nothing on the shelf yet.</p>");
        return """
<!doctype html><meta charset=utf-8><meta name=viewport content="width=device-width,initial-scale=1"><title>MonnyNotch</title>
<style>body{margin:0;padding:18px;background:#0e0d0c;color:#f6f1e3;font:16px system-ui}h2{font-size:12px;letter-spacing:.08em;color:#d4af37;text-transform:uppercase;margin:22px 0 8px}
.f,button,label{display:block;background:#1d1b18;border:1px solid #d4af3747;border-radius:12px;color:inherit;padding:14px;margin:0 0 8px;text-decoration:none;font:600 15px system-ui;word-break:break-all}
.g{display:grid;grid-template-columns:repeat(3,1fr);gap:8px}.g button{margin:0;text-align:center}input{display:none}#s{color:#a59f8e}</style>
<h2>From the PC</h2>
""" + list + """
<h2>Send to the PC</h2><label>Choose photos or files<input id=u type=file multiple></label><p id=s></p>
<h2>Remote</h2><div class=g><button data-k=prev>Previous</button><button data-k=play>Play / pause</button><button data-k=next>Next</button>
<button data-k=quieter>Volume -</button><button data-k=mute>Mute</button><button data-k=louder>Volume +</button>
<button data-k=back>Slide back</button><button data-k=lock>Lock PC</button><button data-k=forward>Slide on</button></div>
<script>document.querySelectorAll('[data-k]').forEach(b=>b.onclick=()=>fetch('key/'+b.dataset.k,{method:'POST'}));
u.onchange=async()=>{for(const f of u.files){s.textContent='Sending '+f.name;const r=await fetch('up/'+encodeURIComponent(f.name),{method:'POST',body:f});s.textContent=r.ok?'Sent '+f.name:'Could not send '+f.name}}</script>
""";
    }

    public void Dispose()
    {
        open = false;
        try { listener.Stop(); } catch { }
    }
}
