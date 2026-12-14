using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using Microsoft.Xna.Framework;
using Newtonsoft.Json.Linq;
using StardewValley;
using StardewValley.Menus;
using StardewValley.Objects;

namespace SdvHarness
{
    /// <summary>Reads and operates whatever menu is up: dialogue, questions, shops, chests, letters, level-ups, and a generic button list for the rest.</summary>
    public static class Menus
    {
        public static T Get<T>(object o, string field)
        {
            try { return ModEntry.Instance.Helper.Reflection.GetField<T>(o, field, required: false) is var f && f != null ? f.GetValue() : default; }
            catch { return default; }
        }

        static IClickableMenu Active()
        {
            var m = Game1.activeClickableMenu;
            if (m is TitleMenu && TitleMenu.subMenu != null) return TitleMenu.subMenu;
            return m;
        }

        public static string Summary()
        {
            var m = Active();
            if (m == null)
            {
                if (Game1.eventUp && Game1.CurrentEvent != null) return "cutscene/event playing" + (Game1.CurrentEvent.skippable ? " (skippable)" : "");
                return null;
            }
            switch (m)
            {
                case DialogueBox db:
                {
                    string who = db.characterDialogue?.speaker?.displayName; // narration ("X seems busy") has no speaker
                    string text = Clean(db.getCurrentString());
                    if (db.isQuestion) return $"question: \"{text}\" options: " + string.Join(" | ", db.responses.Select((r, i) => $"{i}: {r.responseText}"));
                    return (who != null ? who + " says: " : "message: ") + $"\"{text}\"";
                }
                case ShopMenu shop: return $"shop {shop.ShopId} ({shop.forSale.Count} things for sale)";
                case ItemGrabMenu ig: return ig.shippingBin ? "shipping bin" : "container: " + (ig.ItemsToGrabMenu?.actualInventory?.Count(i => i != null) ?? 0) + " stacks inside";
                case LetterViewerMenu lv: return "letter: " + Clean(string.Join(" ", Get<List<string>>(lv, "mailMessage") ?? new List<string>())).Truncate(160);
                case LevelUpMenu lu: return lu.isProfessionChooser ? "level up: choose a profession" : "level up (ok to continue)";
                case ShippingMenu: return "end of day: shipping summary (ok to continue)";
                case ReadyCheckDialog: return "waiting for the other players (e.g. to go to bed); close cancels";
                case BobberBar bb: return FishJob.Freeze ? $"a fish is on the line, waiting for your call (catch meter {(int)Math.Round(bb.distanceFromCatching * 100)}%): sdv_fish play=reel|hold|slack" : "reeling in a fish";
            }
            return m.GetType().Name;
        }

        public static string Clean(string s) => (s ?? "").Replace("^", " ").Replace("#$b#", " ").Replace("  ", " ").Trim();

