// XP, levels, coins, perks, daily challenges and achievements. All local, in BepInEx/config/DoggoLeveling/progress.txt.
// Works without Doggo Extras. Progress made in Doggo Extras 1.2.0 is copied over the first time.
// Nothing of the game's own saves or leaderboards is touched.
using System;
using System.Collections.Generic;
using System.IO;
using System.Reflection;
using System.Text;
using AoQShared;
using BepInEx.Configuration;
using HarmonyLib;
using UnityEngine;

namespace DoggoLeveling
{
    internal static class Progress
    {
        private static readonly Dictionary<string, int> n = new Dictionary<string, int>();
        private static bool dirty;
        private static float nextSave, nextBlade;
        internal static ConfigEntry<bool> UsePerks, Messages;
        private static FieldInfo fAbnormal, fAbnormalMulti;

        internal static readonly string[] PerkIds = Array.ConvertAll(Perks.All, p => p.Id);
        internal const int MaxPerk = 5;

        /// <summary>Force above this counts as this: normal swings end here, mods and tracking glitches don't.</summary>
        internal const int TopForce = 1400;

        internal const int TaskXp = 200;
        internal static int TaskCoins => 400 + 40 * Perk("tasks");
        internal static int RefreshCost => 150 - 15 * Perk("cheap");

        internal static List<Award> awards;

        internal static int Get(string k) => n.TryGetValue(k, out int v) ? v : 0;
        private static void Set(string k, int v) { n[k] = v; dirty = true; }
        private static void Add(string k, int v) => Set(k, Get(k) + v);

        internal static float RunMult => (1f + Perk("run") * 0.04f + (Time.time < rushEnds ? Perk("rush") * 0.05f : 0f)) * Frost.Slow * Ctf.Run;
        internal static float JumpMult => Perk("jump") * 0.15f + 1f;
        /// <summary>The perk's level right now: 0 while perks are switched off.</summary>
        internal static int Perk(string id) => UsePerks != null && UsePerks.Value && !Link.Locked && Held() ? Owned(id) : 0;
        private static int heldAt = -1;
        private static bool held;
        /// <summary>A perk works only while the kills made with it don't count for the leaderboard.</summary>
        private static bool Held()
        {
            if (heldAt == Time.frameCount) return held;
            heldAt = Time.frameCount;
            return held = PerkLevels == 0 || FairPlay.Whole && !FairPlay.Counts;
        }
        internal static int Level => Mathf.FloorToInt(Mathf.Sqrt(Get("xp") / 50f)) + 1;
        private static string SaveFile => Path.Combine(Plugin.DataDir, "progress.txt");

        internal static void Init(Harmony h)
        {
            UsePerks = Plugin.Cfg.Bind("Progress", "UsePerks", true, "Use the perks you bought.");
            UsePerks.SettingChanged += (_, __) =>
            {
                if (PerkLevels == 0) return;
                if (UsePerks.Value) Plugin.Say(FairPlay.PerkWarning, true); else Plugin.Say(ScoreGuard.Engaged ? "Perks are off" : "Perks are off. Kills count for the leaderboard in 30 seconds");
            };
            Notice.Init();
            Messages = Plugin.Cfg.Bind("Progress", "ShowMessages", true, "Show levels, finished challenges and achievements while you play.");
            fAbnormal = Safe.Field(typeof(TitanAI), "abnormal");
            fAbnormalMulti = Safe.Field(typeof(TitanAI_Multi), "abnormal");
            foreach (var place in new[] { "SoloLeveling", "DoggoExtras" })       // the mod's first name, then where it came from
            {
                string old = Path.Combine(Path.Combine(BepInEx.Paths.ConfigPath, place), "progress.txt");
                if (!File.Exists(SaveFile) && File.Exists(old)) File.Copy(old, SaveFile);
            }
            if (File.Exists(SaveFile))
                foreach (var line in File.ReadAllLines(SaveFile))
                {
                    int eq = line.IndexOf('=');
                    if (eq > 0 && int.TryParse(line.Substring(eq + 1), out int v)) n[line.Substring(0, eq)] = v;
                }
            if (!n.ContainsKey("earned"))            // saves from before 1.3.0 didn't count this
            {
                int all = Get("coins");
                foreach (var id in PerkIds) for (int l = Owned(id); l > 0; l--) all += Cost(l);
                Set("earned", all);
            }
            foreach (var old in new[] { "own_fox_forest", "own_fox_beach" })     // no longer in the shop
                if (n.Remove(old)) Refund(Skins.Cost);
            // All kills with this mod so far were kept off the leaderboard, so they stay off.
            if (!n.ContainsKey(FairPlay.HeldKey)) Set(FairPlay.HeldKey, Get("kills"));
            if (Get("best_force") > TopForce) Set("best_force", TopForce);
            awards = Goals.Awards();
            CheckAwards(false);                      // an old save can reach many new awards at once: no pop-up for each
            foreach (var m in new[] { "OnlineBossKill", "OfflineBossKill" })
                Safe.Patch(h, Safe.Method(typeof(Timer), m), postfix: Safe.Hook(typeof(Progress), nameof(BossPostfix)));
            DoggoLeveling.Records.Hook(h);
            foreach (var m in new[] { "ResetPlayer", "LoadCurrent" })
                Safe.Patch(h, Safe.Method(typeof(LoadCurrentScene), m), postfix: Safe.Hook(typeof(Progress), nameof(DeathPostfix)));
        }

