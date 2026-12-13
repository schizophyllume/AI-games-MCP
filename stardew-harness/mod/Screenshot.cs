using System;
using System.Collections.Generic;
using System.IO;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using Newtonsoft.Json.Linq;
using StardewValley;

namespace SdvHarness
{
    /// <summary>What the game window shows, grabbed from the back buffer after the frame is drawn.</summary>
    public static class Screenshot
    {
        static readonly List<Req> pending = new List<Req>();

        public static void Request(Req r) { pending.Add(r); }
        public static bool Pending => pending.Count > 0;

        public static void OnRendered()
        {
            if (pending.Count == 0) return;
            var reqs = pending.ToArray();
            pending.Clear();
            foreach (var r in reqs)
            {
                try { r.Reply(Capture(Math.Clamp(r.Int("width") ?? 960, 160, 1920))); }
                catch (Exception e) { r.Fail("screenshot failed: " + e.Message); }
            }
        }

        static JObject Capture(int width)
        {
            var gd = Game1.graphics.GraphicsDevice;
            int w = gd.PresentationParameters.BackBufferWidth, h = gd.PresentationParameters.BackBufferHeight;
            var px = new Color[w * h];
            gd.GetBackBufferData(px);
            int ow = Math.Min(width, w), oh = Math.Max(1, h * ow / w);
            var outPx = new Color[ow * oh];
            for (int y = 0; y < oh; y++)
            {
                int sy = y * h / oh; // read after the final composite, the rows come top-down
                for (int x = 0; x < ow; x++) { var c = px[sy * w + x * w / ow]; c.A = 255; outPx[y * ow + x] = c; }
            }
            using var tex = new Texture2D(gd, ow, oh);
            tex.SetData(outPx);
            using var ms = new MemoryStream();
            tex.SaveAsJpeg(ms, ow, oh);
            return new JObject { ["width"] = ow, ["height"] = oh, ["jpeg_b64"] = Convert.ToBase64String(ms.ToArray()) };
        }
    }
}
