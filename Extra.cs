// More to do with levels and coins: prestige, daily and weekly quests, a skill tree, hats, trails, kill effects and titles,
// giving coins to others, and clans. The same numbers, save names and messages as extra.c of the Quest version.
using System;
using System.Collections.Generic;
using System.Text;
using AoQShared;
using Photon.Pun;
using Prefabs.WarhammerTitan.Scripts;
using UnityEngine;
using Object = UnityEngine.Object;
using PunPlayer = Photon.Realtime.Player;

namespace DoggoLeveling
{
    internal static class Extra
    {
        internal static int Today => (int)(DateTime.Now.Date - new DateTime(2020, 1, 1)).TotalDays;
        private static int Week => (Today + 2) / 7;      // 1 January 2020 was a Wednesday: weeks start on Monday

        // ---- prestige ----

        internal const int PrestigeLevel = 50, PrestigeMost = 10;
        internal static int Prestige => Mathf.Clamp(Progress.Get("prestige"), 0, PrestigeMost);

        internal static void PrestigeUp()
        {
            if (Prestige >= PrestigeMost) { Plugin.Say($"You have all {PrestigeMost} stars"); return; }
            if (Progress.Level < PrestigeLevel) { Plugin.Say($"You need level {PrestigeLevel}", true); return; }
            Progress.Backup("progress-before-prestige.txt");
            Progress.Put("prestige", Prestige + 1);
            Progress.Put("xp", 0);
            Progress.Found(Worth.Prestige);
            Sfx.Me("flagwin", 1f);
            Plugin.Show($"Prestige {Prestige}! 10% more coins and XP for ever");
        }

        // ---- quests ----

        internal const int Quests = 4;                   // three for today, one for the week
        private struct Quest { internal string Stat, Text; internal int Goal; }
        private static Quest Q(string stat, string text, int goal) => new Quest { Stat = stat, Text = text, Goal = goal };
        private static readonly Quest[] daily =
        {
            Q("kills", "Kill {0} titans", 40), Q("crawlers", "Kill {0} crawlers", 10), Q("abnormals", "Kill {0} abnormal titans", 10), Q("hard_kills", "Make {0} hard cuts", 15), Q("dungeon_rooms", "Clear {0} rooms of the dungeon", 6),
            Q("wins", "Win {0} game", 1), Q("minibosses", "Beat {0} bosses in the dungeon", 2), Q("doubles", "Kill two titans in a row {0} times", 10), Q("all_bosses", "Beat {0} big boss", 1)
        };
        private static readonly Quest[] weekly = { Q("kills", "Kill {0} titans", 300), Q("dungeon_rooms", "Clear {0} rooms of the dungeon", 40), Q("all_bosses", "Beat {0} big bosses", 6), Q("wins", "Win {0} games", 8), Q("challenges", "Do {0} challenges", 15) };
        private static readonly int[] step = { 0, 4, 7 };          // three different ones

        private static Quest QuestAt(int i) => i == 3 ? weekly[Week % weekly.Length] : daily[(Today * 2 + step[i]) % daily.Length];
        internal static int QuestCoins(int i) => Progress.QuestPay(i == 3);

        private static void QuestFresh(int i)
        {
            int stamp = i == 3 ? 100000 + Week : Today;
            if (Progress.Get("q_when" + i) == stamp) return;
            Progress.Put("q_when" + i, stamp);
            Progress.Put("q_from" + i, Progress.Get(QuestAt(i).Stat));
            Progress.Put("q_done" + i, 0);
        }

        internal static bool QuestDone(int i) { QuestFresh(i); return Progress.Get("q_done" + i) == 1; }
        internal static string QuestText(int i) => string.Format(QuestAt(i).Text, QuestAt(i).Goal);
        internal static int QuestGoal(int i) => QuestAt(i).Goal;
        internal static int QuestHave(int i) { var q = QuestAt(i); return QuestDone(i) ? q.Goal : Mathf.Clamp(Progress.Get(q.Stat) - Progress.Get("q_from" + i), 0, q.Goal); }