        private static void Tell(string s) { if (Messages.Value) Plugin.Show(s); }

        // ---- things that happen ----

        /// <summary>I killed this titan.</summary>
        internal static void Kill(Component t, string thrown)
        {
            try
            {
                bool crawler = t is CrawlerAI || t is CrawlerAIMulti, solo = t is TitanAI || t is CrawlerAI;
                bool abnormal = t is TitanAI ? Safe.Get(t, fAbnormal, false) : t is TitanAI_Multi && Safe.Get(t, fAbnormalMulti, false);
                // A boomerang or a spear has no blade force of its own.
                int force = thrown != null ? 0 : Mathf.RoundToInt(Mathf.Max(StaticVariables.leftForce, StaticVariables.rightForce));
                Count("kills");
                Games.MyKill();
                Count(solo ? "solo" : "online");
                if (thrown != null) Count(thrown);          // "boom" or "spear"
                Count(crawler ? "crawlers" : abnormal ? "abnormals" : "normals");

                Add("life", 1);
                Best("best_life", Get("life"));
                TaskBest("life", Get("life"));
                string kind = crawler ? "life_cr" : abnormal ? "life_ab" : "life_no";
                Add(kind, 1);
                TaskBest(kind, Get(kind));
                TaskBest("mix", Mathf.Min(Get("life_cr"), Mathf.Min(Get("life_ab"), Get("life_no"))));
                Best("best_" + kind, Get(kind));
                Best("best_mix", Mathf.Min(Get("life_cr"), Mathf.Min(Get("life_ab"), Get("life_no"))));

                if (force < 50000)                                   // not with Instant Kill
                {
                    force = Mathf.Min(force, TopForce);
                    Best("best_force", force);
                    TaskBest("force", force);
                    if (force >= 600) { Add("hard_kills", 1); Task("hard", 1); }
                    if (force >= 1000) Task("heavy", 1);
                    if (force >= 1200) Add("huge", 1);
                }

                float now = Time.time;
                if (now - lastKill <= 3f) Count("doubles");
                if (now - lastKill <= 5f && now - killBefore <= 5f) Add("triples", 1);
                killBefore = lastKill;
                lastKill = now;
                recent.Enqueue(now);
                while (now - recent.Peek() > 120f) recent.Dequeue();
                Best("best_rush", recent.Count);
                TaskBest("rush", recent.Count);
                combo = now < comboEnds ? combo + 1 : 1;
                comboEnds = now + 10f + 2f * Perk("combo");
                Best("best_combo", combo);
                TaskBest("combo", combo);

                int xp = crawler ? 12 : abnormal ? 15 : 10;
                Task("xp", xp);
                // Coins: 10 for a titan, 12 for a crawler, 15 for an abnormal; 5 more for a hard cut, and 1 more for each kill in a row, up to 10.
                Earn(xp, xp + (force >= 600 && force < 50000 ? HardCoins : 0) + Mathf.Min(combo - 1, ComboCoins));
                Style(thrown);
                KillPerks();
                Extra.Kill(t.transform.position + Vector3.up * 6f);
                Pets.Cheer();
                CheckAwards();
            }
            catch (Exception e) { Safe.WarnOnce("progress", "progress: " + e.Message); }
        }

