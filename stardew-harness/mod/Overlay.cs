using System;
using System.Collections.Generic;
using System.IO;
using System.Net;
using System.Net.Sockets;
using System.Text;
using System.Threading;
using Newtonsoft.Json;
using Newtonsoft.Json.Linq;

namespace SdvHarness
{
    // Tiny localhost HTTP server for the stream overlay (an OBS browser source):
    //   /              overlay page (overlay/index.html next to the DLL; ?view=video or ?view=sidebar for parts)
    //   /stream.mjpg   the game screen as MJPEG
    //   /avatar.vrm    the streamer avatar (SDV_OVERLAY_AVATAR or AvatarPath in config.json)
    //   /frame.jpg     latest single frame
    //   /events        server-sent events: feed items (thought, say, chat, action) and status
    //   /<file>        other files from the overlay folder
    // The overlay folder is read on every request, so the page can be edited without restarting the game.
    public static class Overlay
    {
        private static TcpListener listener;
        private static volatile bool running;
        private static string dir;
        public static string AvatarPath;

        private static readonly object feedLock = new object();
        private static readonly List<(long seq, string json)> feed = new List<(long, string)>();
        private static long feedSeq;
        private static string status;
        private static long statusSeq;

        private static readonly object frameLock = new object();
        private static byte[] frame;
        private static long frameSeq;
        private static int videoClients;
        private static DateTime lastFrameRequest = DateTime.MinValue;

        // True while anyone is watching the video, so the stream camera only renders when needed.
        public static bool WantsFrames
        {
            get { lock (frameLock) return videoClients > 0 || (DateTime.UtcNow - lastFrameRequest).TotalSeconds < 3; }
        }

        public static void Start(int port, string overlayDir)
        {
            dir = overlayDir;
            running = true;
            listener = new TcpListener(IPAddress.Loopback, port);
            listener.Start();
            new Thread(AcceptLoop) { IsBackground = true, Name = "SdvOverlayAccept" }.Start();
        }

        public static void Stop()
        {
            running = false;
            try { listener?.Stop(); } catch { }
        }

        private static readonly object voiceLock = new object();
        private static readonly Dictionary<long, byte[]> voices = new Dictionary<long, byte[]>();
        private static long voiceSeq;

        public static void Post(string kind, string text, string from = null, byte[] wav = null)
        {
            var o = new JObject { ["kind"] = kind, ["text"] = text, ["time"] = DateTime.Now.ToString("HH:mm:ss") };
            if (from != null) o["from"] = from;
            if (wav != null)
            {
                // The line's voice, played by the overlay page (so it goes to the stream through OBS, not the room).
                long id;
                lock (voiceLock)
                {
                    id = ++voiceSeq;
                    voices[id] = wav;
                    voices.Remove(id - 30);
                }
                o["audio"] = $"/voice/{id}.wav";
            }
            lock (feedLock)
            {
                feed.Add((++feedSeq, o.ToString(Formatting.None)));
                if (feed.Count > 100) feed.RemoveAt(0);
                Monitor.PulseAll(feedLock);
            }
        }

        public static void SetStatus(JObject s)
        {
            lock (feedLock)
            {
                status = s.ToString(Formatting.None);
                statusSeq++;
                Monitor.PulseAll(feedLock);
            }
        }

        public static void PublishFrame(byte[] jpg)
        {
            lock (frameLock)
            {
                frame = jpg;
                frameSeq++;
                Monitor.PulseAll(frameLock);
            }
        }

        private static void AcceptLoop()
        {
            while (running)
            {
                TcpClient tcp;
                try { tcp = listener.AcceptTcpClient(); }
                catch { if (!running) return; continue; }
                new Thread(() => Serve(tcp)) { IsBackground = true, Name = "SdvOverlayClient" }.Start();
            }
        }

        private static void Serve(TcpClient tcp)
        {
            try
            {
                using (tcp)
                {
                    tcp.NoDelay = true;
                    var stream = tcp.GetStream();
                    var reader = new StreamReader(stream, Encoding.ASCII);
                    var requestLine = reader.ReadLine();
                    if (requestLine == null) return;
                    while (!string.IsNullOrEmpty(reader.ReadLine())) { }   // headers: not needed
                    var parts = requestLine.Split(' ');
                    if (parts.Length < 2 || parts[0] != "GET") { Simple(stream, 405, "text/plain", "GET only"); return; }
                    var path = parts[1];
                    int q = path.IndexOf('?');
                    if (q >= 0) path = path.Substring(0, q);

                    switch (path)
                    {
                        case "/stream.mjpg": Mjpeg(stream); break;
                        case "/frame.jpg": SingleFrame(stream); break;
                        case "/events": Events(stream); break;
                        case "/avatar.vrm": Avatar(stream); break;
                        case var v when v.StartsWith("/voice/"): Voice(stream, v); break;
                        case "/": File(stream, "index.html"); break;
                        default: File(stream, path.TrimStart('/')); break;
                    }
                }
            }
            catch (IOException) { }
            catch (SocketException) { }
            catch (ObjectDisposedException) { }
            catch (Exception e) { ModEntry.Log("overlay: " + e.Message, StardewModdingAPI.LogLevel.Warn); }
        }

