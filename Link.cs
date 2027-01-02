// Playing with people who use Doggo Extras.
//
// Doggo Extras sends messages that a normal game ignores. This file understands them. Nothing here is hidden: every kind
// has its own switch in the menu, and other players are told that you have the mod.
//   See effects   : explosions, flags, frozen titans, the host's text, other players' boomerangs and pets
//   Accept help   : others may refill your blades and gas; the host may give you infinite gas
//   Host rules    : the host's titan health also counts for your cuts
//   Party games   : tag, hide and seek, flags, and blade fights, where other players can kill you
//   Others can empty my gas / send titans after me
// All of them start on. The readme and the settings page say so, and each can be turned off.
//   Races         : see other players' checkpoints and join races they start
//   Bring         : the host can move you to them
//   An admin you allowed yourself can change your levels: see Admin.cs
// It can only do what is listed here. It can't run anything else, read files, or change your settings.
// If you have Doggo Extras yourself, that one answers and this stays out of the way.
using System;
using System.Collections.Generic;
using AoQShared;
using BepInEx.Bootstrap;
using BepInEx.Configuration;
using ExitGames.Client.Photon;
using HarmonyLib;
using Photon.Pun;
using Photon.Realtime;
using UnityEngine;
using Hashtable = ExitGames.Client.Photon.Hashtable;
using PunPlayer = Photon.Realtime.Player;

namespace DoggoLeveling
{
    internal static class Link
    {
        private const byte ExtrasEvent = 163, ThrowEvent = 164;
        // Names that Doggo Extras uses.
        internal const string Presence = "dgExtras", Mine = "dgLeveling", PlayKey = "dgxPlay",
            RoomGas = "dgxGas", RoomHp = "dgxHp", FightKey = "dgxFight", TeamKey = "dgxTeams";

        internal static ConfigEntry<bool> See, Help, Rules, Party, Race, Bring;
#pragma warning disable CS0649
        private static LoadBalancingClient hooked;
        private static float slow, nextStrike, nextHurt, polesUntil;
        private static int hp;
        private static bool inStrike;
        private static readonly Dictionary<string, float> cooldown = new Dictionary<string, float>();
        private static readonly Dictionary<int, int> taken = new Dictionary<int, int>(), special = new Dictionary<int, int>();
        private static readonly Dictionary<int, float> nextHit = new Dictionary<int, float>();
        private static readonly List<KeyValuePair<GameObject, float>> booms = new List<KeyValuePair<GameObject, float>>();
        private static readonly GameObject[] poles = new GameObject[2];
        private static System.Reflection.FieldInfo fTag, fHeadShown;

        // The test build (build-test.bat) has everything on and no switches. The release build always asks the switch.
#if DOGGO_TEST
        internal static bool Is(ConfigEntry<bool> option) => true;
#else
        internal static bool Is(ConfigEntry<bool> option) => option.Value;
#endif

        internal static bool ExtrasHere => Chainloader.PluginInfos.ContainsKey("doggo.aoq.extras");

        internal static void Init(Harmony h)
        {
#if !DOGGO_TEST
            var c = Plugin.Cfg;
            See = c.Bind("Playing with others", "SeeEffects", true, "See explosions, flags, frozen titans, host messages, and other players' boomerangs and pets.");
            Help = c.Bind("Playing with others", "AcceptHelp", true, "Players with Doggo Extras can refill your blades and gas, and the host can give you infinite gas.");
            Rules = c.Bind("Playing with others", "HostRules", true, "When the host gives titans health, it also counts for your cuts.");
            Party = c.Bind("Playing with others", "JoinPartyGames", true, "Take part in tag, hide and seek, capture the flag and blade fights. In blade fights other players can kill you.");
            Race = c.Bind("Playing with others", "JoinRaces", true, "See other players' checkpoints and join the races they start.");
            Bring = c.Bind("Playing with others", "HostCanBringMe", true, "The host can move you to where they are.");
            Race.SettingChanged += (_, __) => Races.Redraw();
            // They have their place in our own tab; the plain settings page would show them without the explanation.
            foreach (var e in new[] { See, Help, Rules, Party, Race, Bring }) AoQMM.ModMenu.HideInAutoConfig(e);
#endif
            fTag = Safe.Field(typeof(NetworkAssign), "nameTag");
            fHeadShown = Safe.Field(typeof(NetworkAssign), "headPrefab");
            var me = typeof(Link);
            foreach (var t in new[] { typeof(TitanAI_Multi), typeof(CrawlerAIMulti) })
            {
                Safe.Patch(h, Safe.Method(t, "SwordStrike"), prefix: Safe.Hook(me, nameof(StrikePrefix)), finalizer: Safe.Hook(me, nameof(StrikeFinalizer)));
                Safe.Patch(h, Safe.Method(t, "TriggerDetected"), prefix: Safe.Hook(me, nameof(TriggerPrefix)));
            }
        }