        internal const int KillCoins = 10, HardCoins = 5, ComboCoins = 10, LuckyCoins = 25, LevelCoins = 100, BossCoins = 150;
        private static int combo;
        private static float comboEnds, lastKill = -100f, killBefore = -100f, rushEnds;
        private static readonly Queue<float> recent = new Queue<float>();       // when the kills of the last 2 minutes were

        /// <summary>For awards only: how and when you got the kill.</summary>
        private static void Style(string thrown)
        {
            if (thrown == null)
            {
                if (StaticVariables.leftHooked && StaticVariables.rightHooked) Add("hooked", 1);
                if (StaticVariables.leftGas <= 0f && StaticVariables.rightGas <= 0f) Add("dry", 1);
                if (StaticVariables.leftBladeHealth == 1 || StaticVariables.rightBladeHealth == 1) Add("worn", 1);
            }
            var now = DateTime.Now;
            if (now.Hour < 5) Add("night", 1);
            else if (now.Hour < 8) Add("early", 1);

            int today = (now.Date - new DateTime(2020, 1, 1)).Days, last = Get("last_day");
            if (last != today)
            {
                Set("last_day", today);
                Add("days", 1);
                Set("streak", last == today - 1 ? Get("streak") + 1 : 1);
                Best("best_streak", Get("streak"));
                Set("day_kills", 0);
            }
            Add("day_kills", 1);
            Best("best_day", Get("day_kills"));
        }

        private static void KillPerks()
        {
            if (Perk("rush") > 0) rushEnds = Time.time + 8f;
            if (Perk("killgas") > 0) AddGas(6f * Perk("killgas"));
            if (UnityEngine.Random.value < 0.1f * Perk("killblade")) RepairBlades();
            if (UnityEngine.Random.value >= 0.05f * Perk("lucky")) return;
            Pay(LuckyCoins);
            Add("lucky", 1);
            Tell($"Lucky! +{LuckyCoins} coins");
        }

        /// <summary>How many titans one throw or one spear got.</summary>
        internal static void MostHits(string stat, int hits) { if (hits <= Get(stat)) return; Set(stat, hits); CheckAwards(); }

        private static void Count(string stat) { Add(stat, 1); Task(stat, 1); }
        private static void BossPostfix() { Add("bosses", 1); Task("boss", 1); Earn(150 + 30 * Perk("bounty"), BossCoins + BossCoins / 5 * Perk("bounty")); CheckAwards(); }

        private static void DeathPostfix()
        {
            combo = 0;
            DoggoLeveling.Records.Died();
            foreach (var k in new[] { "life", "life_cr", "life_ab", "life_no" }) if (Get(k) != 0) Set(k, 0);
        }

        internal const int WinXp = 300, WinCoins = 500;
        private static float nextWin;

        /// <summary>My team won a game. At most once a minute, so quick games over and over don't pay.</summary>
        internal static void WonGame()
        {
            if (Time.unscaledTime < nextWin) return;
            nextWin = Time.unscaledTime + 60f;
            Add("wins", 1);
            int coins = Get("coins"), xp = Get("xp");
            Earn(WinXp, WinCoins);
            Plugin.Show($"Your team won! +{Get("coins") - coins:N0} coins, +{Get("xp") - xp:N0} XP");
            CheckAwards();
        }

        private static float nextRoomPay;
        /// <summary>Coins for a room of the dungeon: 80 for the first, 20 more for each next one, up to 460. Three times that with a mini boss.</summary>
        internal static int RoomCoins(int room) => 60 + 20 * Mathf.Clamp(room, 1, 20);