        private static void Header(Stream s, int code, string type, long length = -1, string extra = "")
        {
            var h = $"HTTP/1.1 {code} {(code == 200 ? "OK" : "Error")}\r\nContent-Type: {type}\r\nCache-Control: no-cache\r\n" +
                    "Access-Control-Allow-Origin: *\r\n" + (length >= 0 ? $"Content-Length: {length}\r\n" : "") + extra + "Connection: close\r\n\r\n";
            var b = Encoding.ASCII.GetBytes(h);
            s.Write(b, 0, b.Length);
        }

        private static void Simple(Stream s, int code, string type, string body)
        {
            var b = Encoding.UTF8.GetBytes(body);
            Header(s, code, type, b.Length);
            s.Write(b, 0, b.Length);
        }

        private static readonly Dictionary<string, string> Types = new Dictionary<string, string>
        {
            [".html"] = "text/html; charset=utf-8", [".css"] = "text/css", [".js"] = "text/javascript",
            [".png"] = "image/png", [".vrm"] = "model/gltf-binary", [".svg"] = "image/svg+xml", [".jpg"] = "image/jpeg", [".woff2"] = "font/woff2",
        };

        private static void File(Stream s, string name)
        {
            // Flat folder only: no slashes, no "..".
            if (name.Contains("/") || name.Contains("\\") || name.Contains("..")) { Simple(s, 404, "text/plain", "not found"); return; }
            var full = Path.Combine(dir, name);
            if (!System.IO.File.Exists(full)) { Simple(s, 404, "text/plain", "not found: " + name); return; }
            var bytes = System.IO.File.ReadAllBytes(full);
            Types.TryGetValue(Path.GetExtension(name).ToLowerInvariant(), out var type);
            Header(s, 200, type ?? "application/octet-stream", bytes.Length);
            s.Write(bytes, 0, bytes.Length);
        }

        private static void Voice(Stream s, string path)
        {
            byte[] wav = null;
            if (long.TryParse(path.Substring(7).Replace(".wav", ""), out long id)) lock (voiceLock) voices.TryGetValue(id, out wav);
            if (wav == null) { Simple(s, 404, "text/plain", "no such line"); return; }
            Header(s, 200, "audio/wav", wav.Length);
            s.Write(wav, 0, wav.Length);
        }

        private static void Avatar(Stream s)
        {
            if (string.IsNullOrEmpty(AvatarPath) || !System.IO.File.Exists(AvatarPath)) { Simple(s, 404, "text/plain", "no avatar set"); return; }
            var bytes = System.IO.File.ReadAllBytes(AvatarPath);
            Header(s, 200, "model/gltf-binary", bytes.Length);
            s.Write(bytes, 0, bytes.Length);
        }

        private static void SingleFrame(Stream s)
        {
            byte[] jpg;
            lock (frameLock)
            {
                lastFrameRequest = DateTime.UtcNow;
                if (frame == null) Monitor.Wait(frameLock, 2000);
                jpg = frame;
            }
            if (jpg == null) { Simple(s, 503, "text/plain", "no frame yet"); return; }
            Header(s, 200, "image/jpeg", jpg.Length);
            s.Write(jpg, 0, jpg.Length);
        }

        private static void Mjpeg(Stream s)
        {
            const string boundary = "sdvframe";
            Header(s, 200, "multipart/x-mixed-replace; boundary=" + boundary);
            lock (frameLock) videoClients++;
            try
            {
                long seen = -1;
                while (running)
                {
                    byte[] jpg;
                    lock (frameLock)
                    {
                        while (frameSeq == seen && running) Monitor.Wait(frameLock, 1000);
                        seen = frameSeq;
                        jpg = frame;
                    }
                    if (jpg == null) continue;
                    var head = Encoding.ASCII.GetBytes($"--{boundary}\r\nContent-Type: image/jpeg\r\nContent-Length: {jpg.Length}\r\n\r\n");
                    s.Write(head, 0, head.Length);
                    s.Write(jpg, 0, jpg.Length);
                    s.Write(new byte[] { 13, 10 }, 0, 2);
                    s.Flush();
                }
            }
            finally { lock (frameLock) videoClients--; }
        }

        private static void Events(Stream s)
        {
            Header(s, 200, "text/event-stream");
            long sentFeed, sentStatus = -1;
            var backlog = new List<string>();
            lock (feedLock)
            {
                foreach (var f in feed) backlog.Add(f.json);
                sentFeed = feedSeq;
            }
            foreach (var j in backlog) Send(s, "feed", j);
            while (running)
            {
                var items = new List<string>();
                string st = null;
                lock (feedLock)
                {
                    if (feedSeq == sentFeed && statusSeq == sentStatus) Monitor.Wait(feedLock, 15000);
                    foreach (var f in feed) if (f.seq > sentFeed) items.Add(f.json);
                    sentFeed = feedSeq;
                    if (statusSeq != sentStatus && status != null) { st = status; sentStatus = statusSeq; }
                }
                foreach (var j in items) Send(s, "feed", j);
                if (st != null) Send(s, "status", st);
                if (items.Count == 0 && st == null) Write(s, ": keepalive\n\n");
            }
        }

        private static void Send(Stream s, string evt, string json) => Write(s, $"event: {evt}\ndata: {json}\n\n");

        private static void Write(Stream s, string text)
        {
            var b = Encoding.UTF8.GetBytes(text);
            s.Write(b, 0, b.Length);
            s.Flush();
        }
    }
}
