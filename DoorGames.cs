// The door to Doggo Games. Made by quest/tools/parts/doors.py: do not change it here. What is behind it is in the mod DoggoGames; without that mod it says that nothing is here.
using System;
using System.Text;
using System.Collections.Generic;
using AoQShared;
using BepInEx.Configuration;
using HarmonyLib;
using Photon.Pun;
using UnityEngine;
using PunPlayer = Photon.Realtime.Player;
using Object = UnityEngine.Object;

namespace DoggoLeveling
{
    internal static class Games
    {
        internal static GamesApi M = new GamesApi();
        internal static bool Host => PhotonNetwork.InRoom && PhotonNetwork.IsMasterClient;
        internal static string Not(string what) => (PhotonNetwork.InRoom ? "Only the host can " : "You are in no server. Host one first, then you can ") + what;
        internal static string Name(int actor)
        {
            var p = PhotonNetwork.InRoom ? PhotonNetwork.CurrentRoom.GetPlayer(actor) : null;
            return p != null ? Plugin.Clean(p.NickName) : "?";
        }
        internal static Dictionary<int, Vector3> Places()
        {
            var d = new Dictionary<int, Vector3>();
            var pm = PlayerManager.instance;
            foreach (var na in People())
            {
                if (na == null || na.photonView == null) continue;
                if (na.photonView.IsMine) { if (pm != null && pm.centerEyeAnchor != null) d[na.photonView.OwnerActorNr] = pm.centerEyeAnchor.transform.position; }
                else if (Link.Head(na, out var p)) d[na.photonView.OwnerActorNr] = p;
            }
            return d;
        }
        internal static NetworkAssign[] People()
        {
            return Lists.Of<NetworkAssign>(1f);
        }
        internal static bool HeadOf(int actor, out Vector3 head)
        {
            head = Vector3.zero;
            foreach (var na in People()) if (na != null && na.photonView != null && na.photonView.OwnerActorNr == actor && Link.Head(na, out head)) return true;
            return false;
        }
        internal static void Init()
        {
            var c = Plugin.Cfg;
            HordeSize = c.Bind("Games", "HordeSize", 35, new ConfigDescription("Titans at once in Horde and Titan rain. Too many slows the game down for everyone.", new AcceptableValueRange<int>(10, 80)));
            WaveBoss = c.Bind("Games", "BossEveryWaves", 5, new ConfigDescription("Wave survival: a boss every this many waves.", new AcceptableValueRange<int>(1, 20)));
            Minutes = c.Bind("Games", "Minutes", 5, new ConfigDescription("Length of tag, hide and seek, flags and blade fights.", new AcceptableValueRange<int>(1, 30)));
            FightHealth = c.Bind("Games", "FightHealth", 3, new ConfigDescription("Blade fights: hits before you are out.", new AcceptableValueRange<int>(1, 20)));
            DodgeLives = c.Bind("Games", "DodgeballLives", 1, new ConfigDescription("Dodgeball: hits before you are out.", new AcceptableValueRange<int>(1, 5)));
            DodgeRounds = c.Bind("Games", "DodgeballRounds", 3, new ConfigDescription("Dodgeball: rounds to win.", new AcceptableValueRange<int>(1, 9)));
            Everyone = c.Bind("Games", "IncludePlayersWithoutMod", false, "Tag and hide and seek: also count players without a mod. They don't see any messages, so tell them.");
            HillPoints = c.Bind("Games", "HillPoints", 40, new ConfigDescription("King of the hill: points to win. You get two each second you stand alone on the hill.", new AcceptableValueRange<int>(10, 200)));
            KillGoal = c.Bind("Games", "KillRaceGoal", 10, new ConfigDescription("Kill race: titan kills to win.", new AcceptableValueRange<int>(3, 100)));
            ParkCourse = c.Bind("Games", "ParkourCourse", 0, new ConfigDescription("Parkour race: 1 easy, 2 medium, 3 hard, 0 = one after the other.", new AcceptableValueRange<int>(0, 3)));
            PaintFort = c.Bind("Games", "PaintballOnTheFort", false, "Paintball games are played on the fort instead of the field.");
            Events = c.Bind("Games", "RandomEvents", false, "A random event every 4 minutes: all crawlers, all abnormals, a surprise boss, giants or a rush of titans.");
        }
        internal static readonly string[] About =
        {
            "Bigger and bigger waves of titans, with a boss every few waves.",
            "One boss after another.",
            "Titans fall from the sky.",
            "As many titans as you set, all the time.",
            "All titans change size every round, from tiny to giant.",
            "Whoever is it must touch someone. Points for not being it.",
            "One player seeks after 30 seconds. Whoever is found seeks too.",
            "Two teams, in the flag arena. Bring their flag to your base while your own is home. In your half you can knock them out by touching them.",
            "Everyone against everyone with blades.",
            "Two teams with blades.",
            "In the gym. Hit the other team with a ball, or catch theirs. Last team standing wins the round.",
            "On the paintball map, with paint guns. A hit sends you back to your base and gives the other team a point.",
            "Everyone together against goblins and skeletons, on foot with your blades. Every round is a new room, and every third room has a mini boss.",
            "In the colosseum, with blades. Stand alone on the hill in the middle to score.",
            "One player holds the bomb and passes it on by touching someone. Whoever holds it when it goes off is out. The last one wins.",
            "Kill titans. The first player with enough kills wins.",
            "After 10 seconds the floor is lava: touch it and you are out. The last one in the air wins.",
            "Together against waves of zombies on a graveyard. Hits and kills give points: open doors with them, and buy bombs, potions and strength.",
            "Together: protect the crystal of the castle for 12 waves. Alone works too.",
            "Blades, on the normal map. The circle gets smaller, and outside it you lose health. Who is down is out. The last one wins.",
            "On the paintball map, everyone for themselves. Every second hit gives you the next gun. The first with 10 hits wins.",
            "In a village of its own, with houses, a barn, a tower and a maze. Most of you look like crates, barrels, bushes and stones and hide. The others wait 40 seconds, and then they seek with paint guns. Who is found seeks too.",
            "In the sports hall, two teams. Run into the ball or hit it with your hands. 5 goals win.",
            "In the sports hall, two teams. Hit the ball over the net with your hands. 11 points win.",
            "In the sports hall. One after the other, five rounds with two balls each.",
            "Everyone on the same course. The first at the end wins.",
            "Together, only on Shiganshina. The Colossal Titan breaks the gate and the Armoured Titan runs in. Break his armour with thunder spears, cut behind his knees, then his nape, before the town has fallen. Everyone gets thunder spears."
        };
        internal static string AboutOf(int i) => About[i];
        internal static void Choose(int side) => M.Choose(side);
        internal static void Clear() => M.Clear();
        internal static ConfigEntry<int> DodgeLives;
        internal static ConfigEntry<int> DodgeRounds;
        internal static void Down(int winner, int loser) => M.Down(winner, loser);
        internal static void Event() => M.Event();
        internal static ConfigEntry<bool> Events;
        internal static ConfigEntry<bool> Everyone;
        internal static ConfigEntry<int> FightHealth;
        internal static bool FromSky => M.FromSky;
        internal static ConfigEntry<int> HillPoints;
        internal static ConfigEntry<int> HordeSize;
        internal static void IWon() => M.IWon();
        internal static ConfigEntry<int> KillGoal;
        internal static bool Message(PunPlayer from, string what, object[] d) => M.Message(from, what, d);
        internal static ConfigEntry<int> Minutes;
        internal static void MyKill() => M.MyKill();
        internal static int MyPick => M.MyPick;
        internal static readonly string[] Names = { "Wave survival", "Boss rush", "Titan rain", "Horde", "Size rounds", "Tag", "Hide and seek", "Capture the flag", "Blade fight", "Team blade fight", "Dodgeball", "Paintball", "Dungeon", "King of the hill", "Hot potato", "Kill race", "Floor is lava", "Zombies", "Protect the castle", "Battle royale", "Gun game", "Prop hunt", "Football", "Volleyball", "Bowling", "Parkour race", "Fight for Shiganshina" };
        internal static string On => M.On;
        internal static bool OwnSpawns => M.OwnSpawns;
        internal static ConfigEntry<bool> PaintFort;
        internal static ConfigEntry<int> ParkCourse;
        internal static int Pick { get => M.Pick; set => M.Pick = value; }
        internal static string PickText => M.PickText;
        internal static string Ready() => M.Ready();
        internal static void RoyaleOut(int actor) => M.RoyaleOut(actor);
        internal static bool Running => M.Running;
        internal static void SlowTick() => M.SlowTick();
        internal static void Start() => M.Start();
        internal static string Status() => M.Status();
        internal static void Stop(string why) => M.Stop(why);
        internal static string TeamsText() => M.TeamsText();
        internal static void Tick() => M.Tick();
        internal static bool TitansWanted => M.TitansWanted;
        internal static bool UsesGym => M.UsesGym;
        internal static ConfigEntry<int> WaveBoss;
    }
    internal class GamesApi
    {
        internal virtual void Choose(int side) {  }
        internal virtual void Clear() {  }
        internal virtual void Down(int winner, int loser) {  }
        internal virtual void Event() { Parts.Need(Parts.Games); }
        internal virtual bool FromSky => default;
        internal virtual void IWon() {  }
        internal virtual bool Message(PunPlayer from, string what, object[] d) { return default; }
        internal virtual void MyKill() {  }
        internal virtual int MyPick => -1;
        internal virtual string On => "";
        internal virtual bool OwnSpawns => default;
        internal virtual int Pick { get => default; set { } }
        internal virtual string PickText => "";
        internal virtual string Ready() { return ""; }
        internal virtual void RoyaleOut(int actor) {  }
        internal virtual bool Running => default;
        internal virtual void SlowTick() {  }
        internal virtual void Start() { Parts.Need(Parts.Games); }
        internal virtual string Status() { return ""; }
        internal virtual void Stop(string why) {  }
        internal virtual string TeamsText() { return ""; }
        internal virtual void Tick() {  }
        internal virtual bool TitansWanted => default;
        internal virtual bool UsesGym => default;
    }