        internal static void Clear()
        {
            taken.Clear(); special.Clear(); nextHit.Clear(); booms.Clear(); cooldown.Clear();
            poles[0] = poles[1] = null;
            hp = 0;
            meOut = false;
        }

        // ---- messages ----

        internal static void SendThrow(Vector3 from, Vector3 dir, float far = 45f) =>
            PhotonNetwork.RaiseEvent(ThrowEvent, new object[] { from, dir, far }, new RaiseEventOptions { Receivers = ReceiverGroup.Others }, SendOptions.SendReliable);

        /// <summary>Between players with DoggoLeveling only.</summary>
        internal static void SendOwn(params object[] data)
        {
            if (PhotonNetwork.InRoom) PhotonNetwork.RaiseEvent(ThrowEvent, data, new RaiseEventOptions { Receivers = ReceiverGroup.Others }, SendOptions.SendReliable);
        }

        /// <summary>For things that are sent many times a second: one that gets lost doesn't matter.</summary>
        internal static void SendFast(params object[] data)
        {
            if (PhotonNetwork.InRoom) PhotonNetwork.RaiseEvent(ThrowEvent, data, new RaiseEventOptions { Receivers = ReceiverGroup.Others }, SendOptions.SendUnreliable);
        }

        internal static void SendOwnTo(int actor, params object[] data)
        {
            if (PhotonNetwork.InRoom) PhotonNetwork.RaiseEvent(ThrowEvent, data, new RaiseEventOptions { TargetActors = new[] { actor } }, SendOptions.SendReliable);
        }

        /// <summary>Host: a line of text for me and for every player with a Doggo mod.</summary>
        internal static void Announce(string text)
        {
            Plugin.Show(text);
            if (Games.Host) Send(ReceiverGroup.Others, "say", text + "  ");      // two spaces: the mod says it, not the host himself
        }

        // Whoever talks to us in our own words has the mod, also when his version did not get here.
        private static readonly HashSet<int> spoke = new HashSet<int>();
        private static float nextHi;
        internal static bool Has(PunPlayer p) => p != null && (p.IsLocal || spoke.Contains(p.ActorNumber) || p.CustomProperties != null && p.CustomProperties.ContainsKey(Mine));