        private static void QuestsCheck()
        {
            for (int i = 0; i < Quests; i++)
            {
                if (QuestDone(i) || QuestHave(i) < QuestGoal(i)) continue;
                Progress.Put("q_done" + i, 1);
                Plugin.Show($"{(i == 3 ? "Weekly" : "Daily")} quest done! {Progress.Give(QuestCoins(i))}");
                Sfx.Me("flagwin", 0.7f);
            }
        }

        /// <summary>The counts of the bosses go back to 0: titles you have stay yours, and what you did for today's quests still counts.</summary>
        internal static void BeforeBossReset()
        {
            for (int i = 1; i < Looks[Title].Length; i++) if (Have(Title, i)) Progress.Put("own_title_" + Looks[Title][i].Id, 1);
            for (int i = 0; i < Quests; i++)
            {
                QuestFresh(i);
                if (QuestAt(i).Stat == "all_bosses") Progress.Put("q_from" + i, Progress.Get("q_from" + i) - Progress.Get("all_bosses"));
            }
        }

        // ---- the skill tree ----

        internal const int Fight = 0, Life = 1, Coins = 2, Nodes = 5;
        internal static readonly string[] Trees = { "Fighter", "Survivor", "Treasure hunter" };
        internal static readonly string[][] NodeTexts =
        {
            new[] { "10% more damage in the dungeon", "20% more damage in the dungeon", "30%, and 1 hit in 10 does three times as much", "40% more damage", "50%, and 1 hit in 5 does three times as much" },
            new[] { "1 more health in the dungeon", "Potions give 1 more health", "2 more health in the dungeon", "You heal 1 health every 40 seconds", "3 more health in the dungeon" },
            new[] { "Half as many coins again from chests", "Rooms of the dungeon pay 15% more", "Everything at the merchant is 20% cheaper", "Chests hold one thing more", "10% more coins from everything" }
        };

        internal static int Skill(int tree) => Mathf.Clamp(Progress.Get("skill_" + tree), 0, Nodes);
        internal static int MoreHealth { get { int s = Skill(Life); return s >= 5 ? 3 : s >= 3 ? 2 : s >= 1 ? 1 : 0; } }
        internal static int Points
        {
            get
            {
                int spent = 0;
                for (int t = 0; t < Trees.Length; t++) spent += Skill(t) * (Skill(t) + 1) / 2;
                return Mathf.Min(Progress.Level, 50) / 2 + 25 * Prestige - spent;
            }
        }

        internal static void SkillBuy(int tree)
        {
            int s = Skill(tree);
            if (s >= Nodes) { Plugin.Say("You have all of it"); return; }
            if (Points < s + 1) { Plugin.Say($"This one needs {s + 1} points, you have {Mathf.Max(0, Points)}. You get one every 2 levels", true); return; }
            Progress.Put("skill_" + tree, s + 1);
            Sfx.Me("buy", 0.6f);
            Plugin.Say($"{Trees[tree]}: {NodeTexts[tree][s]}");
        }

        internal static void SkillReset()
        {
            for (int t = 0; t < Trees.Length; t++) Progress.Put("skill_" + t, 0);
            Plugin.Say("All your skill points are free again");
        }

        // ---- hats, trails, kill effects, titles ----