        public static JObject Describe()
        {
            var m = Active();
            var o = new JObject();
            if (Game1.eventUp && Game1.CurrentEvent != null)
                o["event"] = new JObject { ["id"] = Game1.CurrentEvent.id, ["skippable"] = Game1.CurrentEvent.skippable, ["hint"] = "dialogue boxes inside events advance with sdv_menu next/choose; skippable events can be skipped with sdv_menu skip" };
            if (m == null) { if (o.Count == 0) o["menu"] = null; return o; }
            o["type"] = m.GetType().Name;
            switch (m)
            {
                case DialogueBox db:
                {
                    o["speaker"] = db.characterDialogue?.speaker?.displayName;
                    o["text"] = Clean(db.getCurrentString());
                    if (db.isQuestion)
                        o["choices"] = new JArray(db.responses.Select((r, i) => new JObject { ["index"] = i, ["text"] = r.responseText, ["key"] = r.responseKey }));
                    o["how"] = db.isQuestion ? "sdv_menu choose (index or text)" : "sdv_menu next (one page) or continue (all pages until a question or the end)";
                    break;
                }
                case ShopMenu shop:
                {
                    o["shop"] = shop.ShopId;
                    o["money"] = ShopMenu.getPlayerCurrencyAmount(Game1.player, shop.currency);
                    var stock = new JArray();
                    for (int i = 0; i < shop.forSale.Count; i++)
                    {
                        var s = shop.forSale[i];
                        if (!shop.itemPriceAndStock.TryGetValue(s, out var info)) continue;
                        var it = new JObject { ["index"] = i, ["name"] = s.DisplayName, ["price"] = info.Price };
                        if (info.Stock != int.MaxValue) it["stock"] = info.Stock;
                        if (info.TradeItem != null) it["trade"] = $"{info.TradeItemCount ?? 1} x {ItemRegistry.GetDataOrErrorItem(info.TradeItem).DisplayName}";
                        if (s.IsRecipe) it["recipe"] = true;
                        stock.Add(it);
                    }
                    o["for_sale"] = stock;
                    o["how"] = "sdv_menu buy item=<name or index> count=N ; sell item=<inventory item> count=N ; close";
                    break;
                }
                case ItemGrabMenu ig:
                {
                    o["kind"] = ig.shippingBin ? "shipping bin" : ig.sourceItem is Chest ? "chest" : "container";
                    var inside = new JArray();
                    var inv = ig.ItemsToGrabMenu?.actualInventory;
                    if (inv != null) for (int i = 0; i < inv.Count; i++) if (inv[i] != null) inside.Add(Util.Item(inv[i], i));
                    o["contents"] = inside;
                    o["how"] = "sdv_menu take item=<name|index|all> ; put item=<inventory item> ; close";
                    break;
                }
                case LetterViewerMenu lv:
                {
                    o["text"] = Clean(string.Join("\n", Get<List<string>>(lv, "mailMessage") ?? new List<string>()));
                    var items = Get<List<ClickableComponent>>(lv, "itemsToGrab");
                    if (items != null && items.Count > 0) o["attached"] = new JArray(items.Where(c => c.item != null).Select(c => c.item.DisplayName));
                    if (lv.moneyIncluded > 0) o["money_included"] = lv.moneyIncluded;
                    if (lv.learnedRecipe != "") o["recipe"] = lv.learnedRecipe;
                    o["text"] = Clean((string)o["text"]);
                    if (lv.acceptQuestButton != null && lv.questID != null) o["quest"] = "can accept quest (sdv_menu click name=acceptQuest)";
                    o["how"] = (o["attached"] != null ? "sdv_menu take (attached items), " : "") + "sdv_menu ok (next page / close)";
                    break;
                }
                case LevelUpMenu lu:
                {
                    o["skill"] = SkillName(Get<int>(lu, "currentSkill"));
                    o["level"] = Get<int>(lu, "currentLevel");
                    if (lu.isProfessionChooser)
                    {
                        var profs = Get<List<int>>(lu, "professionsToChoose");
                        var l = Get<List<string>>(lu, "leftProfessionDescription");
                        var r = Get<List<string>>(lu, "rightProfessionDescription");
                        o["choices"] = new JArray(
                            new JObject { ["index"] = 0, ["text"] = string.Join(" ", l ?? new List<string>()) },
                            new JObject { ["index"] = 1, ["text"] = string.Join(" ", r ?? new List<string>()) });
                        o["how"] = "sdv_menu choose 0 or 1";
                    }
                    else
                    {
                        var extra = Get<List<string>>(lu, "extraInfoForLevel");
                        if (extra != null) o["unlocked"] = string.Join(" ", extra);
                        o["how"] = "sdv_menu ok";
                    }
                    break;
                }
                case ShippingMenu sm:
                    o["shipped"] = Shipped(sm);
                    o["how"] = "sdv_menu ok (the day ends after this)";
                    return o; // its buttons are only category tabs

                case NamingMenu nm:
                    o["title"] = nm.title;
                    o["how"] = "sdv_menu type text=<name>";
                    break;
                case CharacterCustomization cc:
                {
                    // Readable without a screenshot: the current look as the numbers customize takes.
                    var f = Game1.player;
                    string hex(Microsoft.Xna.Framework.Color c) => $"#{c.R:x2}{c.G:x2}{c.B:x2}";
                    o["source"] = cc.source.ToString();
                    o["looks_now"] = new JObject
                    {
                        ["gender"] = f.IsMale ? "male" : "female",
                        ["hair"] = f.hair.Value,
                        ["hair_color"] = hex(f.hairstyleColor.Value),
                        ["skin"] = f.skin.Value,
                        ["eye_color"] = hex(f.newEyeColor.Value),
                        ["shirt"] = f.shirtItem.Value?.ItemId,
                        ["pants"] = f.pantsItem.Value?.ItemId,
                        ["pants_color"] = hex(f.GetPantsColor()),
                        ["accessory"] = f.accessory.Value + 1,
                    };
                    o["choices"] = "hair 0-55 (a few skipped), skin 0-23, accessory 0-30 (0 none), colors #rrggbb; shirt/pants are item ids like 1000-1111 / 0-3";
                    o["how"] = "sdv_title customize name=.. with any looks and confirm=false to preview (sdv_menu read shows looks_now), then confirm=true";
                    break;
                }
            }
            var buttons = Buttons(m);
            if (buttons.Count > 0) o["buttons"] = new JArray(buttons.Select((b, i) => ButtonJson(b, i)).Where(x => x != null).Take(60));
            return o;
        }

