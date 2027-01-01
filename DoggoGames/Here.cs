// What Doggo Games hands over to DoggoLeveling. Made by quest/tools/parts/doors.py: do not change it here.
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
            DoorsOf.Put("Games", here ? new GamesHere() : null);
            DoorsOf.Put("NewGames", here ? new NewGamesHere() : null);
            DoorsOf.Put("Paintball", here ? new PaintballHere() : null);
            DoorsOf.Put("Ctf", here ? new CtfHere() : null);
            DoorsOf.Put("Dodge", here ? new DodgeHere() : null);
            DoorsOf.Put("Races", here ? new RacesHere() : null);
            DoorsOf.Put("Shigan", here ? new ShiganHere() : null);
        }
    }

    internal sealed class GamesHere : GamesApi
    {
        internal override void Choose(int side) => Games.Choose(side);
        internal override void Clear() => Games.Clear();
        internal override void Down(int winner, int loser) => Games.Down(winner, loser);
        internal override void Event() => Games.Event();
        internal override bool FromSky => Games.FromSky;
        internal override void IWon() => Games.IWon();
        internal override bool Message(PunPlayer from, string what, object[] d) => Games.Message(from, what, d);
        internal override void MyKill() => Games.MyKill();
        internal override int MyPick => Games.MyPick;
        internal override string On => Games.On;
        internal override bool OwnSpawns => Games.OwnSpawns;
        internal override int Pick { get => Games.Pick; set => Games.Pick = value; }
        internal override string PickText => Games.PickText;
        internal override string Ready() => Games.Ready();
        internal override void RoyaleOut(int actor) => Games.RoyaleOut(actor);
        internal override bool Running => Games.Running;
        internal override void SlowTick() => Games.SlowTick();
        internal override void Start() => Games.Start();
        internal override string Status() => Games.Status();
        internal override void Stop(string why) => Games.Stop(why);
        internal override string TeamsText() => Games.TeamsText();
        internal override void Tick() => Games.Tick();
        internal override bool TitansWanted => Games.TitansWanted;
        internal override bool UsesGym => Games.UsesGym;
    }

    internal sealed class NewGamesHere : NewGamesApi
    {
        internal override void Build() => NewGames.Build();
        internal override void GoCourse(int c) => NewGames.GoCourse(c);
        internal override void Gone() => NewGames.Gone();
        internal override bool Message(PunPlayer from, string what, object[] d) => NewGames.Message(from, what, d);
        internal override bool Royale => NewGames.Royale;
        internal override void Tick() => NewGames.Tick();
    }

    internal sealed class PaintballHere : PaintballApi
    {
        internal override string Best() => Paintball.Best();
        internal override bool Hunt => Paintball.Hunt;
        internal override bool Message(PunPlayer from, string what, object[] d) => Paintball.Message(from, what, d);
        internal override void SlowTick() => Paintball.SlowTick();
        internal override void Tick() => Paintball.Tick();
        internal override void Use(int w) => Paintball.Use(w);
        internal override bool Wall(Vector3 from, Vector3 to, out RaycastHit first) => Paintball.Wall(from, to, out first);
    }

    internal sealed class CtfHere : CtfApi
    {
        internal override bool Message(PunPlayer from, string what, object[] d) => Ctf.Message(from, what, d);
        internal override float Run => Ctf.Run;
        internal override void Tick() => Ctf.Tick();
    }

    internal sealed class DodgeHere : DodgeApi
    {
        internal override bool Alive => Dodge.Alive;
        internal override void Caught(int thrower) => Dodge.Caught(thrower);
        internal override bool Enemy(int actor) => Dodge.Enemy(actor);
        internal override void Hit(int thrower) => Dodge.Hit(thrower);
        internal override void Keep(GameObject player, Vector3 place) => Dodge.Keep(player, place);
        internal override bool Message(PunPlayer from, string what, object[] d) => Dodge.Message(from, what, d);
        internal override bool On => Dodge.On;
    }

    internal sealed class RacesHere : RacesApi
    {
        internal override void AddPoint() => Races.AddPoint();
        internal override bool CanEnd => Races.CanEnd;
        internal override string Course() => Races.Course();
        internal override void DeleteCourse() => Races.DeleteCourse();
        internal override void EndForAll() => Races.EndForAll();
        internal override void Leave() => Races.Leave();
        internal override void Message(PunPlayer from, string what, object[] d) => Races.Message(from, what, d);
        internal override void OnScene() => Races.OnScene();
        internal override bool Racing => Races.Racing;
        internal override void Redraw() => Races.Redraw();
        internal override void RemovePoint() => Races.RemovePoint();
        internal override void Rings() => Races.Rings();
        internal override bool Shown { get => Races.Shown; set => Races.Shown = value; }
        internal override void SlowTick() => Races.SlowTick();
        internal override void StartRace(bool everyone) => Races.StartRace(everyone);
        internal override string Status() => Races.Status();
        internal override void Tick() => Races.Tick();
    }

    internal sealed class ShiganHere : ShiganApi
    {
        internal override bool AtCentre => Shigan.AtCentre;
        internal override bool Blast(Vector3 at) => Shigan.Blast(at);
        internal override bool Fresh => Shigan.Fresh;
        internal override Vector3 Goal => Shigan.Goal;
        internal override bool Hard => Shigan.Hard;
        internal override string HardStatus() => Shigan.HardStatus();
        internal override bool Lends => Shigan.Lends;
        internal override bool On => Shigan.On;
        internal override string Status() => Shigan.Status();
    }
}
