using System;
using System.Collections;
using System.Collections.Generic;
using System.Threading;
using Unity.Collections;
using UnityEngine;
using UnityEngine.Experimental.Rendering;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;

namespace ClaubePeak
{
    // A third-person camera that follows Claube's scout for the stream overlay, plus the planned
    // path and the trail walked so far drawn as lines. It only renders while someone is watching
    // (Overlay.WantsFrames); frames are read back from the GPU asynchronously and JPEG-encoded off
    // the main thread.
    public class StreamView : MonoBehaviour
    {
        public static StreamView Instance;

        internal int width = 1280, height = 720, fps = 24, quality = 80;
        internal float distance = 4.5f, heightAbove = 1.6f;
        internal bool linesInGame;

        private Camera cam;
        private RenderTexture rt;
        private float nextFrame;
        private bool renderedThisFrame, readbackBusy;

        private Vector3 camPos, behind;
        private bool camPlaced;

        private LineRenderer pathLine, trailLine;
        private readonly List<Vector3> trail = new List<Vector3>();
        private Character trailOwner;
        private const int TrailMax = 400;

        // Encoder thread: one frame in flight at a time keeps memory and latency flat.
        private readonly object encodeLock = new object();
        private byte[] pending;
        private int pendingW, pendingH;
        private Thread encoder;

        private void Awake()
        {
            Instance = this;
            pathLine = MakeLine("ClaubePath", new Color(1f, 0.55f, 0.1f, 0.95f), 0.14f);
            trailLine = MakeLine("ClaubeTrail", new Color(1f, 0.85f, 0.55f, 0.6f), 0.07f);
            RenderPipelineManager.beginCameraRendering += OnBeginCamera;
            encoder = new Thread(EncodeLoop) { IsBackground = true, Name = "ClaubeStreamEncode" };
            encoder.Start();
            StartCoroutine(EndOfFrameLoop());
        }

        private void OnDestroy()
        {
            RenderPipelineManager.beginCameraRendering -= OnBeginCamera;
        }

        public static void SetPath(List<Vector3> points)
        {
            var line = Instance?.pathLine;
            if (line == null) return;
            if (points == null || points.Count < 2) { line.positionCount = 0; return; }
            line.positionCount = points.Count;
            for (int i = 0; i < points.Count; i++) line.SetPosition(i, points[i] + Vector3.up * 0.2f);
        }

        // The part of the path still ahead: from my feet through the remaining waypoints.
        public static void SetPathAhead(Vector3 feet, List<Vector3> points, int next)
        {
            var line = Instance?.pathLine;
            if (line == null) return;
            int n = points.Count - next;
            if (n < 1) { line.positionCount = 0; return; }
            line.positionCount = n + 1;
            line.SetPosition(0, feet + Vector3.up * 0.2f);
            for (int i = 0; i < n; i++) line.SetPosition(i + 1, points[next + i] + Vector3.up * 0.2f);
        }

        private static LineRenderer MakeLine(string name, Color color, float width)
        {
            var go = new GameObject(name);
            DontDestroyOnLoad(go);
            var lr = go.AddComponent<LineRenderer>();
            lr.useWorldSpace = true;
            lr.positionCount = 0;
            lr.widthMultiplier = width;
            lr.numCornerVertices = 3;
            lr.numCapVertices = 3;
            lr.shadowCastingMode = ShadowCastingMode.Off;
            lr.receiveShadows = false;
            lr.startColor = lr.endColor = color;
            // Unlit shaders that are always in a URP build, best first; all of them use vertex color or _BaseColor/_Color.
            foreach (var s in new[] { "Universal Render Pipeline/Particles/Unlit", "UI/Default", "Sprites/Default", "Hidden/Internal-Colored" })
            {
                var shader = Shader.Find(s);
                if (shader == null) continue;
                var m = new Material(shader) { color = color };
                if (m.HasProperty("_BaseColor")) m.SetColor("_BaseColor", color);
                lr.material = m;
                Plugin.Log.LogInfo($"stream lines use shader {s}");
                break;
            }
            return lr;
        }