        internal const int Hat = 0, Trail = 1, Effect = 2, Title = 3;
        internal sealed class Item { internal string Id, Name, Model, Stat; internal int Price, Goal; }
        private static Item I(string id, string name, int price, string model) => new Item { Id = id, Name = name, Price = price, Model = model };
        private static Item T(string id, string name, string stat, int goal) => new Item { Id = id, Name = name, Stat = stat, Goal = goal };
        internal static readonly string[] Kinds = { "Hats", "Trails", "Kill effects", "Titles" };
        internal static readonly Item[][] Looks =
        {
            new[]
            {
                I("", "No hat", 0, null), I("crown", "Crown", 6000, "h_crown"), I("top", "Top hat", 2500, "h_top"), I("wizard", "Wizard hat", 2500, "h_wizard"), I("viking", "Viking helmet", 4000, "h_viking"), I("horns", "Demon horns", 4000, "h_horns"),
                I("halo", "Halo", 6000, "h_halo"), I("party", "Party hat", 1000, "h_party"), I("cowboy", "Cowboy hat", 2500, "h_cowboy"), I("banana", "Banana crown", 4000, "h_banana"), I("dragon", "Dragon crest", 10000, "h_dragon")
            },
            new[]
            {
                I("", "No trail", 0, null), I("spark", "Sparks", 1500, "bspark"), I("leaf", "Leaves", 1500, "bleaf"), I("fluff", "Clouds", 2500, "bfluff"), I("goo", "Slime", 2500, "bgoo"), I("fire", "Fire", 6000, "burst"),
                I("ice", "Ice", 4000, "iceshard"), I("gem", "Jewels", 6000, "gembit"), I("volt", "Lightning", 10000, "bspark")
            },
            new[]
            {
                I("", "No effect", 0, null), I("ring", "Golden pieces", 2500, "ringbit"), I("feather", "Feathers", 1500, "feather"), I("fire", "Explosion", 4000, "burst"), I("ice", "Ice", 4000, "iceshard"),
                I("gem", "Jewels", 6000, "gembit"), I("bone", "Bones", 2500, "bbone"), I("redbolt", "Red lightning", 0, "redbolt")      // the last one only as a reward from the maker of the mod
            },
            new[]
            {
                T("", "No title", null, 0), T("slayer", "Titan Slayer", "kills", 250), T("crawl", "Crawler Crusher", "crawlers", 100), T("diver", "Dungeon Diver", "dungeon_best", 10), T("dragon", "Dragonslayer", "dragons", 1), T("king", "King Breaker", "monkey", 3),
                T("ghost", "Ghost Hunter", "samurai", 1), T("hunter", "Boss Hunter", "all_bosses", 25), T("night", "Nightmare Walker", "dg_best_nightmare", 10), T("champ", "Champion", "wins", 25), T("rich", "Golden Hands", "best_coins", 50000),
                T("fast", "Speedrunner", "rush_best", 1), T("star", "Prestige", "prestige", 1)
            }
        };
        private static readonly string[] ownKey = { "own_hat_", "own_trail_", "own_effect_", "" }, wearKey = { "wear_hat", "wear_trail", "wear_effect", "wear_title" };

        /// <summary>Can't be bought: a reward from the maker of the mod.</summary>
        internal static bool Given(Item l) => l.Price == 0 && l.Stat == null && l.Id.Length > 0;
        internal static bool Have(int kind, int i) { var l = Looks[kind][i]; return i == 0 || (l.Stat != null ? Progress.Get(l.Stat) >= l.Goal || Progress.Get("own_title_" + l.Id) == 1 : Progress.Get(ownKey[kind] + l.Id) == 1); }
        internal static int Worn(int kind) { int i = Progress.Get(wearKey[kind]); return i > 0 && i < Looks[kind].Length && Have(kind, i) ? i : 0; }

        internal static void Use(int kind, int i)
        {
            var l = Looks[kind][i];
            if (!Have(kind, i))
            {
                if (l.Stat != null) { Plugin.Say($"Not yet: {Progress.Get(l.Stat):N0} of {l.Goal:N0}", true); return; }
                if (Given(l)) { Plugin.Say("This one is a reward from the maker of the mod", true); return; }
                if (!Progress.Spend(l.Price)) return;
                Progress.Put(ownKey[kind] + l.Id, 1);
                Sfx.Me("buy", 0.6f);
            }
            Progress.Put(wearKey[kind], Worn(kind) == i ? 0 : i);
            Plugin.Say(Worn(kind) == i && i > 0 ? l.Name + ": on" : l.Name + ": off");
        }

