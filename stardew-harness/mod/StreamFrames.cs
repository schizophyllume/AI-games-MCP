using System;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Threading;
using Microsoft.Xna.Framework;
using StardewValley;

namespace SdvHarness
{
    /// <summary>
    /// The game screen for the stream overlay: grabbed from the back buffer after each drawn frame (only while
    /// someone watches, at most Fps a second) and JPEG-encoded on a worker thread with MonoGame's own encoder.
    /// </summary>
    public static class StreamFrames
    {
        public static int Fps = 20, Width = 1280, Quality = 80;
        static double lastGrab;
        static Color[] px;
        static readonly object encodeLock = new object();
        static byte[] pending;
        static int pendingW, pendingH;
        static Thread encoder;
        static object writer;
        static MethodInfo writeJpg;
        static object rgb;

        public static void Start()
        {
            var t = typeof(Microsoft.Xna.Framework.Game).Assembly.GetType("StbImageWriteSharp.ImageWriter");
            var comp = typeof(Microsoft.Xna.Framework.Game).Assembly.GetType("StbImageWriteSharp.ColorComponents");
            if (t == null || comp == null) { ModEntry.Log("stream: no JPEG encoder found; the overlay will have no video", StardewModdingAPI.LogLevel.Warn); return; }
            writer = Activator.CreateInstance(t, true);
            rgb = Enum.ToObject(comp, 3);
            writeJpg = t.GetMethods(BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic)
                .First(m => m.Name == "WriteJpg" && m.GetParameters()[0].ParameterType == typeof(byte[]));
            encoder = new Thread(EncodeLoop) { IsBackground = true, Name = "SdvStreamEncode" };
            encoder.Start();
        }

        /// <summary>Called after the frame is drawn (SMAPI's Rendered event).</summary>
        public static void OnRendered()
        {
            if (writer == null || !Overlay.WantsFrames) return;
            double now = Game1.currentGameTime?.TotalGameTime.TotalSeconds ?? 0;
            if (now - lastGrab < 1.0 / Fps) return;
            lock (encodeLock) if (pending != null) return; // encoder still busy: skip this frame
            lastGrab = now;
            var gd = Game1.graphics.GraphicsDevice;
            int w = gd.PresentationParameters.BackBufferWidth, h = gd.PresentationParameters.BackBufferHeight;
            if (px == null || px.Length != w * h) px = new Color[w * h];
            gd.GetBackBufferData(px);
            int ow = Math.Min(Width, w), oh = h * ow / w;
            var bytes = new byte[ow * oh * 3];
            for (int y = 0; y < oh; y++)
            {
                int row = (y * h / oh) * w; // read after the final composite, the rows come top-down
                int o = y * ow * 3;
                for (int x = 0; x < ow; x++)
                {
                    var c = px[row + x * w / ow];
                    bytes[o++] = c.R; bytes[o++] = c.G; bytes[o++] = c.B;
                }
            }
            lock (encodeLock) { pending = bytes; pendingW = ow; pendingH = oh; Monitor.Pulse(encodeLock); }
        }

        static void EncodeLoop()
        {
            while (true)
            {
                byte[] data; int w, h;
                lock (encodeLock)
                {
                    while (pending == null) Monitor.Wait(encodeLock);
                    data = pending; w = pendingW; h = pendingH;
                }
                try
                {
                    using var ms = new MemoryStream();
                    writeJpg.Invoke(writer, new object[] { data, w, h, rgb, ms, Quality });
                    Overlay.PublishFrame(ms.ToArray());
                }
                catch (Exception e) { ModEntry.Log("stream encode: " + e.Message, StardewModdingAPI.LogLevel.Warn); }
                lock (encodeLock) pending = null;
            }
        }
    }
}