        /// <summary>The best room on easy, normal and nightmare.</summary>
        internal static readonly string[] Records = { "dg_best_easy", "dg_best_normal", "dg_best_nightmare" };

        /// <summary>Coins from a treasure chest.</summary>
        internal static void Found(int coins) { Earn(0, coins); CheckAwards(); }

        /// <summary>Coins from another player: no bonus on them.</summary>
        internal static void Gift(int coins) { Add("coins", coins); Best("best_coins", Get("coins")); CheckAwards(); }

        /// <summary>A room of the dungeon is cleared and I was in it.</summary>
        internal static void DungeonRoom(int room, bool boss, int hard)
        {
            if (Time.unscaledTime < nextRoomPay || room < 1) return;
            nextRoomPay = Time.unscaledTime + 8f;
            int k = boss ? 3 : 1, coins = Get("coins"), xp = Get("xp");
            Add("dungeon_rooms", 1);
            Best("dungeon_best", room);
            Best(Records[Mathf.Clamp(hard, 0, 2)], room);
            if (room >= Rooms.Last) Add("dragons", 1);
            if (boss) Add("minibosses", 1);
            Earn(Rooms.Coins((60 + 20 * Mathf.Min(room, 20)) * k, hard), Rooms.Coins((RoomCoins(room) * k + (room >= Rooms.Last ? 5000 : 0)) * (Extra.Skill(Extra.Coins) >= 2 ? 115 : 100) / 100, hard));
            Plugin.Show($"Room {room} cleared! +{Get("coins") - coins:N0} coins, +{Get("xp") - xp:N0} XP");
            CheckAwards();
        }

        /// <summary>A wave of zombies (mode 1) or of the castle (2) is over and I was in it.</summary>
        internal static void Wave(int mode, int wave, bool boss, int hard, bool won)
        {
            if (Time.unscaledTime < nextRoomPay || wave < 1) return;
            nextRoomPay = Time.unscaledTime + 6f;
            int coins = Get("coins"), xp = Get("xp"), pay = (40 + 20 * Mathf.Min(wave, 15)) * (boss ? 3 : 1);
            Add("waves", 1);
            Best(mode == 1 ? "zombie_best" : "castle_best", wave);
            if (won) Add("castles", 1);
            if (boss) Add("minibosses", 1);
            Earn(Rooms.Coins(pay, hard), Rooms.Coins((pay + (won ? 3000 : 0)) * (Extra.Skill(Extra.Coins) >= 2 ? 115 : 100) / 100, hard));
            Plugin.Show($"Wave {wave} done! +{Get("coins") - coins:N0} coins, +{Get("xp") - xp:N0} XP");
            CheckAwards();
        }

        /// <summary>I knocked someone out in paintball.</summary>
        internal static void PaintKnockout() { Add("paint_kos", 1); CheckAwards(); }

        private static float nextFrost;
        private static string lastBoss;

        /// <summary>A boss was beaten while I was in the server.</summary>
        internal static void WonFrost(string which, string name)
        {
            if (which == lastBoss && Time.unscaledTime < nextFrost) return;       // the same one twice: that is one win
            lastBoss = which;
            nextFrost = Time.unscaledTime + 60f;
            DoggoLeveling.Records.Won(which);
            bool hard = Frost.Hard;
            Add(which, 1);
            Add("all_bosses", 1);
            if (hard) Add("hard_" + which, 1);
            int coins = Get("coins"), xp = Get("xp");
            Earn(hard ? 7000 : Frost.WinXp, hard ? Frost.WinCoins * 5 / 2 : Frost.WinCoins);
            if (Games.Host) Frost.Won();
            Plugin.Show($"{name} beaten{(hard ? " on hard" : "")}! +{Get("coins") - coins:N0} coins, +{Get("xp") - xp:N0} XP");
            CheckAwards();
        }

        private static void Best(string k, int v) { if (v > Get(k)) Set(k, v); }

