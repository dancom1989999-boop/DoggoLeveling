// What Doggo Dungeon hands over to DoggoLeveling. Made by quest/tools/parts/doors.py: do not change it here.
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
    internal static class Hand
    {
        internal static void Over(bool here)
        {
            DoorsOf.Put("Dungeon", here ? new DungeonHere() : null);
            DoorsOf.Put("Rooms", here ? new RoomsHere() : null);
            DoorsOf.Put("Arms", here ? new ArmsHere() : null);
            DoorsOf.Put("Beasts", here ? new BeastsHere() : null);
            DoorsOf.Put("Rebels", here ? new RebelsHere() : null);
            DoorsOf.Put("Mountain", here ? new MountainHere() : null);
        }
    }

    internal sealed class DungeonHere : DungeonApi
    {
        internal override bool Aim(Vector3 start, Vector3 dir, float far, out Vector3 found) => Dungeon.Aim(start, dir, far, out found);
        internal override void Begin(int players) => Dungeon.Begin(players);
        internal override int Cash => Dungeon.Cash;
        internal override void Clear() => Dungeon.Clear();
        internal override void End() => Dungeon.End();
        internal override bool Fight => Dungeon.Fight;
        internal override void Heal(int much) => Dungeon.Heal(much);
        internal override bool HostTick(float dt) => Dungeon.HostTick(dt);
        internal override void Left() => Dungeon.Left();
        internal override bool Message(PunPlayer from, string what, object[] d) => Dungeon.Message(from, what, d);
        internal override bool On => Dungeon.On;
        internal override void OpenDoor(int i, int who) => Dungeon.OpenDoor(i, who);
        internal override bool Pay(int n) => Dungeon.Pay(n);
        internal override void Rebuild() => Dungeon.Rebuild();
        internal override string Status() => Dungeon.Status();
        internal override void Thrown(Vector3 at, float reach, int amount, int effect) => Dungeon.Thrown(at, reach, amount, effect);
        internal override void Tick() => Dungeon.Tick();
        internal override bool Touches(Vector3 from, Vector3 to, out Vector3 at) => Dungeon.Touches(from, to, out at);
    }

    internal sealed class RoomsHere : RoomsApi
    {
        internal override void Build(int room) => Rooms.Build(room);
        internal override void Clear() => Rooms.Clear();
        internal override GameObject Put(string model, Vector3 at, float yaw, float size) => Rooms.Put(model, at, yaw, size);
        internal override string Tint(string hex, int room) => Rooms.Tint(hex, room);
    }

    internal sealed class ArmsHere : ArmsApi
    {
        internal override void BuyArmour() => Arms.BuyArmour();
        internal override void BuyItem(int i) => Arms.BuyItem(i);
        internal override void BuyUp(int w) => Arms.BuyUp(w);
        internal override void Find(int i, int n) => Arms.Find(i, n);
        internal override void Forget() => Arms.Forget();
        internal override void Rebuild() => Arms.Rebuild();
        internal override void SlowTick() => Arms.SlowTick();
        internal override void Stronger() => Arms.Stronger();
        internal override void Use(int w) => Arms.Use(w);
        internal override void UseShield() => Arms.UseShield();
    }

    internal sealed class BeastsHere : BeastsApi
    {
        internal override bool Aim(Vector3 start, Vector3 dir, float far, out Vector3 found) => Beasts.Aim(start, dir, far, out found);
        internal override Vector3 At => Beasts.At;
        internal override void Clear() => Beasts.Clear();
        internal override int Count => Beasts.Count;
        internal override void Dismiss() => Beasts.Dismiss();
        internal override bool Here => Beasts.Here;
        internal override void Init() => Beasts.Init();
        internal override bool Is(Collider c) => Beasts.Is(c);
        internal override bool Message(PunPlayer from, string what, object[] d) => Beasts.Message(from, what, d);
        internal override string Name(int which) => Beasts.Name(which);
        internal override int Now => Beasts.Now;
        internal override void Redo() => Beasts.Redo();
        internal override float Slow => Beasts.Slow;
        internal override string Stat(int which) => Beasts.Stat(which);
        internal override string Status() => Beasts.Status();
        internal override void Struck(Vector3 from) => Beasts.Struck(from);
        internal override void Summon(int which, Vector3 where, Vector3 caller) => Beasts.Summon(which, where, caller);
        internal override int Third { get => Beasts.Third; set => Beasts.Third = value; }
        internal override void Thrown(Vector3 p, float reach, int amount) => Beasts.Thrown(p, reach, amount);
        internal override void Tick() => Beasts.Tick();
        internal override void Weaken(int percent) => Beasts.Weaken(percent);
    }

    internal sealed class RebelsHere : RebelsApi
    {
        internal override bool AimFor(Vector3 start, Vector3 dir, float far, out Vector3 found) => Rebels.AimFor(start, dir, far, out found);
        internal override Vector3 At => Rebels.At;
        internal override void Clear() => Rebels.Clear();
        internal override void Dismiss() => Rebels.Dismiss();
        internal override bool Here => Rebels.Here;
        internal override void Init(Harmony h) => Rebels.Init(h);
        internal override bool Message(PunPlayer from, string what, object[] d) => Rebels.Message(from, what, d);
        internal override string Status() => Rebels.Status();
        internal override void Summon() => Rebels.Summon();
        internal override void Thrown(Vector3 p, float reach, int amount) => Rebels.Thrown(p, reach, amount);
        internal override void Tick() => Rebels.Tick();
        internal override bool Touches(Vector3 from, Vector3 to, out Vector3 at) => Rebels.Touches(from, to, out at);
        internal override void Weaken(int percent) => Rebels.Weaken(percent);
    }

    internal sealed class MountainHere : MountainApi
    {
        internal override bool Aim(Vector3 start, Vector3 dir, float far, out Vector3 found) => Mountain.Aim(start, dir, far, out found);
        internal override Vector3 At => Mountain.At;
        internal override void Clear() => Mountain.Clear();
        internal override void Dismiss() => Mountain.Dismiss();
        internal override bool Here => Mountain.Here;
        internal override void Init(Harmony h) => Mountain.Init(h);
        internal override bool Is(TitanAI_Multi t) => Mountain.Is(t);
        internal override bool Message(PunPlayer from, string what, object[] d) => Mountain.Message(from, what, d);
        internal override string Status() => Mountain.Status();
        internal override void Summon(Vector3 where, float turn) => Mountain.Summon(where, turn);
        internal override void Thrown(Vector3 p, float reach, int amount) => Mountain.Thrown(p, reach, amount);
        internal override void Tick(float dt) => Mountain.Tick(dt);
        internal override void Weaken(int percent) => Mountain.Weaken(percent);
    }
}
