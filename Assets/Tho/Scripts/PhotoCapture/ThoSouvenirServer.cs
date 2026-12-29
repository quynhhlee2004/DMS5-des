using System;
using System.Collections.Generic;
using System.IO;
using System.IO.Compression;
using System.Linq;
using System.Net;
using System.Net.NetworkInformation;
using System.Net.Sockets;
using System.Security.Cryptography;
using System.Text;
using System.Threading.Tasks;

namespace DMS5.Tho
{
    /// <summary>Token-scoped local download pages. No filesystem paths are accepted from requests.</summary>
    public sealed class ThoSouvenirServer : IDisposable
    {
        private sealed class Session
        {
            public DateTime expires;
            public string folder;
            public string[] photos;
            public string gif;
        }
        private readonly Dictionary<string, Session> sessions = new Dictionary<string, Session>();
        private readonly object gate = new object();
        private readonly HttpListener listener = new HttpListener();
        private readonly int port;
        private string address;
        private bool running;
        public string Address => address;

        public ThoSouvenirServer(int port) { this.port = port; }

        public bool Start(out string error)
        {
            error = null;
            if (running) return true;
            string ip = FindLanAddress();
            if (ip == null) { error = "No reachable local network address"; return false; }
            try
            {
                address = $"http://{ip}:{port}";
                listener.Prefixes.Add(address + "/");
                listener.Start();
                running = true;
                _ = Listen();
                return true;
            }
            catch (Exception exception)
            {
                error = exception.Message;
                address = null;
                return false;
            }
        }

        public string Register(string token, string folder, IEnumerable<string> photos, string gif, TimeSpan lifetime)
        {
            if (!running) return null;
            lock (gate)
            {
                sessions[token] = new Session {
                    expires = DateTime.UtcNow.Add(lifetime), folder = folder,
                    photos = photos.Where(File.Exists).ToArray(), gif = gif
                };
            }
            return $"{address}/s/{token}";
        }

        public void Update(string token, IEnumerable<string> photos, string gif)
        {
            if (string.IsNullOrEmpty(token)) return;
            lock (gate)
                if (sessions.TryGetValue(token, out var session))
                {
                    session.photos = photos.Where(File.Exists).ToArray();
                    session.gif = gif;
                }
        }

        public void Delete(string token)
        {
            Session session;
            lock (gate)
            {
                if (!sessions.TryGetValue(token, out session)) return;
                sessions.Remove(token);
            }
            if (Directory.Exists(session.folder)) Directory.Delete(session.folder, true);
        }

        public void Revoke(string token)
        {
            if (string.IsNullOrEmpty(token)) return;
            lock (gate) sessions.Remove(token);
        }

        public static string NewToken()
        {
            var bytes = new byte[24];
            using (var generator = RandomNumberGenerator.Create()) generator.GetBytes(bytes);
            return BitConverter.ToString(bytes).Replace("-", "").ToLowerInvariant();
        }

        private async Task Listen()
        {
            while (running)
            {
                HttpListenerContext context;
                try { context = await listener.GetContextAsync().ConfigureAwait(false); }
                catch { break; }
                _ = Task.Run(() => Serve(context));
            }
        }