        private static Vector3 Any => UnityEngine.Random.insideUnitSphere;

        /// <summary>at: the nape. high: how far that is over the feet. A boss is bigger than a titan, and so is what comes out of him.</summary>
        private static void Show(int effect, Vector3 at, float high)
        {
            if (effect <= 0 || effect >= Looks[Effect].Length) return;
            float big = Mathf.Clamp(high / 14f, 1f, 4f);
            string m = Looks[Effect][effect].Model;
            if (m == "redbolt") { RedBolts.Start(at, high); return; }
            float size = m == "feather" ? 1.2f : m == "iceshard" ? 1.5f : m == "burst" ? 1.4f : 0.5f;
            for (int k = 0; k < (big > 1f ? 18 : 9); k++) Bits.AddBit(m, at + Any * big, (Any * 7f + Vector3.up * 5f) * big, 1.3f, size * big, m == "burst" ? 1.5f * big : 0.02f, m != "burst");
            for (int k = 0; k < 4; k++) Bits.AddBit("bspark", at, (Any * 6f + Vector3.up * 3f) * big, 0.7f, 0.4f * big, 0.02f, true);
        }

        /// <summary>A titan died here by my hand.</summary>
        internal static void Kill(Vector3 nape, float high)
        {
            if (Clan.Length > 0) Progress.Put("clan_mine", Progress.Get("clan_mine") + 1);
            Mine(nape, high);
        }
        private static void Mine(Vector3 nape, float high)
        {
            int e = Worn(Effect);
            if (e == 0) return;
            high = Mathf.Clamp(high, 1f, 100f);
            Show(e, nape, high);
            Link.SendFast("killfx", e, nape, high);
        }

        // A boss: everyone who gets the reward for him sees his own effect there, and that of the others.
        private static Vector3 bossNape, ruskAt;
        private static float bossHigh, bossWhen = -10f;
        /// <summary>A boss of Doggo Bosses says where his nape is, right before he counts as beaten.</summary>
        internal static void BossNape(Vector3 nape, Vector3 feet) { bossNape = nape; bossHigh = nape.y - feet.y; bossWhen = Time.time; }
        internal static void BossKill(string which)
        {
            if (Worn(Effect) == 0) return;
            if (Time.time - bossWhen < 0.5f) { bossWhen = -10f; Mine(bossNape, bossHigh); return; }
            Vector3 at; float high = 6f;
            switch (which)
            {
                case "frost": if (!Frost.Nape_(out at, out high)) return; break;
                case "mountain": at = Mountain.At; high = 11f; break;
                case "rusk": at = ruskAt; high = 1.5f; break;
                case "ape": at = Ape.At; high = 9f; break;            // an older Doggo Bosses says nothing: about there
                case "eren": at = Eren.At; high = 13f; break;
                case "jaw": at = Jaw.At; high = 5f; break;
                case "colossal": at = Colossal.At; high = 50f; break;
                case "rod": at = Rod.At; high = 40f; break;
                case "ymir": at = Ymir.At; high = 50f; break;
                case "founder": at = Founder.At; high = 50f; break;
                default: at = Beasts.At; break;
            }
            if (at.sqrMagnitude > 1e-4f) Mine(which == "frost" ? at : at + Vector3.up * high, high);
        }
        // The bosses of the game: she or he may be gone when the win comes, so the last place is kept.
        private static Vector3 gameBoss; private static float gameHigh, gameWhen = -100f;
        private static readonly System.Reflection.FieldInfo fArmNape = Safe.Field(typeof(NetworkArmouredTitanController), "nape");
        internal static void WatchBosses()
        {
            if (Rebels.Here && Rebels.At.sqrMagnitude > 1e-4f) ruskAt = Rebels.At;
            if (Worn(Effect) == 0) return;
            foreach (var a in Lists.Of<NetworkArmouredTitanController>(1f)) if (a != null) { var n = Safe.Get<GameObject>(a, fArmNape); Saw(a.transform.position, n != null ? n.transform.position : a.transform.position + Vector3.up * 13f); return; }
            foreach (var f in Lists.Of<FemaleControllerMulti>(1f)) if (f != null) { var n = Boomerang.Nape(f); Saw(f.transform.position, n != null ? n.position : f.transform.position + Vector3.up * 12f); return; }
            foreach (var w in Lists.Of<WarhammerController>(1f)) if (w != null) { Saw(w.transform.position, w.transform.position + Vector3.up * 12f); return; }
        }
        private static void Saw(Vector3 feet, Vector3 nape) { gameBoss = nape; gameHigh = nape.y - feet.y; gameWhen = Time.time; }
        internal static void GameBossKill() { WatchBosses(); if (Time.time - gameWhen < 12f) { gameWhen = -100f; Mine(gameBoss, gameHigh); } }

