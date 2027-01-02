// The pages of the Quest menu on the PC. Each one says what is on it, in order; where it goes and how it looks is up to QuestMenu.cs. The same as pages.inc of the Quest version,
// with what only the PC has added to it.
using System;
using BepInEx.Configuration;
using Photon.Pun;
using UnityEngine;

namespace DoggoLeveling
{
    internal static partial class QuestMenu
    {
        private struct Page { internal string Name; internal Action Fill; }
        private struct Group { internal string Name; internal int Pic, First; }
        private const int HomeAt = 0, PlayAt = 1, JoinAt = 2, BossAt = 7, TimesAt = 9, MapsAt = 12, ForestAt = 13, TrainingAt = 14, UtgardAt = 15, TownAt = 16, CavernAt = 17, ShopAt = 18, CapesAt = 24, MeAt = 30, FriendsAt = 33, AddAt = 34, ClanAt = 35, ClansAt = 36, SettingsAt = 38, UpdatesAt = 39, ChatAt = 40, TutorialAt = 42;
        private static Page Pg(string name, Action fill) => new Page { Name = name, Fill = fill };
        // Left and right walk through all of them. The numbers above are places in this list.
        private static readonly Page[] pages =
        {
            Pg("Home", HomePage), Pg("All games", PlayPage), Pg("Join a game", JoinPage), Pg("Rules", RulesPage), Pg("Dungeon", DungeonPage), Pg("Places", PlacesPage), Pg("Races", RacePage),
            Pg("All bosses", BossPage), Pg("Options", BossMorePage), Pg("Boss times", TimesPage), Pg("Trophies", TrophyPage), Pg("Better bosses and titans", LooksPage),
            Pg("All maps", MapsPage), Pg("Titan Forest", ForestPage), Pg("Training", TrainingPage), Pg("Utgard", UtgardPage), Pg("Shiganshina", TownPage), Pg("Crystal Caverns", CavernPage),
            Pg("Weapons", WeaponPage), Pg("Fight perks", () => PerkPage(true)), Pg("Reward perks", () => PerkPage(false)), Pg("Pets", PetPage), Pg("Blades", () => WearPage(false)), Pg("Cloak shapes", CloakPage), Pg("Cloak designs", () => WearPage(true)),
            Pg("Handles", () => SkinPage(false)), Pg("Grips", () => SkinPage(true)), Pg("Style", StylePage), Pg("Paint guns", GunPage), Pg("Dungeon gear", GearPage),
            Pg("Quests and skills", QuestPage), Pg("Awards", AwardPage), Pg("Stats", StatPage),
            Pg("Friends", FriendsPage), Pg("Add a friend", AddPage), Pg("My clan", ClanPage), Pg("All clans", ClansPage), Pg("Give coins", GiftPage),
            Pg("Settings", SettingsPage), Pg("Updates", UpdatesPage), Pg("Chat", ChatPage), Pg("Quick messages", QuickPage),
            Pg("Tutorial", TutorialPage), Pg("Beat the bosses", BossHowPage), Pg("Play the games", GameHowPage)
        };
        private static Group Gr(string name, int pic, int first) => new Group { Name = name, Pic = pic, First = first };
        private static readonly Group[] groups =
        {
            Gr("Home", P.I_HOME, HomeAt), Gr("Play", P.I_PLAY, PlayAt), Gr("Bosses", P.I_BOSS, BossAt), Gr("Maps", P.I_MAPS, MapsAt), Gr("Shop", P.I_SHOP, ShopAt), Gr("Me", P.I_ME, MeAt), Gr("Friends", P.I_PEOPLE, FriendsAt), Gr("Settings", P.I_SETTINGS, SettingsAt), Gr("Chat", P.I_CHAT, ChatAt), Gr("Tutorial", P.I_BOOK, TutorialAt)
        };

        private static bool Decide => !PhotonNetwork.InRoom || PhotonNetwork.IsMasterClient;
        private static void Flip(ConfigEntry<bool> e) => e.Value = !e.Value;
        /// <summary>The next of these numbers, or the first again.</summary>
        private static void Next(ConfigEntry<int> e, params int[] steps) { foreach (int s in steps) if (s > e.Value) { e.Value = s; return; } e.Value = steps[0]; }
        private const string NextChoice = "Press for the next choice";
        private static string In(string colour, string text) => "<color=" + colour + ">" + text + "</color>";
        private static int Pic(string kind, string id, int none = -1) { int p = Board.Named(kind + "_" + id); return p >= 0 ? p : none; }

        // ---- the games ----

        private static readonly uint[] kindTints = { Green_, Red_, Blue_, Orange, Purple };      // together, against each other, shooting, sports, titans
        private struct Game { internal string Name, Where; internal int Pic, Kind; }
        private static Game Gm(string name, int pic, int kind, string where = "on the normal map") => new Game { Name = name, Pic = pic, Kind = kind, Where = where };
        private static readonly Game[] games =
        {
            Gm("Dungeon", P.I_DUNGEON, 0, "in the dungeon"), Gm("Zombies", P.I_GHOST, 0, "on the graveyard"), Gm("Protect the castle", P.I_CASTLE, 0, "in the castle"), Gm("Fight for Shiganshina", P.I_WARN, 0, "on Shiganshina"),
            Gm("Wave survival", P.I_SHIELD, 4), Gm("Horde", P.I_CROWD, 4), Gm("Size rounds", P.I_SIZES, 4), Gm("Boss rush", P.I_WATCH, 4), Gm("Titan rain", P.I_BOSS, 4),
            Gm("Tag", P.I_RUN, 1), Gm("Hide and seek", P.I_HIDE, 1), Gm("Battle royale", P.I_CHUTE, 1), Gm("Blade fight", P.I_BLADE, 1), Gm("Team blade fight", P.I_PEOPLE, 1), Gm("King of the hill", P.I_CROWN, 1, "in the colosseum"),
            Gm("Hot potato", P.I_BOMB, 1), Gm("Kill race", P.I_SKULL2, 1), Gm("Floor is lava", P.I_VOLCANO, 1),
            Gm("Paintball", P.I_SPLAT, 2, null), Gm("Gun game", P.I_GUN, 2, "on the paintball field"), Gm("Prop hunt", P.I_BOX, 2, "in the village"), Gm("Capture the flag", P.I_FLAG, 2, "in the flag arena"),
            Gm("Dodgeball", P.I_BALL, 3, "in the gym"), Gm("Football", P.I_FOOTBALL, 3, "in the sports hall"), Gm("Volleyball", P.I_VOLLEY, 3, "in the sports hall"), Gm("Bowling", P.I_BOWLING, 3, "in the sports hall"), Gm("Parkour race", P.I_STAIRS, 3, "on the parkour")
        };
        private static int LastGame { get { int g = Progress.Get("set_lastgame"); string n = g >= 0 && g < Games.Names.Length ? Games.Names[g] : ""; return Mathf.Max(0, Array.FindIndex(games, x => x.Name == n)); } }
        private static int LastBoss { get { int b = Mathf.Clamp(Progress.Get("set_lastboss"), 0, Bosses - 1); return b >= Frost.RodTitan ? Kit.GiantNow : b; } }
        private static void Start(string game) { int i = Array.IndexOf(Games.Names, game); if (i < 0) return; Progress.Put("set_lastgame", i); Games.Pick = i; Games.Start(); }
        private static void Keep(Game g) => Progress.Put("set_lastgame", Array.IndexOf(Games.Names, g.Name));
        private static string GameTip(Game g)
        {
            bool alone = g.Kind == 0 || g.Kind == 4 || g.Kind == 3 && g.Name != "Dodgeball";
            string where = g.Where ?? (Games.PaintFort != null && Games.PaintFort.Value ? "in the paintball fort" : "on the paintball field");
            return Games.AboutOf(Array.IndexOf(Games.Names, g.Name)) + "\n\n" + In(Blue, (alone ? "Alone or with others" : "2 players or more") + ", " + where + ".") + "\n\n" + (g.Kind == 4 ? "Works for everyone in the server, also without the mod." : "Everyone who plays needs DoggoLeveling.");
        }

        /// <summary>What is going on right now, and the way in and out: on every page of the games.</summary>
        private static void NowThere()
        {
            if (Games.Running || Games.On != null)
            {
                Words(In(Green, "<b>On now</b>") + "  " + (Games.Host ? Games.Status() : Games.TeamsText()));
                if (Decide) To("Stop the game", () => Games.Stop("Game stopped")).Face(P.I_STOP).Painted(Red_).Doing("Press to stop it for everyone");
            }
            if (Gym.Inside) To("Go back to the map", Gym.Leave).Face(P.I_LEAVE).Doing("Press to go back");
            else if (Gym.Here) To("Go to the place that is open", Gym.Enter).Face(P.I_ENTER).Doing("Press to go there");
        }
        private static bool BossHere => Frost.Here || Frost.Rushing;
        private static void GoBoss() { if (Gym.Inside) Gym.Leave(); Frost.GoThere(); }
        private static void SendAway() { if (Frost.Rushing) Frost.BossRush(); else Frost.Dismiss(); }
        private static void BossThere()
        {
            if (Shigan.Hard) Words(In(Green, "<b>Here now</b>") + "  Armoured Titan, hard. " + Shigan.HardStatus());
            if (!BossHere) return;
            Words(In(Green, "<b>Here now</b>") + "  " + Frost.Status());
            Tiles(2, 74f);
            To("Take me to it", GoBoss).Face(P.I_HERE).Doing("Press to go there");
            if (Decide) To("Send it away", SendAway).Face(P.I_STOP).Painted(Red_).Doing("Press to end the fight");
            Tiles(1);
        }

        /// <summary>A part that this page needs is not here: says so, with the way to it.</summary>
        private static bool Lacks(int part)
        {
            if (Parts.Here(part)) return false;
            Words(In(Gold, Parts.Missing(part)));
            To("Get " + Parts.Names[part], () => ToPage(UpdatesAt)).Face(P.I_GET).Loud().Doing("Press to open the page Updates");
            return true;
        }

        // ---- Home ----

        private static void HomePage()
        {
            if (Admin.Asking || Admin.Active)
            {
                Words(In(Gold, Admin.Asking ? Admin.AskText() : Admin.ActiveText()));
                Tiles(2, 74f);
                if (Admin.Asking) { To("Yes, allow it", Admin.Allow).Face(P.I_CHECK); To("No", Admin.Deny).Face(P.I_CLOSE); } else if (Admin.CanStop) To("Stop that", Admin.Stop).Face(P.I_STOP);
                Tiles(1);
            }
            NowThere();
            BossThere();
            if (!Decide) To("My team, and where to go", () => ToPage(JoinAt)).Face(P.I_PEOPLE).Tells("The host of this server starts the games and calls the bosses. Here you pick your team, and go to where something is on.").Doing("Press to open the page");
            else if (!Games.Running && !BossHere)
            {
                int g = LastGame, b = LastBoss;
                Title("Start something");
                Tiles(2, 214f);
                To(games[g].Name, () => Start(games[g].Name)).Face(games[g].Pic).Painted(kindTints[games[g].Kind]).Shows("start this game").Tells(GameTip(games[g])).Doing("Press to start it");
                To(OwnMenu.BossName(b), () => Frost.Summon(b)).Face(P.BOSS_FROST + b).Shows("call this boss").Tells(bossTexts[b]).Doing("Press to call it");
                Tiles(2, 74f);
                To("Another game", () => Keep(games[(g + 1) % games.Length])).Face(P.I_AGAIN).Doing("Press for the next one");
                To("Another boss", () => Progress.Put("set_lastboss", b >= Frost.RodTitan ? 0 : b + 1)).Face(P.I_AGAIN).Doing("Press for the next one");
                Tiles(1);
            }
            Title("Challenges of today");
            for (int i = 0; i < 3; i++) Fact(Progress.TaskText(i), Progress.TaskPart(i) >= 1f ? "done" : Progress.TaskCount(i).Replace(" / ", " of ") + "   " + In(Gold, "+" + Progress.TaskPay(i))).Filled(Progress.TaskPart(i));
            To("Three new ones now", Progress.Refresh).Face(P.I_AGAIN).Price(Progress.RefreshCost).Tells($"A challenge gives 250 to 650 coins and as much XP: the harder, the more. All three together give {Worth.Sweep} on top.\n\nNew ones come by themselves in {Progress.TimeLeft()}.").Doing("Press to swap them");
            About(P.I_ME, "You", "");
            if (Titans.Come == null) return;
            Title("Titans");
            To("New titans come", () => Theirs(Titans.Come)).Face(P.I_BOSS).Turned(Titans.ComeNow)
                .Tells("Off: the game makes no new titans. Those that are there stay until they are killed.\n\n" + (Decide ? "It counts in the servers you host, and when you play alone." : "The host decides about it here."));
            To("Smiling Titan", () => Theirs(Smile.On)).Face(P.I_FACE).Turned(Smile.OnNow)
                .Tells("Very rarely one of the titans is the Smiling Titan. She walks slowly, always smiles, and grabs suddenly.\n\nOff: she never comes.\n\n<color=#8C94A6>Model by Prime Slayer3D, CC BY 4.0, changed.</color>" + (Decide ? "" : "\n\nThe host decides about it here."));
            To("Super abnormals among them", () => Theirs(Titans.Mad)).Face(P.I_FACE).Turned(Titans.MadNow)
                .Tells("Titans that act weird: they dance, crawl backwards and run at you in circles.\n\nOff: no new titan is one of them." + (Decide ? "" : "\n\nThe host decides about it here."));
        }
        private static void Theirs(ConfigEntry<bool> e) { if (Decide) Flip(e); else Note("The host decides about it here"); }