        static JObject ButtonJson(ClickableComponent c, int i)
        {
            if (c == null || !c.visible) return null;
            var o = new JObject { ["index"] = i };
            if (!string.IsNullOrEmpty(c.name)) o["name"] = c.name;
            if (!string.IsNullOrEmpty(c.label)) o["label"] = c.label;
            if (c is ClickableTextureComponent t && !string.IsNullOrEmpty(t.hoverText)) o["hover"] = t.hoverText;
            if (c.item != null) o["item"] = c.item.DisplayName;
            if (o.Count == 1) return null;
            if (o.Count == 2 && o["name"] != null && ((string)o["name"]).All(char.IsDigit)) return null; // internal slot ids
            return o;
        }

        /// <summary>What the end-of-day summary paid, by category.</summary>
        public static JObject Shipped(ShippingMenu sm)
        {
            var totals = Get<List<int>>(sm, "categoryTotals");
            var items = Get<List<List<Item>>>(sm, "categoryItems");
            string[] names = { "farming", "foraging", "fishing", "mining", "other" };
            var o = new JObject();
            if (totals == null || items == null) return o;
            for (int i = 0; i < 5 && i < items.Count; i++)
                if (items[i].Count > 0) o[names[i]] = new JObject { ["earned"] = totals[i], ["items"] = new JArray(items[i].Select(it => $"{it.Stack} x {it.DisplayName}")) };
            o["total"] = totals.Count > 5 ? totals[5] : totals.Take(5).Sum();
            return o;
        }

        public static string SkillName(int s) => s switch { 0 => "farming", 1 => "fishing", 2 => "foraging", 3 => "mining", 4 => "combat", 5 => "luck", _ => "skill " + s };

        /// <summary>Every clickable component a menu holds (fields and lists), in a stable order.</summary>
        public static List<ClickableComponent> Buttons(IClickableMenu m)
        {
            var list = new List<ClickableComponent>();
            for (var t = m.GetType(); t != null && t != typeof(object); t = t.BaseType)
            {
                foreach (var f in t.GetFields(BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.DeclaredOnly))
                {
                    object v;
                    try { v = f.GetValue(m); } catch { continue; }
                    if (v is ClickableComponent c) { if (!list.Contains(c)) list.Add(c); }
                    else if (v is IEnumerable e && !(v is string) && typeof(ClickableComponent).IsAssignableFrom(f.FieldType.GetGenericArguments().FirstOrDefault() ?? typeof(object)))
                        foreach (var x in e) if (x is ClickableComponent cc && !list.Contains(cc)) list.Add(cc);
                }
            }
            return list;
        }

        public static void Click(IClickableMenu m, ClickableComponent c, bool right = false)
        {
            var p = c.bounds.Center;
            if (right) m.receiveRightClick(p.X, p.Y); else m.receiveLeftClick(p.X, p.Y);
        }

        /// <summary>Answer a dialogue question by index or text. Returns null when answered, "wait" if not clickable yet, else an error.</summary>
        public static string TryAnswer(string answer)
        {
            if (!(Game1.activeClickableMenu is DialogueBox db) || !db.isQuestion) return "no question is being asked";
            if (db.transitioning) return "wait";
            int idx = -1;
            if (int.TryParse(answer, out int n) && n >= 0 && n < db.responses.Length) idx = n;
            if (idx < 0)
            {
                string q = Util.Norm(answer);
                for (int i = 0; i < db.responses.Length; i++)
                    if (Util.Norm(db.responses[i].responseText) == q || Util.Norm(db.responses[i].responseKey) == q) { idx = i; break; }
                if (idx < 0)
                    for (int i = 0; i < db.responses.Length; i++)
                        if (Util.Norm(db.responses[i].responseText).Contains(q)) { idx = i; break; }
            }
            if (idx < 0) return $"no choice '{answer}'. Choices: " + string.Join(" | ", db.responses.Select((r, i) => $"{i}: {r.responseText}"));
            db.characterIndexInDialogue = db.getCurrentString().Length;
            db.safetyTimer = 0;
            db.selectedResponse = idx;
            db.receiveLeftClick(0, 0);
            return null;
        }