        private static void OnOwnEvent(PunPlayer from, object[] d)
        {
            if (spoke.Add(from.ActorNumber) && (from.CustomProperties == null || !from.CustomProperties.ContainsKey(Mine))) Safe.Log?.LogInfo("player " + from.ActorNumber + " has DoggoLeveling, but his version did not get here");
            if (d[0] as string == "hi") { Chat.Hi(from, d); return; }
            if (!(d[0] is string what))
            {
                if (Is(See) && d.Length > 1 && d[0] is Vector3 p && d[1] is Vector3 dir && Ready(from, "throw", 1f)) Boomerang.Seen(from.ActorNumber, p, dir, d.Length > 2 && d[2] is float far ? far : 45f);
            }
            else if (what == "spear") { if (Is(See) && d.Length > 2 && d[1] is Vector3 at && d[2] is Vector3 vel && Ready(from, "spear" + (d.Length > 3 && d[3] is int w && w == 0 ? "l" : ""), 0.5f)) Spears.Fired(from, at, vel, d.Length > 3 && d[3] is int h ? h : 1); }
            else if (what == "petpos") { if (Is(See)) Pets.Message(from, what, d); }
            else if (what == "spearstuck") { if (d.Length > 1 && d[1] is Vector3 at) Spears.Stuck(from.ActorNumber, at, d.Length > 2 && d[2] is int h ? h : 1, d.Length > 2, d.Length > 3 && d[3] is bool t && t); }
            else if (what == "spearhit")
            {
                if (d.Length > 2 && d[1] is Vector3 at && d[2] is float size) Spears.Exploded(from.ActorNumber, at, size, d.Length > 3 && d[3] is int h ? h : 1, Is(See) && size > 0f && Ready(from, "spearhit" + (d.Length > 3 && d[3] is int k && k == 0 ? "l" : ""), 0.5f));
            }
            else if (what == "chat") Chat.Heard(from, d);
            else if (what == "chatmiss") Chat.Asked(from, d);
            else if (Admin.Message(from, what, d) || Gym.Message(from, what, d)) return;
            else if (Dodge.Message(from, what, d) || Ctf.Message(from, what, d) || Paintball.Message(from, what, d) || Frost.Message(from, what, d) || Mountain.Message(from, what, d) || Titans.Message(from, what, d)) return;
            else if (Kit.Message(from, what, d) || Beasts.Message(from, what, d) || Rebels.Message(from, what, d) || Ape.Message(from, what, d) || Eren.Message(from, what, d) || Jaw.Message(from, what, d) || Colossal.Message(from, what, d) || Rod.Message(from, what, d) || Ymir.Message(from, what, d) || Founder.Message(from, what, d) || Dungeon.Message(from, what, d) || Games.Message(from, what, d) || Extra.Message(from, what, d) || Creeps.Message(from, what, d) || NewGames.Message(from, what, d)) return;
            else if (what == "gamewon") { if (from.IsMasterClient && Ready(from, "gamewon", 30f)) Games.IWon(); }
            else { Parts.Heard(what); if (Is(Race)) Races.Message(from, what, d); }
        }

        private static void OnEvent(EventData ev)
        {
            if ((ev.Code != ExtrasEvent && ev.Code != ThrowEvent) || !PhotonNetwork.InRoom) return;
            try
            {
                var d = ev.CustomData as object[];
                var from = PhotonNetwork.CurrentRoom.GetPlayer(ev.Sender);
                if (d == null || d.Length == 0 || from == null) return;
                if (ev.Code == ThrowEvent) { OnOwnEvent(from, d); return; }
                if (d[0] as string == "pvpdown" && d.Length > 1 && d[1] is int by) Games.Down(by, from.ActorNumber);       // the host keeps the score
                if (ExtrasHere) return;
                bool host = from.IsMasterClient;
                switch (d[0] as string)
                {
                    case "blades": if (Is(Help) && Ready(from, "blades", 2f)) { RefillBlades(); FairPlay.Helped(); } break;
                    case "gas": if (Is(Help) && Ready(from, "gas", 2f)) { FillGas(); FairPlay.Helped(); } break;
                    case "say":
                        if (Is(See) && host && d.Length > 1 && d[1] is string text)
                        {
                            bool typed = !text.EndsWith("  ", StringComparison.Ordinal);      // what the host writes himself always shows
                            text = Plugin.Clean(text);
                            Plugin.Show(text.Length > 80 ? text.Substring(0, 80) : text, typed);
                        }
                        break;
                    case "boom":
                        if (Is(See) && host && d.Length > 2 && d[1] is Vector3 at && d[2] is float size && booms.Count < 30) Boom(at, Mathf.Clamp(size, 1f, 30f));
                        break;
                    case "flags":
                        if (Is(See) && host && d.Length > 2 && d[1] is Vector3 red && d[2] is Vector3 blue) Flags(red, blue);
                        break;
                    case "freeze":
                        if (Is(See) && host && d.Length > 2 && d[1] is int view && d[2] is bool on) Freeze(view, on);
                        break;
                    case "hit":
                        if (Is(Rules) && d.Length > 1 && d[1] is int id) { taken.TryGetValue(id, out int n); taken[id] = Mathf.Min(n + 1, Mathf.Max(0, MaxHits(id) - 1)); }
                        break;
                    case "king":
                        if (Is(Rules) && host && d.Length > 2 && d[1] is int king && d[2] is int hits) special[king] = Mathf.Clamp(hits, 1, 500);
                        break;
                    case "pvp": PvpHit(from); break;
                    case "pvpdown":
                        if (Is(Party) && d.Length > 1 && d[1] is int winner && winner == PhotonNetwork.LocalPlayer.ActorNumber) Plugin.Show($"You got {Plugin.Clean(from.NickName)}!");
                        break;
                }
            }
            catch (Exception e) { Safe.WarnOnce("link", "message from another player: " + e.Message); }
        }

