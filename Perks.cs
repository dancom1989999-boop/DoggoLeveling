// The perks: what they are called and what they do in words, and the three that change the game's hooks and air dash.
// The others are used where they belong: Progress.cs (kills, XP, coins, gas, blades), Plugin.cs (run, jump), Boomerang.cs.
using System;
using System.Collections.Generic;
using System.Reflection;
using System.Reflection.Emit;
using AoQShared;
using HarmonyLib;
using UnityEngine;

namespace DoggoLeveling
{
    internal sealed class PerkInfo
    {
        internal string Id, Group, Name, Text;
        internal bool NeedsBoomerang => Group == Perks.Groups[3];
    }

    internal static class Perks
    {
        internal static readonly string[] Groups = { "Movement", "Gas and blades", "XP and coins", "Boomerang perks" };

        internal static readonly PerkInfo[] All =
        {
            P(0, "run", "Swift Feet", "+4% run speed per level"),
            P(0, "jump", "Strong Legs", "+15% jump height per level"),
            P(0, "rush", "Adrenaline", "+5% run speed per level for 8 seconds after a kill"),
            P(0, "reel", "Fast Cables", "+6% speed per level while your hooks pull you"),
            P(0, "range", "Long Cables", "+10% hook range per level"),
            P(0, "dash", "Quick Dash", "10% less wait between air dashes per level"),
            P(1, "gas", "Gas Saver", "Your gas slowly refills, faster per level"),
            P(1, "killgas", "Second Wind", "A kill gives back 3% gas per level"),
            P(1, "blade", "Whetstone", "Your blades slowly repair, faster per level"),
            P(1, "killblade", "Keen Edge", "10% chance per level that a kill repairs your blades a bit"),
            P(2, "xp", "Fast Learner", "+5% XP per level"),
            P(2, "coins", "Greedy", "+5% coins per level"),
            P(2, "lucky", "Lucky Cut", "5% chance per level of 40 extra coins from a kill"),
            P(2, "bounty", "Bounty", "+10% coins and XP per level from every boss"),
            P(2, "tasks", "Go-Getter", "+10% coins and XP per level from challenges and quests"),
            P(2, "cheap", "Haggler", "New challenges cost 20 coins less per level"),
            P(2, "combo", "Combo Keeper", "+2 seconds per level to keep a combo going"),
            P(3, "boomwait", "Quick Hands", "Throw again 0.3 seconds sooner per level"),
            P(3, "boomfar", "Strong Arm", "+10% throwing distance per level"),
            P(3, "boomwide", "Wide Blade", "+10% wider cut per level")
        };

        private static PerkInfo P(int group, string id, string name, string text) => new PerkInfo { Id = id, Group = Groups[group], Name = name, Text = text };

        private static FieldInfo fRange;
        private static GrapplingHook hooks;
        private static int normalRange, range;

        internal static void Init(Harmony h)
        {
            var me = typeof(Perks);
            fRange = Safe.Field(typeof(GrapplingHook), "maxHookDistance");
            var update = Safe.Method(typeof(GrapplingHook), "Update");
            Safe.Patch(h, update, prefix: Safe.Hook(me, nameof(BeforeHooks)));
            // The trigger that presses something on a board of this mod must not shoot as well.
            Safe.Patch(h, update, prefix: Safe.Hook(me, nameof(NotForMenu)));
            foreach (var gun in new[] { typeof(NetworkFlareGun), typeof(FireFlare) }) Safe.Patch(h, Safe.Method(gun, "Update"), prefix: Safe.Hook(me, nameof(NotForMenu)));
            Safe.Patch(h, update, transpiler: After(nameof(ReelCode)));
            foreach (var name in new[] { "LeftAirJump", "RightAirJump" })
            {
                var m = Safe.Method(typeof(OVRPlayerController), name);
                if (m != null) Safe.Patch(h, AccessTools.EnumeratorMoveNext(m), transpiler: After(nameof(DashCode)));
            }
            if (reelSites != 2 || dashSites < 2) Safe.Log?.LogWarning($"Fast Cables found {reelSites}/2 places, Quick Dash {dashSites}/2");
        }

        // Last, so a mod that sets these speeds itself still works and the perk counts on top.
        private static HarmonyMethod After(string name) { var m = Safe.Hook(typeof(Perks), name); m.priority = Priority.Last; return m; }

        private static bool NotForMenu() => !QuestMenu.Pulled();

        private static void BeforeHooks(GrapplingHook __instance)
        {
            if (fRange == null) return;
            if (!ReferenceEquals(hooks, __instance))
            {
                hooks = __instance;
                normalRange = range = Safe.Get(__instance, fRange, 120);
            }
            int want = Mathf.RoundToInt(normalRange * (1f + 0.1f * Progress.Perk("range")));
            if (want == range) return;
            range = want;
            Safe.Set(__instance, fRange, want);
        }

        private static int reelSites, dashSites;

        private static bool IsNumber(CodeInstruction c, float v) => c.opcode == OpCodes.Ldc_R4 && c.operand is float f && f == v;
        private static bool Calls(CodeInstruction c, string type, string name) =>
            c.opcode == OpCodes.Call && c.operand is MethodInfo m && m.Name == name && m.DeclaringType != null && m.DeclaringType.Name == type;

        // playerTravelSpeed = Mathf.Lerp(playerTravelSpeed, 24 (both hooks) or 18 (one hook), Time.deltaTime * 1)
        private static IEnumerable<CodeInstruction> ReelCode(IEnumerable<CodeInstruction> instructions)
        {
            var code = new List<CodeInstruction>(instructions);
            reelSites = 0;
            for (int i = 8; i + 1 < code.Count; i++)
            {
                if (!Calls(code[i], "Mathf", "Lerp") || !(code[i + 1].operand is FieldInfo f) || f.Name != "playerTravelSpeed") continue;
                for (int j = i - 1; j > i - 7; j--)
                {
                    if (!Calls(code[j], "Time", "get_deltaTime")) continue;
                    // The number, or the number and another mod's call on it.
                    bool pull = IsNumber(code[j - 1], 24f) || IsNumber(code[j - 1], 18f)
                        || code[j - 1].opcode == OpCodes.Call && (IsNumber(code[j - 2], 24f) || IsNumber(code[j - 2], 18f));
                    if (!pull) break;
                    code.Insert(j, new CodeInstruction(OpCodes.Call, AccessTools.Method(typeof(Perks), nameof(Reel))));
                    reelSites++;
                    i++;
                    break;
                }
            }
            return code;
        }

        // yield return new WaitForSeconds(1.6f)
        private static IEnumerable<CodeInstruction> DashCode(IEnumerable<CodeInstruction> instructions)
        {
            var code = new List<CodeInstruction>(instructions);
            for (int i = 2; i < code.Count; i++)
            {
                if (code[i].opcode != OpCodes.Newobj || !(code[i].operand is ConstructorInfo c) || c.DeclaringType != typeof(WaitForSeconds)) continue;
                if (!IsNumber(code[i - 1], 1.6f) && !(code[i - 1].opcode == OpCodes.Call && IsNumber(code[i - 2], 1.6f))) continue;
                code.Insert(i, new CodeInstruction(OpCodes.Call, AccessTools.Method(typeof(Perks), nameof(Dash))));
                dashSites++;
                i++;
            }
            return code;
        }

        public static float Reel(float speed) => speed * (1f + 0.06f * Progress.Perk("reel"));
        public static float Dash(float wait) => wait * (1f - 0.1f * Progress.Perk("dash"));
    }
}