        public static void Handle(Req r, Action<Job> start)
        {
            string action = (r.Str("action") ?? "read").ToLowerInvariant();
            if (action == "read") { r.Reply(Describe()); return; }
            start(new MenuJob(r, action));
        }
    }

    public static class StringExt
    {
        public static string Truncate(this string s, int n) => s == null || s.Length <= n ? s : s.Substring(0, n) + "...";
    }

    /// <summary>One menu operation. Runs over a few ticks because dialogue boxes animate before they accept clicks.</summary>
    public class MenuJob : Job
    {
        readonly string action;
        double t, idle;
        int clicks;
        readonly JArray pages = new JArray();
        string lastText;

        public MenuJob(Req r, string action) : base(r) { this.action = action; }

        public override string Describe() => "menu " + action;

        JObject Out(string result, JObject extra = null)
        {
            var o = new JObject { ["result"] = result };
            if (extra != null) foreach (var p in extra) o[p.Key] = p.Value;
            if (Game1.activeClickableMenu != null || Game1.eventUp)
                o["menu_now"] = (action == "buy" || action == "sell" || action == "take" || action == "put") ? (JToken)Menus.Summary() : Menus.Describe();
            else o["menu_now"] = null;
            return o;
        }

        public override bool Tick(double dt)
        {
            t += dt;
            if (t > (action == "continue" ? 120 : 30)) return Done(Out("timeout", new JObject { ["pages"] = pages }));
            var m = Game1.activeClickableMenu;
            if (m is TitleMenu && TitleMenu.subMenu != null) m = TitleMenu.subMenu;
            var me = Game1.player;

            if (action == "skip")
            {
                var ev = Game1.CurrentEvent;
                if (ev == null) return Fail("no event is playing");
                if (!ev.skippable) return Fail("this event can't be skipped; advance its dialogue with next/continue/choose");
                ev.skipEvent();
                return Done(Out("skipped"));
            }

            if (m == null && Game1.eventUp && (action == "continue" || action == "next" || action == "ok"))
            {
                // Cutscenes put up one dialogue box at a time, with walking in between: wait for the next line.
                idle += dt;
                bool waitMore = action == "continue" ? idle < 12 : clicks == 0 && idle < 10;
                if (waitMore) return false;
                return Done(Out(clicks > 0 ? "event_continues" : "event_waiting", new JObject { ["pages"] = pages, ["detail"] = "the cutscene is still playing without dialogue; continue again, or skip it if skippable" }));
            }
            if (m != null) idle = 0;
            if (m == null)
            {
                if (action == "continue" || action == "next" || (clicks > 0 && (action == "ok" || action == "close"))) return Done(Out(clicks > 0 ? "closed" : "no_menu", new JObject { ["pages"] = pages }));
                if (Game1.eventUp) return t > 1.5 ? Done(Out("event_waiting", new JObject { ["detail"] = "the event is playing; wait or skip" })) : false;
                return Fail("no menu is open");
            }

            switch (action)
            {
                case "next":
                case "continue":
                case "ok":
                {
                    if (m is DialogueBox db)
                    {
                        if (db.transitioning) return false;
                        string text = db.getCurrentString();
                        if (db.isQuestion)
                        {
                            if (text != lastText) pages.Add(Menus.Clean(text));
                            return Done(Out("question", new JObject { ["pages"] = pages }));
                        }
                        if (text != lastText) { pages.Add(Menus.Clean(text)); lastText = text; }
                        if (action == "next" && clicks > 0) return Done(Out("next", new JObject { ["pages"] = pages }));
                        if (action == "ok" && clicks > 0 && !Game1.eventUp) return Done(Out("ok", new JObject { ["pages"] = pages }));
                        db.characterIndexInDialogue = text.Length;
                        db.safetyTimer = 0;
                        db.receiveLeftClick(0, 0);
                        clicks++;
                        if (clicks > 40) return Done(Out("many_pages", new JObject { ["pages"] = pages }));
                        return false;
                    }
                    if (m is ReadyCheckDialog)
                        return Done(Out("waiting", new JObject { ["detail"] = "waiting for the other players; nothing to confirm (close would cancel)" }));
                    if (clicks > 0 && m is ShippingMenu)
                    {
                        if (t < 25) return false; // wait for the save and the other players
                        return Done(Out("waiting", new JObject { ["detail"] = "saved; waiting for the other players to finish their day" }));
                    }
                    if (clicks > 0) return Done(Out("ok", new JObject { ["pages"] = pages }));
                    if (m is LetterViewerMenu lv)
                    {
                        pages.Add(Menus.Clean(string.Join("\n", Menus.Get<List<string>>(lv, "mailMessage") ?? new List<string>())));
                        if (lv.forwardButton != null && lv.forwardButton.visible && lv.page < (Menus.Get<List<string>>(lv, "mailMessage")?.Count ?? 1) - 1) Menus.Click(lv, lv.forwardButton);
                        else lv.exitThisMenu();
                    }
                    else if (m is LevelUpMenu lu)
                    {
                        if (lu.isProfessionChooser) return Fail("choose a profession first: sdv_menu choose 0 or 1");
                        lu.okButtonClicked();
                    }
                    else if (m is ShippingMenu sm)
                    {
                        // The summary animates in, then OK starts the outro, the save, and the wait for other players.
                        if (!sm.CanReceiveInput()) return t > 20 && Done(Out("waiting", new JObject { ["detail"] = "the summary is still animating or saving" }));
                        Menus.Click(sm, sm.okButton);
                        clicks++;
                        return false;
                    }
                    else
                    {
                        var ok = Menus.Buttons(m).FirstOrDefault(b => b.visible && (b.name ?? "").ToLowerInvariant().Contains("ok"));
                        if (ok != null) Menus.Click(m, ok);
                        else if (m.readyToClose()) m.exitThisMenu();
                    }
                    clicks++;
                    return false;
                }
                case "choose":
                {
                    string ans = Req.Str("choice") ?? Req.Str("item") ?? Req.Str("text");
                    if (ans == null) return Fail("choose needs choice=<index or text>");
                    if (m is LevelUpMenu lu && lu.isProfessionChooser)
                    {
                        var c = ans == "0" ? lu.leftProfession : ans == "1" ? lu.rightProfession : null;
                        if (c == null) return Fail("choose 0 (left) or 1 (right)");
                        if (Menus.Get<bool>(lu, "informationUp") == false || lu.isActive == false) return t > 3 ? Fail("level-up menu not ready") : false;
                        Menus.Click(lu, c);
                        return Done(Out("chosen"));
                    }
                    var res = Menus.TryAnswer(ans);
                    if (res == "wait") return false;
                    if (res != null) return Fail(res);
                    return Done(Out("answered"));
                }
                case "close":
                {
                    if (m is DialogueBox db)
                    {
                        if (db.isQuestion) return Fail("a question is waiting for an answer (sdv_menu choose)");
                        if (db.transitioning) return false;
                        db.characterIndexInDialogue = db.getCurrentString().Length;
                        db.safetyTimer = 0;
                        db.receiveLeftClick(0, 0);
                        if (++clicks > 40) return Fail("dialogue would not close");
                        return false;
                    }
                    if (m is ShopMenu shop && shop.heldItem is Item held)
                    {
                        if (me.addItemToInventoryBool(held)) shop.heldItem = null;
                    }
                    if (!m.readyToClose()) return t > 3 ? Fail("this menu won't close right now") : false;
                    m.exitThisMenu();
                    return Done(Out("closed"));
                }
                case "buy":
                    return Buy(m as ShopMenu);
                case "sell":
                    return Sell(m as ShopMenu);
                case "take":
                    return Take(m);
                case "put":
                    return Put(m as ItemGrabMenu);
                case "type":
                {
                    if (m is NamingMenu nm)
                    {
                        string text = Req.Str("text");
                        if (string.IsNullOrEmpty(text)) return Fail("type needs text");
                        nm.textBox.Text = text;
                        nm.doneNaming?.Invoke(text);
                        return Done(Out("typed"));
                    }
                    return Fail("no text box here");
                }
                case "click":
                {
                    var buttons = Menus.Buttons(m);
                    ClickableComponent target = null;
                    if (Req.Int("index") is int bi && bi >= 0 && bi < buttons.Count) target = buttons[bi];
                    else if (Req.Str("name") != null)
                    {
                        string q = Util.Norm(Req.Str("name"));
                        target = buttons.FirstOrDefault(b => Util.Norm(b.name) == q || Util.Norm(b.label) == q)
                              ?? buttons.FirstOrDefault(b => Util.Norm(b.name).Contains(q) || Util.Norm(b.label).Contains(q) || (b is ClickableTextureComponent ct && Util.Norm(ct.hoverText).Contains(q)));
                    }
                    if (target == null) return Fail("no such button; sdv_menu read lists them");
                    Menus.Click(m, target, Req.Bool("right") ?? false);
                    return Done(Out("clicked", new JObject { ["button"] = target.name ?? target.label }));
                }
            }
            return Fail("unknown menu action " + action + " (read, next, continue, ok, choose, close, buy, sell, take, put, type, click, skip)");
        }