        internal static bool Ready(PunPlayer from, string what, float wait)
        {
            string k = from.ActorNumber + what;
            if (cooldown.TryGetValue(k, out float t) && Time.unscaledTime < t) return false;
            cooldown[k] = Time.unscaledTime + wait;
            return true;
        }

        /// <summary>For things that rightly come a few at once, like a cut with both blades: this many, and each of them only so often.</summary>
        internal static bool Few(PunPlayer from, string what, int many, float wait)
        {
            for (int i = 0; i < many; i++) if (Ready(from, what + "#" + i, wait)) return true;
            return false;
        }

        internal static void Send(ReceiverGroup to, params object[] data) =>
            PhotonNetwork.RaiseEvent(ExtrasEvent, data, new RaiseEventOptions { Receivers = to }, SendOptions.SendReliable);

        // ---- perks and boomerang: only when everyone in the server has this mod. The thunder spears work always; their kills never count for the leaderboard ----

        /// <summary>Somebody here has no DoggoLeveling. Then they are off, from the moment he joins until he leaves.</summary>
        internal static bool Locked { get; private set; }
        internal static string LockedBy { get; private set; } = "";
        internal static string LockText => LockedBy + " doesn't have DoggoLeveling, so perks and the boomerang are locked";
        private static int lockCount = -1;
        private static float nextLock, lockedSince, nextLockWord;
        private static bool lockTold;

        private static void LockTick()
        {
            int n = PhotonNetwork.InRoom ? PhotonNetwork.CurrentRoom.PlayerCount : 0;
            if (n == lockCount && Time.unscaledTime < nextLock) return;      // at once when somebody comes or goes
            lockCount = n;
            nextLock = Time.unscaledTime + 0.25f;
            PunPlayer without = null;
            if (n > 0) foreach (var p in PhotonNetwork.PlayerList) if (!Has(p)) { without = p; break; }
            if (without != null && !Locked) lockedSince = Time.unscaledTime;
            Locked = without != null;
            if (Locked) LockedBy = Plugin.Clean(without.NickName);
            if (Locked && !lockTold && Time.unscaledTime > lockedSince + 8f)      // whoever has the mod needs a moment to say so
            {
                lockTold = true;
                if (Boomerang.Owned || Progress.UsePerks.Value && Progress.PerkLevels > 0) Plugin.Show(LockText);
            }
            else if (!Locked && lockTold) { lockTold = false; if (n > 0) Plugin.Show("Everyone here has DoggoLeveling: perks and the boomerang work again"); }
        }

        /// <summary>I pressed the button of something that is locked.</summary>
        internal static void SayLocked()
        {
            if (Time.unscaledTime < nextLockWord) return;
            nextLockWord = Time.unscaledTime + 3f;
            Plugin.Show(LockText);
        }

        // ---- every frame ----

        internal static void Tick()
        {
            LockTick();
            for (int i = booms.Count - 1; i >= 0; i--)
            {
                var g = booms[i].Key;
                float a = 1f - (Time.time - booms[i].Value) / 0.6f;
                if (g != null && a > 0f) { g.GetComponent<Renderer>().sharedMaterial.color = new Color(1f, 0.55f * a, 0.1f * a, 0.6f * a); continue; }
                if (g != null) UnityEngine.Object.Destroy(g);
                booms.RemoveAt(i);
            }
            if (Time.unscaledTime > slow) { slow = Time.unscaledTime + 0.5f; SlowTick(); }
            if (!PhotonNetwork.InRoom || ExtrasHere) return;
            if (Is(Help) && Room(RoomGas) is bool on && on) FillGas();
            FightTick();
        }