        private static readonly string[][] mine = { new[] { "Titans killed", "kills" }, new[] { "Bosses beaten", "all_bosses" }, new[] { "Most kills in one life", "best_life" }, new[] { "Best force", "best_force" } };
        /// <summary>The right side of Home: you.</summary>
        private static float HomeSide(float x, float y, float w)
        {
            if (Extra.Prestige > 0) { Board.Picture(P.I_STAR, x, y + 2f, 26f, 26f, Purple); Board.Text(x + 38f, y + 26f, 30f, Board.Bold, Purple, "Prestige " + Extra.Prestige); y += 46f; }
            if (Extra.Clan.Length > 0) { Board.Text(x, y + 26f, 30f, Board.Bold, Blue_, "Clan [" + Extra.Clan + "]"); y += 46f; }
            foreach (var m in mine) { Board.Text(x, y + 28f, 29f, Board.Text_, Quiet, m[0]); Board.Right(x + w, y + 28f, 30f, Board.Bold, Paper, N(Progress.Get(m[1]))); y += 44f; }
            Board.Text(x, y + 28f, 29f, Board.Text_, Quiet, "Awards");
            Board.Right(x + w, y + 28f, 30f, Board.Bold, Paper, Progress.AwardsGot + " of " + Progress.awards.Count);
            return y + 66f;
        }

        // ---- Play ----

        private static void PlayPage()
        {
            Lacks(Parts.Games);
            NowThere();
            if (!Games.Running && !Games.Host) Words(!PhotonNetwork.InRoom ? "Games are played in a server. Host one first, it can be a private one." : "Only the host can start a game.");
            Tiles(5, 184f);
            foreach (var game in games) { var g = game; To(g.Name, () => Start(g.Name)).Face(g.Pic).Painted(kindTints[g.Kind]).Tells(GameTip(g)).Doing("Press to start it"); }
            About(P.I_PLAY, "Games", "Point at a game to see what it is, and pull the trigger to start it for everyone in your server.\n\n- " + In(Green, "Together") + "\n- " + In(Red, "Against each other") + "\n- " + In(Blue, "Shooting") + "\n- " + In("#F0A650", "Sports") + "\n- " + In("#C39BEE", "Titans"));
        }

        private struct Spot { internal string Kind, Name, Text; internal int Pic; }
        private static Spot Sp(string kind, string name, int pic, string text) => new Spot { Kind = kind, Name = name, Pic = pic, Text = text };
        private static readonly Spot[] spots =
        {
            Sp("gym", "Gym", P.I_BALL, "Basketball. Hold a grip button near a ball to take it, let go to throw it."),
            Sp("paint", "Paintball field", P.I_SPLAT, "The trigger shoots, the grip reloads. A hit knocks the other player out for 3 seconds."),
            Sp("fort", "Paintball fort", P.I_SHIELD, "A second paintball map, with walls and towers."),
            Sp("village", "Prop hunt village", P.I_VILLAGE, "Houses, a barn, a tower and a maze, to walk around in."),
            Sp("flags", "Flag arena", P.I_FLAG, "Where capture the flag is played."),
            Sp("colosseum", "Colosseum", P.I_ARENA, "A round arena with a hill in the middle, for blade fights."),
            Sp("parkour", "Parkour", P.I_STAIRS, "Three courses to run alone. The parkour race uses them too."),
            Sp("lobby", "Lobby", P.I_TARGET, "A shooting range, and your trophies on the wall.")
        };
        private static void PlaceTiles()
        {
            Tiles(4, 150f);
            foreach (var one in spots)
            {
                var s = one;
                bool here = Gym.Here && Gym.Kind == s.Kind, inside = here && Gym.Inside;
                var t = To(s.Name, inside ? Gym.Leave : here ? Gym.Enter : (Action)(() => Gym.Open(s.Kind))).Face(s.Pic).Tells(s.Text + (here ? "" : "\n\nIt floats high above the map. In a server the host opens it.")).Doing(inside ? "Press to go back to the map" : here ? "Press to go in" : "Press to open it");
                if (here) t.Is(S.On).Shows(inside ? "you are in it" : "open");
            }
            Tiles(1);
        }
        private static void JoinPage()
        {
            NowThere();
            if (Decide || Games.On == null) Words(Games.TeamsText());
            Title("My team");
            Tiles(3, 74f);
            for (int i = 0; i < 3; i++)
            {
                int side = i - 1;
                var t = To(i == 0 ? "Any team" : i == 1 ? "Red" : "Blue", () => Games.Choose(side)).Painted(i == 0 ? Quiet : i == 1 ? 0xF0695EFF : 0x6BA8FFFF).Tells("Now, and in every new game with teams. You are brought to your side. A team that has more players already is full.").Doing("Press to join");
                if (Games.MyPick == side) t.Is(S.On).Shows(" ");
            }
            Tiles(1);
            Title("Places");
            if (Frost.Here) To("Go to the boss", GoBoss).Face(P.I_HERE).Doing("Press to go there");
            if (!Decide) Words("The host opens the places and starts the games.");
            else { if (Gym.Here && PhotonNetwork.InRoom) To("Bring everyone in", Gym.BringAll).Face(P.I_BRING).Doing("Press to bring them"); PlaceTiles(); }
            About(P.I_PEOPLE, "Join a game", "Pick your team here, and go to where the game is." + (Decide ? "" : "\n\nThe host of this server starts the games."));
        }
        private static void PlacesPage()
        {
            Words(Gym.Status());
            if (Gym.Here)
            {
                Tiles(PhotonNetwork.InRoom && Decide ? 3 : 2, 74f);
                if (Gym.Inside) To("Back to the map", Gym.Leave).Face(P.I_LEAVE); else To("Go in", Gym.Enter).Face(P.I_ENTER);
                if (PhotonNetwork.InRoom && Decide) To("Bring all in", Gym.BringAll).Face(P.I_BRING);
                To("Close it", Gym.Close).Face(P.I_CLOSE).Painted(Red_);
                Tiles(1);
            }
            PlaceTiles();
            if (Gym.Here && Gym.Kind == "gym" && Decide)
            {
                Title("Basketball");
                Tiles(2, 74f);
                To("Score back to 0", Gym.ResetScore).Face(P.I_AGAIN);
                To("Balls to the middle", Gym.ResetBalls).Face(P.I_BALL);
                Tiles(1);
            }
            About(P.I_ARENA, "Places", $"They float high above the map, and everyone with the mod can go in. The sports hall, the graveyard and the castle open with their games.\n\nYour best on the shooting range: {NewGames.BestRange}." + (Gym.Here && Gym.Paints ? "\n\n" + Paintball.Best() : ""));
        }

        private static readonly string[] courses = { "Another one each time", "Easy", "Medium", "Hard" };
        private static void RulesPage()
        {
            Title("All games");
            To("Length of a game", () => Next(Games.Minutes, 3, 5, 10, 15, 20, 30)).Face(P.I_CLOCK).Shows(Games.Minutes.Value + " minutes").Doing(NextChoice);
            To("Tag and hide: also without the mod", () => Flip(Games.Everyone)).Face(P.I_PEOPLE).Turned(Games.Everyone.Value).Tells("On: players without the mod play along. They don't see any messages, so tell them.");
            Title("Against each other");
            To("Blade fights: health", () => Next(Games.FightHealth, 1, 2, 3, 4, 5, 8, 10, 15, 20)).Face(P.I_HEART).Shows(Games.FightHealth.Value.ToString()).Tells("Also in king of the hill and battle royale.").Doing(NextChoice);
            To("King of the hill: points to win", () => Next(Games.HillPoints, 20, 40, 60, 80, 100, 120, 200)).Face(P.I_CROWN).Shows(Games.HillPoints.Value.ToString()).Doing(NextChoice);
            To("Kill race: kills to win", () => Next(Games.KillGoal, 5, 10, 15, 20, 30, 40, 50)).Face(P.I_SKULL2).Shows(Games.KillGoal.Value.ToString()).Doing(NextChoice);
            if (Paintball.Points != null && Ctf.Points != null)
            {
                Title("Shooting");
                To("Paintball map", () => Flip(Games.PaintFort)).Face(P.I_SPLAT).Shows(Games.PaintFort.Value ? "The fort" : "The field").Doing("Press for the other one");
                To("Paintball: hits to win", () => Next(Paintball.Points, 5, 10, 15, 20, 30, 50, 100)).Face(P.I_TARGET).Shows(Paintball.Points.Value.ToString()).Doing(NextChoice);
                To("Everyone uses the Marker", () => Flip(Paintball.PlainGuns)).Face(P.I_GUN).Turned(Paintball.PlainGuns.Value).Tells("On: nobody uses the paint guns from the shop, so everyone has the same.");
                To("Flags to win", () => Next(Ctf.Points, 1, 2, 3, 5, 10)).Face(P.I_FLAG).Shows(Ctf.Points.Value.ToString()).Doing(NextChoice);
                To("Paint guns in capture the flag", () => Flip(Ctf.Guns)).Face(P.I_FLAG).Turned(Ctf.Guns.Value).Tells("On: you can knock the others out with paint, not only by touching them.");
            }
            Title("Sports");
            To("Dodgeball: lives", () => Next(Games.DodgeLives, 1, 2, 3, 4, 5)).Face(P.I_BALL).Shows(Games.DodgeLives.Value.ToString()).Doing(NextChoice);
            To("Dodgeball: rounds to win", () => Next(Games.DodgeRounds, 1, 2, 3, 5, 7, 9)).Face(P.I_BALL).Shows(Games.DodgeRounds.Value.ToString()).Doing(NextChoice);
            if (Gym.Points != null) To("Basketball: points to win", () => Next(Gym.Points, 5, 11, 15, 21, 31, 51, 99)).Face(P.I_BALL).Shows(Gym.Points.Value.ToString()).Doing(NextChoice);
            To("Parkour race: which course", () => Games.ParkCourse.Value = (Games.ParkCourse.Value + 1) % 4).Face(P.I_STAIRS).Shows(courses[Games.ParkCourse.Value & 3]).Tells($"Your times: easy {NewGames.BestTime(1)}, medium {NewGames.BestTime(2)}, hard {NewGames.BestTime(3)}.").Doing(NextChoice);
            Title("Titans");
            To("Horde and rain: titans at once", () => Next(Games.HordeSize, 10, 15, 20, 30, 40, 60, 80)).Face(P.I_CROWD).Shows(Games.HordeSize.Value.ToString()).Tells("If it gets slow, choose fewer of them.").Doing(NextChoice);
            To("Waves until a boss", () => Next(Games.WaveBoss, 1, 2, 3, 5, 10, 20)).Face(P.I_SHIELD).Shows(Games.WaveBoss.Value.ToString()).Doing(NextChoice);
            To("A random event every 4 minutes", () => Flip(Games.Events)).Face(P.I_DICE).Turned(Games.Events.Value).Tells("While you host: titans fall from the sky, or only small ones come, and more like that.");
            To("A random event now", Games.Event).Face(P.I_DICE).Doing("Press for one");
            About(P.I_SETTINGS, "Rules", "For the games you host.\n\nPaint guns: the trigger shoots, the grip reloads. Pick or buy yours in the shop.");
        }