        bool Buy(ShopMenu shop)
        {
            if (shop == null) return Fail("no shop is open");
            if (t < 0.3) return false; // the shop ignores clicks right after opening
            string q = Req.Str("item");
            int count = Math.Max(1, Req.Int("count") ?? 1);
            ISalable item = null;
            if (int.TryParse(q, out int idx) && idx >= 0 && idx < shop.forSale.Count) item = shop.forSale[idx];
            if (item == null)
            {
                string n = Util.Norm(q);
                item = shop.forSale.FirstOrDefault(s => Util.Norm(s.DisplayName) == n) ?? shop.forSale.FirstOrDefault(s => Util.Norm(s.DisplayName).Contains(n));
            }
            if (item == null) return Fail($"the shop doesn't sell '{q}'");
            var me = Game1.player;
            int money0 = ShopMenu.getPlayerCurrencyAmount(me, shop.currency);
            var info = shop.itemPriceAndStock[item];
            // keep = money to leave untouched (a shared wallet: friends spend from it too).
            int keep = Math.Max(0, Req.Int("keep") ?? 0);
            if (keep > 0 && info.Price > 0 && money0 - info.Price * count < keep)
            {
                int fits = Math.Max(0, (money0 - keep) / info.Price);
                if (fits == 0) return Fail($"buying even 1 {item.DisplayName} ({info.Price}g) would leave less than {keep}g (there's {money0}g now)");
                count = fits;
            }
            if (info.Price * count > money0) return Fail($"{count} x {item.DisplayName} costs {info.Price * count}, there's only {money0}g" + (StardewModdingAPI.Context.IsMultiplayer && !Game1.player.team.useSeparateWallets.Value ? " (the wallet is shared: someone else may have just spent)" : ""));
            var m = typeof(ShopMenu).GetMethod("tryToPurchaseItem", BindingFlags.Instance | BindingFlags.NonPublic);
            int bought = 0;
            string problem = null;
            // Buy in stacks the game accepts at once.
            while (bought < count)
            {
                int n = Math.Min(count - bought, Math.Max(1, item.GetSalableInstance().maximumStackSize()));
                int before = ShopMenu.getPlayerCurrencyAmount(me, shop.currency);
                m.Invoke(shop, new object[] { item, null, n, 0, 0 });
                if (ShopMenu.getPlayerCurrencyAmount(me, shop.currency) == before && shop.heldItem == null) { problem = "the shop refused (out of stock, can't carry, or needs a trade item)"; break; }
                if (shop.heldItem is Item held)
                {
                    if (!me.addItemToInventoryBool(held)) { problem = "inventory is full; the rest is held on the cursor and drops when the shop closes"; break; }
                    shop.heldItem = null;
                }
                bought += n;
                if (!shop.itemPriceAndStock.ContainsKey(item)) break;
            }
            int moneyLeft = ShopMenu.getPlayerCurrencyAmount(me, shop.currency);
            if (shop.currency == 0) MoneyWatch.Own += moneyLeft - money0;
            var res = new JObject { ["item"] = item.DisplayName, ["count"] = bought, ["spent"] = money0 - moneyLeft, ["money_before"] = money0, ["money_left"] = moneyLeft, ["problem"] = problem };
            if (keep > 0 && bought < (Req.Int("count") ?? 1)) res["kept"] = $"bought {bought} instead of {Req.Int("count")} to keep {keep}g";
            return Done(Out(bought > 0 ? "bought" : "failed", res));
        }

