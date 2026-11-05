using System;
using BepInEx;
using BepInEx.Configuration;
using BepInEx.Logging;
using HarmonyLib;
using Newtonsoft.Json.Linq;
using UnityEngine;
using UnityEngine.InputSystem;

namespace ClaubePeak
{
    [BepInPlugin("marigold.peak", "Marigold PEAK", "0.4.7")]
    public class Plugin : BaseUnityPlugin
    {
        internal static ManualLogSource Log;
        internal static Bridge Bridge;
        internal static Chat Chat;
        internal static AiControl Ai;
        internal static Runner Runner;

        private ConfigEntry<Key> toggleKey;

        private void Awake()
        {
            Log = Logger;
            var port = Config.Bind("Bridge", "Port", 51777, "Localhost TCP port the AI (MCP server) connects to");
            var aiName = Config.Bind("Chat", "AiName", "Marigold", "The AI's name in game and on stream: chat lines, name tag, overlay (stream persona)");
            toggleKey = Config.Bind("Control", "ToggleKey", Key.F8, "Hand your character to the AI / take it back");
            var overlayPort = Config.Bind("Stream", "OverlayPort", 51778, "Localhost HTTP port for the stream overlay (OBS browser source: http://127.0.0.1:<port>/)");
            var streamW = Config.Bind("Stream", "Width", 1280, "Stream camera width");
            var streamH = Config.Bind("Stream", "Height", 720, "Stream camera height");
            var streamFps = Config.Bind("Stream", "Fps", 24, "Stream camera frames per second (it only renders while the overlay is open)");
            var streamQuality = Config.Bind("Stream", "JpegQuality", 80, "JPEG quality 1-100");
            var camDistance = Config.Bind("Stream", "CameraDistance", 4.5f, "How far behind the scout the stream camera sits");
            var linesInGame = Config.Bind("Stream", "ShowPathInGame", false, "Also draw the planned path and trail in your own view, not just on the stream");
            // -1 = pick by name (orange skin, round glasses, almond eyes, cat mouth, something flowery). Indices come from the "cosmetics" command.
            ClaubeNpc.SkinOverride = Config.Bind("Look", "Skin", -1, "Skin index, -1 = closest to orange").Value;
            ClaubeNpc.AccessoryOverride = Config.Bind("Look", "Accessory", -1, "Accessory index, -1 = round glasses").Value;
            ClaubeNpc.EyesOverride = Config.Bind("Look", "Eyes", -1, "Eyes index, -1 = almond").Value;
            ClaubeNpc.MouthOverride = Config.Bind("Look", "Mouth", -1, "Mouth index, -1 = cat").Value;
            ClaubeNpc.HatOverride = Config.Bind("Look", "Hat", -1, "Hat index, -1 = something flowery").Value;
            ClaubeNpc.OutfitOverride = Config.Bind("Look", "Outfit", -1, "Outfit index, -1 = the AI's pick").Value;

            Chat = new Chat(aiName.Value);
            ClaubeNpc.Name = aiName.Value;
            Ai = new AiControl();
            Bridge = new Bridge(port.Value);
            Bridge.Start();
            new Harmony("marigold.peak").PatchAll();

            // Some games tear down the BepInEx manager object on scene load; run on our own object instead.
            var go = new GameObject("MarigoldPeak");
            DontDestroyOnLoad(go);
            go.hideFlags = HideFlags.HideAndDontSave;
            Runner = go.AddComponent<Runner>();
            Runner.toggleKey = toggleKey;

            var view = go.AddComponent<StreamView>();
            view.width = streamW.Value;
            view.height = streamH.Value;
            view.fps = Mathf.Clamp(streamFps.Value, 1, 60);
            view.quality = Mathf.Clamp(streamQuality.Value, 1, 100);
            view.distance = camDistance.Value;
            view.linesInGame = linesInGame.Value;
            var overlayDir = System.IO.Path.Combine(System.IO.Path.GetDirectoryName(Info.Location), "overlay");
            try { Overlay.Start(overlayPort.Value, overlayDir); }
            catch (Exception e) { Log.LogError($"overlay server failed to start on {overlayPort.Value}: {e.Message}"); }

            Log.LogInfo($"AI bridge listening on 127.0.0.1:{port.Value}, stream overlay on http://127.0.0.1:{overlayPort.Value}/");
        }

        private void OnDestroy()
        {
            // Runner keeps going; the bridge is stopped when the game quits.
        }
    }