        private static void SlowTick()
        {
            var client = PhotonNetwork.NetworkingClient;
            if (client != null && !ReferenceEquals(client, hooked))
            {
                if (hooked != null) hooked.EventReceived -= OnEvent;
                client.EventReceived += OnEvent;
                hooked = client;
            }
            if (Time.time > polesUntil) foreach (var p in poles) if (p != null) p.SetActive(false);
            if (!PhotonNetwork.InRoom) { spoke.Clear(); return; }
            if (Time.unscaledTime > nextHi) { nextHi = Time.unscaledTime + 6f; SendOwn("hi", ModInfo.Version, Chat.Sent, Chat.Tail()); }
            Publish(Tidy.DeviceKey, "PC");
            Publish(Mine, ModInfo.Version);
            Publish(Parts.NoKey, Parts.NotHere);
            if (ExtrasHere) return;
            Publish(Presence, "leveling " + ModInfo.Version);       // so their refill buttons reach us
            Publish(PlayKey, Is(Party));
        }

        // What I tell about myself goes out together, once in a frame: a message for each of the twenty things was twenty for everybody whenever somebody came in.
        private static readonly Hashtable telling = new Hashtable();
        private static readonly Dictionary<string, KeyValuePair<object, float>> onItsWay = new Dictionary<string, KeyValuePair<object, float>>();

        internal static void Publish(string key, object value)
        {
            var mine = PhotonNetwork.LocalPlayer.CustomProperties;
            if (mine.ContainsKey(key) && Equals(mine[key], value)) { onItsWay.Remove(key); telling.Remove(key); return; }
            if (onItsWay.TryGetValue(key, out var sent) && Equals(sent.Key, value) && Time.unscaledTime < sent.Value) return;       // the server has not answered yet
            onItsWay[key] = new KeyValuePair<object, float>(value, Time.unscaledTime + 2f);
            telling[key] = value;
        }

        /// <summary>At the end of every frame.</summary>
        internal static void TellAll()
        {
            if (telling.Count == 0) return;
            var all = new Hashtable();
            all.Merge(telling);
            telling.Clear();
            PhotonNetwork.LocalPlayer.SetCustomProperties(all);
        }

        internal static object Room(string key)
        {
            var r = PhotonNetwork.CurrentRoom;
            return r != null && r.CustomProperties != null && r.CustomProperties.ContainsKey(key) ? r.CustomProperties[key] : null;
        }

        // ---- help ----

        private static void RefillBlades()
        {
            var pm = PlayerManager.instance;
            var nb = pm != null && pm.networkPlayer != null ? pm.networkPlayer.GetComponentInChildren<NetworkBlades>(true) : null;
            if (nb == null) return;
            if (nb.leftBladeStub != null && nb.leftBladeStub.activeSelf) nb.DisableBlade(1);
            if (nb.rightBladeStub != null && nb.rightBladeStub.activeSelf) nb.DisableBlade(2);
            nb.RestockLeft();
            nb.RestockRight();
        }

        private static void FillGas()
        {
            StaticVariables.leftGas = Mathf.Max(200f, StaticVariables.leftGas);
            StaticVariables.rightGas = Mathf.Max(200f, StaticVariables.rightGas);
            StaticVariables.outOfLeftGas = false;
            StaticVariables.outOfRightGas = false;
        }

        // ---- effects ----

        internal static void Boom(Vector3 at, float radius)
        {
            var g = Boomerang.Shape(PrimitiveType.Sphere, new Color(1f, 0.55f, 0.1f, 0.6f));
            g.name = "DoggoLeveling_Boom";
            g.transform.position = at;
            g.transform.localScale = Vector3.one * radius * 2f;
            booms.Add(new KeyValuePair<GameObject, float>(g, Time.time));
        }

        internal static void Flags(Vector3 red, Vector3 blue)
        {
            polesUntil = Time.time + 3f;
            for (int i = 0; i < 2; i++)
            {
                if (poles[i] == null)
                {
                    poles[i] = Boomerang.Shape(PrimitiveType.Cylinder, i == 0 ? new Color(1f, 0.1f, 0.1f, 0.5f) : new Color(0.1f, 0.3f, 1f, 0.5f));
                    poles[i].transform.localScale = new Vector3(0.6f, 20f, 0.6f);
                }
                poles[i].SetActive(true);
                poles[i].transform.position = (i == 0 ? red : blue) + Vector3.up * 20f;
            }
        }

