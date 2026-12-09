using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;

namespace MysteryGame.Tests
{
    /// <summary>
    /// PR #9 playtest ("checked everything again"): a condition that waits
    /// for a flag or an item nothing ever produces is a dead end the player
    /// cannot see. Walks every authored asset by type, not by YAML text.
    /// </summary>
    public class StoryReachabilityTests
    {
        private static readonly string[] Folders = { "Assets/Data", "Assets/Resources" };

        /// <summary>Flags whose names the engine builds at run time.</summary>
        private static readonly string[] EnginePrefixes =
        {
            "mini_event.", "deduction.", "reward.", "companion.", "evidence.", "dialogue.", "ending."
        };

        private sealed class Found
        {
            public readonly Dictionary<string, HashSet<string>> RequiredFlags = new Dictionary<string, HashSet<string>>();
            public readonly Dictionary<string, HashSet<string>> RequiredItems = new Dictionary<string, HashSet<string>>();
            public readonly HashSet<string> ProducedFlags = new HashSet<string>();
            public readonly HashSet<string> ProducedItems = new HashSet<string>();
        }

        private static void Add(Dictionary<string, HashSet<string>> map, string key, string where)
        {
            if (string.IsNullOrWhiteSpace(key)) return;
            if (!map.TryGetValue(key, out HashSet<string> set)) map[key] = set = new HashSet<string>();
            set.Add(where);
        }

        private static void Walk(object value, string where, Found found, int depth)
        {
            if (value == null || depth > 12) return;
            switch (value)
            {
                case ConditionRule rule:
                    if (rule.type == ConditionType.HasFlag) Add(found.RequiredFlags, rule.targetId, where);
                    if (rule.type == ConditionType.HasItem) Add(found.RequiredItems, rule.targetId, where);
                    return;
                case ActionCommand action:
                    if (action.type == ActionType.SetFlag && !string.IsNullOrWhiteSpace(action.targetId))
                        found.ProducedFlags.Add(action.targetId);
                    if (action.type == ActionType.AddItem && !string.IsNullOrWhiteSpace(action.targetId))
                        found.ProducedItems.Add(action.targetId);
                    return;
                case string _:
                    return;
                case IList list:
                    foreach (object item in list) Walk(item, where, found, depth + 1);
                    return;
            }

            Type type = value.GetType();
            if (type.IsPrimitive || type.IsEnum || (depth > 0 && value is UnityEngine.Object)) return;

            foreach (FieldInfo field in type.GetFields(BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic))
            {
                bool serialized = field.IsPublic || field.GetCustomAttribute<SerializeField>() != null;
                if (!serialized || field.IsNotSerialized) continue;
                object child = field.GetValue(value);
                if (field.FieldType == typeof(string))
                {
                    string text = child as string;
                    switch (field.Name)
                    {
                        case "solvedFlag":
                        case "offeringGivenFlag":
                        case "enteredFlag":
                            if (!string.IsNullOrWhiteSpace(text)) found.ProducedFlags.Add(text);
                            break;
                        case "revealFocusWhenFlag":
                            Add(found.RequiredFlags, text, where + "." + field.Name);
                            break;
                    }
                    continue;
                }

                Walk(child, where, found, depth + 1);
            }
        }

        private static Found Collect()
        {
            Found found = new Found();
            foreach (string guid in AssetDatabase.FindAssets("t:ScriptableObject", Folders))
            {
                string path = AssetDatabase.GUIDToAssetPath(guid);
                foreach (UnityEngine.Object asset in AssetDatabase.LoadAllAssetsAtPath(path))
                {
                    if (asset is ScriptableObject so) Walk(so, Path.GetFileNameWithoutExtension(path), found, 0);
                }
            }

            return found;
        }

        private static string ScriptsText()
        {
            return string.Join("\n", Directory.GetFiles("Assets/Scripts", "*.cs", SearchOption.AllDirectories)
                                              .Select(File.ReadAllText));
        }

        [Test]
        public void EveryFlagAConditionWaitsForIsSetSomewhere()
        {
            Found found = Collect();
            string code = ScriptsText();
            List<string> dead = new List<string>();
            foreach (KeyValuePair<string, HashSet<string>> pair in found.RequiredFlags)
            {
                string flag = pair.Key;
                if (found.ProducedFlags.Contains(flag)) continue;
                if (EnginePrefixes.Any(p => flag.StartsWith(p, StringComparison.Ordinal))) continue;
                if (code.Contains("\"" + flag + "\"")) continue;
                dead.Add(flag + " <- " + string.Join(", ", pair.Value.OrderBy(s => s)));
            }

            Assert.That(dead, Is.Empty, "conditions wait for flags nothing sets:\n" + string.Join("\n", dead));
            Assert.That(found.RequiredFlags.Count, Is.GreaterThan(30), "the walker found the conditions");
        }

        [Test]
        public void EveryItemAConditionWaitsForCanBeObtained()
        {
            Found found = Collect();
            string code = ScriptsText();
            List<string> dead = new List<string>();
            foreach (KeyValuePair<string, HashSet<string>> pair in found.RequiredItems)
            {
                if (found.ProducedItems.Contains(pair.Key) || code.Contains("\"" + pair.Key + "\"")) continue;
                dead.Add(pair.Key + " <- " + string.Join(", ", pair.Value.OrderBy(s => s)));
            }

            Assert.That(dead, Is.Empty, "conditions wait for items nothing gives:\n" + string.Join("\n", dead));
            Assert.That(found.RequiredItems.Count, Is.GreaterThan(3), "the walker found the item conditions");
        }

        [Test]
        public void EveryItemThePlayerCanGetHasAnItemEntry()
        {
            Found found = Collect();
            HashSet<string> known = new HashSet<string>();
            foreach (string guid in AssetDatabase.FindAssets("t:ScriptableObject", new[] { "Assets/Data/Items" }))
            {
                known.Add(Path.GetFileNameWithoutExtension(AssetDatabase.GUIDToAssetPath(guid)));
            }

            List<string> missing = found.ProducedItems.Where(i => !known.Contains(i)).OrderBy(i => i).ToList();
            Assert.That(missing, Is.Empty, "items given with no Assets/Data/Items entry: " + string.Join(", ", missing));
        }
    }
}
