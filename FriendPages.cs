// The pages Friends, Add a friend, My clan, All clans and Give coins of the menu. What they show comes from Online.cs.
using System;
using Photon.Pun;
using UnityEngine;

namespace DoggoLeveling
{
    internal static partial class QuestMenu
    {
        /// <summary>One of these pages is open, so what they show has to be fresh.</summary>
        internal static bool AtFriends => open && page >= FriendsAt && page <= ClansAt;
        internal static void GoFriends(bool clan) { if (!Open()) return; ToPage(clan ? ClanAt : FriendsAt); }

        private const string Shared = "What others see:\n\n- <b>Your friends</b>: your name, level, kills, awards, if you are online, and the server and map you are in. A private server only as \"private server\".\n- <b>Everyone</b>, if you are in a clan: your name, level and kills, and when you last played, in the list of clans.\n- <b>The list of servers</b>, if you are in a clan: that somebody of your clan is in that server. Not who.\n- <b>The maker of this mod</b>: your name, level, kills, awards, and if you are online.\n\nNothing else is sent. You can switch it off or delete it here at any time.";

        /// <summary>It is not switched on, or there is no connection: the page says so, and that is all of it.</summary>
        private static bool Closed(string title)
        {
            if (!Online.On)
            {
                Words("Friends and clans work over the internet, also when you are in different servers. They are off until you switch them on.");
                To("Switch on friends and clans", () => Online.Switch(true)).Face(P.I_PEOPLE).Loud().Tells(Shared).Doing("Press to switch it on");
                About(P.I_PEOPLE, title, Shared);
                return true;
            }
            if (Online.Problem.Length > 0 || Online.Trouble) Words(In(Gold, Online.Problem.Length > 0 ? Online.Problem : "No connection to the friends and clans. It tries again by itself."));
            if (Online.Known) return false;
            if (!Online.Trouble) Words("Loading...");
            About(P.I_PEOPLE, title, Shared);
            return true;
        }

        private static string Ago(double when)
        {
            double m = (Online.Now() - when) / 60000.0;
            if (when <= 0) return "never";
            return m < 60 ? Many((int)Math.Max(1, m), "minute") : m < 1440 ? Many((int)(m / 60), "hour") : Many((int)(m / 1440), "day");
        }
        private static string Many(int n, string what) => n + " " + what + (n == 1 ? "" : "s") + " ago";
        private static string WhereIs(Online.Person p) => !p.On ? "Last here " + Ago(p.Seen) : p.Room == null ? "In no server" : p.Room == "private" ? "In a private server, " + p.Map : "In server " + p.Room + ", " + p.Map;
        private static string OnOff(Online.Person p) => p.On ? In(Green, "online") : "offline";