        private static void Earn(int xp, int coins)
        {
            int before = Level;
            Add("xp", Mathf.RoundToInt(xp * (1f + 0.1f * Perk("xp") + 0.1f * Extra.Prestige)));
            // Whole coins only; the bonus is kept in hundredths until it makes one.
            Add("cents", coins * (100 + 20 * Perk("coins") + 10 * Extra.Prestige + (Extra.Skill(Extra.Coins) >= Extra.Nodes ? 10 : 0)));
            Pay(Get("cents") / 100);
            Set("cents", Get("cents") % 100);
            if (Level <= before) return;
            Pay(LevelCoins);
            Tell($"Level {Level}! +{LevelCoins} coins");
        }

        private static void Pay(int coins) { Add("coins", coins); Add("earned", coins); Best("best_coins", Get("coins")); }
        private static void Refund(int coins) { Add("coins", coins); Set("spent", Mathf.Max(0, Get("spent") - coins)); }

        internal static bool Spend(int cost)
        {
            if (Get("coins") < cost) { Plugin.Say($"Costs {cost} coins, you have {Get("coins")}", true); return false; }
            Add("coins", -cost);
            Add("spent", cost);
            return true;
        }

        internal static void Unlock(string id) => Set(id, 1);
        internal static void Put(string k, int v) => Set(k, v);

        private static readonly Dictionary<string, string> perkKeys = new Dictionary<string, string>();
        /// <summary>The perk's level in the save. Its name there is put together only once: this is asked for dozens of times in a frame.</summary>
        internal static int Owned(string perk)
        {
            if (!perkKeys.TryGetValue(perk, out string key)) perkKeys[perk] = key = "perk_" + perk;
            return Get(key);
        }
        internal static int PerkLevels { get { int c = 0; foreach (var p in PerkIds) c += Owned(p); return c; } }
        /// <summary>How many perks are at this level or higher.</summary>
        internal static int PerksAt(int level) { int c = 0; foreach (var p in PerkIds) if (Owned(p) >= level) c++; return c; }

        /// <summary>What a level costs: 100 for the first, 200 for the second, and so on.</summary>
        internal static int Cost(int level) => 100 * level;

        internal static void Buy(string id)
        {
            int have = Owned(id);
            bool first = PerkLevels == 0;
            if (have >= MaxPerk || !Spend(Cost(have + 1))) return;
            Set("perk_" + id, have + 1);
            if (first && UsePerks.Value) Plugin.Say(FairPlay.PerkWarning, true); else Plugin.Say($"Now level {have + 1} of {MaxPerk}");
            CheckAwards();
        }

        /// <summary>Takes one level off and gives back what it cost.</summary>
        internal static void Remove(string id)
        {
            int have = Owned(id);
            if (have <= 0) return;
            Set("perk_" + id, have - 1);
            Refund(Cost(have));
            Plugin.Say($"Removed. {Cost(have)} coins back");
        }

        internal static void RemoveAll()
        {
            int back = 0;
            foreach (var id in PerkIds)
            {
                for (int l = Owned(id); l > 0; l--) back += Cost(l);
                Set("perk_" + id, 0);
            }
            Refund(back);
            Plugin.Say(back > 0 ? $"All perks removed. {back} coins back" : "You have no perks", back == 0);
        }

        /// <summary>Everything back to the start. The old save is kept next to it, in case it was a mistake.</summary>
        internal static void Reset()
        {
            dirty = true;
            Save();
            File.Copy(SaveFile, Path.Combine(Plugin.DataDir, "progress-before-reset.txt"), true);
            int held = Get(FairPlay.HeldKey);            // a reset must not put unfair kills on the leaderboard
            n.Clear();
            Set(FairPlay.HeldKey, held);
            combo = 0;
            comboEnds = 0f;
            lastKill = killBefore = -100f;
            rushEnds = 0f;
            recent.Clear();
            Set("earned", 0);
            Set("xp", 0);                                // never an empty file, so older saves aren't picked up again
            Save();
            Plugin.Say("Everything is reset. You start at level 1");
        }

        /// <summary>Keeps a copy of the save as it is now.</summary>
        internal static void Backup(string name)
        {
            dirty = true;
            Save();
            File.Copy(SaveFile, Path.Combine(Plugin.DataDir, name), true);
        }