        bool Sell(ShopMenu shop)
        {
            if (shop == null) return Fail("no shop is open");
            if (t < 0.3) return false;
            var me = Game1.player;
            int slot = Util.FindSlot(me, Req.Str("item"));
            if (slot < 0) return Fail($"no '{Req.Str("item")}' in inventory");
            var it = me.Items[slot];
            if (shop.inventory.highlightMethod != null && !shop.inventory.highlightMethod(it)) return Fail($"this shop doesn't buy {it.DisplayName}");
            int count = Math.Min(Req.Int("count") ?? it.Stack, it.Stack);
            int money0 = me.Money;
            string name = it.DisplayName;
            shop.safetyTimer = 0;
            var c = shop.inventory.inventory[slot];
            if (count >= it.Stack) Menus.Click(shop, c);
            else for (int i = 0; i < count; i++) { shop.safetyTimer = 0; Menus.Click(shop, c, right: true); if (shop.heldItem != null) { /* right click picks up instead of selling in some shops */ break; } }
            if (shop.heldItem is Item held && held != null) { me.addItemToInventoryBool(held); shop.heldItem = null; }
            MoneyWatch.Own += me.Money - money0;
            return Done(Out(me.Money > money0 ? "sold" : "failed", new JObject { ["item"] = name, ["earned"] = me.Money - money0, ["money_now"] = me.Money }));
        }

