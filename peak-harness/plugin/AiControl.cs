using System;
using System.Collections.Generic;
using System.Linq;
using Newtonsoft.Json.Linq;
using UnityEngine;
using Zorro.Core;

namespace ClaubePeak
{
    // Drives the local character by overwriting CharacterInput after the game samples it,
    // the same way the game's own BotToCharacterTranslator does.
    public class AiControl
    {
        public bool Enabled { get; private set; }

        // Who I drive: my own scout when it exists (host side), else the local scout once handed over (F8).
        public Character Body => ClaubeNpc.IsMine ? ClaubeNpc.Char : Enabled ? Character.localCharacter : null;

        // Held / timed input state.
        private Vector2 move;
        private float moveUntil;
        private bool sprint, crouch, grabHeld;
        private float primaryUntil, secondaryUntil, interactUntil, jumpUntil, dropUntil;
        private bool prevPrimary, prevSecondary, prevInteract, prevJump, prevDrop, prevSprint, prevCrouch;

        private Vector3? lookDir;
        private float reachUntil;
        private float lastBonk;
        internal static string LastBonkBy;
        internal static float LastBonkAt = -10f;
        private bool wasRagdolled;
        private Character bonkWatch;
        private float bonkWatchFrom;
        private float turnSpeed = 360f;

        private const float ClimbHeight = 2.5f;

        private Goal goal;
        private readonly List<Pending> pending = new List<Pending>();

        private class Pending { public float At; public Req R; public Func<JToken> Result; }

        private class Goal
        {
            public Req R;
            public Vector3 Target;
            public float Radius, Deadline, Started, MinStamina;
            public bool? Sprint;    // null = decide as we go
            public bool Sprinting;
            public Vector3 LastPos;
            public float NextProgressCheck, Stuck, NextGrabTry, ClimbGrabs;
            public bool Climb;
            public Vector3 Heading;

            // Chasing a player instead of a fixed point; Follow keeps going until stopped.
            public Character TargetChar;
            public bool Chasing, Follow;
            public float FollowDist;

            // Planned walking path (PathPlanner). Direct = walk/climb straight at the target,
            // used when no path makes progress (e.g. at the foot of a cliff) or path=false.
            public bool UsePath, Direct, WasClimbing;
            public PathPlanner.Plan Plan;
            public int Wp, Replans, StuckReplans;

            // Planned climb in progress: from the foot of the wall to the standable spot on top.
            public Vector3? ClimbLanding;
            public Vector3 ClimbBase;
            public float TopOutUntil, ClimbWaitSince = -1f, GrabTriesUntil;
            public bool Waiting;
            public float LungeAt = -10f;
            public string Phase = "walk";
            public PathPlanner.Wall LastWall;
            public float NextReplan;
            public Vector3 PlannedFor;
        }

        public JObject Autopilot()
        {
            if (goal == null) return null;
            var j = new JObject
            {
                ["mode"] = goal.Follow ? "follow" : "goto",
                ["target"] = new JArray(Math.Round(goal.Target.x, 1), Math.Round(goal.Target.y, 1), Math.Round(goal.Target.z, 1)),
                ["steering"] = goal.Direct || !goal.UsePath ? "direct" : "path",
            };
            if (goal.Chasing && goal.TargetChar != null) j["player"] = goal.TargetChar.characterName;
            if (goal.Plan != null && !goal.Direct) j["waypoints_left"] = Math.Max(0, goal.Plan.Points.Count - goal.Wp);
            j["phase"] = goal.Phase;
            if (goal.Plan != null) j["last_plan"] = new JObject { ["reaches_goal"] = goal.Plan.ReachesGoal, ["climbs"] = goal.Plan.Climbs, ["cells"] = goal.Plan.Cells, ["ms"] = Math.Round(goal.Plan.Ms, 1) };
            return j;
        }

        public void SetEnabled(bool on)
        {
            if (on == Enabled) return;
            Enabled = on;
            ClearInputs(keepGrab: false);
            FinishGoal("control_changed");
            Plugin.Chat.Notice(on ? ClaubeNpc.Name + " has the controls (F8 to take them back)" : "You have the controls back");
            Plugin.Bridge.Broadcast(new JObject { ["event"] = "control", ["ai_control"] = on });
        }

        private void ClearInputs(bool keepGrab)
        {
            move = Vector2.zero;
            moveUntil = primaryUntil = secondaryUntil = interactUntil = jumpUntil = dropUntil = 0f;
            sprint = crouch = false;
            if (!keepGrab) grabHeld = false;
            lookDir = null;
        }