        // ---- what the others see ----

        private sealed class Seen { internal NetworkAssign Who; internal int Hat = -1; internal string Text = ""; internal GameObject Go; internal TMPro.TextMeshPro Sign; internal Vector3 Last; internal int Look, Dice; internal string Clan; }
        private static readonly Dictionary<int, Seen> seen = new Dictionary<int, Seen>();
        private static readonly List<int> gone = new List<int>();
        private static float nextSlow;
        private static Vector3 last, older;
        private static int dice;

        internal static void Clear() { seen.Clear(); }   // the objects go with the level

        /// <summary>Other graphics: the hats are made again.</summary>
        internal static void Redo() { foreach (var s in seen.Values) { if (s.Go != null) Object.Destroy(s.Go); s.Hat = -1; } }

        private static void Drop(Seen s) { if (s.Go != null) Object.Destroy(s.Go); if (s.Sign != null) Object.Destroy(s.Sign.gameObject); }

        private static void WhoIsHere()
        {
            var here = new HashSet<int>();
            if (PhotonNetwork.InRoom && Link.Is(Link.See))
                foreach (var na in Games.People())
                {
                    var pv = na != null ? na.photonView : null;
                    if (pv == null || pv.IsMine || pv.Owner == null || pv.Owner.CustomProperties == null || here.Contains(pv.OwnerActorNr)) continue;
                    var props = pv.Owner.CustomProperties;
                    int look = props.TryGetValue("dgLook", out object a) && a is int n ? n & 0x1fffff : 0;
                    string clan = props.TryGetValue("dgClan", out object b) && b is string c && Read(c, out string tag, out int week, out int kills) ? tag : null;
                    if (clan != null && clan == Clan && Read((string)b, out _, out week, out kills) && week == Week) Meet(Plugin.Clean(pv.Owner.NickName), kills);
                    if (look == 0 && clan == null) continue;
                    here.Add(pv.OwnerActorNr);
                    if (!seen.TryGetValue(pv.OwnerActorNr, out var s)) seen[pv.OwnerActorNr] = s = new Seen();
                    s.Who = na;
                    s.Look = look;
                    s.Clan = clan;
                }
            gone.Clear();
            foreach (var kv in seen) if (!here.Contains(kv.Key)) gone.Add(kv.Key);
            foreach (int k in gone) { Drop(seen[k]); seen.Remove(k); }
        }

        private static TMPro.TMP_FontAsset font;             // the game's own
        private static float nextFont;
        internal static TMPro.TextMeshPro NewSign()
        {
            if (font == null)
            {
                if (Time.unscaledTime < nextFont) return null;
                nextFont = Time.unscaledTime + 1f;
                foreach (var t in Object.FindObjectsOfType<TMPro.TMP_Text>()) if (t.font != null) { font = t.font; break; }
                if (font == null) return null;
            }
            var sign = new GameObject("DoggoLeveling_Title").AddComponent<TMPro.TextMeshPro>();
            sign.font = font;
            sign.fontSize = 1.3f;
            sign.alignment = TMPro.TextAlignmentOptions.Center;
            sign.enableWordWrapping = false;
            sign.richText = true;
            return sign;
        }