        private void Serve(HttpListenerContext context)
        {
            try
            {
                context.Response.Headers["Cache-Control"] = "no-store";
                if (context.Request.HttpMethod != "GET") { Fail(context, 405); return; }
                string[] parts = context.Request.Url.AbsolutePath.Split(new[] { '/' },
                    StringSplitOptions.RemoveEmptyEntries);
                if (parts.Length < 2 || parts[0] != "s") { Fail(context, 404); return; }
                Session session;
                lock (gate)
                {
                    if (!sessions.TryGetValue(parts[1], out session) || session.expires <= DateTime.UtcNow)
                    {
                        sessions.Remove(parts[1]); Fail(context, 404); return;
                    }
                    session = new Session { expires = session.expires, folder = session.folder,
                        photos = (string[])session.photos.Clone(), gif = session.gif };
                }
                if (parts.Length == 2)
                {
                    var page = Page(parts[1], session);
                    Send(context, Encoding.UTF8.GetBytes(page), "text/html; charset=utf-8", null);
                    return;
                }
                if (parts.Length != 3) { Fail(context, 404); return; }
                string name = parts[2];
                if (name == "all.zip")
                {
                    using (var memory = new MemoryStream())
                    {
                        using (var zip = new ZipArchive(memory, ZipArchiveMode.Create, true))
                        {
                            foreach (string path in session.photos.Where(File.Exists))
                                zip.CreateEntryFromFile(path, Path.GetFileName(path));
                            if (session.gif != null && File.Exists(session.gif))
                                zip.CreateEntryFromFile(session.gif, "souvenir.gif");
                        }
                        Send(context, memory.ToArray(), "application/zip", "Tho-souvenirs.zip");
                    }
                    return;
                }
                string selected = session.photos.FirstOrDefault(path => Path.GetFileName(path) == name);
                if (name == "souvenir.gif" && session.gif != null && File.Exists(session.gif))
                    selected = session.gif;
                if (selected == null || !File.Exists(selected)) { Fail(context, 404); return; }
                Send(context, File.ReadAllBytes(selected),
                    name.EndsWith(".gif", StringComparison.OrdinalIgnoreCase) ? "image/gif" : "image/png", name);
            }
            catch { try { Fail(context, 500); } catch { } }
        }

        private static string Page(string token, Session session)
        {
            var html = new StringBuilder("<!doctype html><meta name='viewport' content='width=device-width,initial-scale=1'>");
            html.Append("<title>Thọ souvenirs</title><style>body{font:20px system-ui;background:#fff4d8;color:#2b2450;margin:24px}h1{color:#7d1e31}a{display:block;background:#e5b852;padding:16px;margin:12px 0;border-radius:16px;color:#2b2450;text-decoration:none}img{max-width:100%;border-radius:16px}</style>");
            html.Append("<h1>Thọ souvenirs</h1><p>These downloads belong to this game session.</p>");
            foreach (string photo in session.photos.Where(File.Exists))
            {
                string name = Path.GetFileName(photo);
                html.Append("<a href='/s/").Append(token).Append('/').Append(name).Append("'>Download ")
                    .Append(name).Append("</a>");
            }
            if (session.gif != null && File.Exists(session.gif))
                html.Append("<img src='/s/").Append(token).Append("/souvenir.gif' alt='Souvenir animation'><a href='/s/")
                    .Append(token).Append("/souvenir.gif'>Download animated GIF</a>");
            html.Append("<a href='/s/").Append(token).Append("/all.zip'>Download all as ZIP</a>");
            return html.ToString();
        }

        private static void Send(HttpListenerContext context, byte[] bytes, string mime, string download)
        {
            var response = context.Response;
            response.ContentType = mime;
            if (download != null) response.Headers["Content-Disposition"] = $"attachment; filename=\"{download}\"";
            response.ContentLength64 = bytes.Length;
            response.OutputStream.Write(bytes, 0, bytes.Length);
            response.Close();
        }
        private static void Fail(HttpListenerContext context, int code)
        { context.Response.StatusCode = code; context.Response.Close(); }

        private static string FindLanAddress()
        {
            foreach (var network in NetworkInterface.GetAllNetworkInterfaces()
                .OrderBy(n => n.Name == "en0" ? 0 :
                    n.NetworkInterfaceType == NetworkInterfaceType.Wireless80211 ? 1 : 2))
            {
                if (network.OperationalStatus != OperationalStatus.Up ||
                    network.NetworkInterfaceType == NetworkInterfaceType.Loopback ||
                    network.Name.StartsWith("utun",StringComparison.OrdinalIgnoreCase) ||
                    network.Name.StartsWith("bridge",StringComparison.OrdinalIgnoreCase) ||
                    network.Name.StartsWith("awdl",StringComparison.OrdinalIgnoreCase)) continue;
                foreach (var unicast in network.GetIPProperties().UnicastAddresses)
                {
                    var ip = unicast.Address;
                    if (ip.AddressFamily != AddressFamily.InterNetwork) continue;
                    byte[] b = ip.GetAddressBytes();
                    if (b[0] == 10 || b[0] == 192 && b[1] == 168 ||
                        b[0] == 172 && b[1] >= 16 && b[1] <= 31) return ip.ToString();
                }
            }
            return null;
        }

        public void Dispose()
        {
            running = false;
            if (listener.IsListening) listener.Stop();
            listener.Close();
        }
    }
}
