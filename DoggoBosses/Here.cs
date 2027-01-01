// What Doggo Bosses hands over to DoggoLeveling. Made by quest/tools/parts/doors.py: do not change it here.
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
            DoorsOf.Put("Ape", here ? new ApeHere() : null);
            DoorsOf.Put("Eren", here ? new ErenHere() : null);
            DoorsOf.Put("Jaw", here ? new JawHere() : null);
            DoorsOf.Put("Colossal", here ? new ColossalHere() : null);
            DoorsOf.Put("Rod", here ? new RodHere() : null);
            DoorsOf.Put("Ymir", here ? new YmirHere() : null);
            DoorsOf.Put("Founder", here ? new FounderHere() : null);
        }
    }

    internal sealed class ApeHere : ApeApi
    {
        internal override bool AimFor(Vector3 start, Vector3 dir, float far, out Vector3 found) => Ape.AimFor(start, dir, far, out found);
        internal override Vector3 At => Ape.At;
        internal override void Blood(Vector3 at, int n) => Ape.Blood(at, n);
        internal override void Borrow() => Ape.Borrow();
        internal override void Clear() => Ape.Clear();
        internal override void Dismiss() => Ape.Dismiss();
        internal override GameObject Fx(string name, Vector3 at, float size, float lasts) => Ape.Fx(name, at, size, lasts);
        internal override bool Here => Ape.Here;
        internal override bool Is(Collider c) => Ape.Is(c);
        internal override float Left01 => Ape.Left01;
        internal override bool Message(PunPlayer who, string what, object[] d) => Ape.Message(who, what, d);
        internal override void Order(int what) => Ape.Order(what);
        internal override void Speared(Vector3 p, int amount) => Ape.Speared(p, amount);
        internal override string Status() => Ape.Status();
        internal override void Summon(Vector3 where) => Ape.Summon(where);
        internal override void Thrown(Vector3 p, float reach, int amount) => Ape.Thrown(p, reach, amount);
        internal override void Tick() => Ape.Tick();
        internal override void Torn(Vector3 p, float size) => Ape.Torn(p, size);
        internal override void Weaken(int percent) => Ape.Weaken(percent);
    }

    internal sealed class ErenHere : ErenApi
    {
        internal override bool AimFor(Vector3 start, Vector3 dir, float far, out Vector3 found) => Eren.AimFor(start, dir, far, out found);
        internal override Vector3 At => Eren.At;
        internal override void Clear() => Eren.Clear();
        internal override void Dismiss() => Eren.Dismiss();
        internal override bool Here => Eren.Here;
        internal override bool Is(Collider c) => Eren.Is(c);
        internal override float Left01 => Eren.Left01;
        internal override bool Message(PunPlayer who, string what, object[] d) => Eren.Message(who, what, d);
        internal override void Order(int what) => Eren.Order(what);
        internal override void Speared(Vector3 p, int amount) => Eren.Speared(p, amount);
        internal override string Status() => Eren.Status();
        internal override void Summon(Vector3 where) => Eren.Summon(where);
        internal override void Thrown(Vector3 p, float reach, int amount) => Eren.Thrown(p, reach, amount);
        internal override void Tick() => Eren.Tick();
        internal override void Weaken(int percent) => Eren.Weaken(percent);
    }

    internal sealed class JawHere : JawApi
    {
        internal override bool AimFor(Vector3 start, Vector3 dir, float far, out Vector3 found) => Jaw.AimFor(start, dir, far, out found);
        internal override Vector3 At => Jaw.At;
        internal override void Clear() => Jaw.Clear();
        internal override void Dismiss() => Jaw.Dismiss();
        internal override bool Here => Jaw.Here;
        internal override void Init() => Jaw.Init();
        internal override bool Is(Collider c) => Jaw.Is(c);
        internal override float Left01 => Jaw.Left01;
        internal override bool Message(PunPlayer who, string what, object[] d) => Jaw.Message(who, what, d);
        internal override int Picked { get => Jaw.Picked; set => Jaw.Picked = value; }
        internal override void Speared(Vector3 p, int amount) => Jaw.Speared(p, amount);
        internal override string Status() => Jaw.Status();
        internal override void Summon(Vector3 where) => Jaw.Summon(where);
        internal override void Thrown(Vector3 p, float reach, int amount) => Jaw.Thrown(p, reach, amount);
        internal override void Tick() => Jaw.Tick();
        internal override void Weaken(int percent) => Jaw.Weaken(percent);
    }

    internal sealed class ColossalHere : ColossalApi
    {
        internal override bool AimFor(Vector3 start, Vector3 dir, float far, out Vector3 found) => Colossal.AimFor(start, dir, far, out found);
        internal override Vector3 At => Colossal.At;
        internal override void Clear() => Colossal.Clear();
        internal override void Comes(Vector3 at, float way) => Colossal.Comes(at, way);
        internal override void Dismiss() => Colossal.Dismiss();
        internal override bool Here => Colossal.Here;
        internal override bool Is(Collider c) => Colossal.Is(c);
        internal override void Kicks() => Colossal.Kicks();
        internal override float Left01 => Colossal.Left01;
        internal override bool Message(PunPlayer who, string what, object[] d) => Colossal.Message(who, what, d);
        internal override void Speared(Vector3 p, int amount) => Colossal.Speared(p, amount);
        internal override string Status() => Colossal.Status();
        internal override void Summon(Vector3 where) => Colossal.Summon(where);
        internal override void Thrown(Vector3 p, float reach, int amount) => Colossal.Thrown(p, reach, amount);
        internal override void Tick() => Colossal.Tick();
        internal override void Weaken(int percent) => Colossal.Weaken(percent);
    }

    internal sealed class RodHere : RodApi
    {
        internal override bool AimFor(Vector3 start, Vector3 dir, float far, out Vector3 found) => Rod.AimFor(start, dir, far, out found);
        internal override Vector3 At => Rod.At;
        internal override void Clear() => Rod.Clear();
        internal override void Dismiss() => Rod.Dismiss();
        internal override bool Here => Rod.Here;
        internal override bool Is(Collider c) => Rod.Is(c);
        internal override float Left01 => Rod.Left01;
        internal override bool Message(PunPlayer who, string what, object[] d) => Rod.Message(who, what, d);
        internal override void Speared(Vector3 p, int amount) => Rod.Speared(p, amount);
        internal override string Status() => Rod.Status();
        internal override void Summon(Vector3 where) => Rod.Summon(where);
        internal override void Thrown(Vector3 p, float reach, int amount) => Rod.Thrown(p, reach, amount);
        internal override void Tick() => Rod.Tick();
        internal override void Weaken(int percent) => Rod.Weaken(percent);
    }

    internal sealed class YmirHere : YmirApi
    {
        internal override bool AimFor(Vector3 start, Vector3 dir, float far, out Vector3 found) => Ymir.AimFor(start, dir, far, out found);
        internal override Vector3 At => Ymir.At;
        internal override void Clear() => Ymir.Clear();
        internal override void Dismiss() => Ymir.Dismiss();
        internal override bool Here => Ymir.Here;
        internal override bool Is(Collider c) => Ymir.Is(c);
        internal override float Left01 => Ymir.Left01;
        internal override bool Message(PunPlayer who, string what, object[] d) => Ymir.Message(who, what, d);
        internal override void Speared(Vector3 p, int amount) => Ymir.Speared(p, amount);
        internal override string Status() => Ymir.Status();
        internal override void Summon(Vector3 where) => Ymir.Summon(where);
        internal override void Thrown(Vector3 p, float reach, int amount) => Ymir.Thrown(p, reach, amount);
        internal override void Tick() => Ymir.Tick();
        internal override void Weaken(int percent) => Ymir.Weaken(percent);
    }

    internal sealed class FounderHere : FounderApi
    {
        internal override bool AimFor(Vector3 start, Vector3 dir, float far, out Vector3 found) => Founder.AimFor(start, dir, far, out found);
        internal override Vector3 At => Founder.At;
        internal override void Clear() => Founder.Clear();
        internal override void Dismiss() => Founder.Dismiss();
        internal override bool Here => Founder.Here;
        internal override bool Is(Collider c) => Founder.Is(c);
        internal override float Left01 => Founder.Left01;
        internal override bool Message(PunPlayer who, string what, object[] d) => Founder.Message(who, what, d);
        internal override void Speared(Vector3 p, int amount) => Founder.Speared(p, amount);
        internal override string Status() => Founder.Status();
        internal override void Summon(Vector3 where) => Founder.Summon(where);
        internal override void Thrown(Vector3 p, float reach, int amount) => Founder.Thrown(p, reach, amount);
        internal override void Tick() => Founder.Tick();
        internal override void Weaken(int percent) => Founder.Weaken(percent);
    }
}