        public void Apply(CharacterInput input)
        {
            var ch = Body;
            if (ch == null || ch.input != input) return;
            float now = Time.time;

            input.movementInput = Vector2.ClampMagnitude(now < moveUntil ? move : Vector2.zero, 1f);
            input.lookInput = Vector2.zero;

            Press(ref input.sprintIsPressed, ref input.sprintWasPressed, ref prevSprint, sprint);
            if (now < reachUntil) ch.data.sincePressReach = 0f;
            Press(ref input.crouchIsPressed, ref input.crouchWasPressed, ref prevCrouch, crouch);

            bool primary = grabHeld || now < primaryUntil;
            input.usePrimaryIsPressed = primary;
            input.usePrimaryWasPressed = primary && !prevPrimary;
            input.usePrimaryWasReleased = !primary && prevPrimary;
            prevPrimary = primary;

            bool secondary = now < secondaryUntil;
            input.useSecondaryIsPressed = secondary;
            input.useSecondaryWasPressed = secondary && !prevSecondary;
            input.useSecondaryWasReleased = !secondary && prevSecondary;
            prevSecondary = secondary;

            bool interact = now < interactUntil;
            input.interactIsPressed = interact;
            input.interactWasPressed = interact && !prevInteract;
            input.interactWasReleased = !interact && prevInteract;
            prevInteract = interact;

            bool jump = now < jumpUntil;
            input.jumpIsPressed = jump;
            input.jumpWasPressed = jump && !prevJump;
            prevJump = jump;

            bool drop = now < dropUntil;
            input.dropIsPressed = drop;
            input.dropWasPressed = drop && !prevDrop;
            input.dropWasReleased = !drop && prevDrop;
            prevDrop = drop;

            if (lookDir.HasValue)
            {
                var cur = ch.data.lookDirection.sqrMagnitude > 0.01f ? ch.data.lookDirection : lookDir.Value;
                var next = Vector3.RotateTowards(cur, lookDir.Value, turnSpeed * Mathf.Deg2Rad * Time.deltaTime, 0f);
                ch.data.lookValues = HelperFunctions.DirectionToLook(next);
            }
        }

        private static void Press(ref bool isPressed, ref bool wasPressed, ref bool prev, bool now)
        {
            isPressed = now;
            wasPressed = now && !prev;
            prev = now;
        }

        public void Command(Req r)
        {
            var a = r.Args;
            var ch = Body;
            float now = Time.time;
            switch (r.Cmd)
            {
                case "input":
                {
                    var mv = Commands.Vec(a["move"]) ?? new float[] { 0, 0 };
                    float secs = Mathf.Clamp((float?)a["seconds"] ?? 0.5f, 0f, 10f);
                    CancelGoal();
                    move = new Vector2(mv[0], mv[1]);
                    moveUntil = now + secs;
                    sprint = (bool?)a["sprint"] ?? false;
                    crouch = (bool?)a["crouch"] ?? false;
                    if ((bool?)a["jump"] ?? false) jumpUntil = now + 0.15f;
                    After(secs, r, () => { sprint = false; return StateReader.Brief(ch); });
                    break;
                }
                case "look":
                {
                    var at = Commands.Vec(a["at"]);
                    Vector3 dir;
                    if (at != null)
                        dir = new Vector3(at[0], at[1], at[2]) - ch.Head;
                    else
                    {
                        float yaw = a["yaw"] != null ? (float)a["yaw"] : StateReader.Yaw(ch) + ((float?)a["turn"] ?? 0f);
                        float pitch = (float?)a["pitch"] ?? 0f;
                        dir = Quaternion.Euler(-pitch, yaw, 0f) * Vector3.forward;
                    }
                    if (dir.sqrMagnitude < 1e-4f) { r.Fail("zero look direction"); return; }
                    lookDir = dir.normalized;
                    After(0.6f, r, () => StateReader.Brief(ch));
                    break;
                }
                case "grab":
                {
                    grabHeld = (bool?)a["hold"] ?? true;
                    if (grabHeld && !ch.data.isClimbing)
                        ch.refs.climbing.TryToStartWallClimb(false, default, true, 2.2f);
                    After(0.35f, r, () => StateReader.Brief(ch));
                    break;
                }
                case "jump":
                    jumpUntil = now + 0.15f;
                    After(0.6f, r, () => StateReader.Brief(ch));
                    break;
                case "interact":
                {
                    float secs = Mathf.Clamp((float?)a["seconds"] ?? 0.1f, 0.05f, 15f);
                    if (ch.isBot) { BotInteract(r, ch, secs); break; }
                    interactUntil = now + secs;
                    After(secs + 0.2f, r, () => StateReader.Brief(ch));
                    break;
                }
                case "use":
                {
                    float secs = Mathf.Clamp((float?)a["seconds"] ?? 0.1f, 0.05f, 15f);
                    if ((string)a["button"] == "secondary") secondaryUntil = now + secs;
                    else primaryUntil = now + secs;
                    After(secs + 0.2f, r, () => StateReader.Brief(ch));
                    break;
                }
                case "drop":
                    dropUntil = now + Mathf.Clamp((float?)a["seconds"] ?? 0.1f, 0.05f, 3f);
                    After(dropUntil - now + 0.2f, r, () => StateReader.Brief(ch));
                    break;
                case "equip":
                {
                    int slot = (int?)a["slot"] ?? -1;
                    ch.refs.items.EquipSlot(slot < 0 ? Optionable<byte>.None : Optionable<byte>.Some((byte)slot));
                    After(0.3f, r, () => StateReader.Brief(ch));
                    break;
                }
                case "goto":
                    StartGoal(r, ch, follow: false);
                    break;
                case "follow":
                    StartGoal(r, ch, follow: true);
                    break;
                case "wear":
                {
                    // Interacting with a backpack only opens its wheel; Wear() is what the wheel's "wear" does.
                    var looked = ch.isBot ? LookedAt(ch) : Interaction.instance?.bestInteractable;
                    if (!(looked is Backpack pack)) { r.Fail("not looking at a backpack"); return; }
                    pack.Wear(ch);
                    After(0.4f, r, () => StateReader.Brief(ch));
                    break;
                }
                case "reach":
                {
                    // Hold a hand out (to pull up a friend hanging below). The game reads "reach" from
                    // how recently the button was pressed, so keep that fresh for the duration.
                    float secs = Mathf.Clamp((float?)a["seconds"] ?? 3f, 0.2f, 15f);
                    reachUntil = now + secs;
                    After(secs + 0.1f, r, () => StateReader.Brief(ch));
                    break;
                }
                case "stop":
                    CancelGoal();
                    ClearInputs(keepGrab: ch.data.isClimbing);
                    r.Reply(StateReader.Brief(ch));
                    break;
                default:
                    r.Fail("unknown command: " + r.Cmd);
                    break;
            }
        }

