// The door to Doggo Dungeon. Made by quest/tools/parts/doors.py: do not change it here. What is behind it is in the mod DoggoDungeon; without that mod it says that nothing is here.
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
    internal static class Dungeon
    {
        internal static DungeonApi M = new DungeonApi();
        internal static int NextHard { get { int h = Progress.Get("dg_hard"); return h > 0 && h < 4 ? h - 1 : 1; } set { Progress.Put("dg_hard", Mathf.Clamp(value, 0, 2) + 1); } }
        internal static bool Aim(Vector3 start, Vector3 dir, float far, out Vector3 found) => M.Aim(start, dir, far, out found);
        internal static void Begin(int players) => M.Begin(players);
        internal static int Cash => M.Cash;
        internal static void Clear() => M.Clear();
        internal static void End() => M.End();
        internal static bool Fight => M.Fight;
        internal static readonly string[] HardNames = { "Easy", "Normal", "Nightmare" };
        internal static void Heal(int much) => M.Heal(much);
        internal static bool HostTick(float dt) => M.HostTick(dt);
        internal static void Left() => M.Left();
        internal static bool Message(PunPlayer from, string what, object[] d) => M.Message(from, what, d);
        internal static bool On => M.On;
        internal static void OpenDoor(int i, int who) => M.OpenDoor(i, who);
        internal static bool Pay(int n) => M.Pay(n);
        internal static void Rebuild() => M.Rebuild();
        internal const string RoomKey = "dgRoom";
        internal static string Status() => M.Status();
        internal const int Stunned = 2;
        internal static void Thrown(Vector3 at, float reach, int amount, int effect) => M.Thrown(at, reach, amount, effect);
        internal static void Tick() => M.Tick();
        internal static bool Touches(Vector3 from, Vector3 to, out Vector3 at) => M.Touches(from, to, out at);
    }
    internal class DungeonApi
    {
        internal virtual bool Aim(Vector3 start, Vector3 dir, float far, out Vector3 found) { found = default; return default; }
        internal virtual void Begin(int players) { Parts.Need(Parts.Dungeon); }
        internal virtual int Cash => default;
        internal virtual void Clear() {  }
        internal virtual void End() {  }
        internal virtual bool Fight => default;
        internal virtual void Heal(int much) {  }
        internal virtual bool HostTick(float dt) { return default; }
        internal virtual void Left() {  }
        internal virtual bool Message(PunPlayer from, string what, object[] d) { return default; }
        internal virtual bool On => default;
        internal virtual void OpenDoor(int i, int who) {  }
        internal virtual bool Pay(int n) { return default; }
        internal virtual void Rebuild() {  }
        internal virtual string Status() { return ""; }
        internal virtual void Thrown(Vector3 at, float reach, int amount, int effect) {  }
        internal virtual void Tick() {  }
        internal virtual bool Touches(Vector3 from, Vector3 to, out Vector3 at) { at = default; return default; }
    }

    internal static class Rooms
    {
        internal static RoomsApi M = new RoomsApi();
        internal static void Build(int room) => M.Build(room);
        internal static void Clear() => M.Clear();
        internal const int Last = 30;
        internal static GameObject Put(string model, Vector3 at, float yaw, float size) => M.Put(model, at, yaw, size);
        internal const int Shop = 1000;
        internal static string Tint(string hex, int room) => M.Tint(hex, room);
    }
    internal class RoomsApi
    {
        internal virtual void Build(int room) {  }
        internal virtual void Clear() {  }
        internal virtual GameObject Put(string model, Vector3 at, float yaw, float size) { return default; }
        internal virtual string Tint(string hex, int room) { return hex; }
    }

    internal static class Arms
    {
        internal static ArmsApi M = new ArmsApi();
        internal sealed class Arm { internal string Name, About, Model, Shot; internal int Price; internal float Wait; }
        internal static readonly Arm[] All =
        {
            new Arm { Name = "Blades", About = "What you always have: one in each hand. Fast." },
            new Arm { Name = "Long sword", About = "Twice as long as a blade. One swing cuts everything it goes through.", Price = 2500, Model = "w_sword" },
            new Arm { Name = "War hammer", About = "Slow and heavy. Stuns what it hits, and hurts what stands next to it.", Price = 4000, Model = "w_hammer" },
            new Arm { Name = "Bow", About = "In your other hand. Hold the trigger, pull your hand back, let go. Heads count double.", Price = 4000, Model = "w_bow", Shot = "arrow" },
            new Arm { Name = "Fire staff", About = "Trigger: a ball of fire that bursts and hurts everything around it.", Price = 6000, Model = "w_fire", Shot = "fireball", Wait = 1.3f },
            new Arm { Name = "Ice staff", About = "Trigger: fast shards of ice. What they hit is slow for 3 seconds.", Price = 4000, Model = "w_ice", Shot = "iceshard", Wait = 0.8f },
            new Arm { Name = "Storm staff", About = "Trigger: lightning that finds a monster in front of you and jumps to 3 more.", Price = 6000, Model = "w_storm", Wait = 1.7f },
            new Arm { Name = "Healing staff", About = "Trigger: a bolt of light. Grip: gives 1 health to everyone near you, every 12 seconds.", Price = 2500, Model = "w_heal", Shot = "lightball", Wait = 0.7f }
        };
        internal struct Item { internal string Name, About, Key, Model; internal int Price, N, Most; }
        internal static readonly Item[] Items =
        {
            new Item { Name = "Potion", About = "Hold it to your mouth: 2 health.", Key = "dg_potion", Model = "potion", Price = 200, N = 1, Most = 10 },
            new Item { Name = "Bombs", About = "Hurt and stun everything within 3.5 metres.", Key = "dg_bomb", Model = "bomb", Price = 250, N = 2, Most = 10 },
            new Item { Name = "Throwing knives", About = "Fast and straight. Heads count double.", Key = "dg_knife", Model = "knife", Price = 150, N = 5, Most = 30 }
        };
        internal struct Up { internal string Name, About; internal int Price; }
        internal static readonly Up[] Ups =
        {
            new Up { Name = "Poisoned blades", About = "What you cut is poisoned for 5 seconds.", Price = 2500 },
            new Up { Name = "Burning sword", About = "What you cut burns for 3 seconds.", Price = 4000 },
            new Up { Name = "Earthquake", About = "The hammer hits everything within 3.6 metres, not 1.8.", Price = 4000 },
            new Up { Name = "Triple arrows", About = "Three arrows at once.", Price = 4000 },
            new Up { Name = "Big fire", About = "The ball bursts half as wide again, and sets monsters on fire.", Price = 6000 },
            new Up { Name = "Deep freeze", About = "Ice stops small monsters completely.", Price = 4000 },
            new Up { Name = "Thunderstorm", About = "The lightning jumps to 6 more monsters, not 3.", Price = 6000 },
            new Up { Name = "Holy light", About = "Heals 2 health, every 8 seconds.", Price = 4000 }
        };
        internal static int Armour => Mathf.Clamp(Progress.Get("dg_armour"), 0, 3);
        internal static int ArmourPrice => Armour == 0 ? 2500 : Armour == 1 ? 4000 : 6000;
        internal static bool Better(int w) => Progress.Get("own_up" + w) == 1;
        internal static int Class { get { int c = Progress.Get("dg_class"); return c > 0 && c < Classes.Length ? c : 0; } set { Progress.Put("dg_class", Mathf.Clamp(value, 0, Classes.Length - 1)); } }
        internal static int Count(int i) => Mathf.Clamp(Progress.Get(Items[i].Key), 0, Items[i].Most);
        internal static bool HasShield => Progress.Get("own_shield") == 1;
        internal static int Mine { get { int w = Progress.Get("dg_arm"); return w > 0 && w < All.Length && Owns(w) ? w : 0; } }
        internal static bool Owns(int w) => w == 0 || Progress.Get("own_arm" + w) == 1;
        internal static bool Room(int i) => Count(i) < Items[i].Most;
        internal static bool WantsShield => HasShield && Progress.Get("dg_shield") == 1;
        internal const int Blades = 0;
        internal const int Bombs = 1;
        internal static void BuyArmour() => M.BuyArmour();
        internal static void BuyItem(int i) => M.BuyItem(i);
        internal static void BuyUp(int w) => M.BuyUp(w);
        internal static readonly string[] ClassAbout = {
            "Nothing special.", "1 more health, and blades, sword and hammer do 20% more damage.", "The bow does 30% more damage, throwing knives 50% more.",
            "Fire, ice and storm do 25% more damage, and shoot sooner.", "The healing staff gives 1 more health, and you heal 1 health every 25 seconds."
        };
        internal static readonly string[] Classes = { "No class", "Knight", "Archer", "Mage", "Healer" };
        internal static void Find(int i, int n) => M.Find(i, n);
        internal static void Forget() => M.Forget();
        internal const int Knives = 2;
        internal const int Potion = 0;
        internal static void Rebuild() => M.Rebuild();
        internal const int ShieldPrice = 2500;
        internal static void SlowTick() => M.SlowTick();
        internal static void Stronger() => M.Stronger();
        internal static void Use(int w) => M.Use(w);
        internal static void UseShield() => M.UseShield();
    }
    internal class ArmsApi
    {
        internal virtual void BuyArmour() { Parts.Need(Parts.Dungeon); }
        internal virtual void BuyItem(int i) { Parts.Need(Parts.Dungeon); }
        internal virtual void BuyUp(int w) { Parts.Need(Parts.Dungeon); }
        internal virtual void Find(int i, int n) {  }
        internal virtual void Forget() {  }
        internal virtual void Rebuild() {  }
        internal virtual void SlowTick() {  }
        internal virtual void Stronger() {  }
        internal virtual void Use(int w) { Parts.Need(Parts.Dungeon); }
        internal virtual void UseShield() { Parts.Need(Parts.Dungeon); }
    }

    internal static class Beasts
    {
        internal static BeastsApi M = new BeastsApi();
        internal static bool Aim(Vector3 start, Vector3 dir, float far, out Vector3 found) => M.Aim(start, dir, far, out found);
        internal static Vector3 At => M.At;
        internal static void Clear() => M.Clear();
        internal static int Count => M.Count;
        internal static void Dismiss() => M.Dismiss();
        internal const int Dragon = 5;
        internal const int Golem = 6;
        internal static bool Here => M.Here;
        internal static void Init() => M.Init();
        internal static bool Is(Collider c) => M.Is(c);
        internal const int Jack = 9;
        internal const int Kraken = 4;
        internal static bool Message(PunPlayer from, string what, object[] d) => M.Message(from, what, d);
        internal const int Monkey = 0;
        internal static string Name(int which) => M.Name(which);
        internal static int Now => M.Now;
        internal static void Redo() => M.Redo();
        internal const int Ripper = 8;
        internal static readonly Vector3 RipperHome = new Vector3(0f, 0f, -395f);
        internal const int Roc = 1;
        internal const int Samurai = 7;
        internal static float Slow => M.Slow;
        internal static string Stat(int which) => M.Stat(which);
        internal static string Status() => M.Status();
        internal static void Struck(Vector3 from) => M.Struck(from);
        internal static void Summon(int which, Vector3 where, Vector3 caller) => M.Summon(which, where, caller);
        internal static int Third { get => M.Third; set => M.Third = value; }
        internal static readonly string[] ThirdModes = { "By chance (1 of 5)", "Always", "Never" };
        internal static void Thrown(Vector3 p, float reach, int amount) => M.Thrown(p, reach, amount);
        internal static void Tick() => M.Tick();
        internal static void Weaken(int percent) => M.Weaken(percent);
        internal const int Widow = 3;
        internal const int Wyrm = 2;
    }
    internal class BeastsApi
    {
        internal virtual bool Aim(Vector3 start, Vector3 dir, float far, out Vector3 found) { found = default; return default; }
        internal virtual Vector3 At => default;
        internal virtual void Clear() {  }
        internal virtual int Count => 10;
        internal virtual void Dismiss() {  }
        internal virtual bool Here => default;
        internal virtual void Init() {  }
        internal virtual bool Is(Collider c) { return default; }
        internal virtual bool Message(PunPlayer from, string what, object[] d) { return default; }
        internal virtual string Name(int which) { return new[] { "Monkey King", "Storm Roc", "Sand Wyrm", "Widow Queen", "Kraken", "Ember Dragon", "Stone Golem", "Ghost Samurai", "Wall Ripper", "Giant Lumberjack" }[which]; }
        internal virtual int Now => default;
        internal virtual void Redo() {  }
        internal virtual float Slow => 1f;
        internal virtual string Stat(int which) { return new[] { "monkey", "roc", "wyrm", "widow", "kraken", "ember", "golem", "samurai", "ripper", "jack" }[which]; }
        internal virtual string Status() { return ""; }
        internal virtual void Struck(Vector3 from) {  }
        internal virtual void Summon(int which, Vector3 where, Vector3 caller) { Parts.Need(Parts.Dungeon); }
        internal virtual int Third { get => default; set { } }
        internal virtual void Thrown(Vector3 p, float reach, int amount) {  }
        internal virtual void Tick() {  }
        internal virtual void Weaken(int percent) {  }
    }

    internal static class Rebels
    {
        internal static RebelsApi M = new RebelsApi();
        internal static bool AimFor(Vector3 start, Vector3 dir, float far, out Vector3 found) => M.AimFor(start, dir, far, out found);
        internal static Vector3 At => M.At;
        internal static void Clear() => M.Clear();
        internal static void Dismiss() => M.Dismiss();
        internal static bool Here => M.Here;
        internal static void Init(Harmony h) => M.Init(h);
        internal static bool Message(PunPlayer from, string what, object[] d) => M.Message(from, what, d);
        internal const string Name = "Captain Rusk";
        internal const string Stat = "rusk";
        internal static string Status() => M.Status();
        internal static void Summon() => M.Summon();
        internal static void Thrown(Vector3 p, float reach, int amount) => M.Thrown(p, reach, amount);
        internal static void Tick() => M.Tick();
        internal static bool Touches(Vector3 from, Vector3 to, out Vector3 at) => M.Touches(from, to, out at);
        internal static void Weaken(int percent) => M.Weaken(percent);
    }
    internal class RebelsApi
    {
        internal virtual bool AimFor(Vector3 start, Vector3 dir, float far, out Vector3 found) { found = default; return default; }
        internal virtual Vector3 At => default;
        internal virtual void Clear() {  }
        internal virtual void Dismiss() {  }
        internal virtual bool Here => default;
        internal virtual void Init(Harmony h) {  }
        internal virtual bool Message(PunPlayer from, string what, object[] d) { return default; }
        internal virtual string Status() { return ""; }
        internal virtual void Summon() { Parts.Need(Parts.Dungeon); }
        internal virtual void Thrown(Vector3 p, float reach, int amount) {  }
        internal virtual void Tick() {  }
        internal virtual bool Touches(Vector3 from, Vector3 to, out Vector3 at) { at = default; return default; }
        internal virtual void Weaken(int percent) {  }
    }

    internal static class Mountain
    {
        internal static MountainApi M = new MountainApi();
        internal static bool Aim(Vector3 start, Vector3 dir, float far, out Vector3 found) => M.Aim(start, dir, far, out found);
        internal static Vector3 At => M.At;
        internal static void Clear() => M.Clear();
        internal static void Dismiss() => M.Dismiss();
        internal static bool Here => M.Here;
        internal static void Init(Harmony h) => M.Init(h);
        internal static bool Is(TitanAI_Multi t) => M.Is(t);
        internal static bool Message(PunPlayer from, string what, object[] d) => M.Message(from, what, d);
        internal static string Status() => M.Status();
        internal static void Summon(Vector3 where, float turn) => M.Summon(where, turn);
        internal static void Thrown(Vector3 p, float reach, int amount) => M.Thrown(p, reach, amount);
        internal static void Tick(float dt) => M.Tick(dt);
        internal static void Weaken(int percent) => M.Weaken(percent);
    }
    internal class MountainApi
    {
        internal virtual bool Aim(Vector3 start, Vector3 dir, float far, out Vector3 found) { found = default; return default; }
        internal virtual Vector3 At => default;
        internal virtual void Clear() {  }
        internal virtual void Dismiss() {  }
        internal virtual bool Here => default;
        internal virtual void Init(Harmony h) {  }
        internal virtual bool Is(TitanAI_Multi t) { return default; }
        internal virtual bool Message(PunPlayer from, string what, object[] d) { return default; }
        internal virtual string Status() { return ""; }
        internal virtual void Summon(Vector3 where, float turn) { Parts.Need(Parts.Dungeon); }
        internal virtual void Thrown(Vector3 p, float reach, int amount) {  }
        internal virtual void Tick(float dt) {  }
        internal virtual void Weaken(int percent) {  }
    }
}