        private static void FriendsPage()
        {
            if (Closed("Friends")) return;
            Words("Your friend code:  " + In(Gold, "<b>" + Online.Code + "</b>") + "   Tell it to your friends.");
            if (Online.Wants.Count > 0)
            {
                Title("They want to be your friend");
                foreach (var one in Online.Wants.ToArray())
                {
                    var p = one;
                    Tiles(3, 74f);
                    To(p.Name, () => Online.Accept(p.Uid)).Face(P.I_CHECK).Painted(Green_).Called(p.Name).Tells("You see each other's stats, and where the other one plays.").Doing("Press to say yes");
                    To("No", () => Online.Decline(p.Uid, false)).Face(P.I_CLOSE).Called("No to " + p.Name).Doing("Press to say no");
                    To("Block", () => Online.Decline(p.Uid, true)).Face(P.I_STOP).Painted(Red_).Called("Block " + p.Name).Tells("This player can never ask you again.").Asks("Press again to block");
                }
                Tiles(1);
            }
            if (Pals.Going != "" || Pals.places.Count > 0) Title("Go to them");
            if (Pals.Going != "") To("Stay here", Pals.Stay).Face(P.I_STOP).Painted(Red_).Shows("joining in " + Pals.Seconds);
            foreach (var one in Pals.places.ToArray()) { var at = one; To("Join " + at.Who, () => Pals.Go(at)).Face(P.I_ENTER).Shows(at.Players + " of " + at.Max + (at.Full ? ", full" : "")).Loud(); }
            int on = 0;
            foreach (var f in Online.Friends) if (f.On) on++;
            Title(Online.Friends.Count == 0 ? "Friends" : $"Friends: {on} of {Online.Friends.Count} online");
            if (Online.Friends.Count == 0) Words("You have no friends here yet. Add one with a code, or someone who is in your server.");
            foreach (var one in Online.Friends.ToArray())
            {
                var p = one;
                To(p.Name, () => Online.Unfriend(p.Uid)).Face(P.I_ME).Painted(p.On ? Green_ : Quiet).Shows(OnOff(p)).Under(WhereIs(p))
                    .Tells($"{(p.On ? In(Green, "Online") : "Offline")}\n{WhereIs(p)}\n\nLevel {In(Gold, N(p.Level))}\nTitans killed {In(Gold, N(p.Kills))}\nAwards {In(Gold, N(p.Awards))}").Doing("Press to end the friendship").Asks("Press again: not friends any more");
            }
            To("Add a friend", () => ToPage(AddAt)).Face(P.I_PLUS).Loud().Doing("Press to open the page");
            Title("About you");
            To("Join friends and my clan by itself", () => Pals.Auto = !Pals.Auto).Face(P.I_ENTER).Turned(Pals.Auto).Tells("On the page with the servers you go to a friend, or to somebody of your clan, after five seconds. Open this menu to stay.\n\nOnly servers in your region that are in the list of the game and not full.");
            To("My friends and clan find me", Online.SwitchPlace).Face(P.I_HERE).Turned(Online.Place).Tells("On: your friends see your server and your map, and your clan sees in which server somebody of it is, so they can join you.\n\nOff: they only see that you are online.");
            To("Switch friends and clans off", () => Online.Switch(false)).Face(P.I_HIDE).Tells("You are offline for everyone. Your friends and your clan stay, for when you switch it on again.").Asks("Press again to switch it off");
            To("Delete everything about me", Online.DeleteAll).Face(P.I_TRASH).Painted(Red_).Tells("Out of the database: your name, stats, friends, and you leave your clan. Your level and coins stay. It can't be undone.").Asks("Press again to delete it");
            About(P.I_PEOPLE, "Friends", "Point at a friend to see the stats.\n\n" + Shared);
        }

        private static string typed = "";
        private static void AddPage()
        {
            if (Closed("Add a friend")) return;
            bool any = false;
            if (PhotonNetwork.InRoom)
                foreach (var pl in PhotonNetwork.PlayerListOthers)
                {
                    if (pl.CustomProperties == null || !pl.CustomProperties.ContainsKey(Online.CodeKey) || !(pl.CustomProperties[Online.CodeKey] is string code) || !Online.Real(code)) continue;
                    if (!any) Title("In your server");
                    any = true;
                    To(Online.Nice(pl.NickName), () => Online.AddFriend(code, null)).Face(P.I_PLUS).Doing("Press to ask");
                }
            Title("With a friend code");
            var go = To(typed.PadRight(Online.CodeLong, '_'), () => Online.AddFriend(typed, ok => { if (ok) typed = ""; })).Face(P.I_SEND).Shows("Ask").Called("Friend code").Doing("Press to ask");
            if (typed.Length == Online.CodeLong) go.Loud();
            Tiles(9, 80f);
            foreach (char one in "23456789ABCDEFGHJKLMNPQRSTUVWXYZ") { char c = one; To(c.ToString(), () => { if (typed.Length < Online.CodeLong) typed += c; }).AsKey().Doing("Press for this one"); }
            To("<", () => { if (typed.Length > 0) typed = typed.Substring(0, typed.Length - 1); }).AsKey().Called("Delete").Doing("Press to take the last one away");
            Tiles(1);
            About(P.I_PLUS, "Add a friend", "Your own code is " + In(Gold, "<b>" + Online.Code + "</b>") + ".\n\nType in the code of your friend. You are friends when your friend says yes." + (any ? "" : "\n\nPlayers in your server who use this too stand here by themselves."));
        }

