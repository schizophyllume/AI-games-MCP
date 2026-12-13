using System;
using System.Collections.Concurrent;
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
    // Newline-delimited JSON over localhost TCP (same protocol as the PEAK harness).
    //   request:  {"id": 1, "cmd": "state", ...args}
    //   reply:    {"id": 1, "ok": true, "data": ...} / {"id": 1, "ok": false, "error": "..."}
    //   event:    {"event": "chat", ...}
    public class Bridge
    {
        private readonly int port;
        private TcpListener listener;
        private volatile bool running;
        private readonly ConcurrentQueue<Req> inbox = new ConcurrentQueue<Req>();
        private readonly List<BridgeClient> clients = new List<BridgeClient>();

        public Bridge(int port) { this.port = port; }

        public void Start()
        {
            running = true;
            listener = new TcpListener(IPAddress.Loopback, port);
            listener.Start();
            new Thread(AcceptLoop) { IsBackground = true, Name = "SdvHarnessAccept" }.Start();
        }

        public void Stop()
        {
            running = false;
            try { listener?.Stop(); } catch { }
            lock (clients) foreach (var c in clients) c.Close();
        }

        public void Pump(Action<Req> handler)
        {
            while (inbox.TryDequeue(out var r))
            {
                try { handler(r); }
                catch (Exception e)
                {
                    ModEntry.Log($"command {r.Cmd} failed: {e}", StardewModdingAPI.LogLevel.Error);
                    r.Fail(e.GetType().Name + ": " + e.Message);
                }
            }
        }

        public void Broadcast(JObject evt)
        {
            var line = evt.ToString(Formatting.None);
            lock (clients) foreach (var c in clients) c.Send(line);
        }

        private void AcceptLoop()
        {
            while (running)
            {
                TcpClient tcp;
                try { tcp = listener.AcceptTcpClient(); }
                catch { if (!running) return; continue; }
                var c = new BridgeClient(tcp);
                lock (clients) clients.Add(c);
                ModEntry.Log("AI bridge: client connected");
                new Thread(() => ReadLoop(c)) { IsBackground = true, Name = "SdvHarnessClient" }.Start();
            }
        }

        private void ReadLoop(BridgeClient c)
        {
            try
            {
                var reader = new StreamReader(c.Stream, new UTF8Encoding(false));
                string line;
                while (running && (line = reader.ReadLine()) != null)
                {
                    if (line.Trim().Length == 0) continue;
                    JObject o;
                    try { o = JObject.Parse(line); }
                    catch (Exception e) { c.Send(new JObject { ["ok"] = false, ["error"] = "bad json: " + e.Message }.ToString(Formatting.None)); continue; }
                    inbox.Enqueue(new Req { Id = o["id"], Cmd = (string)o["cmd"] ?? "", Args = o, From = c });
                }
            }
            catch (IOException) { }
            catch (ObjectDisposedException) { }
            finally
            {
                lock (clients) clients.Remove(c);
                c.Close();
                ModEntry.Log("AI bridge: client disconnected");
            }
        }
    }

    public class BridgeClient
    {
        private readonly TcpClient tcp;
        private readonly StreamWriter writer;
        private readonly object writeLock = new object();
        public NetworkStream Stream { get; }

        public BridgeClient(TcpClient tcp)
        {
            this.tcp = tcp;
            tcp.NoDelay = true;
            Stream = tcp.GetStream();
            writer = new StreamWriter(Stream, new UTF8Encoding(false)) { NewLine = "\n" };
        }

        public void Send(string line)
        {
            lock (writeLock)
            {
                try { writer.WriteLine(line); writer.Flush(); }
                catch { }
            }
        }

        public void Close()
        {
            try { tcp.Close(); } catch { }
        }
    }

    public class Req
    {
        public JToken Id;
        public string Cmd;
        public JObject Args;
        public BridgeClient From;
        public bool Done { get; private set; }

        public string Str(string key) => (string)Args[key];
        public int? Int(string key) => Args[key] == null || Args[key].Type == JTokenType.Null ? (int?)null : (int)Args[key];
        public double? Num(string key) => Args[key] == null || Args[key].Type == JTokenType.Null ? (double?)null : (double)Args[key];
        public bool? Bool(string key) => Args[key] == null || Args[key].Type == JTokenType.Null ? (bool?)null : (bool)Args[key];

        public void Reply(JToken data)
        {
            if (Done) return;
            Done = true;
            From.Send(new JObject { ["id"] = Id, ["ok"] = true, ["data"] = data }.ToString(Formatting.None));
        }

        public void Fail(string error)
        {
            if (Done) return;
            Done = true;
            From.Send(new JObject { ["id"] = Id, ["ok"] = false, ["error"] = error }.ToString(Formatting.None));
        }
    }
}