        private static void Follow(Seen s, Vector3 me)
        {
            if (s.Who == null || !Link.Head(s.Who, out var head) || Paintball.Hunt) { if (s.Go != null) s.Go.SetActive(false); if (s.Sign != null) s.Sign.gameObject.SetActive(false); return; }
            int hat = s.Look & 15, trail = s.Look >> 4 & 7 | (s.Look >> 20 & 1) << 3, title = s.Look >> 10 & 31, stars = s.Look >> 15 & 31;
            if (hat >= Looks[Hat].Length) hat = 0;
            if (title >= Looks[Title].Length) title = 0;
            if (hat != s.Hat) { if (s.Go != null) Object.Destroy(s.Go); s.Go = null; s.Hat = hat; }
            if (hat > 0 && s.Go == null) { s.Go = Bits.Thing(Looks[Hat][hat].Model); if (s.Go != null) s.Go.transform.localScale = Vector3.one * 1.25f; }
            if (s.Go != null)
            {
                s.Go.SetActive(true);
                if (Link.HeadPose(s.Who, out var top, out var turned)) s.Go.transform.SetPositionAndRotation(top + turned * new Vector3(0f, 0.12f, -0.085f), turned);      // on the head itself, turned and tilted with it
                else s.Go.transform.SetPositionAndRotation(head + Vector3.up * 0.16f, Quaternion.Euler(0f, s.Who.transform.eulerAngles.y, 0f));
            }

            string text = (stars > 0 ? $"<color=#C58AFF>*{stars}</color> " : "") + (s.Clan != null ? $"<color=#6BC5FF>[{s.Clan}]</color> " : "") + (title > 0 ? $"<color=#FFC83D>{Looks[Title][title].Name}</color>" : "");
            if (text.Length > 0 && s.Sign == null) { s.Sign = NewSign(); s.Text = ""; }
            if (s.Sign != null)
            {
                if (text != s.Text) { s.Text = text; s.Sign.text = text; }
                float far = Vector3.Distance(me, head);
                s.Sign.gameObject.SetActive(text.Length > 0 && far < 60f && !Tidy.NamesOff);
                Vector3 way = head - me;
                way.y = 0f;
                s.Sign.transform.SetPositionAndRotation(head + Vector3.up * 0.78f, way.sqrMagnitude > 0.01f ? Quaternion.LookRotation(way) : Quaternion.identity);
                s.Sign.transform.localScale = Vector3.one * (1f + far * 0.03f);
            }
            if (trail <= 0 || trail >= Looks[Trail].Length || Vector3.Distance(s.Last, head) < 0.4f) return;
            Air.Trail(trail, s.Last - Vector3.up * 0.9f, head - Vector3.up * 0.9f, ref s.Dice);
            s.Last = head;
        }

        // ---- coins for others ----

        private static float nextGift;
        internal static int GiftTo, GiftCoins;
        internal static readonly int[] Gifts = { 100, 500, 1000, 5000 };
        internal static readonly string[] GiftNames = { "100", "500", "1,000", "5,000" };

        /// <summary>The next player in the server, for the menu.</summary>
        internal static void NextFriend()
        {
            if (!PhotonNetwork.InRoom || PhotonNetwork.PlayerListOthers.Length == 0) { GiftTo = 0; Plugin.Say("Nobody else is here", true); return; }
            var all = PhotonNetwork.PlayerListOthers;
            int at = Array.FindIndex(all, p => p.ActorNumber == GiftTo);
            GiftTo = all[(at + 1) % all.Length].ActorNumber;
        }

        internal static string FriendName()
        {
            var p = PhotonNetwork.InRoom && GiftTo > 0 ? PhotonNetwork.CurrentRoom.GetPlayer(GiftTo) : null;
            return p != null ? Plugin.Clean(p.NickName) : "nobody yet";
        }