        private static readonly string[] nextRoom = { "Easy", "Normal", "Nightmare" };
        private static void DungeonPage()
        {
            Lacks(Parts.Dungeon);
            Words(Dungeon.Status());
            NowThere();
            if (!Dungeon.On) To("Start the dungeon", () => Start("Dungeon")).Face(P.I_DUNGEON).Loud().Doing("Press to start it");
            To("Difficulty", () => Dungeon.NextHard = (Dungeon.NextHard + 1) % 3).Face(P.I_SKULL2).Shows(Dungeon.HardNames[Dungeon.NextHard]).Tells("Easy: weaker monsters and more hearts, but fewer coins. Nightmare: the other way round, and traps hurt twice as much.").Doing(NextChoice);
            To("My class", () => Arms.Class = (Arms.Class + 1) % Arms.Classes.Length).Face(P.I_ID).Shows(Arms.Classes[Arms.Class]).Tells(Arms.ClassAbout[Arms.Class]).Doing("Press for the next one");
            Title("Your best");
            for (int i = 0; i < 3; i++) Fact(nextRoom[i], "room " + Progress.Get(Progress.Records[i]));
            Fact("Zombies", "wave " + Progress.Get("zombie_best"));
            Fact("Protect the castle", "wave " + Progress.Get("castle_best"));
            About(P.CHEST, "Dungeon", "30 rooms, with a dragon at the end. Every third room has a boss, and then the merchant comes.\n\n- Touch a chest to open it: everyone finds their own things\n- Watch out for spikes, swinging axes, cracked floors and pools\n- <b>Left trigger</b>: potion, bomb or knife. Hold the <b>left grip</b> to take it, let go to throw\n- Hold a potion to your mouth to drink it");
        }

        private static void RacePage()
        {
            if (Lacks(Parts.Games)) return;
            Words(Races.Status());
            if (Races.Racing) To("Leave the race", Races.Leave).Face(P.I_LEAVE);
            if (Races.CanEnd) To("End the race for everyone", Races.EndForAll).Face(P.I_STOP).Painted(Red_);
            Tiles(2, 74f);
            To("Race alone", () => Races.StartRace(false)).Face(P.I_RUN).Loud().Doing("Press to start");
            To("Race with everyone", () => Races.StartRace(true)).Face(P.I_FINISH).Loud().Doing("Press to start");
            Tiles(1);
            Title("Your course on this map");
            Fact("Checkpoints", Races.Course());
            Tiles(2, 74f);
            To("Add one where I stand", Races.AddPoint).Face(P.I_PLUS).Doing("Press to add it");
            To("Remove the last one", Races.RemovePoint).Face(P.I_MINUS).Doing("Press to remove it");
            To("Rings in the air", Races.Rings).Face(P.I_RING).Tells("A new course for your hooks, made for you: rings between the trees and houses.").Doing("Press to make one");
            To(Races.Shown ? "Hide my checkpoints" : "Show my checkpoints", () => Races.Shown = !Races.Shown).Face(Races.Shown ? P.I_HIDE : P.I_EYE);
            Tiles(1);
            To("Size of a checkpoint", () => { float s = Races.Size.Value; Races.Size.Value = s >= 20f ? 4f : s >= 10f ? s + 5f : s + 2f; }).Face(P.I_SIZES).Shows(Mathf.RoundToInt(Races.Size.Value) + " m").Doing(NextChoice);
            To("Delete the course", Races.DeleteCourse).Face(P.I_TRASH).Painted(Red_).Asks("Press again to delete it");
            About(P.I_FINISH, "Races", "Make a course of checkpoints, and race it alone or with everyone who has DoggoLeveling. They see each other's checkpoints and times.\n\nGreen is the next one.");
        }

        // ---- Bosses ----

        private const int Bosses = 20;
        private static readonly string[] bossTexts =
        {
            "Break its 7 ice plates, then cut the glowing core in its nape.",
            "One of the game's own titans, 60 metres tall, with a forest on its back.\n\nCut the 4 knots of roots on its elbows and knees, then its nape. Let go of it when the sap lights up!",
            "He slams the ground and nine jungle trees shoot up. He swings through them and throws bananas.\n\nCut the 4 golden rings on his wrists and ankles, then the red jewel in his crown. Be in the air when he lands or beats his chest.",
            "A giant bird. It dives, shoots feathers, calls lightning and blows you away.\n\nCut both wings, its tail and its crest, then the storm stone on its back.",
            "It swims under the ground: watch the dust. It bursts out under you and makes sinkholes.\n\nCut its 4 glowing rings when it is out, then the purple stone on its tail.",
            "A giant spider. Her webs make you slow, then she jumps on you.\n\nCut her 4 legs with the red bands, then the red mark on her back.",
            "Your blades do nothing to it. It spits barrels of powder with a burning fuse: hit a barrel, and it flies back into its mouth. The harder you hit, the more it hurts.\n\nBe quick, or the barrel blows up where it lies.",
            "It burns, so nothing can cut it. Stand behind one of the pillars of ice: it dives at you, crashes into the ice and its fire goes out.\n\nThen cut the stone on its back while it lies on the ground.",
            "A memory game: its five runes light up one after the other. When it goes down on its knees, cut them in the same order.\n\nThree times: first 3 runes, then 4, then 5. A wrong one and it starts over.",
            "A duel: blades go through him. Stay close when he lifts his sword, and swing hard when it says NOW! Then you can cut him.\n\nLater there are four of him: only the real one has a shadow. Cut that one.",
            In(Blue, "Only in Shiganshina.") + " It tears the back wall in two and waits outside: first cut the glowing napes of its titans. Then it comes in.\n\nONE hook into a slab on it, the OTHER into a tower of rubble, and hold on: the slab tears off. Cut the wound under it before it is covered again.",
            In(Blue, "Only in the Better Titan Forest.") + " He sleeps in the giant house. Press Take me to it.\n\n- Axe: cut the glowing notch in both his boots, then BOTH hooks into him and pull him over\n- Chainsaw: cut open his three red cans of fuel, then hit the saw: sparks set him on fire\n- If he gets up again: pull the trees with a glowing ring down on him, with both hooks",
            In(Blue, "Only on Training, in Foxwood Camp.") + " The bell rings, everyone comes out of the houses, and she gives a speech. Then all her soldiers come. Each has a health bar: two or three cuts or two bullets, or one cut of 1,000. Your flare gun is a pistol now.\n\nThen she fights herself: jump away from her lunge, or shoot the three buckles off her coat. Hit her while she staggers.",
            "The real one of the game. Or shoot a <color=#C08A55>brown flare</color> (B changes the colour): he comes 3 seconds later, and a green flare sends him away.\n\nA cut of 1,000 takes off an arm or a leg. When his health is gone he calls four titans: kill them, then beat him once more. What you cut off grows back. With both legs off he is down: only his nape counts, and first you must cut off the hand he holds over it.\n\n<color=#8C94A6>Model, animations and voice by the makers of Attack on Quest, used with their permission.</color>",
            "A boxer, 22 metres tall. Or shoot a <color=#FFC83C>golden flare</color> (B changes the colour). A green one sends him away.\n\n- <b>1.</b> Cut his legs until he falls\n- <b>2. Crystal</b> on his calves, ankles and nape: 3 hits of 1,100 or more open a leg, then cut it 5 to 10 times, quickly. He does not limp: he gets wilder. Then the other leg, and he falls. One hit of 1,100 or more breaks his nape. If it is weaker he stands up: cut a leg 3 times, or hit his nape with 1,100\n- <b>3. Berserk:</b> lines glow on his body. He is much faster and hits 3 to 6 times in a row: six fists, a great leap, a bite, the back of his fist, a rock. 5,000 damage to his legs, and 1,500 more for each other player, brings him down: cut his glowing back, below the nape\n- <b>A minute without a hit</b> makes him slow, until somebody hits him\n\n<color=#8C94A6>Made by the makers of Attack on Quest, used with their permission.</color>",
            "Two titans, and the host chooses who comes: on the page Bosses, at the side. Or shoot a <color=#3C96FF>blue flare</color>.\n\n- <b>Porco</b> climbs, leaps and bites. His mask is too hard. Cut him while he hangs or flies, and he falls\n- <b>Falco</b> flies and dives. Cut his wings, and he crashes\n\nThen only the nape counts.\n\n<color=#8C94A6>Models by HiGuys920, CC BY 4.0, changed.</color>",
            "107 metres tall. Call him here, or with a <color=#FF5CA8>pink flare</color>. Stay away: he comes with an explosion.\n\nHook on to him and cut his nape. Or cut his ankles: he falls on his knees, and your cuts do much more.\n\n- <b>Steam</b> and gusts, often: get off him, or you burn\n- <b>His feet and fists</b> make waves over the ground, and rocks rain down: stay in the air\n- <b>In Shiganshina</b> he tears houses out of the town and throws them: get out of the orange circle on the ground\n- <b>He glows:</b> 5 seconds, then he explodes. Get 60 metres away\n- <b>His last attack:</b> smoke hides him. After 10 seconds it glows orange, 10 seconds later all of it explodes. Get more than 130 metres away! Then he is on his knees: finish him.\n\n<color=#8C94A6>Model by Falah3D, CC BY 4.0, changed.</color>",
            "The burning giant. Call him here, or with an <color=#FF6A10>orange flare</color>.\n\nLand on his back and cut his nape. The air near him burns: keep moving.\n\n- <b>His arms</b> sweep and slam: a wave runs over the ground\n- <b>He shakes:</b> jump off\n- <b>He rises up:</b> hit his open belly. Enough hits, and he falls and lies still\n- <b>In Shiganshina</b> he hangs on the wall, right of the gate. Blades do next to nothing there: throw the <b>barrels</b> on the wall at him, with the grip\n- <b>At 75%, or after 3 minutes,</b> he breaks the wall. Now cuts on his nape count in full. When nobody hits him he heals. A barrel from a roof makes him weak for 12 seconds\n- <b>When nearly every home is gone,</b> the town has fallen and nobody gets a reward\n- <b>At the end</b> he swells and glows, and bursts: get far away\n\n<color=#8C94A6>Model by Lightning McQueen productions, CC BY 4.0, changed.</color>",
            "80 metres tall and silent. Call her here, or with an <color=#FF6A10>orange flare</color>: the host chooses which of the three comes, on the page Bosses, at the side.\n\nHook on to her and cut her nape. Or cut her ankles: she goes down on her knees.\n\n- <b>Her hand on the ground glows:</b> spikes of bone shoot up. Be in the air! You can hook on to them while they stand\n- <b>Spears</b> of bone fly at those who are far away\n- <b>A plate of bone</b> over her nape: break it, or cut her ankles\n- <b>Her scream</b> throws you back\n\nAt half of her health the spikes come twice.\n\n<color=#8C94A6>Model by HiGuys920, CC BY 4.0, changed.</color>",
            "260 metres long, and he walks on his ribs. Call him here, or with an <color=#FF6A10>orange flare</color>: the host chooses which of the three comes, on the page Bosses, at the side.\n\nHook on to his ribs, climb up on his spine and run along it to his nape, behind the head. Or cut the ribs of one side: he sinks down on that side.\n\n- <b>Ribs</b> lift and stab down in a row\n- <b>Spikes</b> stand up along his spine: a warning runs along, then jump\n- <b>Splinters of bone</b> rain down on the marked places\n- <b>His head</b> sweeps over the ground in front of him\n\n<color=#8C94A6>Model by HiGuys920, CC BY 4.0, changed.</color>"
        };
        internal static string TextOf(int boss) => bossTexts[boss];
        private static void Tell(string name, Action<int> order, int what) => To(name, () => order(what));
        private static int howBoss;                                           // the one you want to read about
        private static readonly int[] flareOf = { Frost.BeastTitan, Frost.AttackTitan, Frost.JawTitan, Frost.ColossalTitan, Frost.RodTitan };
        private static bool Along(int k) => k >= Frost.BeastTitan ? Kit.Is(k - Frost.BeastTitan) : Kinds()[k];
        private static readonly bool[] kinds = new bool[Bosses];
        private static bool[] Kinds() { Array.Clear(kinds, 0, kinds.Length); Frost.WhoIsHere(kinds); return kinds; }
        private static void BossPage()
        {
            BossThere();
            if (Kit.Many > 0 && Decide) Words("Those who come with a flare can be here together. Choose one more and call it.");
            if (!BossHere && !Games.Host && !Solo.Can) Words(!PhotonNetwork.InRoom ? "Go to a map first." : "Only the host can call a boss.");
            int c = LastBoss, won = Progress.Get(OwnMenu.BossStat(c));
            Lacks(Parts.OfBoss(c));
            Tiles(5, 226f);
            for (int i = 0; i <= Frost.RodTitan; i++)             // the three giants share one place
            {
                int k = i == Frost.RodTitan ? Kit.GiantNow : i, n = Progress.Get(OwnMenu.BossStat(k)), hard = Progress.Get("hard_" + OwnMenu.BossStat(k));
                var t = To(OwnMenu.BossName(k), () => Progress.Put("set_lastboss", k)).Face(P.BOSS_FROST + k).Shows(n == 0 ? "not beaten yet" : hard > 0 ? In("#C39BEE", "beaten on hard") : In(Gold, "beaten " + n + " x"));
                if (k == c) t.Is(S.On);
            }
            // what you have chosen, on the right side
            string time = won > 0 ? Records.Line(c) : "";
            About(P.BOSS_FROST + c, OwnMenu.BossName(c), N(Worth.BossOf(c) * (Frost.HardOf(c) ? 2 : 1)) + " coins and XP, " + Records.LimitOf(c) / 60 + " minutes.\n" + OwnMenu.HardText(c) + (time.Length > 0 ? "\n" + In(Gold, "Your best: ") + time : ""));
            Beside();
            bool here = Along(c);
            Tiles(here && Decide ? 2 : 1);
            To(here ? "Call it again" : "Call it", () => Frost.Summon(c)).Face(P.I_BELL).Loud();
            if (here && Decide) To("Send it away", () => { if (c >= Frost.BeastTitan) Frost.DismissOne(c); else SendAway(); }).Face(P.I_STOP).Painted(Red_);
            Tiles(1);
            if (c == Frost.JawTitan)
            {
                Tiles(2);
                for (int i = 0; i < 2; i++) { int k = i; To(Jaw.Who[k], () => Jaw.Picked = k).Turned(Jaw.Picked == k); }
                Tiles(1);
            }
            if (c >= Frost.RodTitan)
            {
                Tiles(3);
                for (int i = 0; i < 3; i++) { int k = i; To(Kit.Giants[k], () => Kit.Giant = k).Turned(Kit.Giant == k); }
                Tiles(1);
            }
            if (c == Beasts.Jack + 2) To("His third phase", () => Beasts.Third = (Beasts.Third + 1) % Beasts.ThirdModes.Length).Face(P.I_TREE).Shows(Beasts.ThirdModes[Mathf.Clamp(Beasts.Third, 0, Beasts.ThirdModes.Length - 1)]);
            Tiles(2);
            To("Normal", () => Frost.SetHard(c, false)).Face(P.I_SWORDS).Turned(!Frost.HardOf(c));
            To("Hard", () => Frost.SetHard(c, true)).Face(P.I_FIRE).Turned(Frost.HardOf(c));
            Tiles(1);
            int f = Array.IndexOf(flareOf, Mathf.Min(c, Frost.RodTitan));
            if (f >= 0) To(Flares.Titles[f], () => Flares.Tick(f, !Flares.Ticked(f))).Face(P.I_AIM).Turned(Flares.Ticked(f));
            else if (c >= 2) To("Call it with the Frost Titan", () => Frost.SummonPair(c)).Face(P.I_PEOPLE);
            To("How to beat it", () => { howBoss = c; ToPage(TutorialAt + 1); row = c; }).Face(P.I_BOOK);
            if (Decide && here && c == Frost.BeastTitan) { Title("Tell him"); Tiles(2, 54f); Tell("Come to me", Ape.Order, -1); Tell("Slam", Ape.Order, Ape.Slam); Tell("Swing", Ape.Order, Ape.Sweep); Tell("Snatch", Ape.Order, Ape.Grab); Tell("Throw", Ape.Order, Ape.Pick); }
            if (Decide && here && c == Frost.AttackTitan) { Title("Tell him"); Tiles(3, 50f); foreach (var o in Eren.Orders) Tell(o.Value, Eren.Order, o.Key); }
        }