        private static void Freeze(int view, bool on)
        {
            var pv = PhotonView.Find(view);
            if (pv == null || pv.GetComponentInParent<NetworkAssign>() != null) return;      // titans only, never a player
            foreach (var a in pv.GetComponentsInChildren<Animator>()) a.speed = on ? 0f : 1f;
        }

        // ---- the host's titan health ----

        private static int MaxHits(int view) => special.TryGetValue(view, out int own) ? own : Room(RoomHp) is int n ? n : 1;

        private static void StrikePrefix() => inStrike = true;
        private static Exception StrikeFinalizer(Exception __exception) { inStrike = false; return __exception; }

        private static bool TriggerPrefix(Component __instance, int __0) => __0 != 5 || !inStrike || LastHit(__instance);

        /// <summary>Counts a killing cut. True = the titan dies now.</summary>
        internal static bool LastHit(Component titan)
        {
            try
            {
                if (!PhotonNetwork.InRoom || ExtrasHere || !Is(Rules)) return true;
                var pv = titan.GetComponentInParent<PhotonView>();
                int id = pv != null ? pv.ViewID : 0, max = MaxHits(id);
                if (id == 0 || max <= 1) return true;
                if (nextHit.TryGetValue(id, out float t) && Time.time < t) return false;
                nextHit[id] = Time.time + 0.6f;
                taken.TryGetValue(id, out int n);
                taken[id] = ++n;
                if (n >= max) { taken.Remove(id); return true; }
                Safe.Set(titan, Safe.Field(titan.GetType(), "leftNape"), 1);
                Safe.Set(titan, Safe.Field(titan.GetType(), "rightNape"), 1);
                Send(ReceiverGroup.Others, "hit", id);
                Plugin.Show($"Titan health {max - n} / {max}");
                return false;
            }
            catch (Exception e) { Safe.WarnOnce("lasthit", "titan health: " + e.Message); return true; }
        }

        // ---- blade fights ----

        internal static bool Playing(PunPlayer p) => p.IsLocal && !ExtrasHere ? Is(Party)
            : p.CustomProperties != null && p.CustomProperties.ContainsKey(PlayKey) && p.CustomProperties[PlayKey] is bool b && b;

        private static int Fight() => Room(FightKey) is int n ? n : 0;

        private static int Team(int actor)
        {
            if (Room(TeamKey) is string s)
                foreach (var part in s.Split(','))
                    if (part.StartsWith(actor + ":", StringComparison.Ordinal) && int.TryParse(part.Substring(part.IndexOf(':') + 1), out int t)) return t;
            return -1;
        }

        // Who has no team in a team fight, because they came later, is nobody's foe.
        private static bool Foes(int a, int b) { if (a == b) return false; if (!(Room(TeamKey) is string s) || s.Length == 0) return true; int x = Team(a), y = Team(b); return x >= 0 && y >= 0 && x != y; }

        /// <summary>Another player's head as the game shows it: where it is and how it is turned.</summary>
        internal static bool HeadPose(NetworkAssign na, out Vector3 pos, out Quaternion turn)
        {
            pos = Vector3.zero; turn = Quaternion.identity;
            var head = fHeadShown != null ? Safe.Get<GameObject>(na, fHeadShown) : null;
            if (head == null || !Head(na, out var near) || (head.transform.position - near).sqrMagnitude > 2.25f) return false;      // not the head that is shown: it is somewhere else
            pos = head.transform.position;
            turn = head.transform.rotation;
            return true;
        }

        /// <summary>The name over somebody's head.</summary>
        internal static GameObject NameTag(NetworkAssign na) => fTag != null ? Safe.Get<GameObject>(na, fTag) : null;

        internal static bool Head(NetworkAssign na, out Vector3 pos)
        {
            pos = Vector3.zero;
            var tag = Safe.Get<GameObject>(na, fTag);
            if (tag == null) return false;
            pos = tag.transform.position - Vector3.up * 0.3f;
            return true;
        }

