// The door to Doggo Bosses. Made by quest/tools/parts/doors.py: do not change it here. What is behind it is in the mod DoggoBosses; without that mod it says that nothing is here.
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
    internal static class Ape
    {
        internal static ApeApi M = new ApeApi();
        internal static bool AimFor(Vector3 start, Vector3 dir, float far, out Vector3 found) => M.AimFor(start, dir, far, out found);
        internal static Vector3 At => M.At;
        internal static void Blood(Vector3 at, int n) => M.Blood(at, n);
        internal static void Borrow() => M.Borrow();
        internal static void Clear() => M.Clear();
        internal const string Credit = "Beast Titan: model, textures, animations and voice by the makers of Attack on Quest, used with their permission.";
        internal static void Dismiss() => M.Dismiss();
        internal static GameObject Fx(string name, Vector3 at, float size, float lasts) => M.Fx(name, at, size, lasts);
        internal const int Grab = 8;
        internal static bool Here => M.Here;
        internal static bool Is(Collider c) => M.Is(c);
        internal static float Left01 => M.Left01;
        internal static bool Message(PunPlayer who, string what, object[] d) => M.Message(who, what, d);
        internal const string Name = "Beast Titan";
        internal static void Order(int what) => M.Order(what);
        internal const int Pick = 9;
        internal const int Slam = 7;
        internal static void Speared(Vector3 p, int amount) => M.Speared(p, amount);
        internal const string Stat = "ape";
        internal static string Status() => M.Status();
        internal static void Summon(Vector3 where) => M.Summon(where);
        internal const int Sweep = 17;
        internal static void Thrown(Vector3 p, float reach, int amount) => M.Thrown(p, reach, amount);
        internal static void Tick() => M.Tick();
        internal static void Torn(Vector3 p, float size) => M.Torn(p, size);
        internal static void Weaken(int percent) => M.Weaken(percent);
    }
    internal class ApeApi
    {
        internal virtual bool AimFor(Vector3 start, Vector3 dir, float far, out Vector3 found) { found = default; return default; }
        internal virtual Vector3 At => default;
        internal virtual void Blood(Vector3 at, int n) {  }
        internal virtual void Borrow() {  }
        internal virtual void Clear() {  }
        internal virtual void Dismiss() {  }
        internal virtual GameObject Fx(string name, Vector3 at, float size, float lasts) { return default; }
        internal virtual bool Here => default;
        internal virtual bool Is(Collider c) { return default; }
        internal virtual float Left01 => default;
        internal virtual bool Message(PunPlayer who, string what, object[] d) { return default; }
        internal virtual void Order(int what) {  }
        internal virtual void Speared(Vector3 p, int amount) {  }
        internal virtual string Status() { return ""; }
        internal virtual void Summon(Vector3 where) { Parts.Need(Parts.Bosses); }
        internal virtual void Thrown(Vector3 p, float reach, int amount) {  }
        internal virtual void Tick() {  }
        internal virtual void Torn(Vector3 p, float size) {  }
        internal virtual void Weaken(int percent) {  }
    }

    internal static class Eren
    {
        internal static ErenApi M = new ErenApi();
        internal static bool AimFor(Vector3 start, Vector3 dir, float far, out Vector3 found) => M.AimFor(start, dir, far, out found);
        internal static Vector3 At => M.At;
        internal const int Charge = 16;
        internal static void Clear() => M.Clear();
        internal const int Combo = 14;
        internal const string Credit = "Attack Titan: model, textures, animations and sounds by the makers of Attack on Quest, used with their permission.";
        internal static void Dismiss() => M.Dismiss();
        internal const int Hammer = 17;
        internal static bool Here => M.Here;
        internal const int Hook = 5;
        internal static bool Is(Collider c) => M.Is(c);
        internal const int Jump = 8;
        internal static float Left01 => M.Left01;
        internal static bool Message(PunPlayer who, string what, object[] d) => M.Message(who, what, d);
        internal const string Name = "Attack Titan";
        internal static void Order(int what) => M.Order(what);
        internal static readonly KeyValuePair<int, string>[] Orders = {
            new KeyValuePair<int, string>(-1, "Come"), new KeyValuePair<int, string>(5, "Punch"), new KeyValuePair<int, string>(14, "Punch x3"), new KeyValuePair<int, string>(16, "Charge"),
            new KeyValuePair<int, string>(17, "Hammer"), new KeyValuePair<int, string>(7, "Spin kick"), new KeyValuePair<int, string>(8, "Fly kick"), new KeyValuePair<int, string>(9, "Stomp"),
            new KeyValuePair<int, string>(23, "Six fists"), new KeyValuePair<int, string>(24, "Leap"), new KeyValuePair<int, string>(25, "Bite"), new KeyValuePair<int, string>(26, "Backfist"), new KeyValuePair<int, string>(27, "Rock"), new KeyValuePair<int, string>(11, "Scream")
        };
        internal static void Speared(Vector3 p, int amount) => M.Speared(p, amount);
        internal const int Spin = 7;
        internal const string Stat = "eren";
        internal static string Status() => M.Status();
        internal const int Stomp = 9;
        internal static void Summon(Vector3 where) => M.Summon(where);
        internal static void Thrown(Vector3 p, float reach, int amount) => M.Thrown(p, reach, amount);
        internal static void Tick() => M.Tick();
        internal static void Weaken(int percent) => M.Weaken(percent);
    }
    internal class ErenApi
    {
        internal virtual bool AimFor(Vector3 start, Vector3 dir, float far, out Vector3 found) { found = default; return default; }
        internal virtual Vector3 At => default;
        internal virtual void Clear() {  }
        internal virtual void Dismiss() {  }
        internal virtual bool Here => default;
        internal virtual bool Is(Collider c) { return default; }
        internal virtual float Left01 => default;
        internal virtual bool Message(PunPlayer who, string what, object[] d) { return default; }
        internal virtual void Order(int what) {  }
        internal virtual void Speared(Vector3 p, int amount) {  }
        internal virtual string Status() { return ""; }
        internal virtual void Summon(Vector3 where) { Parts.Need(Parts.Bosses); }
        internal virtual void Thrown(Vector3 p, float reach, int amount) {  }
        internal virtual void Tick() {  }
        internal virtual void Weaken(int percent) {  }
    }

    internal static class Jaw
    {
        internal static JawApi M = new JawApi();
        internal static bool AimFor(Vector3 start, Vector3 dir, float far, out Vector3 found) => M.AimFor(start, dir, far, out found);
        internal static Vector3 At => M.At;
        internal static void Clear() => M.Clear();
        internal const string Credit = "Jaw Titan: both models by HiGuys920 on Sketchfab, licence CC BY 4.0. Changed: new skeleton, mouth, pictures and moves, fewer triangles.";
        internal static void Dismiss() => M.Dismiss();
        internal const int Falco = 1;
        internal static bool Here => M.Here;
        internal static void Init() => M.Init();
        internal static bool Is(Collider c) => M.Is(c);
        internal static float Left01 => M.Left01;
        internal static bool Message(PunPlayer who, string what, object[] d) => M.Message(who, what, d);
        internal const string Name = "Jaw Titan";
        internal static int Picked { get => M.Picked; set => M.Picked = value; }
        internal const int Porco = 0;
        internal static void Speared(Vector3 p, int amount) => M.Speared(p, amount);
        internal const string Stat = "jaw";
        internal static string Status() => M.Status();
        internal static void Summon(Vector3 where) => M.Summon(where);
        internal static void Thrown(Vector3 p, float reach, int amount) => M.Thrown(p, reach, amount);
        internal static void Tick() => M.Tick();
        internal static void Weaken(int percent) => M.Weaken(percent);
        internal static readonly string[] Who = { "Porco", "Falco" };
    }
    internal class JawApi
    {
        internal virtual bool AimFor(Vector3 start, Vector3 dir, float far, out Vector3 found) { found = default; return default; }
        internal virtual Vector3 At => default;
        internal virtual void Clear() {  }
        internal virtual void Dismiss() {  }
        internal virtual bool Here => default;
        internal virtual void Init() {  }
        internal virtual bool Is(Collider c) { return default; }
        internal virtual float Left01 => default;
        internal virtual bool Message(PunPlayer who, string what, object[] d) { return default; }
        internal virtual int Picked { get => default; set { } }
        internal virtual void Speared(Vector3 p, int amount) {  }
        internal virtual string Status() { return ""; }
        internal virtual void Summon(Vector3 where) { Parts.Need(Parts.Bosses); }
        internal virtual void Thrown(Vector3 p, float reach, int amount) {  }
        internal virtual void Tick() {  }
        internal virtual void Weaken(int percent) {  }
    }

    internal static class Colossal
    {
        internal static ColossalApi M = new ColossalApi();
        internal static bool AimFor(Vector3 start, Vector3 dir, float far, out Vector3 found) => M.AimFor(start, dir, far, out found);
        internal static Vector3 At => M.At;
        internal static void Clear() => M.Clear();
        internal static void Comes(Vector3 at, float way) => M.Comes(at, way);
        internal const string Credit = "Colossal Titan: made from \"Colossal Titan\" by Falah3D on Sketchfab, licence CC BY 4.0. Changed: new mesh, skeleton, pictures and moves.";
        internal static void Dismiss() => M.Dismiss();
        internal static bool Here => M.Here;
        internal static bool Is(Collider c) => M.Is(c);
        internal static void Kicks() => M.Kicks();
        internal static float Left01 => M.Left01;
        internal static bool Message(PunPlayer who, string what, object[] d) => M.Message(who, what, d);
        internal const string Name = "Colossal Titan";
        internal static void Speared(Vector3 p, int amount) => M.Speared(p, amount);
        internal const string Stat = "colossal";
        internal static string Status() => M.Status();
        internal static void Summon(Vector3 where) => M.Summon(where);
        internal static void Thrown(Vector3 p, float reach, int amount) => M.Thrown(p, reach, amount);
        internal static void Tick() => M.Tick();
        internal static void Weaken(int percent) => M.Weaken(percent);
    }
    internal class ColossalApi
    {
        internal virtual bool AimFor(Vector3 start, Vector3 dir, float far, out Vector3 found) { found = default; return default; }
        internal virtual Vector3 At => default;
        internal virtual void Clear() {  }
        internal virtual void Comes(Vector3 at, float way) {  }
        internal virtual void Dismiss() {  }
        internal virtual bool Here => default;
        internal virtual bool Is(Collider c) { return default; }
        internal virtual void Kicks() {  }
        internal virtual float Left01 => default;
        internal virtual bool Message(PunPlayer who, string what, object[] d) { return default; }
        internal virtual void Speared(Vector3 p, int amount) {  }
        internal virtual string Status() { return ""; }
        internal virtual void Summon(Vector3 where) { Parts.Need(Parts.Bosses); }
        internal virtual void Thrown(Vector3 p, float reach, int amount) {  }
        internal virtual void Tick() {  }
        internal virtual void Weaken(int percent) {  }
    }

    internal static class Rod
    {
        internal static RodApi M = new RodApi();
        internal static bool AimFor(Vector3 start, Vector3 dir, float far, out Vector3 found) => M.AimFor(start, dir, far, out found);
        internal static Vector3 At => M.At;
        internal static void Clear() => M.Clear();
        internal const string Credit = "Rod Reiss Titan: made from \"Rod Reiss Titan\" by Lightning McQueen productions on Sketchfab, licence CC BY 4.0. Changed: fewer triangles, new pictures, skeleton and moves.";
        internal static void Dismiss() => M.Dismiss();
        internal static bool Here => M.Here;
        internal static bool Is(Collider c) => M.Is(c);
        internal static float Left01 => M.Left01;
        internal static bool Message(PunPlayer who, string what, object[] d) => M.Message(who, what, d);
        internal const string Name = "Rod Reiss Titan";
        internal static void Speared(Vector3 p, int amount) => M.Speared(p, amount);
        internal const string Stat = "rod";
        internal static string Status() => M.Status();
        internal static void Summon(Vector3 where) => M.Summon(where);
        internal static void Thrown(Vector3 p, float reach, int amount) => M.Thrown(p, reach, amount);
        internal static void Tick() => M.Tick();
        internal static void Weaken(int percent) => M.Weaken(percent);
    }
    internal class RodApi
    {
        internal virtual bool AimFor(Vector3 start, Vector3 dir, float far, out Vector3 found) { found = default; return default; }
        internal virtual Vector3 At => default;
        internal virtual void Clear() {  }
        internal virtual void Dismiss() {  }
        internal virtual bool Here => default;
        internal virtual bool Is(Collider c) { return default; }
        internal virtual float Left01 => default;
        internal virtual bool Message(PunPlayer who, string what, object[] d) { return default; }
        internal virtual void Speared(Vector3 p, int amount) {  }
        internal virtual string Status() { return ""; }
        internal virtual void Summon(Vector3 where) { Parts.Need(Parts.Bosses); }
        internal virtual void Thrown(Vector3 p, float reach, int amount) {  }
        internal virtual void Tick() {  }
        internal virtual void Weaken(int percent) {  }
    }

    internal static class Ymir
    {
        internal static YmirApi M = new YmirApi();
        internal static bool AimFor(Vector3 start, Vector3 dir, float far, out Vector3 found) => M.AimFor(start, dir, far, out found);
        internal static Vector3 At => M.At;
        internal static void Clear() => M.Clear();
        internal const string Credit = "Ymir Founding Titan: made from \"AoT 4 - Ymir Founding Titan (F.V) (3D Model)\" by HiGuys920 on Sketchfab, licence CC BY 4.0. Changed: new mesh, skeleton, pictures and moves.";
        internal static void Dismiss() => M.Dismiss();
        internal static bool Here => M.Here;
        internal static bool Is(Collider c) => M.Is(c);
        internal static float Left01 => M.Left01;
        internal static bool Message(PunPlayer who, string what, object[] d) => M.Message(who, what, d);
        internal const string Name = "Ymir Founding Titan";
        internal static void Speared(Vector3 p, int amount) => M.Speared(p, amount);
        internal const string Stat = "ymir";
        internal static string Status() => M.Status();
        internal static void Summon(Vector3 where) => M.Summon(where);
        internal static void Thrown(Vector3 p, float reach, int amount) => M.Thrown(p, reach, amount);
        internal static void Tick() => M.Tick();
        internal static void Weaken(int percent) => M.Weaken(percent);
    }
    internal class YmirApi
    {
        internal virtual bool AimFor(Vector3 start, Vector3 dir, float far, out Vector3 found) { found = default; return default; }
        internal virtual Vector3 At => default;
        internal virtual void Clear() {  }
        internal virtual void Dismiss() {  }
        internal virtual bool Here => default;
        internal virtual bool Is(Collider c) { return default; }
        internal virtual float Left01 => default;
        internal virtual bool Message(PunPlayer who, string what, object[] d) { return default; }
        internal virtual void Speared(Vector3 p, int amount) {  }
        internal virtual string Status() { return ""; }
        internal virtual void Summon(Vector3 where) { Parts.Need(Parts.Bosses); }
        internal virtual void Thrown(Vector3 p, float reach, int amount) {  }
        internal virtual void Tick() {  }
        internal virtual void Weaken(int percent) {  }
    }

    internal static class Founder
    {
        internal static FounderApi M = new FounderApi();
        internal static bool AimFor(Vector3 start, Vector3 dir, float far, out Vector3 found) => M.AimFor(start, dir, far, out found);
        internal static Vector3 At => M.At;
        internal static void Clear() => M.Clear();
        internal const string Credit = "Eren Founding Titan: made from \"AoT 4 - Eren Founding Titan (F.V) (3D Model)\" by HiGuys920 on Sketchfab, licence CC BY 4.0. Changed: new mesh, skeleton, pictures and moves.";
        internal static void Dismiss() => M.Dismiss();
        internal static bool Here => M.Here;
        internal static bool Is(Collider c) => M.Is(c);
        internal static float Left01 => M.Left01;
        internal static bool Message(PunPlayer who, string what, object[] d) => M.Message(who, what, d);
        internal const string Name = "Eren Founding Titan";
        internal static void Speared(Vector3 p, int amount) => M.Speared(p, amount);
        internal const string Stat = "founder";
        internal static string Status() => M.Status();
        internal static void Summon(Vector3 where) => M.Summon(where);
        internal static void Thrown(Vector3 p, float reach, int amount) => M.Thrown(p, reach, amount);
        internal static void Tick() => M.Tick();
        internal static void Weaken(int percent) => M.Weaken(percent);
    }
    internal class FounderApi
    {
        internal virtual bool AimFor(Vector3 start, Vector3 dir, float far, out Vector3 found) { found = default; return default; }
        internal virtual Vector3 At => default;
        internal virtual void Clear() {  }
        internal virtual void Dismiss() {  }
        internal virtual bool Here => default;
        internal virtual bool Is(Collider c) { return default; }
        internal virtual float Left01 => default;
        internal virtual bool Message(PunPlayer who, string what, object[] d) { return default; }
        internal virtual void Speared(Vector3 p, int amount) {  }
        internal virtual string Status() { return ""; }
        internal virtual void Summon(Vector3 where) { Parts.Need(Parts.Bosses); }
        internal virtual void Thrown(Vector3 p, float reach, int amount) {  }
        internal virtual void Tick() {  }
        internal virtual void Weaken(int percent) {  }
    }
}