        private static readonly string[] inks = { "#F2E8D0", "#FFFFFF", "#FF5A4A", "#FF9A3C", "#FFE14A", "#7CE36A", "#5FE3E3", "#6FA8FF", "#B98CFF", "#FF8AD0" };
        private static void BossMorePage()
        {
            int best = Progress.Get("rush_best"), last = LastBoss;
            Title("More than one");
            To("The Frost Titan and one more", () => { if (last < 2) Note("Pick another one: the second is the Frost Titan"); else Frost.SummonPair(last); }).Face(P.I_PEOPLE)
                .Tells($"Two at once: the Frost Titan, and the one you chose on the page All bosses ({OwnMenu.BossName(last)}). Both have a bit less health, and each gives half of its reward.").Doing("Press to call them");
            var rush = To(Frost.Rushing ? "Stop the boss rush" : "Boss rush", Frost.BossRush).Face(P.I_WATCH).Tells($"Nine bosses against the clock, with less than half of their health.\n\nEach gives half of its reward, and at the end {N(Worth.Rush)} more.").Doing(Frost.Rushing ? "Press to stop it" : "Press to start it");
            if (best > 0) rush.Shows($"best {best / 60}:{best % 60:00}");
            Title("The game's Armoured Titan");
            int armoured = Progress.Get("hard_armoured");
            var arm = To("Hard: with his armour", () => Frost.SetHardArmoured(!Frost.HardOf(Frost.Armoured))).Face(P.I_SHIELD).Turned(Frost.HardOf(Frost.Armoured)).Tells(OwnMenu.HardArmoured + (Decide ? "" : "\n\nThe host decides about this one.")).Doing("Press to switch it");
            if (armoured > 0) arm.Shows(In("#C39BEE", armoured + " x beaten"));
            Title("Where they come");
            Tiles(2, 74f);
            To("Here, where I stand", () => Frost.SetPlace(true)).Face(P.I_HERE).Tells("On this map, for all bosses. It is saved. The host's place counts.");
            To("The game's own place", () => Frost.SetPlace(false)).Face(P.I_AGAIN);
            To("Show me the place", Frost.Mark).Face(P.I_EYE).Tells("A light in the sky for ten seconds.").Doing("Press to see it");
            To("Take me there", Frost.GoThere).Face(P.I_ENTER).Tells(Frost.Where()).Doing("Press to go there");
            Tiles(1);
            Title("The clock on your handle");
            Tiles(2, 74f);
            int a = Records.TimerColour(), b = Records.KillsColour();
            To("Timer", () => Records.SetTimerColour((a + 1) % Records.Colours.Length)).Face(P.I_CLOCK).Shows(In(inks[a], Records.Colours[a])).Doing("Press for the next colour");
            To("Kills", () => Records.SetKillsColour((b + 1) % Records.Colours.Length)).Face(P.I_SKULL2).Shows(In(inks[b], Records.Colours[b])).Doing("Press for the next colour");
            Tiles(1);
            About(P.I_SETTINGS, "Options", "How and where the bosses come, and the colours of the clock on your handle.");
        }
        private static int timesBoss = -1;
        private static void TimesPage()
        {
            if (timesBoss < 0) timesBoss = LastBoss;
            if (Records.Last.Length > 0) Words(In(Gold, "Last fight  ") + Records.Last);
            Tiles(5, 226f);
            for (int i = 0; i < Bosses; i++)
            {
                int k = i, best = Records.BestOf(i), worlds = Records.WorldOf(i);
                var t = To(OwnMenu.BossName(i), () => timesBoss = k).Face(P.BOSS_FROST + i).Shows(best == 0 ? "no time yet" : worlds > 0 ? In("#7CE36A", "record " + Records.Time_(best)) : In(Gold, Records.Time_(best)));
                if (i == timesBoss) t.Is(S.On);
            }
            About(P.BOSS_FROST + timesBoss, OwnMenu.BossName(timesBoss), "");
            Beside();
            for (int k = 0; k < 4; k++)
            {
                bool hard = k > 1, group = k % 2 == 1; int b = Records.Best(timesBoss, hard, group), at = WorldTimes.At(timesBoss, hard, group), w = WorldTimes.Time_(at); const string none = "<color=#8C94A6>none yet</color>";
                Words(In(Gold, "<b>" + (hard ? "Hard" : "Normal") + (group ? ", together" : ", alone") + "</b>"));
                Fact("You", b > 0 ? Records.Time_(b) + (Records.NoDeaths(timesBoss, hard, group) ? " *" : "") : none);
                Fact("World", w > 0 ? WorldTimes.Name(at) + "  " + In(b > 0 && b <= w + 10 ? "#7CE36A" : "#6BC5FF", Records.Time_(w)) : none);
            }
            Words("<color=#8C94A6>* without dying. World records go from player to player when you meet in a server.</color>");
        }
        private static void TrophyPage()
        {
            Tiles(5, 226f);
            for (int i = 0; i < Bosses; i++)
            {
                int n = Progress.Get(OwnMenu.BossStat(i)), hard = Progress.Get("hard_" + OwnMenu.BossStat(i));
                string time = Records.Line(i);
                To(OwnMenu.BossName(i), null).Still().Face(P.BOSS_FROST + i).Shows(n == 0 ? "not yet" : hard > 0 ? In("#C39BEE", n + " x, " + hard + " hard") : In(Gold, n + " x"))
                    .Tells(n == 0 ? "Not beaten yet." : $"Beaten {n} times, {hard} of them on hard.\n\n{In(Gold, "Best times")}\n\n{(time.Length > 0 ? time : "none yet")}");
            }
            int armoured = Progress.Get("hard_armoured");
            To("Armoured Titan", null).Still().Face(P.I_SHIELD).Shows(armoured == 0 ? "not on hard yet" : In("#C39BEE", armoured + " x hard")).Tells(armoured == 0 ? "The game's own, with his armour: not beaten yet.\n\nSwitch him to hard on the page Options." : $"The game's own, with his armour: beaten {armoured} times.");
            About(P.TROPHY, "Trophies", "Your best time for each boss.\n\nA gold star: without dying. Purple: on hard.\n\nThere is no time in the boss rush or with two at once.");
        }
        private static void LooksPage()
        {
            string host = Decide ? "" : "\n\nThe host decides about this one.";
            To("Better bosses, for everyone", () => BossLooks.SetAll(!BossLooks.ForAll())).Face(P.I_PEOPLE).Turned(BossLooks.ForAll()).Under(BossLooks.Status()).Tells("The bosses of the game. Everyone with the mod in your server sees them." + host);
            To("Better bosses, only for me", () => BossLooks.SetMine(!BossLooks.ForMe())).Face(P.I_EYE).Turned(BossLooks.ForMe()).Tells("Only you see them, on every server.");
            To("Better titans, for everyone", () => TitanLooks.SetAll(!TitanLooks.ForAll())).Face(P.I_PEOPLE).Turned(TitanLooks.ForAll()).Under(TitanLooks.Status()).Tells("The normal titans, the abnormal ones and the crawlers: new skin, muscles, faces and hair.\n\nWhat you can hit stays exactly the same, so nobody has an advantage.\n\nEveryone with the mod in your server sees them." + host);
            To("Better titans, only for me", () => TitanLooks.SetMine(!TitanLooks.ForMe())).Face(P.I_EYE).Turned(TitanLooks.ForMe()).Tells("Only you see them, on every server.");
            About(P.BOSS_BEAST, "Better bosses", "The bosses of the game with rounder and richer bodies and new pictures. The Warhammer Titan has a new hammer, spear, sword and whip.\n\nOnly how they look changes: they are just as strong and as fast.\n\n<color=#8C94A6>Made from the models of Attack on Quest, with the permission of its makers.</color>");
        }