        // Lines show only on the stream camera unless configured to show in game too.
        private void OnBeginCamera(ScriptableRenderContext ctx, Camera c)
        {
            bool show = linesInGame || (cam != null && c == cam);
            pathLine.enabled = show;
            trailLine.enabled = show;
        }

        private void LateUpdate()
        {
            var ch = StateReader.Me();
            UpdateTrail(ch);

            // A screenshot from my own scout's eyes borrows the camera for one frame.
            if (eyesReq != null && ch != null && MainCamera.instance != null)
            {
                EnsureCamera();
                var look = ch.data.lookDirection.sqrMagnitude > 0.01f ? ch.data.lookDirection.normalized : ch.transform.forward;
                cam.transform.position = ch.Head + look * 0.3f + Vector3.up * 0.1f;
                cam.transform.rotation = Quaternion.LookRotation(look, Vector3.up);
                cam.enabled = true;
                eyesThisFrame = true;
                renderedThisFrame = false;
                camPlaced = false;
                return;
            }

            bool want = ch != null && Overlay.WantsFrames && MainCamera.instance != null;
            if (!want)
            {
                if (cam != null) cam.enabled = false;
                camPlaced = false;
                return;
            }
            EnsureCamera();
            Follow(ch);

            float now = Time.unscaledTime;
            renderedThisFrame = now >= nextFrame && !readbackBusy;
            cam.enabled = renderedThisFrame;
            if (renderedThisFrame) nextFrame = Mathf.Max(nextFrame + 1f / fps, now);
        }

        private void UpdateTrail(Character ch)
        {
            if (ch != trailOwner) { trail.Clear(); trailOwner = ch; trailLine.positionCount = 0; }
            if (ch == null || ch.data.dead) return;
            var p = ch.Center + Vector3.down * 0.7f;
            if (trail.Count > 0 && (trail[trail.Count - 1] - p).sqrMagnitude < 0.6f * 0.6f) return;
            trail.Add(p);
            if (trail.Count > TrailMax) trail.RemoveAt(0);
            trailLine.positionCount = trail.Count;
            trailLine.SetPositions(trail.ToArray());
        }

        private void EnsureCamera()
        {
            if (cam != null) return;
            var go = new GameObject("ClaubeStreamCam");
            DontDestroyOnLoad(go);
            cam = go.AddComponent<Camera>();
            var main = MainCamera.instance.cam;
            cam.CopyFrom(main);
            cam.fieldOfView = 65f;
            rt = new RenderTexture(width, height, 24, RenderTextureFormat.ARGB32, RenderTextureReadWrite.sRGB) { name = "ClaubeStreamRT" };
            rt.Create();
            cam.targetTexture = rt;
            cam.depth = main.depth - 1;
            var data = cam.GetUniversalAdditionalCameraData();
            var mainData = main.GetUniversalAdditionalCameraData();
            data.renderType = CameraRenderType.Base;
            data.renderPostProcessing = mainData.renderPostProcessing;
            data.antialiasing = AntialiasingMode.FastApproximateAntialiasing;
            data.volumeLayerMask = mainData.volumeLayerMask;
            data.requiresDepthTexture = mainData.requiresDepthTexture;
            cam.enabled = false;
            Plugin.Log.LogInfo($"stream camera on: {width}x{height} @ {fps} fps");
        }