        private static readonly string[] NotStats = { "xp", "coins", "cents", "period", "pick", "goal", "task", "done", "perk_", "own_", "dg_", "wear_", "got_", "off_", "paid_", "lb_", "skill_", "prestige", "q_", "clan_", "gift_", "rush_best" };

        /// <summary>A change by an admin: me with Doggo Control, or a player I allowed (Admin.cs). Returns what happened.</summary>
        internal static string Change(string what, int amount, string award)
        {
            amount = Mathf.Clamp(amount, -1000000, 1000000);
            switch (what)
            {
                case "coins":
                    int coins = Mathf.Clamp(Get("coins") + amount, 0, 100000000), by = coins - Get("coins");
                    Set("coins", coins);
                    return by >= 0 ? $"{by:N0} coins added" : $"{-by:N0} coins removed";
                case "level":
                    int level = Mathf.Clamp(Level + amount, 1, 1000);
                    Set("xp", 50 * (level - 1) * (level - 1));
                    CheckAwards();
                    return "level is now " + level;
                case "coinsto":                          // exactly this many
                    Set("coins", Mathf.Max(0, amount));
                    return $"coins are now {Get("coins"):N0}";
                case "levelto":
                    Set("xp", 50 * (Mathf.Clamp(amount, 1, 1000) - 1) * (Mathf.Clamp(amount, 1, 1000) - 1));
                    CheckAwards();
                    return "level is now " + Level;
                case "stats":
                    Backup("progress-before-change.txt");
                    foreach (var k in new List<string>(n.Keys))
                        if (k.StartsWith("off_", StringComparison.Ordinal) || !Array.Exists(NotStats, x => k.StartsWith(x, StringComparison.Ordinal))) n.Remove(k);
                    Set("earned", 0);                    // must stay there, or it is worked out from the coins again
                    return "all stats removed";
                case "awards":
                    Backup("progress-before-change.txt");
                    foreach (var a in awards) TakeAward(a);
                    return "all awards removed";
                case "take":
                case "give":
                    var one = awards.Find(a => a.Id == award);
                    if (one == null) return "that award does not exist";
                    if (what == "take") { TakeAward(one); return $"award removed: {one.Name}"; }
                    n.Remove("off_" + one.Id);
                    Set("got_" + one.Id, 1);
                    Reward(one);
                    return $"award given: {one.Name}";
                case "perks":
                    Backup("progress-before-change.txt");
                    foreach (var id in PerkIds) Set("perk_" + id, 0);
                    return "all perks removed";
                case "boomerang":
                case "spear":
                    Set("own_" + what, amount > 0 ? 1 : 0);
                    return (what == "spear" ? "thunder spears " : "boomerang ") + (amount > 0 ? "given" : "removed");
                case "xp":
                    int xp = Mathf.Clamp(Get("xp") + amount, 0, 49900050), more = xp - Get("xp");
                    Set("xp", xp);
                    CheckAwards();
                    return more >= 0 ? $"{more:N0} XP added" : $"{-more:N0} XP removed";
                case "perk":                             // amount = the level it should have
                    var perk = Array.Find(Perks.All, p => p.Id == award);
                    if (perk == null) return "that perk does not exist";
                    Set("perk_" + perk.Id, Mathf.Clamp(amount, 0, MaxPerk));
                    return $"{perk.Name} is now level {Get("perk_" + perk.Id)}";
                case "allperks":
                    foreach (var id in PerkIds) Set("perk_" + id, MaxPerk);
                    return "every perk is at its top level";
                case "allawards":
                    foreach (var a in awards) if (!a.Got) { n.Remove("off_" + a.Id); Set("got_" + a.Id, 1); Set("paid_" + a.Id, 1); }
                    return "all awards given, without their coins";
                case "item":                             // amount 1 = give, 0 = take away
                    var item = Admin.Items.Find(i => i.Key == award);
                    if (item == null) return "that does not exist in this version";
                    Set(item.Key, amount > 0 ? 1 : 0);
                    if (amount > 0 && Array.Exists(Wear.Capes, c => c.Key == award && c.Price == 0)) return item.Name + " given as a reward! Put it on in the Shop, Custom capes";
                    return item.Name + (amount > 0 ? " given" : " removed");
                case "kind":                             // everything of one kind: pets, handles, blades, capes
                    int count = 0;
                    foreach (var i in Admin.Items) if (i.Kind == award) { Set(i.Key, amount > 0 ? 1 : 0); count++; }
                    return count == 0 ? "that does not exist in this version" : $"{count} {award.ToLowerInvariant()} {(amount > 0 ? "given" : "removed")}";
                case "swap":
                    Add("coins", RefreshCost);
                    Refresh();
                    return "three new challenges";
                case "all":
                    Reset();
                    return "everything reset";
            }
            return "this version of DoggoLeveling can't do that";
        }