        private static void FightTick()
        {
            int max = Is(Party) ? Fight() : 0;
            if (max <= 0) { hp = 0; meOut = false; return; }
            if (NewGames.Royale && meOut) return;
            if (hp == 0) { hp = max; nextHurt = Time.time + 5f; Plugin.Show($"Blade fight! Health {hp}"); }
            var pm = PlayerManager.instance;
            float left = StaticVariables.leftForce, right = StaticVariables.rightForce;
            if (pm == null || Time.time < nextStrike || StaticVariables.killed || (left < 150f && right < 150f)) return;
            foreach (var na in Lists.Of<NetworkAssign>(1f))
            {
                var pv = na.photonView;
                if (pv == null || pv.IsMine || pv.Owner == null || !Playing(pv.Owner) || !Foes(PhotonNetwork.LocalPlayer.ActorNumber, pv.OwnerActorNr) || !Head(na, out var head)) continue;
                if (!(left >= 150f && Near(pm.leftBlade, head)) && !(right >= 150f && Near(pm.rightBlade, head))) continue;
                nextStrike = Time.time + 0.7f;
                PhotonNetwork.RaiseEvent(ExtrasEvent, new object[] { "pvp" }, new RaiseEventOptions { TargetActors = new[] { pv.OwnerActorNr } }, SendOptions.SendReliable);
                return;
            }
        }

        private static bool Near(GameObject blade, Vector3 head)
        {
            if (blade == null || !blade.activeInHierarchy) return false;
            var r = blade.GetComponentInChildren<Renderer>();
            Vector3 b = r != null ? r.bounds.center : blade.transform.position;
            return Vector3.Distance(b, head + Vector3.up * Mathf.Clamp(b.y - head.y, -1.6f, 0.2f)) < 1f;
        }

        private static bool meOut;                       // battle royale: out until the game is over

        /// <summary>Battle royale: I am outside the circle, so one health less.</summary>
        internal static void RingHurt()
        {
            if (meOut || Fight() <= 0 || hp <= 0) return;
            Bits.Buzz(true, 1f, 0.2f);
            Bits.Buzz(false, 1f, 0.2f);
            if (--hp > 0) { Plugin.Show($"Outside the circle! Health {hp}"); return; }
            hp = Fight();
            meOut = true;
            Plugin.Show("The circle got you. You are out!");
            if (Games.Host) Games.RoyaleOut(PhotonNetwork.LocalPlayer.ActorNumber); else SendOwn("royalout");
            var pm = PlayerManager.instance;
            if (pm != null && pm.loadCurrentScene != null) pm.loadCurrentScene.ResetPlayer();
        }

        private static void PvpHit(PunPlayer from)
        {
            if (!Is(Party) || Fight() <= 0 || hp <= 0 || meOut || Time.time < nextHurt || StaticVariables.killed || StaticVariables.grabbed) return;
            if (!Playing(from) || !Foes(from.ActorNumber, PhotonNetwork.LocalPlayer.ActorNumber)) return;
            var pm = PlayerManager.instance;
            if (pm == null || pm.centerEyeAnchor == null) return;
            bool close = false;
            foreach (var na in Lists.Of<NetworkAssign>(1f))
                if (na.photonView != null && na.photonView.OwnerActorNr == from.ActorNumber && Head(na, out var head)
                    && Vector3.Distance(head, pm.centerEyeAnchor.transform.position) <= 8f) close = true;
            if (!close) return;
            nextHurt = Time.time + 1f;
            hp--;
            if (hp > 0) { Plugin.Show($"Hit by {Plugin.Clean(from.NickName)}! Health {hp}"); return; }
            hp = Fight();
            nextHurt = Time.time + 10f;
            meOut = NewGames.Royale;
            Plugin.Show($"{Plugin.Clean(from.NickName)} got you" + (meOut ? ". You are out!" : ""));
            Send(ReceiverGroup.All, "pvpdown", from.ActorNumber);
            bool wasIn = Gym.Inside;
            if (pm.loadCurrentScene != null) pm.loadCurrentScene.ResetPlayer();
            if (wasIn && Gym.Here) Gym.GoTo(Gym.Spot(UnityEngine.Random.Range(0, 2), UnityEngine.Random.Range(0, 10)));      // back into the arena, at a start place
        }
    }
}
