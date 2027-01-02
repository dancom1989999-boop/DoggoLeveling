// DoggoLeveling: XP, levels, coins, perks, daily challenges and achievements for your titan kills.
using System;
using System.IO;
using System.Reflection;
using AoQShared;
using BepInEx;
using BepInEx.Configuration;
using HarmonyLib;
using UnityEngine;

namespace DoggoLeveling
{
    [BepInPlugin(ModInfo.Guid, ModInfo.Name, ModInfo.Version)]
    public class Plugin : BaseUnityPlugin
    {
        internal static ConfigFile Cfg;
        private const int Dying = 5;
        private static FieldInfo fMultiDead, fCrawlDead, fSoloTrigger, fSoloCrawlTrigger, fMove;
        private static OVRPlayerController pc;
        private static CharacterController body;

        private void Awake()
        {
            Cfg = Config;
            Safe.Log = Logger;
            var h = new Harmony(ModInfo.Guid);
            fMultiDead = Safe.Field(typeof(TitanAI_Multi), "titanKilled");
            fCrawlDead = Safe.Field(typeof(CrawlerAIMulti), "titanKilled");
            fSoloTrigger = Safe.Field(typeof(TitanAI), "trigger");
            fSoloCrawlTrigger = Safe.Field(typeof(CrawlerAI), "trigger");
            fMove = Safe.Field(typeof(OVRPlayerController), "MoveScaleMultiplier");
            var me = typeof(Plugin);
            // The killer's own game calls TriggerDetected(Dying). Other mods can stop it (titan health), so look before and after.
            foreach (var t in new[] { typeof(TitanAI_Multi), typeof(TitanAI), typeof(CrawlerAIMulti), typeof(CrawlerAI) })
                Safe.Patch(h, Safe.Method(t, "TriggerDetected"), prefix: Safe.Hook(me, nameof(BeforeTrigger)), postfix: Safe.Hook(me, nameof(AfterTrigger)));
            // Only while the game works out your movement, so run speed from other mods still counts.
            Safe.Patch(h, Safe.Method(typeof(OVRPlayerController), "UpdateMovement"),
                prefix: Safe.Hook(me, nameof(BeforeMove)), finalizer: Safe.Hook(me, nameof(AfterMove)));
            try { FairPlay.Init(h, this); }          // before anything that can help you kill
            catch (Exception e) { FairPlay.BlockAll(e.Message); }
            Try("sounds", Sfx.Init);
            Try("bosses in single player", () => Solo.Setup(h));
            Try("movement", Moves.Init);
            Progress.Init(h);
            Boomerang.Init();
            Spears.Init();
            Try("hook and dash perks", () => Perks.Init(h));
            Try("thunder spears", () => Spears.Patch(h));
            Games.Init();
            Races.Init();
            Try("gym", Gym.Init);
            Try("paintball", Paintball.Init);
            Try("capture the flag", Ctf.Init);
            Try("small models", Bits.Init);
            Try("bosses", () => { Frost.Init(); Jaw.Init(); Mountain.Init(h); Beasts.Init(); Rebels.Init(h); });
            Try("flares", () => Flares.Init(h));
            Try("the boards of the regiments", () => RegimentBoard.Init(h));
            Try("maps", Maps.Init);
            Try("updates", () => Updater.Init(this));
            Try("boss records", Records.Init);
            Try("day and night", Sky.Init);
            Try("handles", Skins.Init);
            Try("blades and capes", Wear.Init);
            Try("more avatars", () => Avatar.Init(h));
            Try("graphics", Detail.Init);
            Try("pets", Pets.Init);
            Try("what titans see", () => Titans.Init(h));
            Try("the Smiling Titan", Smile.Init);
            Try("titans for games", () => Spawner.Init(h));
            Try("playing with others", () => { Link.Init(h); linked = true; });
            Try("what starts on", Flares.StartsOn);
            Try("the Quest menu", QuestMenu.Init);
            Try("friends and clans", () => Online.Init(this));
            Try("menu", OwnMenu.Build);
            UnityEngine.SceneManagement.SceneManager.sceneLoaded += (s, m) => 
            {
                if (m == UnityEngine.SceneManagement.LoadSceneMode.Additive) return;
                Lists.Clear(); Female.Clear(); Flares.Clear(); Tidy.Clear(); Arms.Forget(); Ruins.Clear(); Rip.Clear(); Breach.Clear(); Forest.Clear(); Titans.Clear(); Smile.Clear(); Night.Clear(); Rooms.Clear(); Boomerang.Clear(); Link.Clear(); Spears.Clear(); Skins.Clear(); Wear.Clear(); Avatar.Clear(); Pets.Clear(); Extra.Clear(); AwardPopup.Clear(); Gym.Clear(); Dungeon.Clear(); Frost.Clear(); Spawner.Clear(); Games.Clear();
                Try("race course", Races.OnScene);
                Try("graphics", Detail.Game);
            };
            Logger.LogInfo($"{ModInfo.Name} {ModInfo.Version} loaded");
        }