        // What my own scout is looking at: the game's Interaction only aims from the local
        // camera, so bots get a ray from their head, then the nearest interactible ahead.
        public static IInteractible LookedAt(Character ch, float range = 3.5f)
        {
            var dir = ch.data.lookDirection.normalized;
            // Items first: an opened suitcase is still in the way of the things it spilled.
            IInteractible firstOther = null;
            foreach (var hit in Physics.SphereCastAll(ch.Head, 0.25f, dir, range, ~0, QueryTriggerInteraction.Collide).OrderBy(h => h.distance))
            {
                var it = hit.collider.GetComponentInParent<IInteractible>();
                if (it == null || (it is MonoBehaviour mb && mb.GetComponentInParent<Character>() == ch)) continue;
                if (it is Item item && item.itemState != ItemState.Ground) continue;
                bool usable;
                try { usable = it.IsInteractible(ch); } catch { usable = false; }
                if (!usable) continue;
                if (it is Item) return it;
                if (firstOther == null) firstOther = it;
            }
            if (firstOther != null) return firstOther;
            IInteractible best = null;
            float bestScore = float.PositiveInfinity;
            foreach (var col in Physics.OverlapSphere(ch.Head + dir * 1.2f, 1.6f, ~0, QueryTriggerInteraction.Collide))
            {
                var it = col.GetComponentInParent<IInteractible>();
                if (it == null || !(it is MonoBehaviour mb) || mb.GetComponentInParent<Character>() != null) continue;
                if (it is Item item && item.itemState != ItemState.Ground) continue;
                bool ok;
                try { ok = it.IsInteractible(ch); } catch { ok = false; }
                if (!ok) continue;
                var to = it.Center() - ch.Head;
                float score = to.magnitude * (2f - Vector3.Dot(to.normalized, dir));
                if (score < bestScore) { bestScore = score; best = it; }
            }
            return best;
        }

        // Mirrors Interaction: press calls Interact; "constant" ones (luggage, campfire...) also need
        // the button held for their cast time, then Interact_CastFinished.
        private void BotInteract(Req r, Character ch, float secs)
        {
            var it = LookedAt(ch);
            if (it == null) { r.Fail("nothing to interact with in front of me (look at it first)"); return; }
            string name = null;
            try { name = it.GetName(); } catch { }
            if (!it.IsInteractible(ch)) { r.Fail($"can't interact with {name ?? "that"} right now"); return; }
            if (it is IInteractibleConstant c && c.IsConstantlyInteractable(ch))
            {
                float need = c.GetInteractTime(ch);
                it.Interact(ch);
                if (secs + 0.01f < need)
                {
                    After(secs, r, () => { c.CancelCast(ch); return new JObject { ["target"] = name, ["result"] = $"let go too early, needs {need:0.0}s" }; });
                    return;
                }
                After(need, r, () =>
                {
                    c.Interact_CastFinished(ch);
                    if (!c.holdOnFinish) c.CancelCast(ch);
                    return new JObject { ["target"] = name, ["result"] = "done", ["me"] = StateReader.Brief(ch) };
                });
                return;
            }
            it.Interact(ch);
            After(0.4f, r, () => new JObject { ["target"] = name, ["result"] = "done", ["me"] = StateReader.Brief(ch) });
        }

        private void After(float secs, Req r, Func<JToken> result)
        {
            pending.Add(new Pending { At = Time.time + secs, R = r, Result = result });
        }

        // Case-insensitive name match ("nearest" = closest other player).
        public static Character FindPlayer(string name, Character me)
        {
            Character best = null;
            float bestDist = float.PositiveInfinity;
            foreach (var c in Character.AllCharacters)
            {
                if (c == null || c == me || c.isBot || c.isZombie) continue;
                bool match = name == "nearest" || string.Equals(c.characterName, name, StringComparison.OrdinalIgnoreCase);
                float dist = Vector3.Distance(c.Center, me.Center);
                if (match && dist < bestDist) { best = c; bestDist = dist; }
            }
            return best;
        }

        private void StartGoal(Req r, Character ch, bool follow)
        {
            var a = r.Args;
            Vector3 target;
            Character targetChar = null;
            var t = Commands.Vec(a["target"]);
            var off = Commands.Vec(a["offset"]);
            var player = (string)a["player"];
            if (player != null)
            {
                targetChar = FindPlayer(player, ch);
                if (targetChar == null)
                {
                    var names = new List<string>();
                    foreach (var c in Character.AllCharacters)
                        if (c != null && c != ch && !c.isBot && !c.isZombie) names.Add(c.characterName);
                    r.Fail($"no player '{player}' (players: {(names.Count > 0 ? string.Join(", ", names) : "none")})");
                    return;
                }
                target = targetChar.Center;
            }
            else if (follow) { r.Fail("follow needs a player"); return; }
            else if (t != null) target = new Vector3(t[0], t[1], t[2]);
            else if (off != null)
            {
                var fwd = ch.data.lookDirection_Flat.normalized;
                var right = Vector3.Cross(Vector3.up, fwd);
                target = ch.Center + fwd * off[0] + right * off[1] + Vector3.up * (off.Length > 2 ? off[2] : 0f);
            }
            else { r.Fail("goto needs target [x,y,z], offset [forward,right,up] or player"); return; }

            CancelGoal();
            float now = Time.time;
            float timeout = (float?)a["timeout"] ?? (follow ? 0f : 20f);
            goal = new Goal
            {
                R = r,
                Target = target,
                TargetChar = targetChar,
                Chasing = targetChar != null,
                Follow = follow,
                FollowDist = Mathf.Max(1.5f, (float?)a["distance"] ?? 3.5f),
                Radius = Mathf.Max(0.5f, (float?)a["radius"] ?? (targetChar != null ? 3f : 1.5f)),
                Sprint = (bool?)a["sprint"],
                MinStamina = Mathf.Clamp01((float?)a["min_stamina"] ?? 0.25f),
                Climb = (bool?)a["climb"] ?? true,
                UsePath = (bool?)a["path"] ?? true,
                Started = now,
                Deadline = timeout > 0f ? now + Mathf.Clamp(timeout, 1f, 300f) : float.PositiveInfinity,
                LastPos = ch.Center,
                NextProgressCheck = now + 0.5f,
            };
            string what = targetChar != null ? targetChar.characterName : $"({target.x:0}, {target.y:0}, {target.z:0})";
            Overlay.Post("action", follow ? $"following {what}" : $"heading to {what}");
            // Following runs in the background; the result arrives later as an "autopilot" event.
            if (follow) r.Reply(new JObject { ["following"] = targetChar.characterName, ["distance"] = goal.FollowDist });
        }