        // ---- Maps ----

        private const string OnlyLook = "Changes just how things look, and only you see it. It works on every server, also when the host does not have the mod.";
        private static string Who => Forest.Mine ? "You decide here. In a server everyone with the mod sees what you switch on." : "Only the host of this server can switch it.";
        private static void MapsPage()
        {
            if (!Maps.Here) Words("Doggo Maps is not here yet. You can get it in Settings, Updates.");
            Tiles(2, 250f);
            void One(int to, string name, int pic, string s, string text) => To(name, () => ToPage(to)).Face(pic).Shows(s).Tells(text).Doing("Press to open its page");
            One(ForestAt, "Titan Forest", P.MAP_FOREST, Forest.Whole ? "On" : Forest.Wanted() ? "On, go to that map" : Forest.LookOnly() ? "Better look" : "Off", "The forest goes on far behind its old edge: villages, mills, towers, ruins and one giant house.");
            One(TrainingAt, "Training: Foxwood Camp", P.MAP_CAMP, Forest.Camp.Up ? "On" : Forest.Camp.Choice() > 0 ? "On, go to that map" : Forest.Camp.LookOnly() ? "Better look" : "Off", "A camp in the woods around the field: barracks, stables, a smithy, and frames to swing through.");
            One(UtgardAt, "Utgard", P.MAP_UTGARD, Forest.Utgard.Choice() > 0 ? Forest.Utgard.Sizes[Mathf.Clamp(Forest.Utgard.Choice(), 0, 2)] : Forest.Utgard.LookOnly() ? "Better look" : "Off", "The old keep with new stone, or Greywatch: a much bigger fortress in its place.");
            One(TownAt, "Shiganshina", P.MAP_TOWN, TownMap.Wanted ? "The new one" : TownMap.OldWanted ? "The old one" : Town.Look() ? "Better look" : "Off", "New houses, gates, churches, towers and bridges. Or the old map of AoQ 0.3.");
            One(CavernAt, "Crystal Caverns", P.MAP_CAVE, DeepCaves.On ? "Deep Caverns" : DeepCaves.Ember ? "Ember Caverns" : DeepCaves.IsBlue ? "Blue crystals" : Town.CaveLook() ? "On" : "Off", "Glowing crystals in many colours, or Deep Caverns with many more caves.");
            Tiles(1);
            Monsters();
            About(P.I_MAPS, "Maps", "Maps of the game, made better.\n\nOnly the host of a server can switch a whole map, and everyone with the mod sees it. The better look you can always use for yourself.");
        }
        private static string Some(string s) => string.IsNullOrEmpty(s) ? null : s;
        private static void Day()
        {
            if (Sky.Mode == null) return;
            string s = Sky.Status();
            To("Day and night", () => Sky.Choose((Sky.Mine + 1) % Sky.Modes.Length)).Face(P.I_NIGHT).Shows(Sky.Modes[Sky.Mine]).Tells("A day takes 14 minutes. At night there are lamps and fireflies." + (s.Length > 0 ? "\n\n" + s : "")).Doing(NextChoice);
        }
        private static void Nature()
        {
            if (Sky.Birds == null) return;
            Tiles(2, 74f);
            To("Birds", () => Flip(Sky.Birds)).Face(P.I_BIRD).Turned(Sky.Birds.Value);
            To("Grasshoppers", () => Flip(Sky.Hoppers)).Face(P.I_BUG).Turned(Sky.Hoppers.Value);
            Tiles(1);
        }
        private static void ForestPage()
        {
            To("Better Titan Forest", () => Forest.Set(!Forest.Wanted())).Face(P.I_TREE).Turned(Forest.Wanted()).Under(Some(Forest.Status())).Tells(Who);
            To("Only the better look, for me", () => Forest.SetLook(!Forest.LookOnly())).Face(P.I_EYE).Turned(Forest.LookOnly()).Under(Some(Forest.LookStatus())).Tells("The trees, the leaves and the floor.\n\n" + OnlyLook);
            if (Forest.Limit != null) To("Titans at once", () => { if (Forest.Mine) Next(Forest.Limit, 12, 16, 20, 24, 30, 40); else Note("The host decides"); }).Face(P.I_BOSS).Shows(Forest.Mine ? Forest.Limit.Value.ToString() : "the host decides").Tells("If it gets slow, choose fewer of them. Titans walk around in all of the forest.").Doing(NextChoice);
            Day();
            Nature();
            About(P.MAP_FOREST, "Titan Forest", "The forest goes on far behind its old edge: villages, mills, towers, ruins, one giant house, refill stations, birds, crickets, and nights with lamps and fireflies.\n\n" + Who);
        }
        private static void TrainingPage()
        {
            int c = Mathf.Clamp(Forest.Camp.Choice(), 0, 1);
            To("Foxwood Camp", () => Forest.Camp.Choose(1 - c)).Face(P.I_CAMP).Shows(Forest.Camp.Sizes[c]).Under(Some(Forest.Camp.Status())).Tells("The camp with all its houses.\n\n" + Who).Doing(NextChoice);
            To("Only the better look, for me", () => Forest.Camp.SetLook(!Forest.Camp.LookOnly())).Face(P.I_EYE).Turned(Forest.Camp.LookOnly()).Under(Some(Forest.Camp.LookStatus())).Tells("The trees and the meadow.\n\n" + OnlyLook);
            Day();
            Nature();
            About(P.MAP_CAMP, "Foxwood Camp", "A camp in the woods around the field: barracks, a mess hall, stables, a smithy, frames to swing through and a course of beams, walls and nets.\n\n" + Who);
        }
        private static void UtgardPage()
        {
            int c = Mathf.Clamp(Forest.Utgard.Choice(), 0, 2);
            To("The map", () => Forest.Utgard.Choose((c + 1) % 3)).Face(P.I_CASTLE).Shows(Forest.Utgard.Sizes[c]).Under(Some(Forest.Utgard.Status())).Tells("- The old keep: the castle you know, with new stone, furniture and a wild moor around it\n- Greywatch: a much bigger fortress in its place, with walls, halls and towers to swing through\n\nWhen the map changes under your feet, you are brought to the start.\n\n" + Who).Doing(NextChoice);
            To("Only the better look, for me", () => Forest.Utgard.SetLook(!Forest.Utgard.LookOnly())).Face(P.I_EYE).Turned(Forest.Utgard.LookOnly()).Under(Some(Forest.Utgard.LookStatus())).Tells("The stone and the ground.\n\n" + OnlyLook);
            Day();
            Nature();
            About(P.MAP_UTGARD, "Utgard", "The old keep with a wild moor around it, or Greywatch, a fortress to swing through.\n\n" + Who);
        }
        private static void TownPage()
        {
            To("The new Shiganshina", () => TownMap.Set(!TownMap.Wanted)).Face(P.I_TOWN).Turned(TownMap.Wanted).Under(Some(TownMap.Status())).Tells("Tall gates with a crowned sun, the headquarters with its clock tower, six churches, watch towers, stone bridges, boats, 14 houses to walk into, stalls, carts, lamps and trees.\n\nWhile the Wall Ripper is here it sinks into the ground.\n\n" + Who);
            To("The old Shiganshina", () => TownMap.SetOld(!TownMap.OldWanted)).Face(P.MAP_OLDTOWN).Turned(TownMap.OldWanted).Under(Some(TownMap.OldStatus())).Tells("The map as it was in AoQ 0.3: 190 houses, the castle, the river and a wall of 135 m. Everybody is brought to where that map begins.");
            To("Only old titans", () => TownMap.SetOldTitans(!TownMap.OldTitansWanted)).Face(P.I_BOSS).Turned(TownMap.OldTitansWanted).Under(Some(TownMap.OldTitansStatus())).Tells("On the old map: only the titans that game had.");
            To("Only the new look, for me", () => Town.SetLook(!Town.Look())).Face(P.I_EYE).Turned(Town.Look()).Under(Some(Town.Status())).Tells("Beams, windows, doors, tiles and stone for all 1,277 houses, the wall, the gates and the bridges, and new streets. Every shape stays the game's own.\n\n" + OnlyLook);
            About(P.MAP_TOWN, "Shiganshina", Who);
        }
        /// <summary>On the page of all maps and on that of the caves: you find it without going through the caves first.</summary>
        private static void Monsters()
        {
            To("Cave monsters, for me", () => { Creeps.On = !Creeps.On; Plugin.Say(Creeps.On ? "Cave monsters: on" : "Cave monsters: off"); }).Face(P.I_GHOST).Turned(Creeps.On).Tells("Deep Caverns, from 70 metres below the old halls on: you are not alone down there.\n\nOff: none come for you, you don't see or hear those of others, and they can't hurt you. Every player chooses for himself.\n\nOn: something follows you on the way you came, and stands still while you look at it. Stations and the secret rooms are safe. 150 coins if you kill one.");
        }
        private static void CavernPage()
        {
            To("Deep Caverns", () => DeepCaves.Set(!DeepCaves.On)).Face(P.MAP_CAVE).Turned(DeepCaves.On).Under(Some(DeepCaves.Ember ? "Off." : DeepCaves.Say())).Tells("The same map with many more caves: 23 halls, two deep shafts and 28 km of tunnels, 590 m down. The deeper you go, the darker it gets. Look for lanterns: there you get gas and blades. Not every lantern is one.\n\nFive secret rooms are hidden down there. Look for a paw on the floor, and trust no wall.\n\nPlayers without the mod don't have these caves: they see you inside the rock, and they can't follow you.\n\nTitans stay in the upper caves, and come into them only when a PC is the host.\n\n" + Who);
            Monsters();
            To("Ember Caverns", () => DeepCaves.SetEmber(!DeepCaves.Ember)).Face(P.I_FIRE).Turned(DeepCaves.Ember).Under(Some(DeepCaves.SayEmber())).Tells("Another cave, as big as the two halls you know. Thick columns of rock instead of the crystal forest, a ring of stone hanging in the middle of each hall, bridges high up, ledges along the walls, and amber and rose crystals.\n\nPlayers without the mod still see and hit the old map, so play it with people who have the mod.\n\n" + Who);
            To("Blue crystals, for me", () => DeepCaves.PutBlue(!DeepCaves.IsBlue)).Face(P.I_GEM).Turned(DeepCaves.IsBlue).Under(Some(DeepCaves.BlueText())).Tells("The map exactly as the game has it, every pillar, wall and floor, with new rock and clear blue crystal that has cracks and light inside. You hook and hit what you see, because the shapes are the game's own.\n\n" + OnlyLook);
            To("Many colours, for me", () => Town.SetCaveLook(!Town.CaveLook())).Face(P.I_GEM).Turned(Town.CaveLook()).Under(Some(Town.CaveStatus())).Tells("The two halls you know, with new rock, moss, water, and 236 glowing crystals in many colours.\n\n" + OnlyLook);
            About(P.MAP_CAVE, "Crystal Caverns", "You can hook and hit every crystal that is longer than your arm.");
        }

        // ---- Shop ----