    public class Runner : MonoBehaviour
    {
        internal ConfigEntry<Key> toggleKey;
        private float nextStatus;

        private void Update()
        {
            var kb = Keyboard.current;
            if (kb != null && !Plugin.Chat.IsOpen && kb[toggleKey.Value].wasPressedThisFrame)
            {
                if (ClaubeNpc.IsMine) Plugin.Chat.Notice(ClaubeNpc.Name + " has their own scout now, yours stays yours");
                else Plugin.Ai.SetEnabled(!Plugin.Ai.Enabled);
            }

            Plugin.Chat.Update();
            Plugin.Ai.Update();
            ClaubeNpc.Update();
            Plugin.Bridge.Pump(Commands.Handle);

            if (Time.unscaledTime > nextStatus)
            {
                nextStatus = Time.unscaledTime + 0.5f;
                try { Overlay.SetStatus(StateReader.OverlayStatus()); }
                catch (Exception e) { Plugin.Log.LogDebug("overlay status: " + e.Message); }
            }
        }

        private void OnGUI()
        {
            // Chat first: its text field must be the first IMGUI control, or anything appearing
            // before it (name tag, speech bubble) shifts its control id and steals keyboard focus.
            Plugin.Chat.OnGUI();
            ClaubeNpc.OnGUI();
            Plugin.Ai.OnGUI();
        }

        private void OnApplicationQuit()
        {
            Plugin.Bridge.Stop();
            Overlay.Stop();
        }
    }

    [HarmonyPatch(typeof(CharacterInput), nameof(CharacterInput.Sample))]
    internal static class SamplePatch
    {
        private static void Postfix(CharacterInput __instance)
        {
            if (Plugin.Chat.IsOpen)
            {
                __instance.ResetInput();
                __instance.pauseWasPressed = false;
                return;
            }
            Plugin.Ai.Apply(__instance);
        }
    }

    internal static class Commands
    {
        public static void Handle(Req r)
        {
            var a = r.Args;
            switch (r.Cmd)
            {
                case "ping": r.Reply("pong"); break;
                case "state": r.Reply(StateReader.State()); break;
                case "scan": r.Reply(StateReader.Scan()); break;
                case "items": r.Reply(Knowledge.Items()); break;
                case "screenshot":
                    // My own scout sees through its own eyes; otherwise it's the game screen.
                    if (ClaubeNpc.IsMine) StreamView.Instance.RequestEyes(r, (int?)a["width"] ?? 768);
                    else Plugin.Runner.StartCoroutine(StateReader.Screenshot(r, (int?)a["width"] ?? 768));
                    break;
                case "say":
                    Plugin.Chat.SendAi((string)a["text"] ?? "");
                    r.Reply(true);
                    break;
                case "feed":
                {
                    // Lines from outside the game for the stream sidebar (e.g. my Twitch replies).
                    var kind = (string)a["kind"] ?? "action";
                    if (kind != "twitch" && kind != "action") { r.Fail("feed kind must be twitch or action"); break; }
                    var text = ((string)a["text"] ?? "").Trim();
                    if (text.Length > 500) text = text.Substring(0, 500);
                    if (text.Length > 0) Overlay.Post(kind, text, (string)a["from"]);
                    r.Reply(true);
                    break;
                }
                case "think":
                {
                    var text = ((string)a["text"] ?? "").Trim();
                    if (text.Length > 500) text = text.Substring(0, 500);
                    if (text.Length > 0) Overlay.Post("thought", text);
                    r.Reply(true);
                    break;
                }
                case "spawn": r.Reply(new JObject { ["result"] = ClaubeNpc.Spawn() }); break;
                case "despawn": r.Reply(new JObject { ["result"] = ClaubeNpc.Despawn() }); break;
                case "cosmetics": r.Reply(ClaubeNpc.Cosmetics()); break;
                case "control":
                    Plugin.Ai.SetEnabled((bool?)a["on"] ?? true);
                    r.Reply(new JObject { ["ai_control"] = Plugin.Ai.Enabled });
                    break;
                default:
                    if (Plugin.Ai.Body == null)
                    {
                        r.Fail(Character.localCharacter == null ? "no character (not in a run?)" : "no scout to drive: spawn my own (spawn) or have the host hand theirs over (F8 / control)");
                        break;
                    }
                    Plugin.Ai.Command(r);
                    break;
            }
        }

        public static float[] Vec(JToken t) => t?.ToObject<float[]>();
    }
}
