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

namespace ClaubePeak
{
    // Newline-delimited JSON over localhost TCP.
    //   request:  {"id": 1, "cmd": "state", ...args}
    //   reply:    {"id": 1, "ok": true, "data": ...} / {"id": 1, "ok": false, "error": "..."}
    //   event:    {"event": "chat", ...}
    public class Bridge
    {
        private readonly int port;
        private TcpListener listener;
        private volatile bool running;
        private readonly ConcurrentQueue<Req> inbox = new ConcurrentQueue<Req>();
        private readonly List<Client> clients = new List<Client>();

        public Bridge(int port) { this.port = port; }

        public void Start()
        {
            running = true;
            listener = new TcpListener(IPAddress.Loopback, port);
            listener.Start();
            new Thread(AcceptLoop) { IsBackground = true, Name = "ClaubeBridgeAccept" }.Start();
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
                    Plugin.Log.LogError($"command {r.Cmd} failed: {e}");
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
                var c = new Client(tcp);
                lock (clients) clients.Add(c);
                Plugin.Log.LogInfo("AI bridge: client connected");
                new Thread(() => ReadLoop(c)) { IsBackground = true, Name = "ClaubeBridgeClient" }.Start();
            }
        }

        private void ReadLoop(Client c)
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
                Plugin.Log.LogInfo("AI bridge: client disconnected");
            }
        }
    }

    public class Client
    {
        private readonly TcpClient tcp;
        private readonly StreamWriter writer;
        private readonly object writeLock = new object();
        public NetworkStream Stream { get; }

        public Client(TcpClient tcp)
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
        public Client From;
        public bool Done { get; private set; }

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