        private static bool linked;
        private static float nextSlow;

        private static UnityEngine.SceneManagement.Scene mapOf;
        private static string map = "";
        /// <summary>The level's name. Unity makes a new string of it each time, and it is asked for ten times in a frame.</summary>
        internal static string Map
        {
            get
            {
                var s = UnityEngine.SceneManagement.SceneManager.GetActiveScene();
                if (s != mapOf || map.Length == 0) { mapOf = s; map = s.name ?? ""; }
                return map;
            }
        }

        private void Try(string what, Action a)
        {
            try { a(); }
            catch (Exception e) { Logger.LogError($"{what} could not be set up: {e}"); }
        }

        internal static System.Collections.Generic.List<Component> Alive()
        {
            var l = new System.Collections.Generic.List<Component>();
            float old = Photon.Pun.PhotonNetwork.InRoom ? 1.5f : 0.5f;          // in a room every new one is announced
            l.AddRange(Lists.Of<TitanAI_Multi>(old));
            l.AddRange(Lists.Of<CrawlerAIMulti>(old));
            l.AddRange(Lists.Of<TitanAI>(old));
            l.AddRange(Lists.Of<CrawlerAI>(old));
            l.RemoveAll(Dead);
            return l;
        }

        /// <summary>A kill by something thrown ("boom" or "spear"), with the game's normal kill credit.</summary>
        internal static bool Cut(Component t, string by)
        {
            if (t == null || Link.Locked && by != "spear" || Titans.Hidden || Dead(t) || t is TitanAI_Multi boss && Mountain.Is(boss) || !Link.LastHit(t)) return false;
            thrown = by;
            try
            {
                if (t is TitanAI_Multi a) a.TriggerDetected(Dying);
                else if (t is CrawlerAIMulti b) b.TriggerDetected(Dying);
                else if (t is TitanAI c) c.TriggerDetected(Dying);
                else if (t is CrawlerAI d) d.TriggerDetected(Dying);
            }
            finally { thrown = null; }
            return Dead(t);
        }

        internal static bool Throwing => thrown != null;
        private static string thrown;        // what makes this kill, null = blades

        internal static bool Dead(Component c)
        {
            if (c is TitanAI_Multi) return Safe.Get(c, fMultiDead, false);
            if (c is CrawlerAIMulti) return Safe.Get(c, fCrawlDead, false);
            var f = c is TitanAI ? fSoloTrigger : fSoloCrawlTrigger;
            var v = f != null ? f.GetValue(c) : null;
            return v != null && Convert.ToInt32(v) == Dying;
        }

        private static void BeforeTrigger(Component __instance, int __0, out bool __state) => __state = __0 == Dying && !Dead(__instance);

        private static void AfterTrigger(Component __instance, bool __state)
        {
            if (__state && Dead(__instance)) Progress.Kill(__instance, thrown);
        }

        private static void BeforeMove(OVRPlayerController __instance, out float __state)
        {
            __state = Safe.Get(__instance, fMove, 1f);
            if (Progress.RunMult != 1f) Safe.Set(__instance, fMove, __state * Progress.RunMult);
            NoJump(__instance);
        }

        /// <summary>In the games where you fight, nobody jumps: or the walls of the zombies cost nothing.</summary>
        private static void NoJump(OVRPlayerController walker)
        {
            if (walker == null || !walker.jumping || !Gym.Here || !Gym.Inside) return;
            string k = Gym.Kind;
            if (k == "dungeon" || k == "zombies" || k == "castle" || k == "paint" || k == "fort" || k == "village" || k == "flags" || k == "colosseum") walker.jumping = false;
        }