        private static void LockWord() { if (Link.Locked) Words(In(Red, "<b>Locked.</b> " + Link.LockText + ".")); }
        private static string After(string b) => Buttons.Names[(Array.IndexOf(Buttons.Names, b) + 1) % Buttons.Names.Length];
        private static void ButtonsOf(Buttons b)
        {
            Tiles(2, 74f);
            To("Press", () => b.Press.Value = After(b.Press.Value)).Face(P.I_HAND).Shows(b.Press.Value).Tells("The button that fires it.").Doing("Press for the next button");
            To("Hold", () => b.Hold.Value = After(b.Hold.Value)).Face(P.I_FIST).Shows(b.Hold.Value).Tells("The button you hold meanwhile, so that it never goes off by accident.").Doing("Press for the next button");
            Tiles(1);
        }
        private static void Weapon(string name, int pic, string text, int cost, bool have, Action buy, ConfigEntry<bool> use, Buttons b = null)
        {
            Title(name);
            const string board_ = "\n\n<color=#F0A650>Kills with it count for your own total, but not for the world leaderboard.</color>";
            if (have) To("Use it", () => Flip(use)).Face(pic).Called(name).Turned(use.Value).Tells(text + board_); else To("Buy it", buy).Face(pic).Called(name).Price(cost).Tells(text + board_);
            if (b != null) ButtonsOf(b);
        }
        private const string SpearText = "They hang at your hips, 3 on each side. Press the grip with a hand at them: that hand takes one, and it hangs under its handle. Your blades stay.\n\nPress the <b>grip</b> of that hand <b>twice</b> to fire. The spear flies to the reticle of that hand and sticks. Pull that hand back and it explodes, also while it flies. At the end of its cord it explodes by itself. It only hurts near the nape.\n\nFor the next one, reach to your hip again. A refill station fills them with your gas and blades, and when you die you have all six again.";
        private static void WeaponPage()
        {
            LockWord();
            Weapon("Boomerang", P.I_BOOMERANG, "Flies out, cuts napes on the way and comes back to your hand.", Boomerang.Cost, Boomerang.Owned, Boomerang.Buy, Boomerang.On, Boomerang.Use);
            Weapon("Thunder spears", P.I_ROCKET, SpearText, Spears.Cost, Spears.Owned, Spears.Buy, Spears.On);
            if (Spears.Owned)
            {
                var cord = To("Longer cord", Spears.BuyRange).Face(P.I_ROCKET).Shows(Spears.Range + " m").Tells($"A thunder spear explodes at the end of its cord: {Spears.Range} metres now.\n\nEach of the {Spears.RangeLevels} levels makes it 10 metres longer. You have level {Spears.RangeLevel}.");
                if (Spears.RangeLevel < Spears.RangeLevels) cord.Price(Spears.RangeCost).Doing("Press to buy the next level"); else cord.Doing("As long as it gets");
            }
            About(P.I_ROCKET, "Weapons", "For the fight against titans. Buy them once, and they are yours for good.\n\n<color=#F0A650>Kills with these count for your own total, but not for the world leaderboard.</color>");
        }

        private static int PerkPic(string id)
        {
            switch (id)
            {
                case "run": return P.I_RUN; case "jump": return P.I_JUMP; case "rush": return P.I_BOLT; case "reel": return P.I_HOOK; case "range": return P.I_RULER; case "dash": return P.I_WIND; case "gas": return P.I_GAS; case "killgas": return P.I_HEART;
                case "blade": return P.I_BLADE; case "killblade": return P.I_SPARK; case "boomwait": return P.I_HAND; case "boomfar": return P.I_ARROW; case "boomwide": return P.I_SWAP; case "xp": return P.I_GRAD; case "coins": return P.I_SACK;
                case "lucky": return P.I_CLOVER; case "bounty": return P.I_BOSS; case "tasks": return P.I_TASKS; case "cheap": return P.I_TAGS; default: return P.I_WATCH;
            }
        }
        private static void PerkPage(bool fight)
        {
            LockWord();
            foreach (var perk in Perks.All)
            {
                if (perk.Group == Perks.Groups[2] == fight) continue;
                string id = perk.Id;
                int have = Progress.Owned(id);
                bool all = have >= Progress.MaxPerk;
                var t = To(perk.Name, () => { if (perk.NeedsBoomerang && !Boomerang.Owned) Note("You need the boomerang first"); else Progress.Buy(id); }).Face(PerkPic(id)).Under(perk.Text).Filled(have / (float)Progress.MaxPerk)
                    .Tells($"{perk.Text}.\n\nYou have level {have} of {Progress.MaxPerk}." + (perk.NeedsBoomerang && !Boomerang.Owned ? "\n\n" + In(Red, "You need the boomerang first.") : "")).Doing(all ? "You have all of it" : have > 0 ? "Press for level " + (have + 1) : "Press to buy it");
                int need = all ? 0 : Progress.Needs(id);
                if (all) t.Is(S.Mine).Shows("all of it"); else if (need > 0) t.Is(S.Not).Shows("level " + need).Doing($"You need level {need} for the next one. You are level {Progress.Level}"); else t.Price(Worth.PerkCost(have + 1));
            }
            To("Give all perks back", Progress.RemoveAll).Face(P.I_AGAIN).Painted(Red_).Tells("You get back what they cost you.").Asks("Press again to give them back");
            About(fight ? P.I_FIST : P.I_SACK, fight ? "Fight perks" : "Reward perks", fight ? "They make you faster and stronger.\n\nThe five levels of a perk open with your own level: " + $"{Worth.PerkNeeds(1)}, {Worth.PerkNeeds(2)}, {Worth.PerkNeeds(3)}, {Worth.PerkNeeds(4)} and {Worth.PerkNeeds(5)}" + ".\n\n<color=#F0A650>While these are on, your kills don't count for the leaderboard.</color> You can switch them off in Settings." : "More coins and XP.\n\nThe five levels of a perk open with your own level: " + $"{Worth.PerkNeeds(1)}, {Worth.PerkNeeds(2)}, {Worth.PerkNeeds(3)}, {Worth.PerkNeeds(4)} and {Worth.PerkNeeds(5)}" + ".\n\n<color=#F0A650>While your perks are on, your kills don't count for the leaderboard.</color> You can switch them off in Settings.");
        }

        private static int PetPic(Pet p) => p.Boss != null ? Pic("boss", BossPets.Face(p), P.I_PAW) : Pic("pet", p.Id, P.I_PAW);
        private static void PetPage()
        {
            if (Pets.Show != null)
            {
                Tiles(2, 74f);
                To("Place", () => Pets.Angle.Value = (Pets.Around + 45) / 45 * 45 % 360).Face(P.I_HERE).Shows(Pets.Side(Pets.Around)).Doing("Press for the next place");
                To("Size", () => { float s = Pets.Size.Value; Pets.Size.Value = s >= 1.95f ? 0.5f : Mathf.Floor(s * 4f + 1.01f) / 4f; }).Face(P.I_SIZES).Shows(Mathf.RoundToInt(Pets.Size.Value * 100f) + "%").Doing("Press for the next size");
            }
            Tiles(5, 190f);
            foreach (var one in Pets.All)
            {
                var pet = one;
                bool with = Pets.Mine == pet && (Pets.Show == null || Pets.Show.Value), have = Pets.Have(pet);
                var t = To(pet.Name, () => { if (with) Pets.SendHome(); else if (have) Pets.Call(pet); else if (pet.Boss != null) Note(BossPets.How(pet)); else if (pet.Need > 0) Note($"You get it for {pet.Need} awards. You have {Progress.AwardsGot}"); else Pets.Buy(pet); }).Face(PetPic(pet));
                if (with) t.Is(S.On).Shows("with you").Doing("Press to send it home"); else if (have) t.Is(S.Mine).Doing("Press to call it"); else if (pet.Boss != null) t.Is(S.Not).Shows($"{Mathf.Min(BossPets.Wins(pet), BossPets.Need)} of {BossPets.Need}").Doing(BossPets.How(pet)); else if (pet.Need > 0) t.Is(S.Not).Shows(pet.Need + " awards").Doing($"You get it for {pet.Need} awards"); else t.Price(pet.Price);
            }
            About(Pets.Mine != null ? PetPic(Pets.Mine) : P.I_PAW, "Pets", "They follow you, and everyone with this mod sees your pet where you see it.\n\nThey only look nice: they don't fight.\n\nBeat a boss 5 times on hard and you get a small one of it.");
        }
        private static void SkinPage(bool grips)
        {
            Tiles(5, 160f);
            foreach (var one in Skins.All)
            {
                var s = one;
                if (s.Grip != grips) continue;
                bool worn = Skins.Wears(s), have = Skins.Have(s);
                if (s.Reward && !have) continue;                 // a reward that you don't have
                var t = To(s.Name, () => { if (worn) Skins.TakeOff(s); else if (have) Skins.Wear(s); else Skins.Buy(s); });
                int p = Pic("skin", s.Id);
                var c = (Color32)s.Main;
                if (p >= 0) t.Face(p); else if (c.r + c.g + c.b > 0) t.Painted((uint)c.r << 24 | (uint)c.g << 16 | (uint)c.b << 8 | 255);
                if (worn) t.Is(S.On); else if (have) t.Is(S.Mine); else t.Price(Skins.Cost(s));
            }
            About(P.I_GRIP, grips ? "Grips" : "Handles", grips ? "For the grip of your blades. Handles with a name on them cover the grip too." : "For the handles of your blades. The last one that you chose is on them.");
        }
        private static void CloakPage()
        {
            To("Pick a design for it", () => ToPage(CapesAt)).Face(P.I_PALETTE).Shows(Wear.Worn(true)?.Name ?? "the game's own").Doing("Press for the designs");
            Tiles(4, 190f);
            To("The game's own", () => Cloaks.Use(null)).Face(P.I_CAPE).Is(Cloaks.Worn == 0 ? S.On : S.Mine).Doing("Press to wear it");
            for (int i = 0; i < Cloaks.All.Length; i++)
            {
                var k = Cloaks.All[i];
                bool worn = Cloaks.Worn == i + 1, have = Cloaks.Have(k);
                var t = To(k.Name, () => { if (worn) Cloaks.Use(null); else if (have) Cloaks.Use(k); else Cloaks.Buy(k); }).Face(Pic("cloak", k.Id, P.I_CAPE)).Tells(k.Text);
                if (worn) t.Is(S.On); else if (have) t.Is(S.Mine); else t.Price(k.Price);
            }
            About(P.I_CAPE, "Cloak shapes", "First pick a shape, then a design. Every design fits on every shape.\n\nIt is on your back: others with this mod see it, you don't.");
        }
        private static void WearPage(bool capes)
        {
            int with = -1;
            if (!capes && Wear.Effects != null) To("Flames, mist and sparks", () => Flip(Wear.Effects)).Face(P.I_FIRE).Turned(Wear.Effects.Value).Tells("Switch it off if the game gets slow.");
            Tiles(5, 176f);
            foreach (var one in capes ? Wear.Capes : Wear.Blades)
            {
                var l = one;
                bool worn = Wear.Worn(capes) == l, have = Wear.Have(l);
                if (l.Price <= 0 && !have) continue;             // a reward that you don't have
                int p = Pic(capes ? "cape" : "blade", l.Id);
                var t = To(l.Name, () => { if (worn) Wear.TakeOff(l); else if (have) Wear.Use(l); else Wear.Buy(l); }).Face(p);
                if (worn) { t.Is(S.On); with = p; } else if (have) t.Is(S.Mine); else t.Price(l.Price);
            }
            About(with >= 0 ? with : capes ? P.I_PALETTE : P.I_BLADE, capes ? "Cloak designs" : "Blades", capes ? "They go on every cloak shape. Players with this mod see each other's.\n\nSome can't be bought: they are a reward from the maker of the mod." : "For your blades, and the spare ones at your hips. Players with this mod see them.\n\nThey are as long as your normal ones and cut the same.");
        }

        private static readonly int[] stylePics = { P.I_HAT, P.I_WIND, P.I_SPARK, P.I_MEDAL };
        private static readonly string[] styleTexts = { "Others see it on your head.", "It follows you while you fly.", "It bursts out of a titan that you kill.", "It stands above your name." };
        private static void StylePage()
        {
            for (int k = 0; k < Extra.Kinds.Length; k++)
            {
                int kind = k;
                Title(Extra.Kinds[k]);
                Tiles(k == Extra.Title ? 2 : 5, k == Extra.Title ? 74f : 160f);
                for (int i = 1; i < Extra.Looks[k].Length; i++)
                {
                    int at = i;
                    var l = Extra.Looks[k][i];
                    if (Extra.Given(l) && !Extra.Have(k, i)) continue;      // a reward that you don't have
                    var t = To(l.Name, () => Extra.Use(kind, at)).Face(k == Extra.Hat ? Pic("hat", l.Id, stylePics[k]) : stylePics[k]).Tells(styleTexts[k]);
                    if (Extra.Worn(k) == i) t.Is(S.On); else if (Extra.Have(k, i)) t.Is(S.Mine);
                    else if (l.Stat != null) { int v = Progress.Get(l.Stat); t.Is(S.Not).Shows(N(v) + " of " + N(l.Goal)).Filled(l.Goal > 0 ? v / (float)l.Goal : 0f).Doing("You earn it"); }
                    else t.Price(l.Price);
                }
                Tiles(1);
            }
            About(P.HAT_CROWN, "Style", "Hats, trails, kill effects and titles. Players with DoggoLeveling see them.\n\nTitles cost nothing: you earn them.");
        }

