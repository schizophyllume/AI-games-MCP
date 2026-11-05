using System.Collections.Generic;
using ExitGames.Client.Photon;
using Newtonsoft.Json.Linq;
using Photon.Pun;
using Photon.Realtime;
using UnityEngine;
using UnityEngine.InputSystem;

namespace ClaubePeak
{
    // PEAK has voice only, so this adds a small text chat. Lines go to every player
    // running this mod (Photon event) and to the Claube bridge.
    public class Chat
    {
        private const byte EventCode = 177;
        private const int MaxLines = 8;
        private const float FadeAfter = 20f;

        private class Line { public string From, Text; public float Time; public bool Ai, System; }

        private readonly string aiName;
        private readonly List<Line> lines = new List<Line>();
        private readonly List<InputActionMap> pausedMaps = new List<InputActionMap>();
        private string draft = "";
        private float openedAt, closedAt = -1f;
        private bool hooked;
        private GUIStyle lineStyle, boxStyle, fieldStyle;

        public bool IsOpen { get; private set; }

        public Chat(string aiName) { this.aiName = aiName; }

        public void Update()
        {
            if (!hooked && PhotonNetwork.NetworkingClient != null)
            {
                PhotonNetwork.NetworkingClient.EventReceived += OnEvent;
                hooked = true;
            }
            var kb = Keyboard.current;
            if (kb == null) return;
            // The Enter that sends a line reaches the Input System a frame after IMGUI saw it;
            // without the grace period it would reopen the chat right after sending.
            if (!IsOpen && Character.localCharacter != null && Time.unscaledTime - closedAt > 0.3f &&
                (kb.enterKey.wasPressedThisFrame || kb.numpadEnterKey.wasPressedThisFrame))
                Open();
        }

        private void Open()
        {
            IsOpen = true;
            draft = "";
            openedAt = Time.unscaledTime;
            // Pause the game's action maps so typing doesn't jump, swap items, emote...
            pausedMaps.Clear();
            var asset = CharacterInput.action_move?.actionMap?.asset;
            if (asset != null)
                foreach (var map in asset.actionMaps)
                    if (map.enabled) { map.Disable(); pausedMaps.Add(map); }
        }

        private void Close()
        {
            IsOpen = false;
            closedAt = Time.unscaledTime;
            foreach (var map in pausedMaps) map.Enable();
            pausedMaps.Clear();
        }

        public static string LocalName()
        {
            var ch = Character.localCharacter;
            if (ch != null && Usable(ch.characterName)) return ch.characterName;
            if (Usable(PhotonNetwork.NickName)) return PhotonNetwork.NickName;
            try { return Steamworks.SteamFriends.GetPersonaName(); } catch { return "Scout"; }
        }

        private static bool Usable(string name) => !string.IsNullOrEmpty(name);

        public void SendLocal(string text) => Send(LocalName(), text, false);
        public void SendAi(string text) => Send(aiName, text, true);

        public void Notice(string text) => Add(new Line { From = "", Text = text, System = true });

        private void Send(string from, string text, bool ai)
        {
            text = text.Trim();
            if (text.Length == 0) return;
            if (text.Length > 300) text = text.Substring(0, 300);
            Add(new Line { From = from, Text = text, Ai = ai });
            Overlay.Post(ai ? "say" : "chat", text, from);
            if (ai) ClaubeNpc.ShowLine(text);
            if (PhotonNetwork.InRoom)
                PhotonNetwork.RaiseEvent(EventCode, new object[] { from, text, ai },
                    new RaiseEventOptions { Receivers = ReceiverGroup.Others }, SendOptions.SendReliable);
            // The AI's own lines are already known to it; only forward what humans say.
            if (!ai) Forward(from, text, false, true);
        }

        private void OnEvent(EventData e)
        {
            if (e.Code != EventCode || !(e.CustomData is object[] d) || d.Length < 3) return;
            var text = (d[1] as string ?? "").Trim();
            if (text.Length == 0) return;
            if (text.Length > 300) text = text.Substring(0, 300);
            var from = (d[0] as string ?? "?").Trim();
            if (from.Length > 24) from = from.Substring(0, 24);
            // Keep one chatty (or broken) client from flooding everyone: 6 lines per 8 s each.
            if (Flooding(e.Sender)) return;
            var line = new Line { From = from, Text = text, Ai = d[2] is bool b && b };
            Add(line);
            Overlay.Post(line.Ai ? "say" : "chat", line.Text, line.From);
            if (line.Ai) ClaubeNpc.ShowLine(line.Text);
            Forward(line.From, line.Text, line.Ai, false);
        }

        private readonly Dictionary<int, Queue<float>> recentBySender = new Dictionary<int, Queue<float>>();

        private bool Flooding(int sender)
        {
            if (!recentBySender.TryGetValue(sender, out var q)) recentBySender[sender] = q = new Queue<float>();
            float now = Time.unscaledTime;
            while (q.Count > 0 && now - q.Peek() > 8f) q.Dequeue();
            if (q.Count >= 6) return true;
            q.Enqueue(now);
            return false;
        }

        private static void Forward(string from, string text, bool ai, bool local)
        {
            Plugin.Bridge.Broadcast(new JObject
            {
                ["event"] = "chat",
                ["from"] = from,
                ["text"] = text,
                ["ai"] = ai,
                ["local"] = local,
                ["time"] = System.DateTime.Now.ToString("HH:mm:ss"),
            });
        }