    internal static class NewGames
    {
        internal static NewGamesApi M = new NewGamesApi();
        internal static string BestTime(int c) { int b = Progress.Get("best_par" + c); return b > 0 ? $"{b / 100}.{b % 100:00} s" : "none yet"; }
        internal static int BestRange => Progress.Get("range_best");
        internal static void Build() => M.Build();
        internal static readonly string[] Courses = { "Easy", "Medium", "Hard" };
        internal static void GoCourse(int c) => M.GoCourse(c);
        internal static void Gone() => M.Gone();
        internal static bool Message(PunPlayer from, string what, object[] d) => M.Message(from, what, d);
        internal static bool Royale => M.Royale;
        internal static void Tick() => M.Tick();
    }
    internal class NewGamesApi
    {
        internal virtual void Build() {  }
        internal virtual void GoCourse(int c) { Parts.Need(Parts.Games); }
        internal virtual void Gone() {  }
        internal virtual bool Message(PunPlayer from, string what, object[] d) { return default; }
        internal virtual bool Royale => default;
        internal virtual void Tick() {  }
    }

    internal static class Paintball
    {
        internal static PaintballApi M = new PaintballApi();
        internal static void Init()
        {
            var c = Plugin.Cfg;
            Points = c.Bind("Games", "PaintballPoints", 25, new ConfigDescription("Paintball: hits a team needs to win.", new AcceptableValueRange<int>(3, 100)));
            LeftHanded = c.Bind("Paintball", "LeftHanded", false, "Hold the paint gun in your left hand.");
            PlainGuns = c.Bind("Games", "PaintballEveryoneUsesTheMarker", false, "Paintball games you host: everyone uses the Marker, whatever they bought.");
        }
        internal sealed class Weapon
        {
            internal string Name, About;
            internal int Price, Mag, Pellets;
            internal float Speed, Drop, Every, Reload, Spread, Muzzle;
            internal bool Hold;                          
            internal object[][] Boxes;
        }
        internal static object[] B(float x, float y, float z, float hx, float hy, float hz, string colour) => new object[] { new Vector3(x, y, z), new Vector3(hx, hy, hz), colour };
        internal static readonly Weapon[] Weapons =
        {
            new Weapon { Name = "Marker", About = "The gun everyone has. 30 shots, steady fire.", Price = 0, Speed = 48f, Drop = 5f, Every = 0.25f, Reload = 1.4f, Spread = 0.008f, Mag = 30, Pellets = 1, Hold = true, Muzzle = 0.43f },
            new Weapon
            {
                Name = "Pistol", About = "Fast and exact, and quick to reload. 12 shots, one for each pull.", Price = 1500, Speed = 60f, Drop = 4f, Every = 0.14f, Reload = 0.8f, Spread = 0.004f, Mag = 12, Pellets = 1, Muzzle = 0.21f,
                Boxes = new[] { B(0f, 0.04f, 0.05f, 0.016f, 0.028f, 0.07f, "2B3142"), B(0f, 0.055f, 0.15f, 0.011f, 0.011f, 0.05f, "8A94A6"), B(0f, -0.03f, 0f, 0.014f, 0.045f, 0.02f, "1C2130"), B(0f, 0.075f, 0.02f, 0.012f, 0.008f, 0.04f, null) }
            },
            new Weapon
            {
                Name = "Shotgun", About = "Seven balls of paint at once. Best up close. 6 shots.", Price = 2500, Speed = 42f, Drop = 7f, Every = 0.9f, Reload = 2f, Spread = 0.06f, Mag = 6, Pellets = 7, Muzzle = 0.53f,
                Boxes = new[] { B(0f, 0.045f, 0.08f, 0.026f, 0.034f, 0.14f, "6B4A2E"), B(0.012f, 0.06f, 0.36f, 0.011f, 0.011f, 0.16f, "8A94A6"), B(-0.012f, 0.06f, 0.36f, 0.011f, 0.011f, 0.16f, "8A94A6"), B(0f, 0.02f, 0.26f, 0.022f, 0.018f, 0.06f, "2B3142"),
                    B(0f, -0.03f, 0f, 0.016f, 0.05f, 0.022f, "1C2130"), B(0f, 0.03f, -0.16f, 0.024f, 0.03f, 0.09f, "59391F"), B(0f, 0.1f, 0.08f, 0.03f, 0.012f, 0.05f, null) }
            },
            new Weapon
            {
                Name = "Rifle", About = "Automatic: hold the trigger. 40 shots, but they spread.", Price = 4000, Speed = 52f, Drop = 5f, Every = 0.09f, Reload = 1.8f, Spread = 0.022f, Mag = 40, Pellets = 1, Hold = true, Muzzle = 0.51f,
                Boxes = new[] { B(0f, 0.045f, 0.08f, 0.022f, 0.032f, 0.16f, "2B3142"), B(0f, 0.055f, 0.36f, 0.01f, 0.01f, 0.14f, "8A94A6"), B(0f, -0.04f, 0.12f, 0.014f, 0.055f, 0.024f, "1C2130"), B(0f, -0.03f, 0f, 0.016f, 0.05f, 0.022f, "1C2130"),
                    B(0f, 0.035f, -0.17f, 0.02f, 0.026f, 0.1f, "2B3142"), B(0f, 0.045f, 0.27f, 0.02f, 0.022f, 0.07f, "3A4254"), B(0f, 0.115f, 0.06f, 0.03f, 0.03f, 0.05f, null) }
            },
            new Weapon
            {
                Name = "Sniper", About = "One fast, straight shot that reaches across the map. 5 shots, and slow.", Price = 6000, Speed = 150f, Drop = 0.6f, Every = 1.6f, Reload = 2.4f, Spread = 0f, Mag = 5, Pellets = 1, Muzzle = 0.88f,
                Boxes = new[] { B(0f, 0.045f, 0.1f, 0.02f, 0.03f, 0.2f, "3A4254"), B(0f, 0.055f, 0.55f, 0.008f, 0.008f, 0.28f, "8A94A6"), B(0f, 0.1f, 0.1f, 0.013f, 0.013f, 0.09f, "1C2130"), B(0f, 0.078f, 0.04f, 0.006f, 0.012f, 0.008f, "1C2130"),
                    B(0f, 0.078f, 0.16f, 0.006f, 0.012f, 0.008f, "1C2130"), B(0f, -0.03f, 0f, 0.016f, 0.05f, 0.022f, "1C2130"), B(0f, 0.03f, -0.2f, 0.022f, 0.032f, 0.12f, "3A4254"), B(0f, 0.055f, 0.84f, 0.014f, 0.014f, 0.03f, "1C2130"),
                    B(0f, 0.075f, -0.08f, 0.022f, 0.01f, 0.04f, null) }
            }
        };
        internal static bool Owns(int w) => w == 0 || Progress.Get("own_gun" + w) == 1;
        internal static int Chosen => Progress.Get("paint_gun");
        internal static string Best() => M.Best();
        internal static bool Hunt => M.Hunt;
        internal static ConfigEntry<bool> LeftHanded;
        internal static bool Message(PunPlayer from, string what, object[] d) => M.Message(from, what, d);
        internal static ConfigEntry<bool> PlainGuns;
        internal static ConfigEntry<int> Points;
        internal static void SlowTick() => M.SlowTick();
        internal static void Tick() => M.Tick();
        internal static void Use(int w) => M.Use(w);
        internal static bool Wall(Vector3 from, Vector3 to, out RaycastHit first) => M.Wall(from, to, out first);
    }
    internal class PaintballApi
    {
        internal virtual string Best() { return ""; }
        internal virtual bool Hunt => default;
        internal virtual bool Message(PunPlayer from, string what, object[] d) { return default; }
        internal virtual void SlowTick() {  }
        internal virtual void Tick() {  }
        internal virtual void Use(int w) { Parts.Need(Parts.Games); }
        internal virtual bool Wall(Vector3 from, Vector3 to, out RaycastHit first) { first = default; return default; }
    }