        private static readonly int[] gunPics = { P.GUN_MARKER, P.GUN_PISTOL, P.GUN_SHOTGUN, P.GUN_RIFLE, P.GUN_SNIPER };
        private static void GunPage()
        {
            Tiles(3, 220f);
            for (int i = 0; i < Paintball.Weapons.Length; i++)
            {
                int w = i;
                var gun = Paintball.Weapons[i];
                var t = To(gun.Name, () => Paintball.Use(w)).Face(gunPics[i % gunPics.Length]).Tells(gun.About);
                if (Paintball.Owns(i) && Paintball.Chosen == i) t.Is(S.On).Shows("in your hand").Doing("You use this one"); else if (Paintball.Owns(i)) t.Is(S.Mine); else t.Price(gun.Price);
            }
            Tiles(1);
            if (Paintball.LeftHanded != null) To("The gun in my left hand", () => Flip(Paintball.LeftHanded)).Face(P.I_HAND).Turned(Paintball.LeftHanded.Value);
            About(P.GUN_MARKER, "Paint guns", "Your gun on the paintball maps. Others see which one you hold.\n\nThe trigger shoots, the grip reloads. The host of a game can decide that everyone uses the Marker.");
        }
        private static readonly int[] armPics = { P.I_BLADE, P.ARM_SWORD, P.ARM_HAMMER, P.ARM_BOW, P.ARM_FIRE, P.ARM_ICE, P.ARM_STORM, P.ARM_HEAL }, itemPics = { P.ITEM_POTION, P.ITEM_BOMB, P.ITEM_KNIFE };
        private static void GearPage()
        {
            int m = Arms.Mine;
            Title("Weapons");
            Tiles(4, 196f);
            for (int i = 0; i < Arms.All.Length; i++)
            {
                int w = i;
                var t = To(Arms.All[i].Name, () => Arms.Use(w)).Face(armPics[i % armPics.Length]).Tells(Arms.All[i].About);
                if (m == i) t.Is(S.On).Shows("in your hand").Doing("You fight with it"); else if (Arms.Owns(i)) t.Is(S.Mine); else t.Price(Arms.All[i].Price);
            }
            Tiles(1);
            var up = To(Arms.Ups[m].Name, () => Arms.BuyUp(m)).Face(P.I_HAMMER).Under("The upgrade for the " + (m > 0 ? Arms.All[m].Name : "blades")).Tells(Arms.Ups[m].About + "\n\nTake another weapon to see its upgrade.");
            if (Arms.Better(m)) up.Is(S.Mine).Doing("You have it"); else up.Price(Arms.Ups[m].Price);
            Title("To protect you");
            Tiles(2, 98f);
            var shield = To("Shield", Arms.UseShield).Face(P.ARM_SHIELD).Tells("On your other arm, with the sword, the hammer or a staff. Hold it towards a hit to block it.");
            if (Arms.WantsShield) shield.Is(S.On).Shows("on your arm"); else if (Arms.HasShield) shield.Is(S.Mine); else shield.Price(Arms.ShieldPrice);
            var armour = To("Armour " + Arms.Armour + " of 3", Arms.BuyArmour).Face(P.I_SHIELD).Tells("1 more health in the dungeon for each. You start with 3.");
            if (Arms.Armour < 3) armour.Price(Arms.ArmourPrice); else armour.Is(S.Mine).Shows("all of it").Doing("You have all of it");
            Title("To use up");
            Tiles(3, 176f);
            for (int i = 0; i < Arms.Items.Length; i++) { int k = i; var it = Arms.Items[i]; To($"{it.Name}: {Arms.Count(i)} of {it.Most}", () => Arms.BuyItem(k)).Face(itemPics[i % itemPics.Length]).Tells(it.About + $"\n\nYou get {it.N} for this price.").Price(it.Price); }
            Tiles(1);
            About(P.ARM_SWORD, "Dungeon gear", "What you fight with in the dungeon. The boomerang and the thunder spears work there too.");
        }

        // ---- Me ----

        private static readonly int[] treePics = { P.I_FIST, P.I_HEART, P.I_SACK }, awardPics = { P.I_BOSS, P.I_BUG, P.I_CROWN, P.I_AIM, P.I_PEOPLE, P.I_STAR, P.I_TASKS, P.I_SACK, P.I_PALETTE, P.I_CALENDAR };
        private static void QuestPage()
        {
            int points = Mathf.Max(0, Extra.Points);
            Title("Quests of today");
            for (int i = 0; i < Extra.Quests; i++)
            {
                if (i == 3) Title("Quest of this week");
                int have = Extra.QuestHave(i), goal = Extra.QuestGoal(i);
                Fact(Extra.QuestText(i), Extra.QuestDone(i) ? "done" : $"{N(have)} of {N(goal)},  {In(Gold, "+" + N(Extra.QuestCoins(i)))}").Filled(goal > 0 ? have / (float)goal : 0f);
            }
            Title("Skills");
            for (int i = 0; i < Extra.Trees.Length; i++)
            {
                int k = i, n = Extra.Skill(i);
                string text = Extra.NodeTexts[i][Mathf.Min(n, Extra.Nodes - 1)];
                var t = To(Extra.Trees[i], () => Extra.SkillBuy(k)).Face(treePics[i % 3]).Filled(n / (float)Extra.Nodes).Under(text).Tells($"Step {n} of {Extra.Nodes}. The next one: {text}.\n\nYou have {In(Gold, points + " points")} to spend: one for every 2 levels, and 25 for each prestige.").Doing(n < Extra.Nodes ? "Press to learn it" : "You have all of it");
                if (n < Extra.Nodes) t.Shows(n + 1 + (n > 0 ? " points" : " point")); else t.Is(S.Mine).Shows("all of it");
            }
            To("Take all skill points back", Extra.SkillReset).Face(P.I_AGAIN).Asks("Press again to take them back");
            Title("Prestige");
            var up = To("Start again at level 1", Extra.PrestigeUp).Face(P.I_STAR).Painted(Purple).Shows($"{Extra.Prestige} of {Extra.PrestigeMost} stars")
                .Tells($"From level {Extra.PrestigeLevel} on: your level starts at 1 again, and you get 10% more coins and XP for ever, {N(Worth.Prestige)} coins, 25 skill points and a star that others see. You keep everything else.");
            if (Progress.Level >= Extra.PrestigeLevel) up.Asks("Press again to go back to level 1"); else up.Doing("You need level " + Extra.PrestigeLevel);
            About(P.I_TASKS, "Quests and skills", $"Quests give coins and XP. New ones come every day, and one every week.\n\nSkills help you in the dungeon. You have {In(Gold, points + " points")} to spend.");
        }
        private static void AwardPage()
        {
            string group = null;
            foreach (var a in Progress.awards)
            {
                if (a.Group != group) { Tiles(1); group = a.Group; Title(group); Tiles(2, 98f); }
                bool got = a.Got;
                int v = Mathf.Min(a.Value(), a.Goal);
                var t = To(a.Name, null).Still().Face(awardPics[Mathf.Max(0, Array.IndexOf(Goals.Groups, group)) % awardPics.Length]).Under(a.How);
                if (got) t.Is(S.On).Shows(" ").Tells($"{a.How}.\n\n{In(Green, "Done.")} It gave you {N(a.Coins)} coins and as much XP.");
                else { t.Shows("+" + N(a.Coins)).Tells($"{a.How}.\n\nYou are at {N(v)} of {N(a.Goal)}. It gives {N(a.Coins)} coins and as much XP."); if (a.Goal > 1) t.Filled(v / (float)a.Goal); }
            }
            Tiles(1);
            About(P.TROPHY, "Awards", $"You have {In(Gold, Progress.AwardsGot + " of " + Progress.awards.Count)}.\n\nThey give coins and XP, once, and some pets come only with them.");
        }
        private static readonly string[][] stats =
        {
            new[] { "Titans killed", "kills" }, new[] { "Normal titans", "normals" }, new[] { "Abnormals", "abnormals" }, new[] { "Crawlers", "crawlers" }, new[] { "Bosses", "bosses" }, new[] { "Solo kills", "solo" }, new[] { "Multiplayer kills", "online" }, new[] { "Best force", "best_force" },
            new[] { "Most kills in one life", "best_life" }, new[] { "Best combo", "best_combo" }, new[] { "Most kills in 2 minutes", "best_rush" }, new[] { "Most kills in one day", "best_day" }, new[] { "Challenges done", "challenges" }, new[] { "Coins earned", "earned" }, new[] { "Coins spent", "spent" }
        };
        private static void StatPage()
        {
            foreach (var s in stats) Fact(s[0], N(Progress.Get(s[1])));
            About(P.CHEST, "Where coins come from", "Coins and XP come together, the same number of both.\n\n"
                + $"- Titan {Worth.Titan}, crawler {Worth.Crawler}, abnormal {Worth.Abnormal}\n- Hard cut {Worth.Hard} more, and 1 more for each kill in a row, up to {Worth.Row}\n- Boss {N(Worth.GameBoss)} to {N(Worth.BigBoss)}, twice that on hard\n"
                + $"- Game {Worth.Minute} a minute, {Worth.Minute * 2} if you win\n- Dungeon {Worth.Room(1)} to {Worth.Room(30)} a room\n- Waves {Worth.Wave(1)} to {Worth.Wave(20)}\n- Challenge 250 to 650\n- Quest {Worth.Quest}, of the week {N(Worth.Weekly)}\n- Award 100 to 20,000\n- New level: ten times its number");
        }

        // ---- Settings ----