        // ---- clans ----

        private static readonly int[] newTag = new int[4];
        private static bool tagSet;
        private static string NewTag { get { string s = ""; foreach (int c in newTag) if (c > 0) s += (char)('A' + c - 1); return s; } }

        private static void ClanPage()
        {
            if (Closed("My clan")) { if (!Online.On && Extra.Clan.Length > 0) { Words("You still wear the letters [" + Extra.Clan + "] from before. Switch this on and make the clan, so nobody else can take the name."); To("Take the letters off", Extra.LeaveClan).Face(P.I_LEAVE); } return; }
            if (Online.Clan.Length == 0) { NewClan(); return; }
            var m = Online.Mine;
            if (m == null) { Words("Loading..."); return; }
            int sum = Extra.ClanKills(out int people), on = 0;
            long level = 0;
            foreach (var p in m.In) { if (p.On) on++; level += p.Level; }
            Title("Clan " + m.Tag);
            Fact("Players", people + ", " + on + " online");
            Fact("Leader", m.Chief?.Name ?? "nobody");
            Fact("Titans killed by all of you", N(Online.KillsOf(m)));
            Fact("Level of all together", N(level));
            Title("This week");
            Fact("Titans killed together", N(sum)).Filled(sum / (float)Extra.ClanGoals[2]);
            for (int i = 0; i < 3; i++) Fact(N(Extra.ClanGoals[i]) + " titans", Extra.ClanGot(i) ? In(Green, N(Extra.ClanCoins[i]) + " coins") : N(Extra.ClanCoins[i]) + " coins");
            if (Online.Joins.Count > 0)
            {
                Title("They want to join");
                Tiles(2, 74f);
                foreach (var one in Online.Joins.ToArray())
                {
                    var p = one;
                    To(p.Name, () => Online.LetIn(p)).Face(P.I_CHECK).Painted(Green_).Shows("level " + N(p.Level)).Doing("Press to let this player in");
                    To("No", () => Online.Refuse(p)).Face(P.I_CLOSE).Called("No to " + p.Name).Doing("Press to say no");
                }
                Tiles(1);
            }
            Title("Who is in it");
            bool boss = Online.Chief;
            foreach (var one in m.In.ToArray())
            {
                var p = one;
                bool me = p.Uid == Online.Uid;
                var t = To(p.Name + (me ? " (you)" : ""), boss && !me ? (Action)(() => Online.Kick(p)) : null).Face(p.Uid == m.Owner ? P.I_CROWN : P.I_ME).Painted(p.On ? Green_ : Quiet).Shows(OnOff(p)).Under(Line(p)).Tells(AboutOne(p));
                if (!boss || me) { t.Still(); continue; }
                t.Doing("Press to send this player out").Asks("Press again: out of the clan");
                if (people <= 12) To("Make " + p.Name + " the leader", () => Online.Lead(p)).Face(P.I_CROWN).Asks("Press again to hand the clan over");
            }
            To("Leave the clan", () => Online.Leave()).Face(P.I_LEAVE).Painted(Red_).Tells(boss ? people > 1 ? "The one with the most kills leads it then." : "You are the last one: the clan ends, and its name is free again." : "You can ask to join again later.").Asks("Press again to leave it");
            About(P.I_PEOPLE, "Clan " + m.Tag, "What all of you kill in a week counts together, also in different servers." + (boss ? "\n\nYou lead it: you let players in, and you can send them out." : ""));
        }
        private static string Line(Online.Person p) => "Level " + N(p.Level) + ", " + N(p.Kills) + " titans";
        private static string AboutOne(Online.Person p) => $"{(p.On ? In(Green, "Online") : "Last here " + Ago(p.Seen))}\n\nLevel {In(Gold, N(p.Level))}\nTitans killed {In(Gold, N(p.Kills))}\nThis week {In(Gold, N(p.Week == Extra.ThisWeek ? p.WeekKills : 0))}";