        private void Add(Line line)
        {
            line.Time = Time.unscaledTime;
            lines.Add(line);
            if (lines.Count > 50) lines.RemoveAt(0);
        }

        public void OnGUI()
        {
            float ui = UiScale;
            if (IsOpen && DrawField(ui)) return;
            DrawLines(ui);
        }

        // Returns true when the chat just closed this event.
        private bool DrawField(float ui)
        {
            EnsureStyles(ui);
            float now = Time.unscaledTime;
            float width = Mathf.Min(560f * ui, Screen.width - 32f);
            float x = 16f * ui, bottom = Screen.height * 0.72f;
            var ev = Event.current;
            if (ev.type == EventType.KeyDown)
            {
                bool enter = ev.keyCode == KeyCode.Return || ev.keyCode == KeyCode.KeypadEnter;
                if (enter && now - openedAt > 0.15f)
                {
                    SendLocal(draft);
                    Close();
                    ev.Use();
                    return true;
                }
                if (ev.keyCode == KeyCode.Escape)
                {
                    Close();
                    ev.Use();
                    return true;
                }
            }

            GUI.SetNextControlName("claube_chat");
            draft = GUI.TextField(new Rect(x, bottom + 4f * ui, width, 30f * ui), draft, 300, fieldStyle);
            // IMGUI identifies controls by draw order: anything drawn before the field that comes
            // or goes (a new chat line, a name tag) shifts its id and steals focus. The field is
            // drawn first, and refocused every frame for good measure.
            GUI.FocusControl("claube_chat");
            return false;
        }

        private void EnsureStyles(float ui)
        {
            if (lineStyle == null || lineStyle.fontSize != Mathf.RoundToInt(17 * ui))
            {
                lineStyle = new GUIStyle(GUI.skin.label) { fontSize = Mathf.RoundToInt(17 * ui), richText = true, wordWrap = true };
                boxStyle = new GUIStyle(GUI.skin.box);
                fieldStyle = new GUIStyle(GUI.skin.textField) { fontSize = Mathf.RoundToInt(17 * ui) };
            }
        }

        private void DrawLines(float ui)
        {
            EnsureStyles(ui);
            float now = Time.unscaledTime;
            float width = Mathf.Min(560f * ui, Screen.width - 32f);
            float x = 16f * ui, bottom = Screen.height * 0.72f;

            var visible = new List<Line>();
            for (int i = lines.Count - 1; i >= 0 && visible.Count < MaxLines; i--)
                if (IsOpen || now - lines[i].Time < FadeAfter) visible.Insert(0, lines[i]);

            if (visible.Count > 0)
            {
                var texts = visible.ConvertAll(Format);
                var heights = texts.ConvertAll(t => lineStyle.CalcHeight(new GUIContent(t), width - 12f));
                float total = 0f;
                foreach (var h in heights) total += h;
                float y = bottom - total - 8f;
                var prevColor = GUI.color;
                GUI.color = new Color(0f, 0f, 0f, IsOpen ? 0.55f : 0.35f);
                GUI.Box(new Rect(x, y - 4f, width, total + 8f), GUIContent.none, boxStyle);
                GUI.color = prevColor;
                for (int i = 0; i < texts.Count; i++)
                {
                    GUI.Label(new Rect(x + 6f, y, width - 12f, heights[i]), texts[i], lineStyle);
                    y += heights[i];
                }
            }

        }

        // IMGUI sizes are in pixels; the layout was tuned at 1080p.
        public static float UiScale => Mathf.Max(1f, Screen.height / 1080f) * 1.25f;

        private static string Format(Line l)
        {
            string text = Escape(l.Text);
            if (l.System) return $"<color=#bbbbbb><i>{text}</i></color>";
            string color = l.Ai ? "#ff9a3c" : NameColor(l.From);
            return $"<b><color={color}>{Escape(l.From)}</color></b>: {text}";
        }

        // Each player gets their own colour (stable per name) so a busy lobby stays readable;
        // orange is kept for the AI.
        private static readonly string[] Palette = { "#9fd3ff", "#b6f09c", "#f7a8d8", "#d6b4ff", "#ffe27a", "#8fe8d8", "#ffb3a7", "#c8d6ff" };

        private static string NameColor(string name)
        {
            unchecked
            {
                int h = 17;
                foreach (char c in name ?? "") h = h * 31 + c;
                return Palette[(h & 0x7fffffff) % Palette.Length];
            }
        }

        // IMGUI rich text has no escaping; break tags with a zero-width space.
        private static string Escape(string s) => NoEmoji(s).Replace("<", "<​");

        // The game's IMGUI font has no emoji; drop surrogate pairs and variation selectors so
        // the font doesn't churn trying to render them.
        public static string NoEmoji(string s)
        {
            var sb = new System.Text.StringBuilder(s.Length);
            for (int i = 0; i < s.Length; i++)
            {
                char c = s[i];
                if (char.IsSurrogate(c) || c == '\uFE0F' || c == '\u200D') continue;
                sb.Append(c);
            }
            return sb.ToString().Replace("  ", " ").Trim();
        }
    }
}