        private static void SettingsPage()
        {
            Title("This menu");
            if (AoQMM.ModMenu.HostPresent) To("Use the Quest menu", () => Set(!Wanted)).Face(P.I_VR).Turned(Wanted).Tells("Off: this mod is in the Mods menu of the game again, with its own pages. There you can switch this one on again: Settings.");
            To("It opens with", () => Way = (Way + 1) % Ways.Length).Face(P.I_HAND).Shows(Ways[Way]).Doing(NextChoice);
            if (AoQMM.ModMenu.HostPresent) To("Open the PC menu once", () => ToPc("home")).Face(P.I_PC).Tells("It has a few things more: each boss and game explained on its own page, a keyboard for the chat, and pictures of a map.").Doing("Press to open it");
            To("Stick drift", () => Drift = !Drift).Face(P.I_HAND).Turned(Drift).Tells("On: the joysticks do nothing in this menu. Point and pull the trigger. Hold it on an arrow of the bar to scroll, and Y goes to the next page.\n\nOff: the joysticks move, turn pages and scroll.");
            Title("While you play");
            To("Size of the damage numbers", () => Cuts.NextSize()).Face(P.I_SIZES).Shows(Cuts.SizeName()).Tells("The number you see when you hit something, from very small to very big.").Doing(NextChoice);
            To("Tips while you play", () => Flip(Notice.Tutorial)).Face(P.I_BOOK).Turned(Notice.Tutorial.Value).Tells("Cards in front of you that say what to do: in a boss fight, with the flares and with the weapons.\n\nOff: they are only on the pages of the tutorial.");
            To("Levels, awards and results", () => Flip(Progress.Messages)).Face(P.I_BELL).Turned(Progress.Messages.Value).Tells("A new level, an award, a boss that is beaten, who won.");
            To("Use my perks", () => Flip(Progress.UsePerks)).Face(P.I_FIST).Turned(Progress.UsePerks.Value).Under(Progress.UsePerks.Value && Link.Locked ? "On, but locked now" : null).Tells("Off: you play as if you had none, and your kills count for the world leaderboard too.");
            To("Graphics", () => Detail.Set((Detail.Level + 1) % Detail.Names.Length)).Face(P.I_SCREEN).Shows(Detail.Names[Detail.Level]).Tells(Detail.About[Detail.Level]).Doing(NextChoice);
            To("Also the game's own graphics", () => Flip(Detail.GameToo)).Face(P.I_SCREEN).Turned(Detail.GameToo.Value).Tells("Shadows, sharpness and distance of the whole game go along. Good = the game's own settings.");
            To("Loudness of this mod", () => { float v = Sfx.Volume.Value; Sfx.Volume.Value = v >= 0.95f ? 0f : Mathf.Floor(v * 5f + 1.01f) / 5f; }).Face(P.I_BELL).Shows(Mathf.RoundToInt(Sfx.Volume.Value * 100f) + "%").Tells("Bosses, paintball, flags and the shop.").Doing(NextChoice);
            To("Sharper while the menu is open", () => { Progress.Put("set_sharpmenu", Soft ? 1 : 0); Sharp(!Soft); }).Face(P.I_EYE).Turned(!Soft).Tells("The picture in the headset has a quarter more dots while you read.\n\n<color=#F0A650>The screen goes black for a moment each time the menu opens and closes, and on some PCs the game can crash.</color> Leave it off if that happens.");
            Title("Flares in your flare gun");
            Tiles(2, 74f);
            for (int i = 0; i < Flares.Titles.Length; i++) { int k = i; To(Flares.Titles[k], () => Flares.Tick(k, !Flares.Ticked(k))).Face(P.I_FIRE).Turned(Flares.Ticked(k)).Tells("Calls the " + Flares.Calls(k) + ".\n\nOff: B leaves it out when you go through the colours of your flare gun."); }
            Tiles(1);
            To("Die from flares", () => Flares.Kill = !Flares.Kill).Face(P.I_SKULL2).Turned(Flares.Kill).Tells("Hit by a flare: you are dead. Your own flare counts too: when you shoot at yourself, when it comes off the ground or a wall beside you, when it falls on you, and when it burns on the ground beside you.\n\nOnly for you. If all of you switch it on, you can fight with flares.");
            Title("The boomerang fires with");
            ButtonsOf(Boomerang.Use);
            Title("The mod");
            To("Updates and parts", () => ToPage(UpdatesAt)).Face(P.I_GET).Shows(Updater.Asks ? In(Green, "something new") : ModInfo.Version).Doing("Press to open the page");
            To("Look for new versions by itself", () => Updater.Set(!Updater.Wanted())).Face(P.I_AGAIN).Turned(Updater.Wanted()).Tells("It looks when you start the game and every quarter of an hour. Nothing is loaded before you say yes.");
            To("Reset everything", Progress.Reset).Face(P.I_TRASH).Painted(Red_).Asks("Press again to lose everything").Tells("Your level, coins, awards and everything you bought. It can't be undone.");
            About(P.I_SETTINGS, "Settings", "Leaderboard: " + FairPlay.Status() + "\n\nYour save is in BepInEx, config, DoggoLeveling. The Quest version uses the same.\n\n<color=#8C94A6>DoggoLeveling " + ModInfo.Version + ". Letters: Fira Sans and Grenze. Icons: Font Awesome.</color>");
        }

        // ---- Tutorial ----

        private static readonly string[,] lessons =
        {
            { "The menu", "Hold X to open it, hold X again to shut it. Or press both sticks in.\n\nPoint with a hand and pull the trigger. The groups are on the left, their pages at the top. To scroll, hold the trigger on an arrow of the bar, or use the right stick.\n\n<b>Does a joystick drift?</b> Switch on Stick drift in the settings: then the joysticks do nothing in the menu.\n\nPress on a boss, and everything about it is on the right side." },
            { "The flares", "Take your flare gun and press B: the colour changes. Then shoot.\n\n" + "- <color=#C08A55>Brown</color>: the Beast Titan\n- <color=#FFC83C>Golden</color>: the Attack Titan\n- <color=#3C96FF>Blue</color>: the Jaw Titan\n- <color=#FF5CA8>Pink</color>: the Colossal Titan\n- <color=#FF6A10>Orange</color>: Rod Reiss, Ymir or Eren: the host chooses\n- Green: sends them away\n\nOnly the host's flare calls a boss. You can leave a colour out: press on the boss, on the page Bosses." },
            { "Thunder spears", "Buy them in the shop.\n\n<b>Take one:</b> they hang at your hips, 3 on each side. Press the grip with a hand at them: that hand takes one, and it hangs under its handle. Your blades stay. The same again hangs it back. After a shot, reach to your hip for the next one.\n\n<b>Fire:</b> press the grip of that hand twice. The spear flies to the reticle of that hand and sticks.\n\n<b>Explode:</b> pull that hand back, also while the spear still flies. At the end of its cord (110 metres, more when you buy a longer cord) it explodes by itself. It only hurts near the nape. The crystal on a leg of the Attack Titan breaks with two spears, and the crystal on his nape with one when he is down.\n\n<b>Refill:</b> at a refill station, together with your gas and blades. When you die you have all six again." },
            { "The boomerang", "Buy it in the shop. The buttons for it are in the settings. It flies, cuts and comes back." },
            { "Levels and coins", "Every titan gives XP and coins, and so do bosses, games and challenges. Each new level gives coins too." },
            { "Perks", "You buy them in the shop with coins. While they are on, your kills count for your own total, but not for the world leaderboard. You can switch them off in the settings." },
            { "Playing with others", "Boomerang, spears and perks work while everyone in the server has DoggoLeveling. Bosses, games and chat need the mod too." },
            { "The clock on your handle", "In a boss fight it shows the time that is left. If you die it costs time." }
        };
        private static readonly int[] lessonPics = { P.I_MENU, P.I_FIRE, P.I_ROCKET, P.I_BOOMERANG, P.I_RANK, P.I_FIST, P.I_PEOPLE, P.I_CLOCK };
        private static void TutorialPage()
        {
            To("Tips while you play", () => Flip(Notice.Tutorial)).Face(P.I_BELL).Turned(Notice.Tutorial.Value).Tells("On: cards in front of you say what to do in a fight, with the flares and with the weapons.\n\nOff: nothing pops up, and you read it here.");
            Title("How it works");
            for (int i = 0; i < lessonPics.Length; i++) To(lessons[i, 0], null).Still().Face(lessonPics[i]).Tells(lessons[i, 1]);
            About(P.I_BOOK, "Tutorial", "Point at something to read about it.");
        }
        private static bool howHealth;
        private static void BossHowPage()
        {
            Tiles(5, 226f);
            for (int i = 0; i < Bosses; i++)
            {
                if (i < Frost.AttackTitan) { To(OwnMenu.BossName(i), null).Still().Face(P.BOSS_FROST + i).Shows(" ").Tells(Healths.Of(i) + "\n\n" + bossTexts[i]); continue; }
                To(OwnMenu.BossName(i), () => howHealth = !howHealth).Face(P.BOSS_FROST + i).Shows(howHealth ? "health" : "how to").Tells(howHealth ? Healths.Of(i) : bossTexts[i]).Doing(howHealth ? "Press for how to beat him" : "Press for the health of each stage");      // too much for one side
            }
            About(P.I_BOSS, "Beat the bosses", "Point at a boss to read how to beat it.\n\nIf the time runs out you still get up to half of the reward, by how much health it lost.");
        }
        private static void GameHowPage()
        {
            Tiles(2, 74f);
            foreach (var g in games) To(g.Name, null).Still().Face(g.Pic).Painted(kindTints[g.Kind]).Tells(GameTip(g));
            About(P.I_PLAY, "Play the games", "Point at a game to read how it goes.");
        }

        private static void UpdatesPage()
        {
            Title("What you have");
            for (int i = 0; i < Parts.Count; i++) { var t = Fact(Parts.Names[i], ""); int p = Updater.Percent(i); t.Value = p >= 0 ? p + "%" : Updater.Ready(i) ? In(Green, Updater.New(i) + " is ready") : Parts.Here(i) ? Parts.Version(i) : "not here"; if (p >= 0) t.Filled(p / 100f); }
            Words(Updater.Status());
            if (Updater.Asks)
            {
                Title("Something new is out");
                for (int i = 0; i < Parts.Count; i++) if (Updater.Offered(i)) { int k = i; To(Parts.Names[i] + " " + Updater.New(i), () => Updater.Tick(k, !Updater.Ticked(k))).Face(News.PartPic(i)).Turned(Updater.Ticked(i)).Under(Updater.Mb(i) + " MB").Doing("Press to take or leave it"); }
                To("Update now", Updater.Get).Face(P.I_GET).Loud().Doing("Press to load what is on");
                To("What is new", () => News.Show(true)).Face(P.I_BOOK).Doing("Press to read it");
                To("Not now", Updater.NotNow).Face(P.I_CLOSE);
            }
            else To("Look for something new", Updater.LookNow).Face(P.I_AGAIN).Doing("Press to look now");
            About(P.I_GET, "Updates", "The mod looks by itself, and a window opens when something new is out. It is loaded while you play, and you get it the next time you start the game.\n\nDoggo Maps are the better Titan Forest, Foxwood Camp, Utgard, Greywatch, the new and the old Shiganshina and Crystal Caverns. The rest of the mod works without them.");
        }

        // ---- Chat ----

        private static readonly string[] keyRows = { "1234567890", "QWERTYUIOP", "ASDFGHJKL'", "ZXCVBNM,.?" };
        private static void Type(char c)
        {
            string s = Chat.Draft;
            if (s.Length >= Chat.Longest) { Note("That is as long as it can be"); return; }
            bool first = s.Length == 0 || s.Length > 1 && s[s.Length - 1] == ' ' && (s[s.Length - 2] == '.' || s[s.Length - 2] == '?');
            Chat.Draft = s + (first ? c : char.ToLowerInvariant(c));      // a capital only at the start of a sentence
        }
        private static void ChatPage()
        {
            string draft = Chat.Draft;
            Chat.Last(5, (who, text, me) => Words($"<b><color={(me ? Green : Blue)}>{who}</color></b>  <color=#F2E8D0>{text}</color>"));
            var send = To((draft.Length > 52 ? draft.Substring(draft.Length - 50) : draft) + "_", () => Chat.Write(Chat.Draft)).Face(P.I_SEND).Shows("Send").Doing("Press to send it");
            if (draft.Length > 0) send.Loud();
            Tiles(10, 80f);
            foreach (string r in keyRows) foreach (char one in r) { char c = one; To(c.ToString(), () => Type(c)).AsKey().Doing("Press for this letter"); }
            Tiles(3, 80f);
            To("Space", () => Type(' ')).AsKey().Doing("Press for a space");
            To("Delete", () => { if (Chat.Draft.Length > 0) Chat.Draft = Chat.Draft.Substring(0, Chat.Draft.Length - 1); }).AsKey().Doing("Press to take the last letter away");
            To("Clear", () => Chat.Draft = "").AsKey().Doing("Press to take all of it away");
            Tiles(1);
            int n = Chat.Readers();
            About(P.I_CHAT, "Chat", (PhotonNetwork.InRoom ? "" : "You are in no server.\n\n") + n + (n == 1 ? " other player here can read this." : " other players here can read this.") + " Only players with DoggoLeveling can.\n\nNever tell anyone your real name, address, school or passwords. You can mute people on the page Quick messages.");
        }
        private static void QuickPage()
        {
            Tiles(2, 74f);
            foreach (string one in Chat.Quick) { string s = one; To(s, () => Chat.Write(s)).Face(P.I_MESSAGE).Doing("Press to say it"); }
            Tiles(1);
            Title("What you see");
            To("Chat", () => Flip(Chat.On)).Face(P.I_CHAT).Turned(Chat.On.Value);
            To("Small messages too", () => Flip(Notice.All)).Face(P.I_BELL).Turned(Notice.All.Value).Tells("Off: the ones that most people don't need are left out.");
            bool any = false;
            if (PhotonNetwork.InRoom)
                foreach (var one in PhotonNetwork.PlayerListOthers)
                {
                    var p = one;
                    if (!Chat.Reads(p)) continue;
                    if (!any) Title("Who you hear");
                    any = true;
                    bool muted = Chat.Muted(p);
                    To(Chat.Plain(Plugin.Clean(p.NickName), 20) + " ", () => Chat.Mute(p)).Face(muted ? P.I_MUTE : P.I_ME).Turned(!muted).Doing(muted ? "Press to hear them again" : "Press to mute them");
                }
            About(P.I_MESSAGE, "Quick messages", "Say something without typing it.\n\nNever tell anyone your real name, address, school or passwords. Mute whoever annoys you.");
        }
    }
}