        internal static void Gift()
        {
            var p = PhotonNetwork.InRoom && GiftTo > 0 ? PhotonNetwork.CurrentRoom.GetPlayer(GiftTo) : null;
            if (p == null || p.IsLocal) { Plugin.Say("Pick a player first", true); return; }
            if (!(p.CustomProperties != null && p.CustomProperties.TryGetValue(Link.Mine, out object o) && o is string v && System.Version.TryParse(v, out var version) && version >= new System.Version(1, 32))) { Plugin.Say(FriendName() + " needs DoggoLeveling 1.32 or newer", true); return; }
            if (Time.unscaledTime < nextGift) { Plugin.Say("Wait a moment", true); return; }
            int coins = Gifts[Mathf.Clamp(GiftCoins, 0, Gifts.Length - 1)];
            if (!Progress.Spend(coins)) return;
            nextGift = Time.unscaledTime + 5f;
            Link.SendOwnTo(p.ActorNumber, "giftcoins", coins);
            Plugin.Say($"You gave {coins:N0} coins to {FriendName()}");
        }

        // ---- clans ----

        internal static readonly int[] ClanGoals = { 250, 1000, 3000 }, ClanCoins = Worth.Clan;
        internal static readonly string[] Letters = "- A B C D E F G H I J K L M N O P Q R S T U V W X Y Z".Split(' ');

        internal static string Clan
        {
            get
            {
                var s = new StringBuilder();
                for (int i = 0; i < 4; i++) { int c = Progress.Get("clan_l" + i); if (c >= 1 && c <= 26) s.Append((char)('A' + c - 1)); }
                return s.ToString();
            }
        }

        internal static int Letter(int i) => Mathf.Clamp(Progress.Get("clan_l" + i), 0, 26);
        internal static void Letter(int i, int c) { Progress.Put("clan_l" + i, Mathf.Clamp(c, 0, 26)); Progress.Put("clan_n", 0); }
        internal static int ThisWeek => Week;
        internal static int MyWeek { get { ClanFresh(); return Progress.Get("clan_mine"); } }
        /// <summary>What the database says about my clan: the letters above my head follow it.</summary>
        internal static void InClan(string tag)
        {
            if (tag == Clan) return;
            for (int i = 0; i < 4; i++) Letter(i, i < tag.Length ? tag[i] - 'A' + 1 : 0);
        }
        internal static void LeaveClan() { for (int i = 0; i < 4; i++) Letter(i, 0); Plugin.Say("You left the clan"); }

        /// <summary>"ABCD:week:kills", what others say about themselves.</summary>
        private static bool Read(string text, out string tag, out int week, out int kills)
        {
            tag = null;
            week = kills = 0;
            var a = text.Split(':');
            if (a.Length != 3 || a[0].Length < 1 || a[0].Length > 5 || !int.TryParse(a[1], out week) || !int.TryParse(a[2], out kills) || kills < 0 || kills > 20000) return false;
            foreach (char c in a[0]) if (c < 'A' || c > 'Z') return false;
            tag = a[0];
            return true;
        }

        private static void ClanFresh()
        {
            if (Progress.Get("clan_week") == Week) return;
            Progress.Put("clan_week", Week);
            Progress.Put("clan_mine", 0);
            for (int i = 0; i < 3; i++) Progress.Put("clan_got" + i, 0);
            Progress.Put("clan_n", 0);
        }

        /// <summary>Someone of my clan is here: remember how much they did this week.</summary>
        private static void Meet(string name, int kills)
        {
            uint h = 5381;
            foreach (byte c in Encoding.UTF8.GetBytes(name)) h = unchecked(h * 33 + c);
            int code = (int)(h & 0x7fffffff), n = Mathf.Clamp(Progress.Get("clan_n"), 0, 30);
            for (int i = 0; i < n; i++)
                if (Progress.Get("clan_h" + i) == code) { if (kills > Progress.Get("clan_k" + i)) Progress.Put("clan_k" + i, kills); return; }
            if (n >= 30) return;
            Progress.Put("clan_h" + n, code);
            Progress.Put("clan_k" + n, kills);
            Progress.Put("clan_n", n + 1);
            Plugin.Show(name + " is in your clan too!");
        }