    internal static class Ctf
    {
        internal static CtfApi M = new CtfApi();
        internal static void Init()
        {
            var c = Plugin.Cfg;
            Points = c.Bind("Games", "FlagsToWin", 3, new ConfigDescription("Capture the flag: flags a team needs to win.", new AcceptableValueRange<int>(1, 10)));
            Guns = c.Bind("Games", "FlagsWithPaintGuns", false, "Capture the flag: everyone also has a paint gun. A hit knocks the other player out.");
        }
        internal static ConfigEntry<bool> Guns;
        internal static bool Message(PunPlayer from, string what, object[] d) => M.Message(from, what, d);
        internal static ConfigEntry<int> Points;
        internal static float Run => M.Run;
        internal static void Tick() => M.Tick();
    }
    internal class CtfApi
    {
        internal virtual bool Message(PunPlayer from, string what, object[] d) { return default; }
        internal virtual float Run => 1f;
        internal virtual void Tick() {  }
    }

    internal static class Dodge
    {
        internal static DodgeApi M = new DodgeApi();
        internal static bool Alive => M.Alive;
        internal static void Caught(int thrower) => M.Caught(thrower);
        internal static bool Enemy(int actor) => M.Enemy(actor);
        internal static void Hit(int thrower) => M.Hit(thrower);
        internal static void Keep(GameObject player, Vector3 place) => M.Keep(player, place);
        internal static bool Message(PunPlayer from, string what, object[] d) => M.Message(from, what, d);
        internal static bool On => M.On;
    }
    internal class DodgeApi
    {
        internal virtual bool Alive => default;
        internal virtual void Caught(int thrower) {  }
        internal virtual bool Enemy(int actor) { return default; }
        internal virtual void Hit(int thrower) {  }
        internal virtual void Keep(GameObject player, Vector3 place) {  }
        internal virtual bool Message(PunPlayer from, string what, object[] d) { return default; }
        internal virtual bool On => default;
    }