        private static void NewClan()
        {
            if (!tagSet) { tagSet = true; for (int i = 0; i < 4; i++) newTag[i] = i < Online.Letters.Length ? Online.Letters[i] - 'A' + 1 : 0; }
            if (Online.Asked.Length > 0) { Words("You asked to join " + In(Gold, Online.Asked) + ". Its leader has to say yes."); To("Take it back", Online.AskNoMore).Face(P.I_CLOSE); }
            To("Join a clan", () => ToPage(ClansAt)).Face(P.I_PEOPLE).Loud().Doing("Press to see all clans");
            Title("Or make your own");
            Tiles(4, 96f);
            for (int i = 0; i < 4; i++) { int k = i; To(Extra.Letters[newTag[k]], () => newTag[k] = (newTag[k] + 1) % 27).AsKey().Called("Letter " + (i + 1)).Tells("The name has 2 to 4 letters. Nobody else can have the same one.").Doing("Press for the next letter"); }
            for (int i = 0; i < 4; i++) { int k = i; To("back", () => newTag[k] = (newTag[k] + 26) % 27).AsKey().Called("Letter " + (i + 1)).Doing("Press for the letter before"); }
            Tiles(1);
            string tag = NewTag;
            if (Online.Fits(tag)) To("Make the clan " + tag, () => Online.Found(tag)).Face(P.I_FLAG).Painted(Green_).Doing("Press to make it");
            About(P.I_PEOPLE, "My clan", "You are in no clan.\n\nAsk to join one, or make your own. Its letters stand above your head, and what all of you kill in a week counts together.");
        }

        private static void ClansPage()
        {
            if (Closed("All clans")) return;
            Online.FreshClans();
            if (Online.Clans.Count == 0) Words("There is no clan yet. Make the first one on the page My clan.");
            int week = Extra.ThisWeek, n = 0;
            foreach (var one in Online.Clans.ToArray())
            {
                if (++n > 60) break;
                var c = one;
                int on = 0;
                string who = "";
                for (int i = 0; i < c.In.Count; i++) { var p = c.In[i]; if (p.On) on++; if (i < 12) who += "\n- " + (p.On ? In(Green, p.Name) : p.Name) + ", level " + N(p.Level); }
                if (c.In.Count > 12) who += "\n- and " + (c.In.Count - 12) + " more";
                bool mine = c.Tag == Online.Clan, asked = c.Tag == Online.Asked;
                var t = To(n + ".  " + c.Tag, mine || asked || Online.Clan.Length > 0 ? null : (Action)(() => Online.AskIn(c.Tag))).Face(P.I_FLAG).Painted(mine ? Green_ : Blue_).Shows(mine ? "your clan" : asked ? "asked" : c.In.Count + (c.In.Count == 1 ? " player" : " players"))
                    .Under(N(Online.WeekOf(c, week)) + " titans this week").Called("Clan " + c.Tag)
                    .Tells($"Leader: {c.Chief?.Name ?? "nobody"}\nPlayers: {c.In.Count}, {on} online\nTitans this week: {In(Gold, N(Online.WeekOf(c, week)))}\nTitans in all: {In(Gold, N(Online.KillsOf(c)))}\n{who}");
                if (mine || asked || Online.Clan.Length > 0) t.Still(); else t.Doing("Press to ask if you can join").Asks("Press again to ask");
            }
            To("Look again", () => Online.FreshClans(true)).Face(P.I_AGAIN);
            About(P.I_FLAG, "All clans", "The one that killed the most titans this week is first. Point at a clan to see who is in it.");
        }

        private static void GiftPage()
        {
            Title("Give coins");
            Tiles(2, 74f);
            To("To", Extra.NextFriend).Face(P.I_ME).Shows(Extra.FriendName()).Doing("Press for the next player");
            To("How much", () => Extra.GiftCoins = (Extra.GiftCoins + 1) % Extra.GiftNames.Length).Face(P.COIN).Shows(Extra.GiftNames[Mathf.Clamp(Extra.GiftCoins, 0, Extra.GiftNames.Length - 1)]).Doing("Press for more");
            Tiles(1);
            To("Give them", Extra.Gift).Face(P.I_GIFT).Loud().Asks("Press again to give them");
            About(P.I_GIFT, "Give coins", "To someone in your server who has DoggoLeveling too.");
        }
    }
}