        private static Exception AfterMove(OVRPlayerController __instance, float __state, Exception __exception)
        {
            if (Progress.RunMult != 1f) Safe.Set(__instance, fMove, __state);
            try { NoJump(__instance); } catch { }
            return __exception;
        }

        /// <summary>After the game has moved its titans.</summary>
        private void LateUpdate()
        {
            try { Titans.Late(); } catch (Exception e) { Safe.WarnOnce("crazy", "Super Abnormals: " + e); }
            try { Spears.Late(); } catch (Exception e) { Safe.WarnOnce("spears3", "spears: " + e); }
            try { Link.TellAll(); } catch (Exception e) { Safe.WarnOnce("tellall", "telling the others: " + e); }
            try { Lists.Tick(); } catch (Exception e) { Safe.WarnOnce("lists", "what is here: " + e); }
        }

        private void Update()
        {
            try
            {
                Progress.Tick();
                JumpTick();
            }
            catch (Exception e) { Safe.WarnOnce("update", "DoggoLeveling: " + e); }
            try { FairPlay.Tick(); } catch (Exception e) { Safe.WarnOnce("fairplay", "leaderboard: " + e); }
            try { Boomerang.Tick(); } catch (Exception e) { Safe.WarnOnce("boomerang", "boomerang: " + e); }
            if (linked) try { Link.Tick(); } catch (Exception e) { Safe.WarnOnce("link-tick", "playing with others: " + e); }
            try { Spears.Tick(); } catch (Exception e) { Safe.WarnOnce("spears", "spears: " + e); }
            try { Races.Tick(); } catch (Exception e) { Safe.WarnOnce("races", "races: " + e); }
            try { AwardPopup.Tick(); } catch (Exception e) { Safe.WarnOnce("award-popup", "award pop-up: " + e); }
            try { Gym.Tick(); } catch (Exception e) { Safe.WarnOnce("gym", "gym: " + e); }
            try { Paintball.Tick(); } catch (Exception e) { Safe.WarnOnce("paintball", "paintball: " + e); }
            try { Ctf.Tick(); } catch (Exception e) { Safe.WarnOnce("flags", "capture the flag: " + e); }
            try { Frost.Tick(); } catch (Exception e) { Safe.WarnOnce("frost", "frost titan: " + e); }
            try { Bits.Tick(); } catch (Exception e) { Safe.WarnOnce("bits", "dust and splinters: " + e); }
            try { Beasts.Tick(); } catch (Exception e) { Safe.WarnOnce("beasts", "bosses: " + e); }
            try { QuestMenu.Tick(); } catch (Exception e) { Safe.WarnOnce("questmenu", "the Quest menu: " + e); }
            try { Online.Tick(); } catch (Exception e) { Safe.WarnOnce("friends", "friends and clans: " + e); }
            try { Updater.Show(); } catch (Exception e) { Safe.WarnOnce("updates", "updates: " + e); }
            try { Flares.Tick(); } catch (Exception e) { Safe.WarnOnce("flares", "flares: " + e); }
            try { Kit.Tick(); } catch (Exception e) { Safe.WarnOnce("kit", "a boss on his way: " + e); }
            try { Ape.Tick(); } catch (Exception e) { Safe.WarnOnce("ape", "Beast Titan: " + e); }
            try { Eren.Tick(); } catch (Exception e) { Safe.WarnOnce("eren", "Attack Titan: " + e); }
            try { Jaw.Tick(); } catch (Exception e) { Safe.WarnOnce("jaw", "Jaw Titan: " + e); }
            try { Colossal.Tick(); } catch (Exception e) { Safe.WarnOnce("colossal", "Colossal Titan: " + e); }
            try { Rod.Tick(); } catch (Exception e) { Safe.WarnOnce("rod", "Rod Reiss Titan: " + e); }
            try { Ymir.Tick(); } catch (Exception e) { Safe.WarnOnce("ymir", "Ymir Founding Titan: " + e); }
            try { Founder.Tick(); } catch (Exception e) { Safe.WarnOnce("founder", "Eren Founding Titan: " + e); }
            try { Female.Tick(); } catch (Exception e) { Safe.WarnOnce("female", "Female Titan: " + e); }
            try { Avatar.Frame(); } catch (Exception e) { Safe.WarnOnce("avatar2", "more avatars: " + e); }
            try { TitanLooks.Tick(); } catch (Exception e) { Safe.WarnOnce("titanlooks", "better titans: " + e); }
            try { BossLooks.Tick(); } catch (Exception e) { Safe.WarnOnce("looks", "better bosses: " + e); }
            try { Rebels.Tick(); } catch (Exception e) { Safe.WarnOnce("rebels", "Captain Rusk: " + e); }
            try { Detail.Tick(); } catch (Exception e) { Safe.WarnOnce("detail", "graphics: " + e); }
            try { Ruins.Tick(); } catch (Exception e) { Safe.WarnOnce("ruins", "houses: " + e); }
            try { Spawner.PlaceTick(); } catch (Exception e) { Safe.WarnOnce("place", "titans through the wall: " + e); }
            try { Titans.Tick(); } catch (Exception e) { Safe.WarnOnce("titans", "titans: " + e); }
            try { Smile.Tick(); } catch (Exception e) { Safe.WarnOnce("smile-tick", "the Smiling Titan: " + e); }
            try { Night.Tick(); } catch (Exception e) { Safe.WarnOnce("nighttick", "night over Shiganshina: " + e); }
            try { Forest.Tick(); } catch (Exception e) { Safe.WarnOnce("forest", "better Titan Forest: " + e); }
            try { WorldTimes.Tick(); } catch (Exception e) { Safe.WarnOnce("worldtimes", "world records: " + e); }
            try { Records.Tick(); } catch (Exception e) { Safe.WarnOnce("records", "boss records: " + e); }
            try { Preload.Tick(); } catch (Exception e) { Safe.WarnOnce("preloadtick", "loading ahead: " + e); }
            try { TownMap.Tick(); } catch (Exception e) { Safe.WarnOnce("townmaptick", "the new Shiganshina: " + e); }
            try { Town.Tick(); } catch (Exception e) { Safe.WarnOnce("towntick", "the new look of the maps: " + e); }
            try { Tour.Tick(); } catch (Exception e) { Safe.WarnOnce("tourtick", "pictures of the map: " + e); }
            try { Sky.Tick(); } catch (Exception e) { Safe.WarnOnce("sky", "day, night and birds: " + e); }
            try { RedBolts.Tick(); } catch (Exception e) { Safe.WarnOnce("redbolts", "red lightning: " + e); }
            try { Air.Tick(); } catch (Exception e) { Safe.WarnOnce("airtick", "dust and trails: " + e); }
            try { Rip.Tick(); } catch (Exception e) { Safe.WarnOnce("rip", "the wall of Shiganshina: " + e); }
            try { Breach.Tick(); } catch (Exception e) { Safe.WarnOnce("breach", "the hole in the wall: " + e); }
            try { Dungeon.Tick(); Games.Tick(); } catch (Exception e) { Safe.WarnOnce("dungeon", "dungeon and games: " + e); }
            try { NewGames.Tick(); Bits.StopBuzz(); } catch (Exception e) { Safe.WarnOnce("party", "new games: " + e); }
            try { Creeps.Tick(); } catch (Exception e) { Safe.WarnOnce("creeps", "monsters: " + e); }
            try { Pals.Tick(); } catch (Exception e) { Safe.WarnOnce("pals", "friends: " + e); }
            try { Extra.Tick(); } catch (Exception e) { Safe.WarnOnce("extra", "quests and looks: " + e); }
            try { Pets.Tick(); } catch (Exception e) { Safe.WarnOnce("pets", "pets: " + e); }
            try { Notice.Tick(); } catch (Exception e) { Safe.WarnOnce("notice", "messages: " + e); }
            if (Time.unscaledTime < nextSlow) return;
            nextSlow = Time.unscaledTime + 0.5f;
            try { FairPlay.SlowTick(); } catch (Exception e) { Safe.WarnOnce("fairplay-slow", "leaderboard: " + e); }
            try { Gym.SlowTick(); } catch (Exception e) { Safe.WarnOnce("gym-slow", "gym: " + e); }
            try { Spears.SlowTick(); } catch (Exception e) { Safe.WarnOnce("spears2", "spears: " + e); }
            try { Arms.SlowTick(); } catch (Exception e) { Safe.WarnOnce("arms", "dungeon weapons: " + e); }
            try { Paintball.SlowTick(); } catch (Exception e) { Safe.WarnOnce("paintball-slow", "paintball: " + e); }
            try { Races.SlowTick(); } catch (Exception e) { Safe.WarnOnce("races-slow", "races: " + e); }
            try { Skins.Tick(); } catch (Exception e) { Safe.WarnOnce("skins", "grips and handles: " + e); }
            try { Avatar.Tick(); } catch (Exception e) { Safe.WarnOnce("avatar", "more avatars: " + e); }
            try { Wear.Tick(); } catch (Exception e) { Safe.WarnOnce("wear", "blades and capes: " + e); }
            try { Extra.WatchBosses(); } catch (Exception e) { Safe.WarnOnce("bosswatch", "where the bosses are: " + e.Message); }
            try { Tidy.SlowTick(); } catch (Exception e) { Safe.WarnOnce("tidy", "names and swords: " + e); }
            try { Cuts.SizeTick(); } catch (Exception e) { Safe.WarnOnce("damagesize", "the damage numbers: " + e); }
            try { Updater.SlowTick(); } catch (Exception e) { Safe.WarnOnce("updates", "updates: " + e); }
            try { Chat.SlowTick(); } catch (Exception e) { Safe.WarnOnce("chat", "chat: " + e); }
            try { Admin.SlowTick(); } catch (Exception e) { Safe.WarnOnce("admin", "admin: " + e); }
            try { Spawner.SlowTick(); Games.SlowTick(); } catch (Exception e) { Safe.WarnOnce("games", "games: " + e); }
        }