        private void Follow(Character ch)
        {
            float dt = Time.unscaledDeltaTime;
            // Behind the scout; when climbing, out from the wall so we see them on it.
            Vector3 want = ch.data.isClimbing ? ch.data.climbNormal : -ch.data.lookDirection_Flat;
            want.y = 0f;
            if (want.sqrMagnitude < 1e-4f) want = behind.sqrMagnitude > 0 ? behind : Vector3.back;
            want.Normalize();
            behind = camPlaced ? Vector3.Slerp(behind, want, 1f - Mathf.Exp(-2.5f * dt)).normalized : want;

            var pivot = ch.Center + Vector3.up * 0.6f;
            var desired = pivot + behind * distance + Vector3.up * heightAbove;
            // Pull in rather than clip through rocks and walls.
            var dir = desired - pivot;
            if (Physics.SphereCast(pivot, 0.3f, dir.normalized, out var hit, dir.magnitude, HelperFunctions.AllPhysicalExceptCharacter, QueryTriggerInteraction.Ignore))
                desired = pivot + dir.normalized * Mathf.Max(0.8f, hit.distance - 0.1f);
            camPos = camPlaced ? Vector3.Lerp(camPos, desired, 1f - Mathf.Exp(-8f * dt)) : desired;
            camPlaced = true;
            cam.transform.position = camPos;
            cam.transform.rotation = Quaternion.LookRotation(pivot - camPos, Vector3.up);
        }

        private IEnumerator EndOfFrameLoop()
        {
            var wait = new WaitForEndOfFrame();
            while (true)
            {
                yield return wait;
                if (eyesThisFrame)
                {
                    eyesThisFrame = false;
                    var r = eyesReq;
                    eyesReq = null;
                    cam.enabled = false;
                    try { r.Reply(EncodeRt(eyesWidth)); }
                    catch (Exception e) { r.Fail("eyes screenshot failed: " + e.Message); }
                    continue;
                }
                if (!renderedThisFrame || cam == null || rt == null) continue;
                renderedThisFrame = false;
                readbackBusy = true;
                AsyncGPUReadback.Request(rt, 0, TextureFormat.RGBA32, OnReadback);
            }
        }

        private Req eyesReq;
        private int eyesWidth;
        private bool eyesThisFrame;

        public void RequestEyes(Req r, int width)
        {
            if (eyesReq != null) { r.Fail("a screenshot is already being taken"); return; }
            eyesWidth = width;
            eyesReq = r;
        }

        private Newtonsoft.Json.Linq.JObject EncodeRt(int width)
        {
            width = Mathf.Clamp(width, 160, rt.width);
            int height = Mathf.RoundToInt(width * (float)rt.height / rt.width);
            var small = RenderTexture.GetTemporary(width, height, 0);
            var tex = new Texture2D(width, height, TextureFormat.RGB24, false);
            var prev = RenderTexture.active;
            try
            {
                Graphics.Blit(rt, small);
                RenderTexture.active = small;
                tex.ReadPixels(new Rect(0, 0, width, height), 0, 0);
                tex.Apply();
                return new Newtonsoft.Json.Linq.JObject { ["jpeg_b64"] = Convert.ToBase64String(tex.EncodeToJPG(75)), ["width"] = width, ["height"] = height, ["eyes"] = "own scout" };
            }
            finally
            {
                RenderTexture.active = prev;
                RenderTexture.ReleaseTemporary(small);
                Destroy(tex);
            }
        }

        private void OnReadback(AsyncGPUReadbackRequest req)
        {
            readbackBusy = false;
            if (req.hasError) return;
            NativeArray<byte> data = req.GetData<byte>();
            lock (encodeLock)
            {
                if (pending == null || pending.Length != data.Length) pending = new byte[data.Length];
                data.CopyTo(pending);
                pendingW = req.width;
                pendingH = req.height;
                Monitor.Pulse(encodeLock);
            }
        }

        private void EncodeLoop()
        {
            byte[] work = null;
            while (true)
            {
                int w, h;
                lock (encodeLock)
                {
                    while (pendingW == 0) Monitor.Wait(encodeLock);
                    if (work == null || work.Length != pending.Length) work = new byte[pending.Length];
                    Buffer.BlockCopy(pending, 0, work, 0, pending.Length);
                    w = pendingW; h = pendingH;
                    pendingW = 0;
                }
                try
                {
                    var jpg = ImageConversion.EncodeArrayToJPG(work, GraphicsFormat.R8G8B8A8_SRGB, (uint)w, (uint)h, 0, quality);
                    Overlay.PublishFrame(jpg);
                }
                catch (Exception e) { Plugin.Log.LogWarning("stream encode: " + e.Message); Thread.Sleep(1000); }
            }
        }
    }
}