        bool Take(IClickableMenu m)
        {
            var me = Game1.player;
            if (m is LetterViewerMenu lv)
            {
                var items = Menus.Get<List<ClickableComponent>>(lv, "itemsToGrab");
                int n = 0;
                if (items != null) foreach (var c in items.Where(c => c.item != null).ToList()) { Menus.Click(lv, c); n++; }
                return Done(Out("took", new JObject { ["count"] = n }));
            }
            if (!(m is ItemGrabMenu ig)) return Fail("no chest/container is open");
            if (t < 0.2) return false;
            string q = Req.Str("item") ?? "all";
            var inv = ig.ItemsToGrabMenu.actualInventory;
            var took = new JArray();
            for (int i = 0; i < inv.Count && i < ig.ItemsToGrabMenu.inventory.Count; i++)
            {
                var it = inv[i];
                if (it == null) continue;
                bool want = q == "all" || (int.TryParse(q, out int qi) && qi == i) || Util.Norm(it.DisplayName).Contains(Util.Norm(q));
                if (!want) continue;
                if (!me.couldInventoryAcceptThisItem(it)) { took.Add(new JObject { ["item"] = it.DisplayName, ["problem"] = "inventory full" }); break; }
                string name = it.DisplayName; int st = it.Stack;
                Menus.Click(ig, ig.ItemsToGrabMenu.inventory[i]);
                if (ig.heldItem != null) { var h = ig.heldItem; ig.heldItem = null; if (!me.addItemToInventoryBool(h)) { ig.heldItem = h; break; } }
                took.Add(new JObject { ["item"] = name, ["stack"] = st });
                if (q != "all") break;
            }
            return Done(Out(took.Count > 0 ? "took" : "nothing_taken", new JObject { ["items"] = took }));
        }

        bool Put(ItemGrabMenu ig)
        {
            if (ig == null) return Fail("no chest/container is open");
            if (t < 0.2) return false;
            var me = Game1.player;
            int slot = Util.FindSlot(me, Req.Str("item"));
            if (slot < 0) return Fail($"no '{Req.Str("item")}' in inventory");
            string name = me.Items[slot].DisplayName, id = me.Items[slot].QualifiedItemId;
            int Have() => me.Items.Where(i => i != null && i.QualifiedItemId == id).Sum(i => i.Stack);
            int had = Have();
            Menus.Click(ig, ig.inventory.inventory[slot]);
            // A chest reopens its menu after taking something: what didn't fit is held by the new menu, not the old one
            // (the old one still points at the stack that went in; giving that back would copy it).
            var now = Game1.activeClickableMenu as ItemGrabMenu ?? ig;
            if (now.heldItem != null) { var h = now.heldItem; now.heldItem = null; me.addItemToInventoryBool(h); }
            int moved = had - Have();
            if (moved <= 0) return Done(Out("failed", new JObject { ["detail"] = "the container would not take it (full?)" }));
            return Done(Out("put", new JObject { ["item"] = name, ["count"] = moved }));
        }
    }
}