        /// <summary>If the stats already reach it, it would be back with the next kill. So it stays off until the stats start over.</summary>
        private static void TakeAward(Award a)
        {
            n.Remove("got_" + a.Id);
            dirty = true;
            if (a.Done) Set("off_" + a.Id, 1);
        }

        // ---- challenges: three at a time, new ones at midnight and at noon, or right away for coins ----

        private static int Period => (int)(DateTime.Now.Date - new DateTime(2020, 1, 1)).TotalDays * 2 + (DateTime.Now.Hour >= 12 ? 1 : 0);

        internal static string TimeLeft()
        {
            var now = DateTime.Now;
            var left = now.Date.AddHours(now.Hour >= 12 ? 24 : 12) - now;
            return left.Hours > 0 ? $"{left.Hours}h {left.Minutes}m" : left.Minutes > 0 ? $"{left.Minutes}m" : "less than a minute";
        }

        private static Challenge At(int slot)
        {
            int key = Get("pick" + slot);
            foreach (var c in Goals.Challenges) if (c.Key == key) return c;
            return null;
        }

        private static void Fresh()
        {
            if (Get("period") == Period && At(0) != null && At(1) != null && At(2) != null) return;
            Deal();
            Set("period", Period);
        }

        /// <summary>Three different kinds, none of them the same kind as one that is there now.</summary>
        private static void Deal()
        {
            var from = new List<Challenge>(Goals.Challenges);
            for (int i = 0; i < 3; i++) from.Remove(At(i));
            if (!Boomerang.Owned) from.RemoveAll(c => c.Id == "boom");
            if (!Spears.Owned) from.RemoveAll(c => c.Id == "spear");
            var r = new System.Random();
            for (int i = 0; i < 3; i++)
            {
                var c = from[r.Next(from.Count)];
                from.Remove(c);
                Set("pick" + i, c.Key);
                Set("goal" + i, c.Goals[r.Next(c.Goals.Length)]);
                Set("task" + i, 0);
                Set("done" + i, 0);
            }
        }

        internal static void Refresh()
        {
            Fresh();
            if (!Spend(RefreshCost)) return;
            Deal();
            Add("refreshes", 1);
            Plugin.Say("Three new challenges");
            CheckAwards();
        }

        private static void Task(string id, int add) => Move(id, v => v + add);
        private static void TaskBest(string id, int value) => Move(id, v => Mathf.Max(v, value));

        private static void Move(string what, Func<int, int> change)
        {
            Fresh();
            for (int i = 0; i < 3; i++)
            {
                if (At(i).Id != what || Get("done" + i) == 1) continue;
                int v = change(Get("task" + i));
                if (v != Get("task" + i)) Set("task" + i, v);
                if (v < Get("goal" + i)) continue;
                Set("done" + i, 1);
                Add("challenges", 1);
                if (Get("done0") + Get("done1") + Get("done2") == 3) Add("sweeps", 1);
                Tell($"Challenge done! +{TaskCoins} coins");
                Earn(TaskXp, TaskCoins);
            }
        }

        internal static string TaskText(int slot) { Fresh(); return At(slot).Say(Get("goal" + slot)); }

        internal static float TaskPart(int slot)
        {
            Fresh();
            return Get("done" + slot) == 1 ? 1f : Mathf.Clamp01(Get("task" + slot) / (float)Get("goal" + slot));
        }