        private void CancelGoal() => FinishGoal("replaced");

        private void FinishGoal(string result)
        {
            if (goal == null) return;
            var g = goal;
            goal = null;
            var ch = Body;
            move = Vector2.zero;
            sprint = false;
            lookDir = null;
            StreamView.SetPath(null);
            // Never let go of a wall just because a goto ended; falling is the LLM's call.
            grabHeld = ch != null && ch.data.isClimbing;
            var res = new JObject
            {
                ["result"] = result,
                ["elapsed"] = Math.Round(Time.time - g.Started, 1),
                ["climb_grabs"] = g.ClimbGrabs,
            };
            if (g.Plan != null) res["replans"] = g.Replans;
            if (g.LastWall.Found) res["wall"] = WallJson(g.LastWall);
            if (ch != null)
            {
                res["dist_left"] = Math.Round(Vector3.Distance(ch.Center, g.Target), 1);
                res["me"] = StateReader.Brief(ch);
            }
            if (result != "replaced") Overlay.Post("action", result.Replace('_', ' '));
            if (g.R.Done)
            {
                res["event"] = "autopilot";
                res["mode"] = g.Follow ? "follow" : "goto";
                Plugin.Bridge.Broadcast(res);
            }
            else g.R.Reply(res);
        }

        public void Update()
        {
            float now = Time.time;
            for (int i = pending.Count - 1; i >= 0; i--)
            {
                if (now < pending[i].At) continue;
                var p = pending[i];
                pending.RemoveAt(i);
                try { p.R.Reply(p.Result()); }
                catch (Exception e) { p.R.Fail(e.Message); }
            }
            if (goal != null) StepGoal(now);
            DetectBonk(now);
            StepOntoLedgeWhenPulled(now);
        }

        // A friend's hand pulls my scout up a wall, but the game then expects the pulled player to
        // walk onto the ledge; without that we dangled and fell back off. For a moment after each
        // pull, walk toward the helper (unless an autopilot climb is already handling it).
        private void StepOntoLedgeWhenPulled(float now)
        {
            var ch = Body;
            if (ch == null || ch != ClaubeNpc.Char || now - ClaubeNpc.LastPullAt > 1.2f) return;
            if (goal != null && goal.ClimbLanding.HasValue) return;
            var to = ClaubeNpc.LastHelperPos - ch.Center;
            to.y = 0f;
            if (to.sqrMagnitude < 0.04f) return;
            lookDir = (to.normalized + Vector3.up * 0.2f).normalized;
            move = new Vector2(0f, 1f);
            moveUntil = now + 0.3f;
            if (ch.data.isClimbing) grabHeld = true;
        }

        // Knocked over (falling ragdoll, a coconut, a friend's shove): tell the LLM and the stream,
        // with a guess at what hit us from fast-moving items close by.
        private void DetectBonk(float now)
        {
            var ch = Body;
            if (ch == null || ch.data.dead) { wasRagdolled = false; return; }
            // A freshly spawned scout flops while it settles; that's not a bonk.
            if (ch != bonkWatch) { bonkWatch = ch; bonkWatchFrom = now + 4f; }
            if (now < bonkWatchFrom) { wasRagdolled = true; return; }
            // Being carried, put down or passed out flops the ragdoll too; that's not a bonk.
            if (ch.data.isCarried || ch.data.passedOut || ch.data.fullyPassedOut) { wasRagdolled = true; return; }
            bool ragdolled = ch.data.fallSeconds > 0f || ch.data.currentRagdollControll < 0.4f;
            if (ragdolled && !wasRagdolled && now - lastBonk > 3f)
            {
                lastBonk = now;
                // Exact when the bonk happened on this client (Bonkable patch), else a guess from
                // fast items next to my head (a friend's throw is processed on their client).
                string by = now - LastBonkAt < 1.5f ? LastBonkBy : null;
                if (by == null)
                foreach (var col in Physics.OverlapSphere(ch.Head, 2.5f, ~0, QueryTriggerInteraction.Ignore))
                {
                    var item = col.GetComponentInParent<Item>();
                    if (item == null || item.rig == null || item.rig.linearVelocity.magnitude < 3f) continue;
                    try { by = item.GetItemName(); } catch { by = item.name; }
                    break;
                }
                var evt = new JObject { ["event"] = "bonked", ["fall_seconds"] = Math.Round(ch.data.fallSeconds, 1), ["me"] = StateReader.Brief(ch) };
                if (by != null) evt["by"] = by;
                Plugin.Bridge.Broadcast(evt);
                Overlay.Post("action", by != null ? $"bonked by a {by.ToLowerInvariant()}!" : "knocked over!");
            }
            wasRagdolled = ragdolled;
        }

