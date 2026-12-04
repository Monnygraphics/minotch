using System.Net;
using System.Net.Sockets;
using System.Text;
using System.Text.Json;

namespace MonnyNotch;

/// <summary>
/// Lets scripts and AI tools on this PC speak through the island. Listens on 127.0.0.1 only, is off until
/// switched on, and needs the secret from the settings file, so a web page cannot use it.
/// POST /notify {"title":"","text":""}   POST /progress {"label":"","percent":40}
/// POST /agent {"id":"","project":"","title":"","detail":"","state":"working|needs|done|gone"}
/// </summary>
public sealed record AgentUpdate(string Id, string Agent, string Project, string Title, string Detail, string State);

internal sealed class LocalApi : IDisposable
{
    public const int Port = 4790;
    readonly TcpListener listener = new(IPAddress.Loopback, Port);
    readonly string secret;
    readonly Action<string, string> notify;
    readonly Action<string, int> progress;
    volatile bool open;

    public bool Listening => open;
    readonly Action<AgentUpdate> agent;

    public LocalApi(string secret, Action<string, string> notify, Action<string, int> progress, Action<AgentUpdate> agent)
    {
        this.agent = agent;
        this.secret = secret;
        this.notify = notify;
        this.progress = progress;
        try { listener.Start(); open = true; _ = Accept(); }
        catch { open = false; } // port in use
    }

    async Task Accept()
    {
        while (open)
        {
            try { _ = Serve(await listener.AcceptTcpClientAsync()); }
            catch { if (!open) return; await Task.Delay(500); }
        }
    }

    async Task Serve(TcpClient client)
    {
        using (client)
        {
            try
            {
                using var patience = new CancellationTokenSource(3000);
                var stream = client.GetStream();
                var buffer = new byte[16384];
                int used = 0, head = -1, length = 0;
                var headers = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
                string request = "";
                while (used < buffer.Length)
                {
                    int n = await stream.ReadAsync(buffer.AsMemory(used), patience.Token);
                    if (n == 0) break;
                    used += n;
                    if (head < 0)
                    {
                        var text = Encoding.ASCII.GetString(buffer, 0, used);
                        int end = text.IndexOf("\r\n\r\n", StringComparison.Ordinal);
                        if (end < 0) continue;
                        head = end + 4;
                        var lines = text[..end].Split("\r\n");
                        request = lines[0];
                        foreach (var l in lines.Skip(1))
                        {
                            int c = l.IndexOf(':');
                            if (c > 0) headers[l[..c].Trim()] = l[(c + 1)..].Trim();
                        }
                        if (headers.TryGetValue("Content-Length", out var cl)) int.TryParse(cl, out length);
                    }
                    if (head >= 0 && used >= head + length) break;
                }
                int status = 400;
                if (head >= 0)
                {
                    if (headers.ContainsKey("Origin")) status = 403; // browsers send this; scripts do not
                    else if (!(headers.TryGetValue("X-MiNotch-Key", out var key) || headers.TryGetValue("X-MonnyNotch-Key", out key)) || key != secret) status = 401;
                    else if (length >= 0 && head + length <= used) status = Handle(request, Encoding.UTF8.GetString(buffer, head, length));
                }
                var reply = Encoding.ASCII.GetBytes($"HTTP/1.1 {status} {(status == 200 ? "OK" : "Refused")}\r\nContent-Length: 0\r\nConnection: close\r\n\r\n");
                await stream.WriteAsync(reply, patience.Token);
            }
            catch { }
        }
    }

    int Handle(string request, string body)
    {
        var parts = request.Split(' ');
        if (parts.Length < 2) return 400;
        if (parts[0] == "GET" && parts[1] == "/ping") return 200;
        if (parts[0] != "POST") return 405;
        try
        {
            using var doc = JsonDocument.Parse(body);
            var root = doc.RootElement;
            string Text(string name, int max) => root.TryGetProperty(name, out var v) && v.ValueKind == JsonValueKind.String ? Cut(v.GetString() ?? "", max) : "";
            if (parts[1] == "/notify")
            {
                var title = Text("title", 80);
                if (title.Length == 0) return 400;
                notify(title, Text("text", 160));
                return 200;
            }
            if (parts[1] == "/progress" && root.TryGetProperty("percent", out var p) && p.TryGetInt32(out int percent))
            {
                progress(Text("label", 60), Math.Clamp(percent, 0, 100));
                return 200;
            }
            if (parts[1] == "/agent")
            {
                var state = Text("state", 10);
                var id = Text("id", 80);
                if (id.Length == 0 || state is not ("working" or "needs" or "done" or "gone")) return 400;
                agent(new AgentUpdate(id, Text("agent", 30), Text("project", 60), Text("title", 90), Text("detail", 120), state));
                return 200;
            }
            return 404;
        }
        catch { return 400; }
    }

    static string Cut(string s, int max) => s.Length <= max ? s : s[..max];

    public void Dispose()
    {
        open = false;
        try { listener.Stop(); } catch { }
    }
}