        private static void JumpTick()
        {
            float jump = Progress.JumpMult;
            var pm = PlayerManager.instance;
            if (jump <= 1f || pm == null || pm.player == null) return;
            if (pc == null)
            {
                pc = pm.player.GetComponent<OVRPlayerController>();
                if (pc == null) pc = pm.player.GetComponentInParent<OVRPlayerController>();
                body = pc != null ? pc.GetComponent<CharacterController>() : null;
            }
            if (pc == null || body == null || !body.enabled || !pc.jumping || StaticVariables.grabbed || StaticVariables.killed) return;
            body.Move(Vector3.up * pc.jumpLerpDown * 8f * (jump - 1f) * Time.deltaTime);
        }

        private void OnApplicationQuit()
        {
            try { Progress.Save(); } catch (Exception e) { Logger.LogError("saving progress: " + e.Message); }
        }

        // ---- messages and files ----

        internal static void Say(string msg, bool warn = false)
        {
            Safe.Log?.LogInfo(msg);
            if (!warn && Notice.All != null && !Notice.All.Value && Notice.Small(msg)) return;       // the menu shows it already
            if (!warn && !Menus.Open && (!Notice.Wanted(msg) || (msg = Notice.Rest(msg)) == "")) return;
            Menus.Say(msg, warn);
        }

        /// <summary>In your view while you play, or in the menu while that is open.</summary>
        internal static void Show(string msg) => Show(msg, false);      // Doggo Maps calls this one: never change it
        internal static void Show(string msg, bool sure)
        {
            if (Notice.All != null && !Notice.All.Value && Notice.Small(msg)) return;
            if (!sure && (!Notice.Wanted(msg) || (msg = Notice.Rest(msg)) == "")) return;
            if (Menus.Open) { Menus.Say(msg); return; }
            Notice.Add(msg);
        }

        private static readonly System.Text.RegularExpressions.Regex Tags = new System.Text.RegularExpressions.Regex("<[^>]*>");
        internal static string Clean(string s) => Tags.Replace(s ?? "", "").Trim();

        internal static string DataDir
        {
            get
            {
                string d = Path.Combine(Paths.ConfigPath, "DoggoLeveling");
                Directory.CreateDirectory(d);
                return d;
            }
        }
    }
}