        private void StepGoal(float now)
        {
            var ch = Body;
            if (ch == null) { FinishGoal("no_character"); return; }
            if (ch.data.dead) { FinishGoal("dead"); return; }
            if (ch.data.fullyPassedOut) { FinishGoal("passed_out"); return; }

            if (goal.Chasing)
            {
                // Unity's == null is also true once the character object is destroyed (player left).
                if (goal.TargetChar == null || goal.TargetChar.data.dead) { FinishGoal("target_gone"); return; }
                goal.Target = goal.TargetChar.Center;
            }

            var d = goal.Target - ch.Center;
            var flat = new Vector3(d.x, 0f, d.z);
            float flatDist = flat.magnitude;
            bool climbing = ch.data.isClimbing;
            if (now > goal.Deadline) { FinishGoal("timeout"); return; }
            moveUntil = now + 0.25f;

            if (goal.Follow)
            {
                // Close enough: wait and watch them instead of crowding.
                if (!climbing && flatDist < goal.FollowDist && Mathf.Abs(d.y) < ClimbHeight)
                {
                    move = Vector2.zero;
                    sprint = false;
                    grabHeld = false;
                    lookDir = (goal.TargetChar.Head - ch.Head).normalized;
                    goal.Plan = null;
                    goal.Direct = false;
                    goal.Stuck = 0f;
                    goal.LastPos = ch.Center;
                    StreamView.SetPath(null);
                    return;
                }
            }
            // On foot a target only counts as "above" when it's a real climb; small height
            // differences are just slopes and must not keep us circling under the point.
            // Never "arrive" halfway up a wall we're climbing toward a top: we'd let go and slide.
            else if ((d.magnitude < goal.Radius && !(climbing && goal.ClimbLanding.HasValue)) ||
                     (!climbing && !goal.ClimbLanding.HasValue && flatDist < goal.Radius && d.y < ClimbHeight))
            { FinishGoal("arrived"); return; }
            else if (!climbing && flatDist < goal.Radius && !goal.ClimbLanding.HasValue)
            {
                // Right under the target: only worth staying if a planned climb can still get us up.
                bool canTry = goal.Climb && goal.UsePath && !goal.Direct && (goal.Plan == null || ClimbAhead(goal));
                if (!canTry) { FinishGoal(goal.Climb ? "below_target" : "arrived"); return; }
            }

            float maxStam = ch.GetMaxStamina();
            float stam = ch.GetTotalStamina();

            // Coming off a wall: a planned climb tops out onto its landing; anything else plans afresh.
            if (goal.WasClimbing && !climbing)
            {
                if (goal.ClimbLanding.HasValue) goal.TopOutUntil = now + 2.5f;
                else { goal.Plan = null; goal.Direct = false; }
            }
            goal.WasClimbing = climbing;

            if (climbing)
            {
                // A planned climb was sized to fit a stamina bar, so it pushes on; only an
                // improvised (direct) climb respects min_stamina.
                bool planned = goal.ClimbLanding.HasValue;
                if (!planned && stam < goal.MinStamina * maxStam) { FinishGoal("low_stamina"); return; }
                // Planned climbs ride the bar down to the last-sliver lunge; give up only once spent.
                if (planned && stam <= 0f && ch.data.outOfStaminaFor > 0.6f) { FinishGoal("low_stamina"); return; }
                var aim = planned ? goal.ClimbLanding.Value + Vector3.up * 1.2f - ch.Center : d;
                var n = ch.data.climbNormal;
                var up = Vector3.ProjectOnPlane(Vector3.up, n).normalized;
                var side = -Vector3.Cross(up, n).normalized;
                float lateral = Vector3.Dot(aim, side), vertical = Vector3.Dot(aim, up);
                // Mostly up: sideways only matters once we're about level with the target,
                // otherwise we'd crab along the face instead of climbing it.
                if (Mathf.Abs(aim.y) > 1.5f) lateral = Mathf.Clamp(lateral * 0.35f, -0.4f, 0.4f);
                if (planned) vertical = Mathf.Max(vertical, 1f);
                // Spikes on the face: sidestep anything near our line, and don't climb into one
                // sitting just above us.
                foreach (var hz in StateReader.Hazards(ch))
                {
                    var rel = hz.Pos - ch.Center;
                    float hs = Vector3.Dot(rel, side), hu = Vector3.Dot(rel, up);
                    if (hu < -1f || hu > 3.5f || Mathf.Abs(hs) > 2.2f || Vector3.Dot(rel, -n) > 2f) continue;
                    float push = (2.2f - Mathf.Abs(hs)) / 2.2f;
                    lateral = Mathf.Clamp(lateral - Mathf.Sign(hs == 0f ? 1f : hs) * push * 1.2f, -1f, 1f);
                    if (hu > 0f && Mathf.Abs(hs) < 1.2f) vertical = Mathf.Min(vertical, 0.1f);
                    goal.Phase = "dodging_hazard";
                }
                var v = new Vector2(lateral, vertical);
                move = v.magnitude > 1f ? v.normalized : v;
                grabHeld = true;
                // Lunge (sprint while climbing) with the last sliver of stamina: it drains up to 0.2
                // but only needs *some* stamina left (or to have run out under 0.5 s ago), so the
                // burst is nearly free at the bottom of the bar (skizy's trick). The press has to be
                // fresh, so sprint is held only briefly and lunges are at least 1.3 s apart.
                sprint = false;
                if (planned && vertical > 0.5f)
                {
                    float remaining = goal.ClimbLanding.Value.y - (ch.Center.y - 1f);
                    bool lastSliver = stam < 0.04f && (stam > 0f || ch.data.outOfStaminaFor < 0.4f);
                    if (lastSliver && remaining > 0.8f && now - goal.LungeAt > 1.3f)
                        goal.LungeAt = now;
                    sprint = now - goal.LungeAt < 0.2f;
                }
                lookDir = (-n + up * 0.4f).normalized;
                goal.Phase = "climbing";
                return;
            }

            // Just let go at the top of a planned climb: keep pushing onto the landing, and grab
            // again if what's ahead is still too steep to stand on (that's how we slid off before).
            if (goal.ClimbLanding.HasValue && goal.TopOutUntil > 0f)
            {
                var L = goal.ClimbLanding.Value;
                var toL = L - ch.Center;
                var toLFlat = new Vector3(toL.x, 0f, toL.z);
                goal.Phase = "topping_out";
                if (ch.Center.y < goal.ClimbBase.y + 1.2f || now > goal.TopOutUntil)
                {
                    // Fell back down (or got stuck on the lip): plan again from here.
                    goal.ClimbLanding = null;
                    goal.TopOutUntil = 0f;
                    goal.Plan = null;
                    goal.StuckReplans++;
                }
                else if (ch.data.isGrounded && (toLFlat.magnitude < 1.2f || ch.Center.y > L.y + 0.5f))
                {
                    goal.ClimbLanding = null;
                    goal.TopOutUntil = 0f;
                    // Done with that climb step (only if the route still points at this landing).
                    if (goal.Plan != null && goal.Wp < goal.Plan.Points.Count && FlatDist(goal.Plan.Points[goal.Wp], L) < 0.1f) goal.Wp++;
                }
                else
                {
                    var dirL = toLFlat.sqrMagnitude > 0.01f ? toLFlat.normalized : ch.data.lookDirection_Flat.normalized;
                    lookDir = (dirL + Vector3.up * 0.2f).normalized;
                    move = new Vector2(0f, 1f);
                    grabHeld = false;
                    if (!ch.data.isGrounded && Physics.Raycast(ch.Center, dirL, out var lip, 1.2f, HelperFunctions.terrainMapMask, QueryTriggerInteraction.Ignore) && lip.normal.y < 0.64f)
                    {
                        ch.refs.climbing.TryToStartWallClimb(false, default, true, 1.5f);
                        goal.TopOutUntil = now + 2.5f;
                    }
                    return;
                }
            }

            if (ch.data.isRopeClimbing || ch.data.isVineClimbing)
            {
                move = new Vector2(0f, Mathf.Sign(d.y));
                grabHeld = true;
                return;
            }

            grabHeld = false;
            // A chased player who moved well away from where we gave up on paths: try paths again.
            if (goal.Direct && goal.Chasing && Vector3.Distance(goal.Target, goal.PlannedFor) > 6f)
            { goal.Direct = false; goal.Plan = null; }
            bool direct = !goal.UsePath || goal.Direct;
            goal.Waiting = false;
            goal.Phase = direct ? "direct" : "walk";
            if (!direct)
            {
                var wp = NextWaypoint(ch, now);
                direct = goal.Direct;
                if (!direct && wp.HasValue)
                {
                    // Next step is a climb and we're at its foot: get it started (or wait for stamina).
                    if (goal.Plan != null && goal.Wp < goal.Plan.ClimbTo.Count && goal.Plan.ClimbTo[goal.Wp] &&
                        FlatDist(ch.Center, goal.Plan.Points[goal.Wp - 1]) < 1.4f)
                    {
                        StartPlannedClimb(ch, now, goal.Plan.Points[goal.Wp - 1], wp.Value, stam, maxStam);
                        if (goal.Waiting) goal.LastPos = ch.Center;
                        return;
                    }
                    d = wp.Value - ch.Center;
                    flat = new Vector3(d.x, 0f, d.z);
                    flatDist = flat.magnitude;
                }
            }
            // Hold the heading steady when nearly on top of the target so it can't flip every frame.
            if (flatDist > 1f || goal.Heading == Vector3.zero)
                goal.Heading = flatDist > 0.05f ? flat / flatDist : ch.data.lookDirection_Flat.normalized;
            var fwd = AvoidHazards(ch, goal.Heading, flatDist);
            float pitchUp = Mathf.Clamp(d.y / Mathf.Max(flatDist, 1f), -0.3f, 1f);
            lookDir = (fwd + Vector3.up * pitchUp).normalized;
            // Only walk once we roughly face the target so we don't arc around it.
            float facing = Vector3.Dot(ch.data.lookDirection_Flat.normalized, fwd);
            move = new Vector2(0f, facing > 0.7f ? 1f : 0.2f);
            sprint = WantSprint(flatDist, stam, maxStam);

            // A steep wall in the way and the target is well above us: grab it, but only with
            // enough stamina to get somewhere.
            // Paths only cover walkable ground, so walls are only grabbed when steering direct.
            if (direct && goal.Climb && d.y > ClimbHeight && now > goal.NextGrabTry &&
                Physics.Raycast(ch.Center, fwd, out var hit, 1.3f, HelperFunctions.terrainMapMask, QueryTriggerInteraction.Ignore) &&
                hit.normal.y < 0.6f)
            {
                // Look before leaping: is there a standable top within one stamina bar, and no overhang?
                var wall = PathPlanner.WallProbe(ch.Center + Vector3.down * 0.9f, fwd, PathPlanner.ClimbCapacity(maxStam));
                goal.LastWall = wall;
                goal.NextGrabTry = now + 0.4f;
                // The game grabs faces up to ~150-170° and overhangs cost no extra stamina, so only
                // ceiling-like faces are refused; for the rest the stamina check below decides.
                bool ceiling = wall.MaxAngle > 140f || wall.SlideOnly;
                if (!wall.Landing.HasValue || ceiling || wall.Hazard)
                {
                    if (goal.Follow) { move = Vector2.zero; sprint = false; goal.Phase = wall.Hazard ? "hazard_on_wall" : "wall_too_hard"; return; }
                    FinishGoal(wall.Hazard ? "wall_hazard" : ceiling ? "wall_overhang" : "wall_too_high");
                    return;
                }
                if (stam < PathPlanner.StaminaFor(wall.Height) * wall.CostFactor && stam < maxStam - 0.02f)
                {
                    // Following: wait at the foot of the wall until stamina is back.
                    if (goal.Follow) { move = Vector2.zero; sprint = false; goal.Phase = "waiting_for_stamina"; return; }
                    FinishGoal("wall_needs_stamina");
                    return;
                }
                lookDir = (-hit.normal + Vector3.up * 0.3f).normalized;
                ch.refs.climbing.TryToStartWallClimb(false, default, true, 1.5f);
                if (ch.data.isClimbing)
                {
                    goal.ClimbGrabs++;
                    // Climb to the top the probe found and push onto it, same as a planned climb.
                    goal.ClimbLanding = wall.Landing;
                    goal.ClimbBase = ch.Center;
                }
            }

            if (now > goal.NextProgressCheck && !goal.Waiting)
            {
                float moved = Vector3.Distance(new Vector3(ch.Center.x, 0, ch.Center.z), new Vector3(goal.LastPos.x, 0, goal.LastPos.z));
                goal.Stuck = moved < 0.25f && facing > 0.7f ? goal.Stuck + 0.5f : 0f;
                goal.LastPos = ch.Center;
                goal.NextProgressCheck = now + 0.5f;
                if (goal.Stuck >= 1f && ch.data.isGrounded) jumpUntil = now + 0.15f;
                // On a path, being stuck means the plan missed something: plan again from here,
                // and after a few tries fall back to steering straight at the target.
                if (!direct && goal.Stuck >= 2f)
                {
                    goal.Stuck = 0f;
                    goal.Plan = null;
                    if (++goal.StuckReplans >= 3) { goal.Direct = true; StreamView.SetPath(null); }
                }
                if (goal.Stuck >= 4f) { FinishGoal("stuck"); return; }
            }
        }