        /// <summary>Titans this week, of me and of everyone in it that I have met.</summary>
        internal static int ClanKills(out int people)
        {
            ClanFresh();
            if (Online.On && Online.Mine != null)
            {
                int all = Progress.Get("clan_mine");
                foreach (var p in Online.Mine.In) if (p.Uid != Online.Uid && p.Week == Week) all += p.WeekKills;
                people = Online.Mine.In.Count;
                return all;
            }
            int n = Mathf.Clamp(Progress.Get("clan_n"), 0, 30), sum = Progress.Get("clan_mine");
            for (int i = 0; i < n; i++) sum += Progress.Get("clan_k" + i);
            people = n + 1;
            return sum;
        }

        internal static bool ClanGot(int i) => Progress.Get("clan_got" + i) == 1;

        // ---- every frame ----

        internal static void Tick()
        {
            var pm = PlayerManager.instance;
            if (Time.unscaledTime > nextSlow)
            {
                nextSlow = Time.unscaledTime + 2f;
                QuestsCheck();
                ClanFresh();
                string clan = Clan;
                if (clan.Length > 0)
                {
                    int sum = ClanKills(out _);
                    for (int i = 0; i < 3; i++)
                    {
                        if (sum < ClanGoals[i] || ClanGot(i)) continue;
                        Progress.Put("clan_got" + i, 1);
                        Plugin.Show($"Your clan killed {ClanGoals[i]:N0} titans this week! {Progress.Give(ClanCoins[i])}");
                    }
                }
                if (PhotonNetwork.InRoom)
                {
                    Link.Publish("dgClan", clan.Length > 0 ? $"{clan}:{Week}:{Progress.Get("clan_mine")}" : "");
                    Link.Publish("dgLook", Worn(Hat) | (Worn(Trail) & 7) << 4 | Worn(Trail) >> 3 << 20 | Worn(Effect) << 7 | Worn(Title) << 10 | Prestige << 15);
                }
                WhoIsHere();
            }
            if (pm == null || pm.centerEyeAnchor == null) return;
            Vector3 me = pm.centerEyeAnchor.transform.position;
            foreach (var s in seen.Values) Follow(s, me);
            int trail = Worn(Trail);                     // mine: behind me
            if (trail == 0 || Vector3.Distance(last, me) < 0.4f) return;
            Air.Trail(trail, older - Vector3.up, last - Vector3.up, ref dice);
            older = last;
            last = me;
        }

        /// <summary>True if the message was one of these.</summary>
        internal static bool Message(PunPlayer from, string what, object[] d)
        {
            if (what == "killfx")
            {
                if (d.Length > 2 && d[1] is int e && d[2] is Vector3 at && at.sqrMagnitude < 1e10f && Link.Is(Link.See) && Link.Ready(from, "killfx", 0.4f)) Show(e, at, d.Length > 3 && d[3] is float high ? Mathf.Clamp(high, 1f, 100f) : 5.6f);
                return true;
            }
            if (what != "giftcoins") return false;
            if (d.Length < 2 || !(d[1] is int coins) || coins < 1 || coins > 5000 || !Link.Ready(from, "giftcoins", 4f)) return true;
            string name = Plugin.Clean(from.NickName);
            if (Progress.Get("gift_day") != Today) { Progress.Put("gift_day", Today); Progress.Put("gift_sum", 0); }
            if (Progress.Get("gift_sum") + coins > 25000) { Plugin.Show(name + " wanted to give you coins, but you got enough for today"); return true; }
            Progress.Put("gift_sum", Progress.Get("gift_sum") + coins);
            Progress.Gift(coins);
            Plugin.Show($"{name} gave you {coins:N0} coins!");
            Sfx.Me("buy", 0.8f);
            return true;
        }
    }
}