        internal static string TaskCount(int slot)
        {
            Fresh();
            return Get("done" + slot) == 1 ? "Done" : $"{Get("task" + slot)} / {Get("goal" + slot)}";
        }

        // ---- awards ----

        private static void CheckAwards(bool tell = true)
        {
            int sum = 0;
            List<string> names = null;
            foreach (var a in awards)
            {
                if (a.Got)
                {
                    if (Get(a.PaidKey) == 0) late += Reward(a);          // from before awards gave coins
                    continue;
                }
                if (!a.Done || Get("off_" + a.Id) == 1) continue;
                Set("got_" + a.Id, 1);
                int coins = Reward(a);
                if (!tell) { late += coins; continue; }
                sum += coins;
                (names ?? (names = new List<string>())).Add(a.Name);
            }
            if (names == null || !Messages.Value) return;
            AwardPopup.Add(names);
            if (sum > 0) Plugin.Show($"+{sum:N0} coins");
        }

        private static int late;             // coins for awards from before, told once you are in a level

        private static int Reward(Award a)
        {
            if (Get(a.PaidKey) == 1) return 0;
            Set(a.PaidKey, 1);
            Pay(a.Coins);
            return a.Coins;
        }

        internal static int AwardsGot { get { int c = 0; if (awards != null) foreach (var a in awards) if (a.Got) c++; return c; } }

        // ---- perks at work, saving ----

        internal static void Tick()
        {
            if (late > 0 && Time.timeSinceLevelLoad > 8f && PlayerManager.instance != null && PlayerManager.instance.scorePopup != null)
            {
                Plugin.Show($"Awards give coins now! +{late:N0} for yours");
                late = 0;
            }
            int gas = Perk("gas"), blade = Perk("blade");
            if (gas > 0) AddGas(gas * 0.6f * Time.deltaTime);
            if (blade > 0 && Time.time > nextBlade)
            {
                nextBlade = Time.time + 40f / blade;
                RepairBlades();
            }
            if (dirty && Time.unscaledTime > nextSave) { nextSave = Time.unscaledTime + 15f; CheckAwards(); Save(); }
        }

        private const float FullGas = 200f, Restart = 8f;
        private static bool leftDry, rightDry;

        // The game marks an empty tank and only a refill station takes that mark off, so gas added here would be useless.
        // The mark goes once there is enough for a short boost; not sooner, or the boost would only stutter.
        private static void AddGas(float amount)
        {
            if (StaticVariables.leftGas <= 0f) leftDry = true;
            if (StaticVariables.rightGas <= 0f) rightDry = true;
            if (StaticVariables.leftGas < FullGas) StaticVariables.leftGas = Mathf.Min(FullGas, Mathf.Max(0f, StaticVariables.leftGas) + amount);
            if (StaticVariables.rightGas < FullGas) StaticVariables.rightGas = Mathf.Min(FullGas, Mathf.Max(0f, StaticVariables.rightGas) + amount);
            if (leftDry && StaticVariables.leftGas >= Restart) { leftDry = false; StaticVariables.outOfLeftGas = false; }
            if (rightDry && StaticVariables.rightGas >= Restart) { rightDry = false; StaticVariables.outOfRightGas = false; }
        }

        private static void RepairBlades()
        {
            if (!StaticVariables.leftBladeEmpty && StaticVariables.leftBladeHealth > 0 && StaticVariables.leftBladeHealth < 6) StaticVariables.leftBladeHealth++;
            if (!StaticVariables.rightBladeEmpty && StaticVariables.rightBladeHealth > 0 && StaticVariables.rightBladeHealth < 6) StaticVariables.rightBladeHealth++;
        }

        internal static void Save()
        {
            if (!dirty) return;
            var l = new List<string>();
            foreach (var kv in n) l.Add(kv.Key + "=" + kv.Value);
            string tmp = SaveFile + ".tmp";
            File.WriteAllLines(tmp, l.ToArray());
            File.Copy(tmp, SaveFile, true);          // a crash while writing never leaves half a save
            File.Delete(tmp);
            dirty = false;
        }
    }
}