        // Sprint on open ground while stamina is comfortable, with some hysteresis so we don't
        // flicker; keep enough in reserve for a planned climb coming up.
        private bool WantSprint(float dist, float stam, float maxStam)
        {
            if (goal.Sprint == false || dist < 4f) return goal.Sprinting = false;
            float reserve = goal.Sprint == true ? 0.3f * maxStam : 0.5f * maxStam;
            if (goal.Plan != null && !goal.Direct)
                for (int i = Math.Max(1, goal.Wp); i < goal.Plan.ClimbTo.Count && i <= goal.Wp + 2; i++)
                    if (goal.Plan.ClimbTo[i])
                    {
                        float need = PathPlanner.StaminaFor(goal.Plan.Points[i].y - goal.Plan.Points[i - 1].y);
                        reserve = Mathf.Max(reserve, need + 0.15f);
                    }
            if (goal.Sprinting) goal.Sprinting = stam > reserve;
            else goal.Sprinting = stam > Mathf.Min(maxStam - 0.02f, reserve + 0.2f);
            return goal.Sprinting;
        }

        private static bool ClimbAhead(Goal g)
        {
            if (g.Plan == null) return false;
            for (int i = Math.Max(1, g.Wp); i < g.Plan.ClimbTo.Count; i++) if (g.Plan.ClimbTo[i]) return true;
            return false;
        }