    internal static class Races
    {
        internal static RacesApi M = new RacesApi();
        internal static void Init() =>
            Size = Plugin.Cfg.Bind("Races", "CheckpointSize", 6f, new ConfigDescription("How close you must get to a checkpoint, in metres.", new AcceptableValueRange<float>(2f, 25f)));
        internal static void AddPoint() => M.AddPoint();
        internal static bool CanEnd => M.CanEnd;
        internal static string Course() => M.Course();
        internal static void DeleteCourse() => M.DeleteCourse();
        internal static void EndForAll() => M.EndForAll();
        internal static void Leave() => M.Leave();
        internal static void Message(PunPlayer from, string what, object[] d) => M.Message(from, what, d);
        internal static void OnScene() => M.OnScene();
        internal static bool Racing => M.Racing;
        internal static void Redraw() => M.Redraw();
        internal static void RemovePoint() => M.RemovePoint();
        internal static void Rings() => M.Rings();
        internal static bool Shown { get => M.Shown; set => M.Shown = value; }
        internal static ConfigEntry<float> Size;
        internal static void SlowTick() => M.SlowTick();
        internal static void StartRace(bool everyone) => M.StartRace(everyone);
        internal static string Status() => M.Status();
        internal static void Tick() => M.Tick();
    }
    internal class RacesApi
    {
        internal virtual void AddPoint() { Parts.Need(Parts.Games); }
        internal virtual bool CanEnd => default;
        internal virtual string Course() { return ""; }
        internal virtual void DeleteCourse() {  }
        internal virtual void EndForAll() {  }
        internal virtual void Leave() {  }
        internal virtual void Message(PunPlayer from, string what, object[] d) {  }
        internal virtual void OnScene() {  }
        internal virtual bool Racing => default;
        internal virtual void Redraw() {  }
        internal virtual void RemovePoint() {  }
        internal virtual void Rings() { Parts.Need(Parts.Games); }
        internal virtual bool Shown { get => default; set { } }
        internal virtual void SlowTick() {  }
        internal virtual void StartRace(bool everyone) { Parts.Need(Parts.Games); }
        internal virtual string Status() { return ""; }
        internal virtual void Tick() {  }
    }

    internal static class Shigan
    {
        internal static ShiganApi M = new ShiganApi();
        internal static bool AtCentre => M.AtCentre;
        internal static bool Blast(Vector3 at) => M.Blast(at);
        internal static bool Fresh => M.Fresh;
        internal static Vector3 Goal => M.Goal;
        internal static bool Hard => M.Hard;
        internal static string HardStatus() => M.HardStatus();
        internal static bool Lends => M.Lends;
        internal static bool On => M.On;
        internal static string Status() => M.Status();
    }
    internal class ShiganApi
    {
        internal virtual bool AtCentre => default;
        internal virtual bool Blast(Vector3 at) { return default; }
        internal virtual bool Fresh => default;
        internal virtual Vector3 Goal => default;
        internal virtual bool Hard => default;
        internal virtual string HardStatus() { return ""; }
        internal virtual bool Lends => default;
        internal virtual bool On => default;
        internal virtual string Status() { return ""; }
    }
}
