using System;
using System.Linq;
using System.Reflection;
using Newtonsoft.Json.Linq;
using UnityEngine;
using Zorro.Core;

namespace ClaubePeak
{
    // Dumps game data that lives in assets rather than code, for the knowledge corpus.
    public static class Knowledge
    {
        public static JArray Items()
        {
            var items = new JArray();
            var db = SingletonAsset<ItemDatabase>.Instance;
            if (db == null || db.itemLookup == null) throw new InvalidOperationException("item database not loaded yet (start a run first)");
            foreach (var kv in db.itemLookup.OrderBy(kv => kv.Key))
            {
                var item = kv.Value;
                if (item == null) continue;
                // One broken prefab must not sink the whole dump; record the error and move on.
                try
                {
                    var actions = new JArray();
                    foreach (var action in item.GetComponents<ItemActionBase>())
                        if (action != null)
                            actions.Add(new JObject { ["type"] = action.GetType().Name, ["fields"] = SimpleFields(action) });
                    // Other gameplay components hint at what an item is (Backpack, RopeSpool, Lantern...).
                    // Missing-script components come back as null.
                    var parts = item.GetComponents<MonoBehaviour>()
                        .Where(c => c != null)
                        .Select(c => c.GetType())
                        .Where(t => t.Assembly == typeof(Item).Assembly && !typeof(ItemActionBase).IsAssignableFrom(t) && t != typeof(Item))
                        .Select(t => t.Name)
                        .Distinct();
                    string name;
                    try { name = item.GetItemName(); } catch { name = item.UIData?.itemName; }
                    items.Add(new JObject
                    {
                        ["id"] = kv.Key,
                        ["name"] = name,
                        ["prefab"] = item.name,
                        ["mass"] = item.mass,
                        ["uses"] = item.totalUses,
                        ["use_time"] = item.usingTimePrimary,
                        ["prompt"] = item.UIData?.mainInteractPrompt,
                        ["actions"] = actions,
                        ["components"] = new JArray(parts),
                    });
                }
                catch (Exception e)
                {
                    items.Add(new JObject { ["id"] = kv.Key, ["prefab"] = item.name, ["error"] = e.GetType().Name + ": " + e.Message });
                }
            }
            return items;
        }

        private static JObject SimpleFields(object o)
        {
            var j = new JObject();
            for (var t = o.GetType(); t != null && t != typeof(ItemActionBase) && t != typeof(MonoBehaviour); t = t.BaseType)
            {
                foreach (var f in t.GetFields(BindingFlags.Public | BindingFlags.Instance | BindingFlags.DeclaredOnly))
                {
                    var ft = f.FieldType;
                    if (!(ft.IsPrimitive || ft.IsEnum || ft == typeof(string))) continue;
                    object v;
                    try { v = f.GetValue(o); } catch { continue; }
                    // Skip ItemAction trigger flags that are off; they're noise.
                    if (v is bool b && !b && t == typeof(ItemAction)) continue;
                    j[f.Name] = v == null ? null : JToken.FromObject(ft.IsEnum ? v.ToString() : v);
                }
            }
            return j;
        }
    }
}