        public static JObject WallJson(PathPlanner.Wall w) => new JObject
        {
            ["distance"] = Math.Round(w.Distance, 1),
            ["height"] = w.Landing.HasValue ? Math.Round(w.Height, 1) : (JToken)$">{w.Height:0}",
            ["steepest_deg"] = Math.Round(w.MaxAngle),
            ["overhang"] = w.Overhang,
            ["standable_top"] = w.Landing.HasValue,
            ["stamina_needed"] = w.Landing.HasValue ? Math.Round(PathPlanner.StaminaFor(w.Height) * w.CostFactor, 2) : (JToken)null,
            ["surface_cost"] = Math.Round(w.CostFactor, 2),
            ["slide_only"] = w.SlideOnly,
            ["hazard_on_wall"] = w.Hazard,
            ["thin"] = w.Thin,
        };

        // At the foot of a planned climb: face the wall, wait until the climb fits in our stamina,
        // then grab. Gives up on this plan after a few seconds of failed grabs.
        private void StartPlannedClimb(Character ch, float now, Vector3 foot, Vector3 landing, float stam, float maxStam)
        {
            var dir = landing - foot;
            dir.y = 0f;
            if (dir.sqrMagnitude < 0.01f) dir = ch.data.lookDirection_Flat;
            dir.Normalize();
            sprint = false;
            lookDir = (dir + Vector3.up * 0.35f).normalized;
            float need = PathPlanner.StaminaFor(landing.y - foot.y);
            if (stam < need && stam < maxStam - 0.02f)
            {
                if (goal.ClimbWaitSince < 0f) goal.ClimbWaitSince = now;
                if (now - goal.ClimbWaitSince < 25f)
                {
                    move = Vector2.zero;
                    goal.Waiting = true;
                    goal.Phase = "waiting_for_stamina";
                    return;
                }
            }
            goal.ClimbWaitSince = -1f;
            goal.Phase = "grabbing";
            if (goal.GrabTriesUntil <= 0f) goal.GrabTriesUntil = now + 3f;
            move = new Vector2(0f, 0.5f);   // lean into the face
            float facing = Vector3.Dot(ch.data.lookDirection_Flat.normalized, dir);
            if (facing > 0.8f && now > goal.NextGrabTry)
            {
                goal.NextGrabTry = now + 0.3f;
                ch.refs.climbing.TryToStartWallClimb(false, default, true, 1.6f);
                if (ch.data.isClimbing)
                {
                    goal.ClimbGrabs++;
                    goal.ClimbLanding = landing;
                    goal.ClimbBase = ch.Center;
                    goal.GrabTriesUntil = 0f;
                    return;
                }
            }
            if (now > goal.GrabTriesUntil)
            {
                // Couldn't get hold of this wall: let the planner try again, then give up on paths.
                goal.GrabTriesUntil = 0f;
                goal.Plan = null;
                if (++goal.StuckReplans >= 3) { goal.Direct = true; StreamView.SetPath(null); }
            }
        }

        private static float FlatDist(Vector3 a, Vector3 b) => Vector2.Distance(new Vector2(a.x, a.z), new Vector2(b.x, b.z));

        // Current path waypoint, planning (or replanning) when needed. Sets goal.Direct when no
        // walking path gets us any closer, e.g. at the foot of the cliff the target sits on.
        private Vector3? NextWaypoint(Character ch, float now)
        {
            var g = goal;
            // A chased player who moved on gets a new plan, at most every 1.5 s (planning costs a frame hitch).
            bool replan = g.Plan == null || (g.Chasing && Vector3.Distance(g.Target, g.PlannedFor) > 4f && now > g.NextReplan);
            if (!replan)
            {
                var pts = g.Plan.Points;
                // Reached means close horizontally AND at about that height; a climb's landing sits
                // right above its foot, so flat distance alone would skip the climb.
                float feetY = ch.Center.y - 1f;
                while (g.Wp < pts.Count && FlatDist(ch.Center, pts[g.Wp]) < (g.Wp == pts.Count - 1 ? 0.8f : 1.3f) &&
                       Mathf.Abs(feetY - pts[g.Wp].y) < 1.6f) g.Wp++;
                StreamView.SetPathAhead(ch.Center + Vector3.down * 0.7f, pts, g.Wp);
                if (g.Wp < pts.Count) return pts[g.Wp];
                // Path used up without arriving: the last metre to a reachable goal is walked
                // straight; otherwise the goal was beyond the planned area, so plan the next leg.
                if (g.Plan.ReachesGoal) return g.Target;
            }

            // Smaller area while chasing someone: replans are frequent and each one is a frame hitch.
            var plan = PathPlanner.Find(ch.Center, g.Target, g.Chasing ? 30f : 45f,
                g.Climb ? PathPlanner.ClimbCapacity(ch.GetMaxStamina()) : 0f);
            g.Replans++;
            g.PlannedFor = g.Target;
            g.NextReplan = now + 1.5f;
            g.Plan = plan;
            g.Wp = 1;
            if (plan.Points.Count <= 1 || (!plan.ReachesGoal && FlatDist(plan.Points[plan.Points.Count - 1], ch.Center) < 2f))
            {
                g.Direct = true;
                StreamView.SetPath(null);
                return null;
            }
            StreamView.SetPath(plan.Points);
            return plan.Points[1];
        }

        // Bend the heading away from hazards close to our path, like a simple potential field.
        private static Vector3 AvoidHazards(Character ch, Vector3 heading, float flatDist)
        {
            var push = Vector3.zero;
            var me = ch.Center;
            foreach (var h in StateReader.Hazards(ch))
            {
                var to = h.Pos - me;
                to.y = 0f;
                float along = Vector3.Dot(to, heading);
                if (along < -0.5f || along > Mathf.Min(6f, flatDist + 1f) || Mathf.Abs(h.Pos.y - me.y) > 3f) continue;
                var lateral = to - heading * along;
                float side = lateral.magnitude;
                const float Clear = 2f;
                if (side > Clear) continue;
                // Push away sideways; hazards dead ahead pick a consistent side.
                var away = side > 0.05f ? -lateral / side : Vector3.Cross(Vector3.up, heading);
                push += away * (Clear - side) / Clear * (1f - Mathf.Clamp01(along / 6f) * 0.5f) * 1.5f;
            }
            if (push == Vector3.zero) return heading;
            var bent = heading + push;
            bent.y = 0f;
            return bent.normalized;
        }

        public void OnGUI()
        {
            if (!Enabled || ClaubeNpc.IsMine) return;
            float ui = Chat.UiScale;
            var style = new GUIStyle(GUI.skin.label) { fontSize = Mathf.RoundToInt(18 * ui), fontStyle = FontStyle.Bold };
            style.normal.textColor = new Color(1f, 0.6f, 0.2f);
            GUI.Label(new Rect(16 * ui, 12 * ui, 800 * ui, 34 * ui), "<3 " + ClaubeNpc.Name + " is driving  (F8 to take over)", style);
        }
    }
}
