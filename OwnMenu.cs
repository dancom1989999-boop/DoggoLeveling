// The DoggoLeveling menu: its own tab in AoQ Mod Manager. Seven tabs: Home (level, challenges, quests), Games (every game, in groups),
// Bosses, Shop (everything to buy), Pets, Awards and Settings. Everything else opens from one of those.
// Level and coins are always in the title bar. Doggo Menu, if installed, only gets a row that opens it.
using System;
using System.Collections.Generic;
using System.Linq;
using AoQMM;
using AoQShared;
using UnityEngine;

namespace DoggoLeveling
{
    internal static class OwnMenu
    {
        private const string Gold = "#FFC83D", Green = "#7CE38B", Grey = "#9AA4B2", Orange = "#FF9F45";
        private static readonly string[] Titles = { "Recruit", "Cadet", "Scout", "Veteran", "Elite", "Captain", "Legend" };
        private static readonly int[] TitleFrom = { 1, 5, 10, 20, 35, 50, 75 };

        private static string Paint(string text, string colour) => $"<color={colour}>{text}</color>";

        internal static string Title()
        {
            string t = Titles[0];
            for (int i = 0; i < Titles.Length; i++) if (Progress.Level >= TitleFrom[i]) t = Titles[i];
            return t;
        }

        // XP needed to be at a level: 50 * (level - 1) squared.
        private static int From(int level) => 50 * (level - 1) * (level - 1);
        private static float XpPart() { int l = Progress.Level; return Mathf.Clamp01((Progress.Get("xp") - From(l)) / (float)(From(l + 1) - From(l))); }
        private static string XpText() { int l = Progress.Level; return $"{Progress.Get("xp") - From(l):N0} / {From(l + 1) - From(l):N0} XP"; }
        private static string Coins() => Paint($"{Progress.Get("coins"):N0}", Gold);

        internal static void Build()
        {
            var menu = ModMenu.Menu(ModInfo.Guid, ModInfo.Name).Description("Level up by killing titans.").HideAutoConfig()
                .Status(() => $"Level {Progress.Level}   {Progress.Get("coins"):N0} coins");       // always in view at the top
            // The tabs, always in view. Everything else is one step below one of them.
            Home(menu, menu.Page("home", "Home"));
            GamesPage(Of(Parts.Games, menu.Page("games", "Play")));
            BossesPage(menu, menu.Page("bosses", "Bosses"));
            LevelsPage(menu.Page("levels", "Maps"));
            Shop(menu, menu.Page("shop", "Shop"));
            MePage(menu.Page("me", "Me"));
            ChatPage(menu.Page("chat", "Chat"));
            Settings(menu.Page("settings", "Settings"));

            UpdatesPage(menu.Page(Updater.Page, "Updates"));
            JoinPage(menu.Page("join", "Join a game"));
            BetterBossesPage(menu.Page("betterbosses", "Better bosses and titans"));
            ForestPage(menu.Page("forest", "Titan Forest"));
            TrainingPage(menu.Page("training", "Training"));
            UtgardPage(menu.Page("utgard", "Utgard"));
            TownPage(menu.Page("town", "Shiganshina"));
            CavernPage(menu.Page("cavern", "Crystal Caverns"));
            PetsPage(menu.Page("pets", "Pets"));
            Awards(menu, menu.Page("awards", "Awards"));
            RacesPage(Of(Parts.Games, menu.Page("races", "Races")));
            GymPage(menu.Page("gym", "Gym"));
            PaintPage(Of(Parts.Games, menu.Page("paint", "Paintball")));
            FlagPage(Of(Parts.Games, menu.Page("flags", "Capture the flag")));
            BossPage(Hp(menu.Page("frost", "Frost Titan"), 0), 0);
            BossPage(Of(Parts.Dungeon, Hp(menu.Page("mountain", "Mountain Titan"), 1)), 1);
            BeastPage(Of(Parts.Dungeon, Hp(menu.Page("monkey", "Monkey King"), 2)), Beasts.Monkey);
            BeastPage(Of(Parts.Dungeon, Hp(menu.Page("roc", "Storm Roc"), 3)), Beasts.Roc);
            BeastPage(Of(Parts.Dungeon, Hp(menu.Page("wyrm", "Sand Wyrm"), 4)), Beasts.Wyrm);
            BeastPage(Of(Parts.Dungeon, Hp(menu.Page("widow", "Widow Queen"), 5)), Beasts.Widow);
            BeastPage(Of(Parts.Dungeon, Hp(menu.Page("kraken", "Kraken"), 6)), Beasts.Kraken);
            BeastPage(Of(Parts.Dungeon, Hp(menu.Page("ember", "Ember Dragon"), 7)), Beasts.Dragon);
            BeastPage(Of(Parts.Dungeon, Hp(menu.Page("golem", "Stone Golem"), 8)), Beasts.Golem);
            BeastPage(Of(Parts.Dungeon, Hp(menu.Page("samurai", "Ghost Samurai"), 9)), Beasts.Samurai);
            BeastPage(Of(Parts.Dungeon, Hp(menu.Page("ripper", "Wall Ripper"), 10)), Beasts.Ripper);
            BeastPage(Of(Parts.Dungeon, Hp(menu.Page("jack", "Giant Lumberjack"), 11)), Beasts.Jack);
            RuskPage(Of(Parts.Dungeon, Hp(menu.Page("rusk", "Captain Rusk"), 12)));
            ApePage(Of(Parts.Bosses, Hp(menu.Page("ape", "Beast Titan"), 13)));
            ErenPage(Of(Parts.Bosses, Hp(menu.Page("eren", "Attack Titan"), 14)));
            JawPage(Of(Parts.Bosses, Hp(menu.Page("jaw", "Jaw Titan"), 15)));
            ColossalPage(Of(Parts.Bosses, Hp(menu.Page("colossal", "Colossal Titan"), 16)));
            GiantPage(Of(Parts.Bosses, Hp(menu.Page("rod", Rod.Name), 17)), Frost.RodTitan, "orange", "#FF6A10", Rod.Credit);
            GiantPage(Of(Parts.Bosses, Hp(menu.Page("ymir", Ymir.Name), 18)), Frost.YmirTitan, "orange", "#FF6A10", Ymir.Credit);
            GiantPage(Of(Parts.Bosses, Hp(menu.Page("founder", Founder.Name), 19)), Frost.FounderTitan, "orange", "#FF6A10", Founder.Credit);
            QuestPage(menu.Page("quests", "Quests, skills, prestige"));
            StylePage(menu, menu.Page("style", "Hats, trails, titles"));
            ClanPage(menu.Page("clan", "Clan and friends"));
            DungeonPage(Of(Parts.Dungeon, menu.Page("dungeon", "Dungeon")));
            ArmsPage(Of(Parts.Dungeon, menu.Page("arms", "Dungeon gear")));
            ColosseumPage(Of(Parts.Games, menu.Page("colosseum", "Colosseum")));
            PvpPage(Of(Parts.Games, menu.Page("pvp", "Battle royale, gun game, prop hunt")));
            PartyPage(Of(Parts.Games, menu.Page("party", "Tag, blade fights and more")));
            TitanPage(Of(Parts.Games, menu.Page("titans", "Titan games")));
            GameSetPage(menu.Page("gameset", "Game settings"));
            GunsPage(Of(Parts.Games, menu.Page("guns", "Paint guns")));
            ZombiePage(Of(Parts.Dungeon, menu.Page("zombies", "Zombies")));
            CastlePage(Of(Parts.Dungeon, menu.Page("castle", "Protect the castle")));
            HallPage(Of(Parts.Games, menu.Page("hall", "Sports hall")));
            ParkourPage(menu.Page("parkour", "Parkour"));
            LobbyPage(menu.Page("lobby", "Lobby and shooting range"));
            FortPage(menu.Page("fort", "Paintball fort"));

            MenuBridge.Page(ModInfo.Name, ModInfo.Name)
                .Label(() => $"Level {Progress.Level} {Title()}   Coins {Progress.Get("coins"):N0}")
                .Button("Open DoggoLeveling", () => { if (!QuestMenu.Wanted || !QuestMenu.Open()) ModMenu.Open(ModInfo.Guid); });
        }

        /// <summary>What this page is about is in a part that may not be here: then it says so, and how to get it.</summary>
        /// <summary>At the top of the page of a boss: what each stage of the fight takes.</summary>
        private static PageBuilder Hp(PageBuilder p, int boss) => p.Text(() => Healths.Of(boss)).Id("Health" + boss);
        private static PageBuilder Of(int part, PageBuilder p)
        {
            Func<bool> gone = () => !Parts.Here(part);
            p.Text(() => Paint("Not here", Gold) + "   " + Parts.Missing(part)).Id("No" + Parts.Files[part]).When(gone).SubPage("Get " + Parts.Names[part], Updater.Page).Id("Get" + Parts.Files[part]).When(gone);
            return p;
        }
        private static void Banner(PageBuilder p, string name)
        {
            var t = Pics.Get("b_" + name);
            if (t != null) p.HeaderImage(ImageRef.Texture(t), 44f);
        }

        private static string Warning(string text) => "<size=85%>" + Paint("Careful: " + text, Orange) + "</size>";
        private static string Small(string text) => "<size=85%>" + Paint(text, Grey) + "</size>";

        // ---- home: your level, today's challenges, what is next ----

        private static void Home(MenuBuilder menu, PageBuilder p)
        {
            Banner(p, "home");
            p.Trigger("Open the Quest menu", () => QuestMenu.Open(), "Open").Id("ToQuestMenu").When(() => QuestMenu.Wanted);
            p.Text(() => Paint(Admin.AskText(), Gold)).Id("AdminAsk").When(() => Admin.Asking)
                .Trigger("Let them be your admin", () => Admin.Allow(), "Allow").When(() => Admin.Asking)
                .Trigger("Don't let them", () => Admin.Deny(), "No").When(() => Admin.Asking)
                .Text(Admin.ActiveText).Id("AdminActive").When(() => Admin.Active)
                .Trigger("Stop them", () => Admin.Stop(), "Stop").When(() => Admin.CanStop);
            p.Text(() => $"<size=150%><b>{Paint("LEVEL " + Progress.Level, Gold)}</b></size>   {Title()}").Id("LevelText")
                .Progress("Next level", XpPart, XpText)
                .Status("Coins", Coins).Pic("i_coins")
                .Text(NextAward).Id("NextAward");
            p.Header("Quick start");
            QuickGame(p, "Home");
            QuickBoss(p, "Home");
            p.Header("Titans")
                .Toggle("Titans come", Titans.Come).Tip("Off = the game makes no new ones. Those that are there stay until they are killed. Titan games still make theirs.")
                .Toggle("Super Abnormals", Titans.Mad).Tip("Off = new titans are never the mad ones.")
                .Toggle("Smiling Titan", Smile.On).Tip("Very rarely one of the titans is her: she walks slowly, smiles, and grabs suddenly. Off = she never comes. Model by Prime Slayer3D, CC BY 4.0, changed.")
                .Text(() => Photon.Pun.PhotonNetwork.InRoom && !Photon.Pun.PhotonNetwork.IsMasterClient ? $"The host decides here. Titans: {(Titans.ComeNow ? "on" : "off")}. Super Abnormals: {(Titans.MadNow ? "on" : "off")}." : "For the servers you host, and when you play alone.").Id("TitansWho");

            p.Header("Challenges")
                .Text(() => Small($"Harder ones pay more, and all three together {Worth.Sweep} on top. New ones in {Progress.TimeLeft()}.")).Id("ChallengeInfo");
            for (int i = 0; i < 3; i++)
            {
                int k = i;
                p.Text(() => $"<b>{k + 1}.</b> {Progress.TaskText(k)}  {Paint(Progress.TaskPart(k) >= 1f ? "done" : $"+{Progress.TaskPay(k):N0}", Progress.TaskPart(k) >= 1f ? Green : Gold)}").Id("ChallengeText" + k)
                    .Progress("Done", () => Progress.TaskPart(k), () => Progress.TaskCount(k)).Id("Challenge" + k);
            }
            p.Trigger("Swap all three now", () => Progress.Refresh(), "Swap").Confirm("Swap all three for new ones? Progress on unfinished ones is lost.")
                    .EnabledWhen(() => Progress.Get("coins") >= Progress.RefreshCost, "Not enough coins yet")
                .Text(() => Small($"Swapping costs {Progress.RefreshCost} coins.")).Id("SwapPrice");

            menu.Page("stats", "My stats")
                .Header("Titans killed")
                .Status("All titans", () => Progress.Get("kills").ToString("N0"))
                .Status("Crawlers", () => Progress.Get("crawlers").ToString("N0"))
                .Status("Abnormals", () => Progress.Get("abnormals").ToString("N0"))
                .Status("Bosses", () => Progress.Get("bosses").ToString("N0"))
                .Header("Personal bests")
                .Status("Biggest combo", () => "x" + Progress.Get("best_combo"))
                .Status("Hardest hit", () => Progress.Get("best_force").ToString("N0"))
                .Status("Kills in one life", () => Progress.Get("best_life").ToString("N0"))
                .Status("Kills in one day", () => Progress.Get("best_day").ToString("N0"))
                .Header("Everything else")
                .Status("Challenges finished", () => Progress.Get("challenges").ToString("N0"))
                .Status("Frost Titans beaten", () => Progress.Get("frost").ToString("N0"))
                .Status("Mountain Titans beaten", () => Progress.Get("mountain").ToString("N0"))
                .Status("Team games won", () => Progress.Get("wins").ToString("N0"))
                .Status("Awards", () => $"{Progress.AwardsGot} / {Progress.awards.Count}")
                .Status("Coins earned", () => Progress.Get("earned").ToString("N0"))
                .Status("Coins spent", () => Progress.Get("spent").ToString("N0"));
            menu.Page("help", "How it works")
                .Text("<b>1. Kill titans.</b> Every kill gives XP and coins.")
                .Text("<b>2. Finish challenges.</b> You get three new ones every 12 hours.")
                .Text("<b>3. Unlock awards.</b> Each one pays coins once.")
                .Text("<b>4. Spend your coins.</b> Perks make you stronger. Weapons, blades, capes, pets and handles are in the Shop.")
                .Separator()
                .Text("Bought the wrong perk? <b>Shop, Take perks off</b> gives you its coins back.")
                .Text("Want another button for a weapon? Pick it in <b>Settings</b>.")
                .Text("Kills count for the leaderboard only while your perks are switched off. Kills with the boomerang or thunder spears never do.")
                .Header("Where things are")
                .Text("<b>Home:</b> your level, the quick start for a game or a boss, and your challenges.")
                .Text("<b>Play:</b> every game, in groups. Open a game to start it, to read how it works and to open its map.")
                .Text("<b>Bosses:</b> the ten big bosses, the hard version, two at once, the boss rush and your trophies.")
                .Text("<b>Shop:</b> everything that costs coins: weapons, perks, blades, capes, handles, hats, paint guns and dungeon gear.")
                .Text("<b>Maps:</b> the better maps.  <b>Me:</b> quests, skills, awards, stats, clan and everything you own.  <b>Chat:</b> write to the others.");
            var help = menu.Page("help", "How it works");
            help.Header("How you earn coins")
                .Text(Small("Coins and XP always come together, the same number of both. A minute of play is worth about 150, whatever you do, and harder things pay more."))
                .Text($"<b>Kills:</b> {Paint(Worth.Titan.ToString(), Gold)} for a titan, {Worth.Crawler} for a crawler, {Worth.Abnormal} for an abnormal. {Worth.Hard} more for a hard cut, and 1 more for each kill in a row, up to {Worth.Row}.")
                .Text($"<b>Bosses:</b> {Paint(N(Worth.GameBoss), Gold)} for one of the game, {Paint(N(Worth.Boss), Gold)} for a big one, {Paint(N(Worth.BigBoss), Gold)} for the Wall Ripper, the Giant Lumberjack, Captain Rusk, the Beast Titan, the Attack Titan, the Jaw Titan, the Colossal Titan, the Rod Reiss Titan and the two Founding Titans. Twice as much on hard, half in the boss rush and with two at once. If a big one gets away, up to half for what you did to it.")
                .Text($"<b>Games:</b> {Paint(Worth.Minute.ToString(), Gold)} a minute for everyone who plays, twice as much for who wins, for up to {Worth.LongestGame} minutes.")
                .Text($"<b>Dungeon:</b> {Paint(Worth.Room(1).ToString(), Gold)} to {Paint(Worth.Room(30).ToString(), Gold)} a room, twice that with a mini boss, {N(Worth.Dragon)} for the dragon, and what is in the chests. <b>Waves:</b> {Paint(Worth.Wave(1).ToString(), Gold)} to {Paint(Worth.Wave(20).ToString(), Gold)}, {N(Worth.Castle)} for the castle. A quarter less on easy, half more on nightmare.")
                .Text($"<b>Challenges:</b> {Paint("250 to 650", Gold)}, by how hard they are.  <b>Quests:</b> {Paint(N(Worth.Quest), Gold)} a day, {Paint(N(Worth.Weekly), Gold)} for the one of the week.  <b>Awards:</b> 100 to 20,000, once.")
                .Text($"<b>A new level:</b> ten times its number in coins, and every fifth level fifty times: {N(Worth.Level(20))} for level 20.")
                .Header("What things cost")
                .Text(Small($"A perk: {N(Worth.PerkCost(1))}, {N(Worth.PerkCost(2))}, {N(Worth.PerkCost(3))}, {N(Worth.PerkCost(4))} and {N(Worth.PerkCost(5))} for its five levels, from your level 1, {Worth.PerkNeeds(2)}, {Worth.PerkNeeds(3)}, {Worth.PerkNeeds(4)} and {Worth.PerkNeeds(5)}. Handles and grips 500 to 1,500, blades 750 to 6,000, capes 500 to 4,000, cloak shapes 500 to 6,000, hats, trails and kill effects 1,000 to 10,000, pets 1,500 to 15,000, paint guns 1,500 to 6,000, dungeon weapons and upgrades 2,500 to 6,000, the boomerang {N(Worth.Boomerang)}, thunder spears {N(Worth.Spears)}."));

        }

        private static string N(int v) => v.ToString("N0");
        /// <summary>What a big boss pays, for the page about it.</summary>
        private static string BossPay(int boss, string also) => $"Every player in the server who has DoggoLeveling gets {Paint(N(Worth.BossOf(boss)) + " coins", Gold)} and {Paint(N(Worth.BossOf(boss)) + " XP", Green)}{also}. Twice as much on hard. If the time runs out, you still get up to half, by how much health it lost.";

        private static void MePage(PageBuilder p)
        {
            Banner(p, "awards");
            p.Text(() => $"<b>{Paint("Level " + Progress.Level, Gold)}</b>   {Title()}").Id("MeLevel")
                .SubPage("Quests, skills and prestige", "quests").Pic("i_tasks").Id("MeQuests")
                .SubPage("Awards", "awards").Pic("i_aw0").Id("MeAwards")
                .SubPage("My pet", "pets").Pic("pet_" + Pets.All[0].Id).Id("MePets")
                .SubPage("My handles and grips", "looksmine").Pic("i_owned").Id("MeOwned")
                .SubPage("My hats, trails, kill effects and title", "style").Pic("i_custom").Id("MeStyle")
                .SubPage("Clan and giving coins", "clan").Pic("i_coins").Id("MeClan")
                .SubPage("My stats", "stats").Pic("i_stats").Id("MeStats")
                .SubPage("Boss trophies and best times", "trophies").Pic("i_frost").Id("MeTrophies")
                .SubPage("How it works, and what pays coins", "help").Pic("i_help").Id("MeHelp")
                .Header("Does it count?")
                .Status("Leaderboard", () => Paint(FairPlay.Status(), FairPlay.Counts ? Green : Grey)).Tip("Every titan kill counts for your own total. Kills with perks, the boomerang or thunder spears are only kept off the world leaderboard.")
                .Status("Perks, boomerang", () => Link.Locked ? Paint("Locked: " + Link.LockedBy + " has no mod", Orange) : Paint("Unlocked", Green)).Id("LockState").Tip("They only work when everyone in the server has DoggoLeveling. Thunder spears always work.");
        }

        /// <summary>Pick a game and start it, without looking for its page. It remembers the last one.</summary>
        private static void QuickGame(PageBuilder p, string tag)
        {
            const EntryFlags host = EntryFlags.MasterOnly | EntryFlags.InRoomOnly;
            Func<int> pick = () => Mathf.Clamp(Progress.Get("set_lastgame"), 0, Games.Names.Length - 1);
            p.Text(Games.Status).Id("QuickStatus" + tag).When(() => Games.Running)
                .Trigger("Stop the game", () => Games.Stop("Game stopped"), "Stop").Flags(host).Id("QuickStop" + tag).When(() => Games.Running)
                .Trigger("Go to the place that is open", () => Gym.Enter(), "Go in").Id("QuickGo" + tag).When(() => Gym.Here && !Gym.Inside)
                .Trigger("Go back to the map", () => Gym.Leave(), "Go back").Id("QuickBack" + tag).When(() => Gym.Here && Gym.Inside)
                .Choice("Game", Games.Names, pick, i => Progress.Put("set_lastgame", i)).Inputs(ChoiceInput.Cycle | ChoiceInput.Dropdown).Id("QuickPick" + tag).When(() => !Games.Running)
                .Trigger("Start this game", () => { Games.Pick = pick(); Games.Start(); }, "Start").Flags(host).Id("QuickStart" + tag).When(() => !Games.Running);
        }

        private static void QuickBoss(PageBuilder p, string tag)
        {
            const EntryFlags host = EntryFlags.MasterOnly | EntryFlags.InRoomOnly;
            Func<int> pick = () => Mathf.Clamp(Progress.Get("set_lastboss"), 0, Frost.Names.Length - 1);
            p.Text(Frost.Status).Id("QuickBossStatus" + tag).When(() => Frost.Here)
                .Trigger("Go to the boss", () => { if (Gym.Inside) Gym.Leave(); Frost.GoThere(); }, "Go").Id("QuickBossGo" + tag).When(() => Frost.Here)
                .Trigger("Send the boss away", () => Frost.Dismiss(), "Send away").Flags(host).Id("QuickBossAway" + tag).When(() => Frost.Here && !Frost.Rushing)
                .Choice("Boss", Frost.Names, pick, i => Progress.Put("set_lastboss", i)).Inputs(ChoiceInput.Cycle | ChoiceInput.Dropdown).Id("QuickBossPick" + tag).When(() => !Frost.Alone)
                .Trigger("Summon this boss", () => Frost.Summon(pick()), "Summon").Flags(host).Id("QuickBossCall" + tag).When(() => !Frost.Taken(pick()));
        }

        private static Award next;
        private static float nextLook;

        /// <summary>The award you are closest to.</summary>
        private static string NextAward()
        {
            if (Time.unscaledTime > nextLook)
            {
                nextLook = Time.unscaledTime + 2f;
                next = null;
                float best = -1f;
                foreach (var a in Progress.awards)
                {
                    float part = a.Got ? -1f : Mathf.Min(1f, a.Value() / (float)a.Goal);
                    if (part >= 0f && part > best) { best = part; next = a; }
                }
            }
            return next == null ? Paint("Every award unlocked!", Gold) : $"Next award: <b>{next.Name}</b>  {Small(next.How)}  {Mathf.Min(next.Value(), next.Goal):N0} / {next.Goal:N0}  {Paint($"+{next.Coins:N0}", Gold)}";
        }

        // ---- shop ----

        private static void Shop(MenuBuilder menu, PageBuilder p)
        {
            Banner(p, "shop");
            p.Text(() => Warning(Link.LockText + ".")).Id("LockedShop").When(() => Link.Locked);
            p.Status("Coins", Coins).Pic("i_coins").Id("ShopCoins")
                .SubPage("Weapons: boomerang and thunder spears", "weapons").Pic("i_boomerang").Id("ToWeapons")
                .SubPage("Perks", "perks").Pic("i_perks0").Id("ToPerks")
                .SubPage($"Blades  {Small(Wear.Blades.Length + ", each with its own shape")}", "blades").Pic("b_ice").Id("To_blades")
                .SubPage($"Cloak shapes  {Small(Cloaks.All.Length + ": wings, a hood, a high collar")}", "cloaks").Pic("c_royal").Id("To_cloaks")
                .SubPage($"Cloak designs  {Small(Array.FindAll(Wear.Capes, c => c.Price > 0 || Wear.Have(c)).Length.ToString())}", "capes").Pic("c_fire").Id("To_capes")
                .SubPage("Pets", "pets").Pic("pet_" + Pets.All[0].Id).Id("ShopPets")
                .SubPage("Handles and grips", "handles").Pic("i_picture").Id("ShopHandles")
                .SubPage("Hats, trails, kill effects and titles", "style").Pic("i_custom").Id("ShopStyle")
                .SubPage("Paint guns", "guns").Pic("i_paint").Id("ShopGuns")
                .SubPage("Dungeon weapons, spells and gear", "arms").Pic("i_blade").Id("ShopArms");
            WearPage(menu.Page("blades", "Blades"), Wear.Blades);
            WearPage(menu.Page("capes", "Cloak designs"), Wear.Capes);
            CloakPage(menu.Page("cloaks", "Cloak shapes"));

            p = menu.Page("weapons", "Weapons");
            ForSale(p, "Boomerang", "i_boomerang", "Throw a blade that cuts napes on the way out and back.", Boomerang.Cost, Boomerang.Use, () => Boomerang.Owned, Boomerang.Buy);
            ForSale(p, "Thunder Spears", "i_spear", "They hang at your hips, 3 on each side: press the grip with a hand at them, and that hand takes one. Press the grip of that hand twice: the spear flies to your reticle and sticks. Pull that hand back: it explodes, and hurts only near the nape. Reach to your hip for the next one, and refill them at a refill station.",
                Spears.Cost, null, () => Spears.Owned, Spears.Buy);
            p.Trigger("Longer cord", Spears.BuyRange, $"{Spears.RangeCost:N0} coins").Pic("i_spear").Id("SpearRange").When(() => Spears.Owned && Spears.RangeLevel < Spears.RangeLevels).EnabledWhen(() => Progress.Get("coins") >= Spears.RangeCost, "Not enough coins yet")
                .Text(() => Small($"A thunder spear explodes at the end of its cord: {Spears.Range} metres now. Level {Spears.RangeLevel} of {Spears.RangeLevels}, each makes it 10 metres longer.")).Id("SpearRangeText").When(() => Spears.Owned);

            p = menu.Page("perks", "Perks");
            p.Status("Coins", Coins).Pic("i_coins").Id("PerkCoins")
                .Toggle("Perks switched on", Progress.UsePerks).Tip("Off = you keep your perks, but they do nothing.")
                .Text(Warning("While perks are on, your kills count for your own total, but not for the world leaderboard. Switch them off to make them count.")).Id("PerkBoard");
            for (int i = 0; i < Perks.Groups.Length; i++)
            {
                string group = Perks.Groups[i], id = "perks" + i;
                var mine = Array.FindAll(Perks.All, x => x.Group == group);
                p.SubPage(group, id).Pic("i_perks" + i);
                var q = menu.Page(id, group);
                q.Progress("Levels bought", () => Bought(mine) / (float)(mine.Length * Progress.MaxPerk), () => $"{Bought(mine)} / {mine.Length * Progress.MaxPerk}").Id("Bought" + i);
                if (mine[0].NeedsBoomerang) q.Text(Paint("You need the Boomerang first.", Gold)).When(() => !Boomerang.Owned);
                q.Text(Warning("With perks on, kills don't count for the world leaderboard, only for your own total.")).Id("Warn" + i);
                foreach (var perk in mine) PerkRows(q, perk);
            }
            p.SubPage("Take perks off", "perksoff").Pic("i_remove");
            var off = menu.Page("perksoff", "Take perks off");
            off.Text("You get back the coins that each level cost.")
                .Text("You have no perks.").When(() => Progress.PerkLevels == 0);
            foreach (var perk in Perks.All)
            {
                string id = perk.Id, name = perk.Name;
                for (int l = 1; l <= Progress.MaxPerk; l++)
                {
                    int have = l;
                    off.Trigger($"{name}  {Small($"level {have}")}", () => Progress.Remove(id), "Take 1 off").Pic("i_" + id).Id($"Off_{id}_{have}").When(() => Progress.Owned(id) == have);
                }
            }
            off.Header("All perks")
                .Trigger("Take all perks off", () => Progress.RemoveAll(), "Remove all").Confirm("Remove every perk? You get all their coins back.");

            p = menu.Page("handles", "Handles and grips");
            p.Text(Small("500 to 1,500 coins. Wear one handle and one grip at a time."));
            LookPage(menu, p, "looksmine", "Everything I own", "i_owned", "What you bought, and what you unlocked in the game.", Skins.All, true);
            var custom = new List<Skin>(Array.FindAll(Skins.All, s => s.Painted));
            custom.AddRange(Array.FindAll(Skins.All, s => s.Custom && !s.Grip && !s.Painted));
            const int onePage = 20;
            for (int i = 0; i * onePage < custom.Count; i++)
                LookPage(menu, p, "looks" + i, "Custom handles " + (i + 1), i == 0 ? "i_picture" : "i_custom", "Players with DoggoLeveling see these. Others see a plain handle in that colour.",
                    custom.GetRange(i * onePage, Mathf.Min(onePage, custom.Count - i * onePage)).ToArray(), false);
            LookPage(menu, p, "looksgrips", "Custom grips", "i_grips", "Players with DoggoLeveling see these. Others see your normal grip.", Array.FindAll(Skins.All, s => s.Custom && s.Grip), false);
            LookPage(menu, p, "looksnamed", "Named handles", "i_named", "Everyone sees these. They cover your grip too.", Array.FindAll(Skins.All, s => s.Named > 0), false);
            LookPage(menu, p, "looksgame", "From the game", "i_game", "Everyone sees these.", Array.FindAll(Skins.All, s => !s.Custom && s.Named == 0), false);
        }

        private static void ForSale(PageBuilder p, string name, string pic, string text, int cost, Buttons button, Func<bool> owned, Action buy)
        {
            p.Trigger(name, buy, $"{cost:N0} coins").Pic(pic).Id("Buy_" + name).Confirm($"Buy the {name}? Kills with it never count for the leaderboard.").When(() => !owned()).EnabledWhen(() => Progress.Get("coins") >= cost, "Not enough coins yet")
                .Status(name, () => Paint("Yours", Green)).Pic(pic).Id("Have_" + name).When(owned)
                .Text(() => Small(owned() && button != null ? "Fires with " + button + ". Change that in Settings." : text)).Id("About_" + name)
                .Text(Warning("Kills with it count for your own total, but not for the world leaderboard.")).Id("Warn_" + name);
        }

        /// <summary>One row to buy the next level, and what it does under it.</summary>
        private static void PerkRows(PageBuilder p, PerkInfo perk)
        {
            string id = perk.Id;
            for (int l = 0; l < Progress.MaxPerk; l++)
            {
                int have = l, cost = Worth.PerkCost(l + 1), need = Worth.PerkNeeds(l + 1);
                string wants = (perk.NeedsBoomerang ? "You need the Boomerang, " : "You need ") + (need > 1 ? $"level {need} and " : "") + $"{cost:N0} coins";
                p.Trigger($"{perk.Name}  {Small($"level {have} of {Progress.MaxPerk}")}", () => Progress.Buy(id), $"{cost:N0} coins").Pic("i_" + id).Id($"Buy_{id}_{have}")
                    .When(() => Progress.Owned(id) == have)
                    .EnabledWhen(() => Progress.Get("coins") >= cost && Progress.Level >= need && (!perk.NeedsBoomerang || Boomerang.Owned), wants);
            }
            p.Status(perk.Name, () => Paint("Maxed out", Green)).Pic("i_" + id).Id("Max_" + id).When(() => Progress.Owned(id) >= Progress.MaxPerk)
                .Text(Small(perk.Text)).Id("About_" + id);
        }

        private static int Bought(PerkInfo[] perks) { int n = 0; foreach (var x in perks) n += Progress.Owned(x.Id); return n; }

        private static void LookPage(MenuBuilder menu, PageBuilder hub, string id, string title, string pic, string text, Skin[] list, bool ownedOnly)
        {
            hub.SubPage(ownedOnly ? title : $"{title}  {Small(list.Length.ToString())}", id).Pic(pic).Id("To_" + id);
            var p = menu.Page(id, title);
            p.Text(Small(text));
            if (ownedOnly || list.Length > 0 && list[0].Custom && !list[0].Grip)
                p.Int("Pattern repeats", Skins.Repeat, 1, 30).Tip("For custom handles and grips. More = smaller patterns.");
            foreach (var skin in list)
            {
                var s = skin;
                if (!ownedOnly && !s.Reward)
                    Row(p.Trigger(s.Name, () => Skins.Buy(s), $"{Skins.Cost(s):N0} coins"), s, "Buy_").When(() => !Skins.Have(s)).EnabledWhen(() => Progress.Get("coins") >= Skins.Cost(s), "Not enough coins yet");
                Row(p.Trigger(s.Name, () => Skins.Wear(s), "Wear"), s, "Wear_").When(() => Skins.Have(s) && !Skins.Wears(s));
                Row(p.Trigger(s.Name + "  " + Paint("on", Green), () => Skins.TakeOff(s), "Take off"), s, "Off_").When(() => Skins.Wears(s));
            }
        }

        private static void CloakPage(PageBuilder p)
        {
            p.Text("<b>1.</b> Pick the shape here.  <b>2.</b> Then pick what is on it.")
                .Text(() => "Shape: " + Paint(Cloaks.WornName, Gold) + "     Design: " + Paint(Wear.Worn(true)?.Name ?? "the game's own", Gold)).Id("CloakNow")
                .SubPage("Next: pick a design", "capes").Pic("c_fire").Id("CloakNext")
                .Trigger("The game's own shape", () => Cloaks.Use(null), "Use").Id("CloakNone").When(() => Cloaks.Worn > 0);
            for (int i = 0; i < Cloaks.All.Length; i++)
            {
                int n = i + 1;
                var k = Cloaks.All[i];
                p.Trigger("<b>" + k.Name + "</b>", () => Cloaks.Buy(k), $"{k.Price:N0} coins").Id("BuyCloak_" + k.Id).When(() => !Cloaks.Have(k)).EnabledWhen(() => Progress.Get("coins") >= k.Price, "Not enough coins yet")
                    .Trigger("<b>" + k.Name + "</b>", () => Cloaks.Use(k), "Use").Id("UseCloak_" + k.Id).When(() => Cloaks.Have(k) && Cloaks.Worn != n)
                    .Trigger("<b>" + k.Name + "</b>  " + Paint("on", Green), () => Cloaks.Use(null), "Take off").Id("OffCloak_" + k.Id).When(() => Cloaks.Worn == n)
                    .Text(Small(k.Text)).Id("AboutCloak_" + k.Id);
            }
            p.Text(Small("Every design fits on every shape, also the game's own capes. Your cloak is on your back, so others with this mod see it, not you."));
        }

        private static void WearPage(PageBuilder p, Look[] list)
        {
            bool cape = list.Length > 0 && list[0].Cape;
            if (cape) p.Text(() => "Shape: " + Paint(Cloaks.WornName, Gold) + "     Design: " + Paint(Wear.Worn(true)?.Name ?? "the game's own", Gold)).Id("CapeNow").SubPage("Pick a shape: long, wings, a hood..", "cloaks").Pic("c_royal").Id("CapeShape");
            p.Text(Small(cape ? "Your cape is on your back, so others see it, not you. Some capes can't be bought: they are a reward from the maker of the mod." : "Every blade has its own shape, with flames, mist, sparks and more. They are as long as your normal ones and cut the same."));
            if (!cape && Wear.Effects != null) p.Toggle("Flames, mist and sparks", Wear.Effects).Tip("Switch it off if the game gets slow.");
            foreach (var look in list)
            {
                var l = look;
                p.Trigger(l.Name, () => Wear.Buy(l), $"{l.Price:N0} coins").Pic(l.Pic).Id("Buy_" + l.Pic).When(() => l.Price > 0 && !Wear.Have(l)).EnabledWhen(() => Progress.Get("coins") >= l.Price, "Not enough coins yet")
                    .Trigger(l.Name, () => Wear.Use(l), "Use").Pic(l.Pic).Id("Use_" + l.Pic).When(() => Wear.Have(l) && Wear.Worn(l.Cape) != l)
                    .Trigger(l.Name + "  " + Paint("on", Green), () => Wear.TakeOff(l), "Take off").Pic(l.Pic).Id("Off_" + l.Pic).When(() => Wear.Worn(l.Cape) == l);
            }
        }

        private static PageBuilder Row(PageBuilder p, Skin s, string id)
        {
            p.Id(id + s.Id);
            return s.Picture != null ? p.Icon(ImageRef.Texture(s.Picture)) : p;
        }

        // ---- pets ----

        private static void PetsPage(PageBuilder p)
        {
            Banner(p, "pets");
            p.Text(() => Pets.Mine != null ? "With you now: <b>" + Paint(Pets.Mine.Name, Green) + "</b>" : "Buy a pet and it follows you everywhere.").Id("PetNow")
                .Header("Pets");
            foreach (var pet in Pets.All) if (pet.Need == 0 && pet.Boss == null) PetRow(p, pet);
            p.Header("From awards");
            foreach (var pet in Pets.All) if (pet.Need > 0) PetRow(p, pet);
            p.Header("From bosses").Text(Small($"Beat a boss {BossPets.Need} times on hard and a small one of it follows you."));
            foreach (var pet in Pets.All) if (pet.Boss != null) PetRow(p, pet);
            if (Pets.Show != null)
                p.Header("My pet")
                    .Toggle("Show my pet", Pets.Show)
                    .Int("Where it is around me", Pets.Angle, 0, 359, 1).Tip("In degrees, all the way around you: 0 in front, 90 right, 180 behind, 270 left.")
                    .Status("It stays", () => Pets.Side(Pets.Around)).Id("PetSide")
                    .Float("Pet size", Pets.Size, 0.5f, 2f, 0.1f, "0.0").Tip("Everyone sees your pet this big.");
            p.Text(Small("Players with DoggoLeveling see each other's pets."));
        }

        private static void PetRow(PageBuilder p, Pet pet)
        {
            string pic = "pet_" + pet.Id;
            if (pet.Boss != null)
                p.Status(pet.Name, () => Paint(BossPets.How(pet), Grey)).Pic(pic).Id("Need_" + pet.Id).When(() => !Pets.Have(pet));
            else if (pet.Need > 0)
                p.Status(pet.Name, () => $"{pet.Need} awards  {Paint($"{Progress.AwardsGot} / {pet.Need}", Grey)}").Pic(pic).Id("Need_" + pet.Id).When(() => !Pets.Have(pet));
            else
                p.Trigger(pet.Name, () => Pets.Buy(pet), $"{pet.Price:N0} coins").Pic(pic).Id("Buy_" + pet.Id).When(() => !Pets.Have(pet))
                    .EnabledWhen(() => Progress.Get("coins") >= pet.Price, "Not enough coins yet");
            p.Trigger(pet.Name, () => Pets.Call(pet), "Call").Pic(pic).Id("Call_" + pet.Id).When(() => Pets.Have(pet) && Pets.Mine != pet)
                .Trigger(pet.Name + "  " + Paint("with you", Green), () => Pets.SendHome(), "Send home").Pic(pic).Id("Home_" + pet.Id).When(() => Pets.Mine == pet);
        }

        // ---- awards ----

        private static void Awards(MenuBuilder menu, PageBuilder p)
        {
            Banner(p, "awards");
            p.Progress("All awards", () => Progress.AwardsGot / (float)Progress.awards.Count, () => $"{Progress.AwardsGot} / {Progress.awards.Count}")
                .Text(NextAward).Id("NextAward2")
                .Header("Pick a list");
            for (int i = 0; i < Goals.Groups.Length; i++)
            {
                string group = Goals.Groups[i], id = "awards" + i;
                var mine = Progress.awards.FindAll(a => a.Group == group);
                p.SubPage(group, id).Pic("i_aw" + i);
                var q = menu.Page(id, group);
                q.Progress("Unlocked", () => Got(mine) / (float)mine.Count, () => $"{Got(mine)} / {mine.Count}").Id("Unlocked" + i);
                foreach (var award in mine)              // what is left first
                {
                    var a = award;
                    q.Status($"<b>{a.Name}</b>  {Small(a.How)}", () => $"{Mathf.Min(a.Value(), a.Goal):N0} / {a.Goal:N0}  {Paint($"+{a.Coins:N0}", Gold)}")
                        .Id("Left_" + a.Id).Tip(a.How).When(() => !a.Got);
                }
                q.Header("Done").When(() => Got(mine) > 0);
                foreach (var award in mine)
                {
                    var a = award;
                    q.Indicator($"{a.Name}  {Small(a.How)}", () => StatusLevel.Ok, () => Paint($"+{a.Coins:N0}", Green)).Id("Done_" + a.Id).Tip(a.How).When(() => a.Got);
                }
            }
        }

        private static int Got(List<Award> list) { int n = 0; foreach (var a in list) if (a.Got) n++; return n; }

        // ---- games, races, settings ----

        private static void LevelsPage(PageBuilder p)
        {
            p.Text("Maps of the game, made better. Each one has its own page.")
                .SubPage("Titan Forest", "forest").Id("ToForest")
                .Text(Forest.Status).Id("LevelsForestText")
                .SubPage("Training", "training").Id("ToTraining")
                .Text(Forest.Camp.Status).Id("LevelsTrainingText")
                .SubPage("Utgard", "utgard").Id("ToUtgard")
                .SubPage("Shiganshina", "town").Id("ToTown")
                .SubPage("Crystal Caverns", "cavern").Id("ToCavern")
                .Text(Forest.Utgard.Status).Id("LevelsUtgardText")
                .Header("Is something wrong on a map?")
                .Trigger("Take pictures of this map", () => Tour.Start(), "Start").Id("MapTour").Tip("Stand still for about 25 seconds. The mod looks at the map from many places and measures how fast it runs. The pictures are saved on this PC only, in BepInEx, folder DoggoPictures.")
                .Text(Small("More maps can come later. Only the host of a server can switch a whole map, and everyone with the mod sees it. The better look you can always use for yourself.")).Id("LevelsInfo");
        }

        private static void BetterBossesPage(PageBuilder p)
        {
            p.Text("The bosses of the game with rounder and richer bodies, new pictures and, for the Warhammer Titan, new weapons.").Id("LooksAbout")
                .Header("For everyone")
                .Text("The " + Paint("host of the server", Gold) + " can switch this. Everyone with the mod sees it.").Id("LooksHost")
                .Toggle("Better bosses", BossLooks.ForAll, BossLooks.SetAll).Flags(EntryFlags.MasterOnly).Id("BetterBosses").Tip("Off = the bosses as they always were.")
                .Header("Only for you")
                .Toggle("Better bosses, only for me", BossLooks.ForMe, BossLooks.SetMine).Id("BetterBossesMe").Tip("Only you see it, and it works on every server, also when the host has it off or does not have the mod.")
                .Text(BossLooks.Status).Id("LooksText")
                .Header("The normal titans")
                .Toggle("Better titans", TitanLooks.ForAll, TitanLooks.SetAll).Flags(EntryFlags.MasterOnly).Id("BetterTitans").Tip("Normal titans, abnormal ones and crawlers with new skin, faces and hair. What you can hit stays the same. Off = as they always were.")
                .Toggle("Better titans, only for me", TitanLooks.ForMe, TitanLooks.SetMine).Id("BetterTitansMe").Tip("Only you see it, and it works on every server.")
                .Text(TitanLooks.Status).Id("TitanLooksText")
                .Text(Small("Armoured Titan, Female Titan, Warhammer Titan with hammer, spear, sword and whip, and the Beast Titan. Only how they look changes: they are just as strong and as fast. Made from the models of Attack on Quest, with the permission of its makers.")).Id("LooksInfo");
        }

        private static void ForestPage(PageBuilder p)
        {
            p.Text("Only the " + Paint("host of the server", Gold) + " can switch these. Everyone with the mod sees them.").Id("ForestHost")
                .Toggle("Better Titan Forest", Forest.Wanted, Forest.Set).Flags(EntryFlags.MasterOnly).Id("BetterForest").Tip("Off = the map as it always was.")
                .Text(Forest.Status).Id("BetterForestText");
            if (Forest.Limit != null) p.Int("Titans at once", Forest.Limit, 12, 40).Flags(EntryFlags.MasterOnly).Id("ForestTitans").Tip("The game's own limit is 12. If the game gets slow, choose fewer.");
            DayAndNight(p, "Forest");
            p.Header("Only for you")
                .Toggle("Only the better look", Forest.LookOnly, Forest.SetLook).Id("ForestLook").Tip("Better trees, leaves and floor, without the new places. Only you see it, and it works on every server.")
                .Text(Forest.LookStatus).Id("ForestLookText")
                .Text(Small("The forest goes on far behind its old edge: a big lodge instead of the cabin, villages, mills, towers, ruins, refill stations, one giant house of a lumberjack, birds, crickets, and nights with lamps and fireflies. Titans walk around in all of it.")).Id("ForestInfo");
        }

        private static void TrainingPage(PageBuilder p)
        {
            p.Text("Only the " + Paint("host of the server", Gold) + " can switch these. Everyone with the mod sees them.").Id("CampHost")
                .Choice("Foxwood Camp", Forest.Camp.Sizes, Forest.Camp.Choice, Forest.Camp.Choose).Flags(EntryFlags.MasterOnly).Id("FoxwoodCamp").Tip("Off = the map as it always was. On = the camp in the woods.")
                .Text(Forest.Camp.Status).Id("FoxwoodCampText");
            DayAndNight(p, "Camp");
            p.Header("Only for you")
                .Toggle("Only the better look", Forest.Camp.LookOnly, Forest.Camp.SetLook).Id("CampLook").Tip("Better trees, leaves and grass, without the camp. Only you see it, and it works on every server.")
                .Text(Forest.Camp.LookStatus).Id("CampLookText")
                .Text(Small("A camp in the woods next to the Training field: barracks, a mess hall, a smithy, tall frames to swing through, a course of beams, walls and nets, and nights with stars, a moon and warm lamps.")).Id("CampInfo");
        }

        private static void UtgardPage(PageBuilder p)
        {
            p.Text("Only the " + Paint("host of the server", Gold) + " can switch these. Everyone with the mod sees them.").Id("UtgardHost")
                .Choice("Map", Forest.Utgard.Sizes, Forest.Utgard.Choice, Forest.Utgard.Choose).Flags(EntryFlags.MasterOnly).Id("UtgardMap").Tip("Off = the map as it always was. The old keep = the game's castle, much better. Greywatch = a bigger fortress of our own in its place.")
                .Text(Forest.Utgard.Status).Id("UtgardText");
            DayAndNight(p, "Utgard");
            p.Header("Only for you")
                .Toggle("Only the better look", Forest.Utgard.LookOnly, Forest.Utgard.SetLook).Id("UtgardLook").Tip("Better pictures for the castle, the trees and the ground, without new things. Only you see it, and it works on every server.")
                .Text(Forest.Utgard.LookStatus).Id("UtgardLookText")
                .Text(Small("The old keep: new stone and wood, rooms with furniture and fires, and wild hills around it. Greywatch: high walls, towers to climb, halls, stairs and warm lamps. When you switch, whoever is at the castle stands at the start again.")).Id("UtgardInfo");
        }

        private static void CavernPage(PageBuilder p)
        {
            p.Header("Blue crystals")
                .Toggle("Blue crystals", () => DeepCaves.IsBlue, DeepCaves.PutBlue).Id("CavernBlue").Tip("Only for you, on every server.")
                .Text(DeepCaves.BlueText).Id("CavernBlueText")
                .Text(Small("The map exactly as the game has it, every pillar, wall and floor, with new rock and clear blue crystal that has cracks and light inside. You hook and hit what you see, because the shapes are the game's own."));
            p.Header("Ember Caverns")
                .Toggle("Ember Caverns", () => DeepCaves.Ember, DeepCaves.SetEmber).Flags(EntryFlags.MasterOnly).Id("CavernEmber").Tip("The host switches it for everyone with the mod.")
                .Text(DeepCaves.SayEmber).Id("CavernEmberText")
                .Text(Small("Another cave, as big as the two halls you know. Thick columns of rock instead of the crystal forest, a ring of stone hanging in the middle of each hall, bridges high up, ledges along the walls, and amber and rose crystals. Players without the mod still see and hit the old map, so play it with people who have the mod."));
            p.Header("Deep Caverns")
                .Toggle("Deep Caverns", () => DeepCaves.On, DeepCaves.Set).Flags(EntryFlags.MasterOnly).Id("CavernDeep").Tip("The host switches it for everyone with the mod. It brings the new look with it.")
                .Text(DeepCaves.Say).Id("CavernDeepText")
                .Text(Small("The same map with many more caves: five halls, a shaft of 220 m with ledges and bridges, a rift, and tunnels that join them all. Look for the big crystals beside the openings. Players without the mod don't have these caves: they see you inside the rock, and they can't follow you. Titans come into them only when a PC is the host.")).Id("CavernDeepInfo")
                .Header("Only for you")
                .Toggle("The new look", Town.CaveLook, Town.SetCaveLook).Id("CavernLook").Tip("New rock, moss, water, and glowing crystals in many colours. It works on every server.")
                .Text(Town.CaveStatus).Id("CavernLookText")
                .Text(Small("The two halls you know, with 236 glowing crystals and smaller ones growing around them. You hook and hit the same pillars as always; the small crystals are only there to look at.")).Id("CavernInfo");
        }

        private static void TownPage(PageBuilder p)
        {
            p.Header("The new Shiganshina")
                .Toggle("The new map", () => TownMap.Wanted, TownMap.Set).Flags(EntryFlags.MasterOnly).Id("TownMap").Tip("The host switches it for everyone with the mod. It brings the new look with it.")
                .Text(TownMap.Status).Id("TownMapText")
                .Text(Small("Tall gates with a crowned sun, the headquarters of the Garrison with a clock tower, six churches, six watch towers, stone bridges, boats, a home with a garden near the inner gate, 14 houses along the main street to walk into, stalls, carts, lamps and trees, and woods on the hills outside. While the Wall Ripper is here it sinks into the ground and he gets the old houses.")).Id("TownMapInfo")
                .Header("The old Shiganshina")
                .Toggle("The map of the old game", () => TownMap.OldWanted, TownMap.SetOld).Flags(EntryFlags.MasterOnly).Id("TownOld").Tip("The host switches it for everyone with the mod. Everybody is brought to where that map begins.")
                .Text(TownMap.OldStatus).Id("TownOldText")
                .Toggle("Only old titans", () => TownMap.OldTitansWanted, TownMap.SetOldTitans).Flags(EntryFlags.MasterOnly).Id("TownOldTitans").Tip("The big-mouth titans of the old game instead of today's. Only on the old Shiganshina, and only in a server. Everybody sees them.")
                .Text(TownMap.OldTitansStatus).Id("TownOldTitansText")
                .Text(Small("Shiganshina as it was in Attack on Quest 0.3: 190 houses, six towers, the castle, the river with its bridges and a wall of 135 m, with the game's own shapes and pictures of then. Titans walk its streets. The Wall Ripper does not come there. Players without the mod still see today's map.")).Id("TownOldInfo")
                .Header("Only for you")
                .Toggle("The new look", Town.Look, Town.SetLook).Id("TownLook").Tip("New house fronts, roofs, stone and streets. Every shape stays the game's own, so nothing plays differently. It works on every server.")
                .Text(Town.Status).Id("TownLookText")
                .Text(Small("Beams, windows, doors, tiles and stone for all 1,277 houses, the wall, the gates, the headquarters and the bridges. The Wall Ripper throws them just the same.")).Id("TownInfo");
        }

        /// <summary>One clock for all better maps.</summary>
        private static void DayAndNight(PageBuilder p, string id)
        {
            if (Sky.Birds != null) p.Toggle("Birds", Sky.Birds).Tip("Off = you see and hear none. Only for you.").Toggle("Grasshoppers", Sky.Hoppers).Tip("Off = you see and hear none, no crickets either. Only for you.");
            if (Sky.Mode != null) p.Choice("Day and night", Sky.Modes, () => Sky.Mine, Sky.Choose).Flags(EntryFlags.MasterOnly).Id(id + "Day").Tip("A whole day takes 14 minutes. It is the same time on all better maps.").Text(Sky.Status).Id(id + "DayText");
        }

        // Every game on one page, each with its own start button. Pick a kind to see only those.
        private static readonly string[] kindNames = { "All games", "Together against monsters", "Against each other", "Shooting", "Sports", "Titans" };
        private static readonly string[][] kinds =
        {
            new string[0], new[] { "Dungeon", "Zombies", "Protect the castle", "Fight for Shiganshina" },
            new[] { "Tag", "Hide and seek", "Battle royale", "Blade fight", "Team blade fight", "King of the hill", "Hot potato", "Kill race", "Floor is lava" },
            new[] { "Paintball", "Gun game", "Prop hunt", "Capture the flag" }, new[] { "Dodgeball", "Football", "Volleyball", "Bowling", "Parkour race" }, new[] { "Wave survival", "Horde", "Size rounds", "Boss rush", "Titan rain" }
        };
        private static readonly string[] kindColours = { Gold, "#7CE38B", "#FF7A6B", "#FFB03A", "#6BC5FF", "#C58AFF" };

        /// <summary>The page with the rules and the settings of a game, if it has one.</summary>
        private static string RulesOf(string game) =>
            game == "Dungeon" ? "dungeon" : game == "Zombies" ? "zombies" : game == "Protect the castle" ? "castle" : game == "King of the hill" ? "colosseum" : game == "Paintball" ? "paint" : game == "Capture the flag" ? "flags"
            : game == "Dodgeball" ? "gym" : game == "Football" ? "hall" : game == "Parkour race" ? "parkour" : game == "Wave survival" ? "titans" : game == "Tag" ? "party" : game == "Battle royale" ? "pvp" : null;

        private static void GamesPage(PageBuilder p)
        {
            const EntryFlags host = EntryFlags.MasterOnly | EntryFlags.InRoomOnly;
            Func<int> show = () => Mathf.Clamp(Progress.Get("set_gamekind"), 0, kinds.Length - 1);
            Banner(p, "play");
            // what is on now, and how to get in: only there while something is on
            p.Text(() => Paint("ON NOW", Green) + "   " + Games.TeamsText()).Id("NowText").When(() => Games.Running)
                .Text(Games.Status).Id("NowStatus").When(() => Games.Running && Games.Host)
                .Trigger("Stop the game", () => Games.Stop("Game stopped"), "Stop").Flags(host).Id("NowStop").When(() => Games.Running)
                .Trigger("Go to where it is", () => Gym.Enter(), "Go in").Id("NowIn").When(() => Gym.Here && !Gym.Inside)
                .Trigger("Go back to the map", () => Gym.Leave(), "Go back").Id("NowOut").When(() => Gym.Here && Gym.Inside)
                .Trigger("Bring everyone in", () => Gym.BringAll(), "Bring all").Flags(host).Id("NowBring").When(() => Gym.Here)
                .Text(() => Small(!Photon.Pun.PhotonNetwork.InRoom ? "You are in no server. Host one first, it can be a private one." : Games.Host ? "No game is on. Press Start." : "No game is on. Only the host can start one.")).Id("NowNone").When(() => !Games.Running)
                .SubPage("Teams and places", "join").Id("HubJoin")
                .SubPage("Game settings: minutes, health, points to win", "gameset").Id("HubSet")
                .SubPage("Races with your own checkpoints, and rings", "races").Pic("i_race").Id("HubRaces")
                .SubPage("Lobby: shooting range and trophies", "lobby").Id("HubLobby")
                .Choice("Show", kindNames, show, i => Progress.Put("set_gamekind", i)).Inputs(ChoiceInput.Cycle | ChoiceInput.Dropdown).Id("HubKind");
            for (int k = 1; k < kinds.Length; k++)
            {
                int kind = k;
                Func<bool> there = () => show() == 0 || show() == kind;
                p.Header(Paint(kindNames[k], kindColours[k])).Id("Kind" + k).When(there);
                foreach (string game in kinds[k])
                {
                    int i = Array.IndexOf(Games.Names, game);
                    if (i < 0) continue;
                    bool alone = k == 1 || k == 5 || k == 4 && game != "Dodgeball";
                    p.Trigger($"<b>{game}</b>  {Small(alone ? "also alone" : "2 players or more")}", () => { Progress.Put("set_lastgame", i); Games.Pick = i; Games.Start(); }, "Start").Flags(host).Id("Go" + i).When(there)
                        .Text(Small(Games.AboutOf(i))).Id("GoAbout" + i).When(there);
                    string rules = RulesOf(game);
                    if (rules != null) p.SubPage(Small("     Rules, map and settings"), rules).Id("GoRules" + i).When(there);
                }
            }
            p.Text(Small("Titan games work for everyone in the server. For all the others every player needs DoggoLeveling."));
        }

        /// <summary>For everybody: what is on, my team, and the way to where it is.</summary>
        private static void JoinPage(PageBuilder p)
        {
            const EntryFlags host = EntryFlags.MasterOnly | EntryFlags.InRoomOnly;
            p.Text(Games.TeamsText).Id("JoinWhat")
                .Header("My team")
                .Text(() => "You play for: " + Paint(Games.PickText, Gold) + Small("  Counts now, and in every new game with teams.")).Id("JoinPick")
                .Trigger("Join Red", () => Games.Choose(0), "Red")
                .Trigger("Join Blue", () => Games.Choose(1), "Blue")
                .Trigger("Join any team", () => Games.Choose(-1), "Any").Tip("The team with fewer players.")
                .Text(Small("You are brought to your side. A team that has more players already is full.")).Id("JoinFull")
                .Header("Places")
                .Text(Gym.Status).Id("JoinPlace")
                .Trigger("Go to the place that is open", () => Gym.Enter(), "Go in").Id("JoinGo").When(() => Gym.Here && !Gym.Inside)
                .Trigger("Go back to the map", () => Gym.Leave(), "Go back").Id("JoinBack").When(() => Gym.Here && Gym.Inside)
                .Trigger("Go to the boss", () => { if (Gym.Inside) Gym.Leave(); Frost.GoThere(); }, "Go").Id("JoinBoss").When(() => Frost.Here)
                .Trigger("Bring everyone in", () => Gym.BringAll(), "Bring all").Flags(host).Id("JoinBring").When(() => Gym.Here)
                .Header("Open a place").When(() => !Photon.Pun.PhotonNetwork.InRoom || Photon.Pun.PhotonNetwork.IsMasterClient);
            foreach (string k in new[] { "gym", "paint", "fort", "village", "flags", "colosseum", "parkour", "lobby" })
            {
                string kind = k;
                p.Trigger("The " + Gym.NameOf(kind), () => Gym.Open(kind), "Open").Id("JoinOpen" + kind).Flags(EntryFlags.MasterOnly).When(() => !(Gym.Here && Gym.Kind == kind));
            }
            p.Text(Small("The dungeon, the graveyard, the castle and the sports hall open with their games."));
        }

        /// <summary>A row that starts this game, and what the game is under it.</summary>
        private static void GameRow(PageBuilder p, string game, string tag)
        {
            int i = Array.IndexOf(Games.Names, game);
            StartRow(p, game, tag + i);
            p.Text(Small(Games.AboutOf(i))).Id("About" + tag + i);
        }

        private static void PvpPage(PageBuilder p)
        {
            p.Text(Games.Status).Id("PvpStatus");
            foreach (string game in new[] { "Battle royale", "Gun game", "Prop hunt" }) GameRow(p, game, "Pvp");
            StopRow(p);
            p.SubPage("Game settings", "gameset").Id("PvpSet")
                .Text(Small("Battle royale uses the health of blade fights. Gun game is on the paintball map, prop hunt in its own village: they open by themselves."))
                .Text(Warning("Every player needs DoggoLeveling 1.33 or newer."));
        }

        private static void PartyPage(PageBuilder p)
        {
            p.Text(Games.Status).Id("PartyStatus")
                .Text(() => "Ready to play: " + Games.Ready()).Id("GameReady");
            foreach (string game in new[] { "Tag", "Hide and seek", "Blade fight", "Team blade fight", "Hot potato", "Kill race", "Floor is lava" }) GameRow(p, game, "Party");
            StopRow(p);
            p.SubPage("Game settings", "gameset").Id("PartySet")
                .Text(Small("These are played on the normal map, or in a map of the mod while everyone is in it."));
        }

        private static void TitanPage(PageBuilder p)
        {
            const EntryFlags host = EntryFlags.MasterOnly | EntryFlags.InRoomOnly;
            p.Text(Games.Status).Id("TitanStatus")
                .Text("These work for everyone in the server, even without the mod.");
            foreach (string game in new[] { "Wave survival", "Boss rush", "Titan rain", "Horde", "Size rounds" }) GameRow(p, game, "Titan");
            StopRow(p);
            p.Text(Small("This boss rush uses the game's own bosses. The rush with the ten big bosses is in the Bosses tab."))
                .Header("Settings")
                .Int("Titans at once in Horde and Rain", Games.HordeSize, 10, 80, 5)
                .Int("Waves until a boss", Games.WaveBoss, 1, 20)
                .Header("Random events")
                .Toggle("A random event every 4 minutes", Games.Events)
                .Trigger("Random event now", () => Games.Event(), "Go").Flags(host);
        }

        private static void GameSetPage(PageBuilder p)
        {
            p.Text("For the games you host.")
                .Header("All player games")
                .Int("Minutes", Games.Minutes, 1, 30)
                .Text(() => $"Everyone who plays gets {Paint(Worth.Minute + " coins", Gold)} and {Paint(Worth.Minute + " XP", Green)} a minute, and who wins twice as much. Up to {Worth.LongestGame} minutes count.").Id("GameReward")
                .Toggle("Tag and Hide: include players without the mod", Games.Everyone).Tip("They don't see any messages, so tell them.")
                .Header("Blades")
                .Int("Health in blade fights", Games.FightHealth, 1, 20).Tip("Also in king of the hill and battle royale.")
                .Int("King of the hill: points to win", Games.HillPoints, 10, 200, 10)
                .Int("Kill race: kills to win", Games.KillGoal, 3, 100)
                .Header("Paintball and flags")
                .Int("Paintball hits to win", Paintball.Points, 3, 100)
                .Toggle("Paintball on the fort", Games.PaintFort).Tip("Off = on the field.")
                .Toggle("Paintball: everyone uses the Marker", Paintball.PlainGuns).Tip("So nobody has an advantage from a gun they bought.")
                .Int("Flags to win", Ctf.Points, 1, 10)
                .Toggle("Capture the flag with paint guns", Ctf.Guns)
                .Header("Dodgeball and parkour")
                .Int("Lives in dodgeball", Games.DodgeLives, 1, 5)
                .Int("Dodgeball rounds to win", Games.DodgeRounds, 1, 9)
                .Choice("Course for the parkour race", new[] { "One after the other", "Easy", "Medium", "Hard" }, () => Games.ParkCourse.Value, i => Games.ParkCourse.Value = i).Id("SetCourse").Flags(EntryFlags.MasterOnly);
        }

        /// <summary>Opening, going in and out, for the gym and the paintball map. Only one of them is open at a time.</summary>
        private static void MapRows(PageBuilder p, string kind, string name)
        {
            Func<bool> open = () => Gym.Here && Gym.Kind == kind;
            p.Text(Gym.Status).Id("MapStatus")
                .Trigger($"Open the {name} and go in", () => Gym.Open(kind), "Open").Flags(EntryFlags.MasterOnly).When(() => !open())
                .Text(Small("It appears high above the map, so no titan comes in. If the other one is open, it closes.")).Id("MapWhere").When(() => !open())
                .Trigger("Go to the " + name, () => Gym.Enter(), "Go in").When(() => open() && !Gym.Inside)
                .Trigger("Go back to the map", () => Gym.Leave(), "Go back").When(() => open() && Gym.Inside)
                .Trigger("Bring everyone in", () => Gym.BringAll(), "Bring all").Flags(EntryFlags.MasterOnly | EntryFlags.InRoomOnly).When(open)
                .Trigger($"Close the {name}", () => Gym.Close(), "Close").Flags(EntryFlags.MasterOnly).When(open).Confirm("Close it? Everyone in it goes back to the map.");
        }

        private static void BossPage(PageBuilder p, int which)
        {
            const EntryFlags host = EntryFlags.MasterOnly | EntryFlags.InRoomOnly;
            bool hill = which == 1;
            string name = hill ? "Mountain Titan" : "Frost Titan";
            Banner(p, hill ? "mountain" : "frost");
            p.Text(Frost.Status).Id("BossStatus")
                .Trigger("Summon the " + name, () => Frost.Summon(which), "Summon").Flags(host).When(() => !Frost.Here)
                .Trigger("Send it away", () => Frost.Dismiss(), "Send away").Flags(host).When(() => Frost.Here)
                .Trigger("Take me there", () => Frost.GoThere(), "Go").Tip("Puts you in front of it, at a safe distance.")
                .Header("Where it comes out of the ground")
                .Text(Frost.Where).Id("BossPlace")
                .Trigger("Show me the place", () => Frost.Mark(), "Show").Tip("A light in the sky for ten seconds.")
                .Trigger("Make it the place where I stand", () => Frost.SetPlace(true), "Set here").Tip("For both bosses, on this map. It is saved. The host's place counts.")
                .Trigger("Back to the game's place", () => Frost.SetPlace(false), "Back")
                .Header("How to beat it");
            if (hill)
                p.Text("One of the game's own titans, but so old that a forest grows on its back, and about 60 metres tall.")
                    .Text("<b>1.</b> Cut the 4 knots of roots with the yellow sap: both elbows and both knees. A boomerang or thunder spear works too.")
                    .Text("<b>2.</b> Then the stone over its nape breaks. Climb up and cut it. At half health it really wakes up: faster, and two knots grow back.")
                    .Text("Cut its eyes and it can't see you for a moment.")
                    .Header("Its attacks")
                    .Text("<b>Steps:</b> never be under a foot.")
                    .Text("<b>Boulders:</b> they come off its back. Leave the glowing circles.")
                    .Text("<b>Roots:</b> they come out of the ground where you stand. Keep moving, or go up.")
                    .Text("<b>Thorns:</b> when the sap lights up, let go of it. You have a bit more than a second.")
                    .Text("<b>On its knees:</b> cut a knee and it goes down. Be off the ground when it lands.")
                    .Text("<b>Hands:</b> it can grab you, like every titan.");
            else
                p.Text("<b>1.</b> Break its 7 ice plates: shoulders, arms, shins and chest. Cut them, or use the boomerang or thunder spears.")
                    .Text("<b>2.</b> Then the glowing core in its nape is open. At half health it gets furious: faster, and three plates grow back.")
                    .Header("Its attacks. It is very hard!")
                    .Text("<b>Stomp:</b> lines of ice spikes on the ground. Go up.")
                    .Text("<b>Snowballs:</b> several at once, thrown at where you are.")
                    .Text("<b>Leap:</b> it jumps to you, and a ring of ice runs out. Be off the ground.")
                    .Text("<b>Icicle rain:</b> leave the glowing circles.")
                    .Text("<b>Ice beam:</b> from its eyes. It follows you slowly, so keep moving.")
                    .Text("<b>Swipe:</b> when you are close in front of it.")
                    .Text("<b>Frost burst:</b> it curls up and sucks in the cold. Get away from it!")
                    .Text("<b>Cold breath:</b> makes you slow. And stay away from its feet.");
            p.Text("<b>One hit and you are dead.</b> Harder cuts do more damage, with no limit.")
                .Header("Reward")
                .Text(BossPay(hill ? 1 : 0, ", also those who did not get a cut in"))
                .Text(Small(hill ? "It has more health when more players have DoggoLeveling. Its slams break houses, and they come back later. Others see a giant titan without the forest, and can't hurt it."
                    : "It has more health when more players have DoggoLeveling. Its slams break houses, and they come back later. Only they can see it."));
            if (hill) p.Header("More bosses").When(() => Spawner.Beast != null)
                .Trigger("Beast Titan", () => Spawner.CallBeast(), "Summon").Flags(host).When(() => Spawner.Beast != null).Tip("Only in game versions that have one.");
        }

        /// <summary>The four bosses of Beasts.cs.</summary>
        private static void BeastPage(PageBuilder p, int which)
        {
            const EntryFlags host = EntryFlags.MasterOnly | EntryFlags.InRoomOnly;
            string name = Beasts.Name(which);
            p.Text(Frost.Status).Id("BossStatus")
                .Trigger("Summon the " + name, () => Frost.Summon(2 + which), "Summon").Flags(host).When(() => !Frost.Here)
                .Trigger("Send it away", () => Frost.Dismiss(), "Send away").Flags(host).When(() => Frost.Here)
                .Trigger("Take me there", () => Frost.GoThere(), "Go").Tip("Puts you in front of it, at a safe distance.")
                .Header("Where it comes to")
                .Text(Frost.Where).Id("BossPlace")
                .Trigger("Show me the place", () => Frost.Mark(), "Show").Tip("A light in the sky for ten seconds.")
                .Trigger("Make it the place where I stand", () => Frost.SetPlace(true), "Set here").Tip("For all bosses, on this map. It is saved. The host's place counts.")
                .Trigger("Back to the game's place", () => Frost.SetPlace(false), "Back")
                .Header("How to beat it");
            if (which == Beasts.Monkey)
                p.Text("A giant ape with a crown. He runs in from the edge of the map and slams the ground. Nine giant jungle trees shoot up around his place, and they stay for the whole fight.")
                    .Text("<b>1.</b> Cut the 4 golden rings: both wrists and both ankles. A boomerang or thunder spear works too.")
                    .Text("<b>2.</b> Then cut the red jewel on top of his crown. At half health he gets furious, and two rings grow back.")
                    .Text("You can hook on to his trees: the trunk, the branches and the crown. And on to him: arms, legs, body and head.")
                    .Header("His attacks")
                    .Text("<b>Slam:</b> a ring runs over the ground, and the bananas fall out of all his trees. They burst where the circles are. Be in the air, and not over a circle.")
                    .Text("<b>Bananas:</b> he goes to a tree, picks its bananas and throws them. They burst where the circles are.")
                    .Text("<b>Tree swing:</b> he jumps into a tree and swings from tree to tree. From the last one he throws bananas, and then he dives at the big circle.")
                    .Text("<b>Leap:</b> he jumps to where you are. Leave the big circle, and be off the ground when he lands.")
                    .Text("<b>Spin:</b> when you are close, his tail sweeps around him. Go up.")
                    .Text("<b>Chest beating:</b> three rings over the ground, one after another. Stay in the air.")
                    .Text("<b>Houses and trees of the map:</b> he tears them out and throws them at the big circle, walks right through houses, and swings through the map's own trees too.");
            else if (which == Beasts.Roc)
                p.Text("A giant bird that circles high above its place.")
                    .Text("<b>1.</b> Cut the feathers on both wings, its tail and the crest on its head. Each time it falls to the ground for a few seconds.")
                    .Text("<b>2.</b> Then cut the glowing storm stone on its back, between the wings.")
                    .Header("Its attacks")
                    .Text("<b>Dive:</b> it swoops down at you. Get out of its way.")
                    .Text("<b>Feathers:</b> a volley that hits where the blue circles are.")
                    .Text("<b>Lightning:</b> strikes the blue circles after a moment, all the way up. Leave them.")
                    .Text("<b>Gust:</b> it comes down low and blows you away. That does not hurt, but it costs you your place.")
                    .Text("<b>Perch:</b> it lands on the highest roof near you and shakes stones loose. That is a good moment to cut it.");
            else if (which == Beasts.Wyrm)
                p.Text("A worm as long as a train that swims under the ground. The dust shows where it is.")
                    .Text("<b>1.</b> Cut the 4 glowing rings on its body when it is out of the ground.")
                    .Text("<b>2.</b> Then cut the purple stone at the end of its tail.")
                    .Text("When a ring breaks, it crawls over the ground for a few seconds: that is your chance.")
                    .Header("Its attacks")
                    .Text("<b>Burst:</b> it comes up right under you, in an arc, and dives back in. Leave the circle. Its head hurts when you touch it.")
                    .Text("<b>Rocks:</b> it sticks its head out and spits rocks at the circles.")
                    .Text("<b>Circling:</b> it swims around you, half out of the ground. Stay away from its head, and cut its body.")
                    .Text("<b>Sinkhole:</b> the ground in the big circle falls in. Be in the air or outside it.")
                    .Text("<b>Through a house:</b> it bursts up through a house near you, and the walls fly around. Don't hide next to one.");
            else if (which == Beasts.Kraken)
                p.Text("A giant sea monster that breaks out of the ground. " + Paint("Your blades do nothing to it.", Orange))
                    .Text("<b>How to beat it:</b> it spits barrels of powder that lie around you with a burning fuse. Hit a barrel, and it flies back into its mouth and blows up there. The harder you hit the barrel, the more it hurts.")
                    .Text("Be quick: a barrel that nobody hits blows up where it lies. Shortly before that it shakes.")
                    .Header("Its attacks")
                    .Text("<b>Slam:</b> two or three arms come down in long lines. Leave the line of circles.")
                    .Text("<b>Arms from below:</b> they shoot out of the ground at the circles.")
                    .Text("<b>Whirl:</b> when you are close, all its arms sweep around. Go up, or away.")
                    .Text("<b>Dive:</b> it goes under and comes up right below you. Leave the big circle.");
            else if (which == Beasts.Dragon)
                p.Text("A dragon in flames. " + Paint("It burns, so nothing can cut it", Orange) + " until its fire goes out.")
                    .Text("<b>How to beat it:</b> four pillars of ice stand around its place. Stand behind one, so that the ice is between you and the dragon. It dives at you and crashes into the ice. That puts its fire out.")
                    .Text("Then it lies on the ground for a few seconds: cut the stone on its back. The ice grows back later, and you do it again.")
                    .Header("Its attacks")
                    .Text("<b>Dive:</b> it swoops down at you. Behind the ice you are safe, everywhere else get out of its way.")
                    .Text("<b>Ring of fire:</b> a wall of fire all around you, with one way out.")
                    .Text("<b>Burning line:</b> it flies over you and leaves a line of fire on the ground.")
                    .Text("<b>Fire breath:</b> in front of it. Get to its side.");
            else if (which == Beasts.Golem)
                p.Text("A giant made of rocks, with five runes on its body. " + Paint("It is a memory game.", Orange))
                    .Text("<b>How to beat it:</b> watch the runes: they light up one after the other. Then it goes down on its knees, and you cut the runes " + Paint("in the same order", Gold) + ".")
                    .Text("All right: a layer of stone falls off. Three layers and it is beaten. The order gets longer each time: 3 runes, then 4, then 5.")
                    .Text("One wrong rune, or too slow, and it starts over. How hard you cut does not matter here.")
                    .Header("Its attacks")
                    .Text("<b>Cracks:</b> the ground cracks away from it in six lines. Stand between them, or be in the air.")
                    .Text("<b>Roll:</b> it curls up and rolls over you. Get out of its line.")
                    .Text("<b>Walls:</b> a wall of stone comes up around you, and one falls into the middle. Get out over the top.");
            else if (which == Beasts.Ripper)
                p.Text("A giant of black rock, nearly as tall as the wall. " + Paint("It only comes to Shiganshina.", Orange))
                    .Text("<b>1. The wall:</b> it tears the back wall in two and roars through the hole. Every house flies away, and " + Paint("a house in flight kills", Orange) + ": be up on the wall or high above the roofs. Most heap up against the walls, and some pile up into " + Paint("twenty towers of rubble", Gold) + " in the town.")
                    .Text("<b>2. Its titans:</b> it waits outside and sends its own titans in, the Wallborn. They are rock: only the " + Paint("glowing nape", Gold) + " at the back of the neck can be cut. The big ones need more than one cut. Cut down enough of them (the line at the top counts).")
                    .Text("<b>3. Angry:</b> then it roars, the whole town shakes, and it comes in. Now you can beat it.")
                    .Text("<b>How to beat it:</b> it wears four slabs of the wall: on both shoulders, on its chest and on its back. Blades bounce off them.")
                    .Text("Put " + Paint("one hook into a slab and the other into a tower of rubble", Gold) + ", and hold on for two seconds. The slab is torn off and flies to the tower.")
                    .Text("Under each slab is a red wound. Only wounds can be cut. After 18 seconds it covers the wound again.")
                    .Text("At three quarters, half and a quarter of its health the quake comes again: all four slabs are back, it gets faster, and more Wallborn come in.")
                    .Header("Its attacks")
                    .Text("Its attacks " + Paint("come to where you are", Gold) + ": on the ground, on a roof, on a tower of rubble or up on the wall.")
                    .Text("<b>Houses:</b> it throws them at the circles.")
                    .Text("<b>Rocks from the sky:</b> it roars upwards, and rocks come down on the circles.")
                    .Text("<b>Stamp:</b> a very big circle around it. Be off the ground.")
                    .Text("<b>Fists:</b> both fists on the ground, three times. Each time a ring runs out over the ground. Be above it.")
                    .Text("<b>Claws:</b> they sweep over the ground in front of it. Go up high, or behind it.")
                    .Text("<b>Fire:</b> the fire in its chest sweeps over the ground from one side to the other. Leave the circles before it gets to them.")
                    .Text("<b>The bridge:</b> it leaps to one of the three bridges of the map, tears it out with its towers, jumps, and throws it down. Leave the very big circle. Then pieces fly out to all sides, and a ring runs out. When all three are gone it tears a keep out of the ground.")
                    .Text("<b>The run:</b> it puts its head down and runs at you. The circles show its way: get out of it, or be higher than 60 m.")
                    .Text("<b>Spikes:</b> it slams both hands down, and spikes of rock shoot out of the ground in rows. Stand between the rows, or be in the air.")
                    .Text(Small("While it is here it is night over Shiganshina, with the night sky of Utgard Keep. When it is beaten or sent away, the wall closes, the houses fly home and it is day again. The wall's shape and the night sky are read from your own game files, version 0.5.0. With another version it walks through the wall without tearing it, and the sky stays as it is."));
            else if (which == Beasts.Jack)
                p.Text("A giant who lives in the giant house, far out in the forest. " + Paint("He only comes in the Better Titan Forest.", Orange) + " Summon him, then press Take me there: you stand in front of his door while he wakes up.")
                    .Text("<b>1. The axe.</b> Cut the " + Paint("glowing notch in both his boots", Gold) + ". Then he sways like a tree. Put " + Paint("both hooks into him", Gold) + " from a bit further away and hold on: you pull him over. TIMBER! While he lies there, cut his nape.")
                    .Text("If nobody pulls him over in 9 seconds he stands firm again. Every fall costs him a sixth of his health.")
                    .Text("<b>2. The chainsaw,</b> from half of his health on. He rages, all the trees shake, and he starts his saw. Cut open his " + Paint("three red cans of fuel", Gold) + ": one on each hip and one on his back. Now he is soaked. Hit his " + Paint("chainsaw", Gold) + ": the sparks set him on fire.")
                    .Text("Most of the time he burns, runs around and falls: you have won.")
                    .Text("<b>3. The forest burns.</b> Sometimes he gets up again, sets the whole forest on fire and takes the axe AND the saw, with all his health. Now he is too hot to be cut. Look for the " + Paint("trees with a glowing ring", Gold) + ": put both hooks into one, hold on, and it falls on him if he is close enough. Three trees bury him, four on hard.")
                    .Choice("His third phase", Beasts.ThirdModes, () => Beasts.Third, i => Beasts.Third = i).Inputs(ChoiceInput.Cycle | ChoiceInput.Dropdown).Id("JackThird").Tip("The setting of the host counts.")
                    .Header("His attacks")
                    .Text("<b>Trees:</b> the ones he cuts are really gone until the fight is over. A falling tree kills. Get out from under it.")
                    .Text("<b>Axe throw:</b> it spins at you, spikes come out of the ground where it hits, and a ring runs out. Then it flies back to him: do not stand in its way.")
                    .Text("<b>Tree spear:</b> he throws a whole tree at the big circle.")
                    .Text("<b>Rolling logs:</b> they come at you in a fan. Go up.")
                    .Text("<b>Whirl and split:</b> when you are close. Go up high, or away from in front of him.")
                    .Text("<b>With the saw:</b> he runs you down and every tree in his way falls. He kicks trees that bounce three times. He swings the saw low and high, saws up the ground so that stones fly, and jumps with the saw first.")
                    .Text("<b>With both:</b> the axe flies around him, three rings of fire run over the ground, and a stamp shakes fire out of the trees.")
                    .Text(Small("Everyone in the fight needs 1.44 or newer. The trees are the ones of your own game."));
            else if (which == Beasts.Samurai)
                p.Text("The ghost of a giant swordsman. " + Paint("Blades go right through him", Orange) + " while his guard is up.")
                    .Text("<b>How to beat him:</b> it is a duel. Stay close when he lifts his sword over you. When it says " + Paint("NOW!", Gold) + " swing as hard as you can. That breaks his guard, and you can cut him for a few seconds.")
                    .Text("<b>Later there are four of him.</b> Only the real one has a shadow on the ground. Cut that one. A wrong one just laughs at you.")
                    .Header("His attacks")
                    .Text("<b>The strike:</b> swing back in time, or be far away when it comes down.")
                    .Text("<b>Behind you:</b> he is gone, and a moment later he stands behind you. Move on.");
            else
                p.Text("A giant spider that comes down on a thread.")
                    .Text("<b>1.</b> Cut her 4 front legs, the ones with the red bands. A cut leg falls off.")
                    .Text("<b>2.</b> Then cut the red mark on her back. At half health two legs grow back.")
                    .Header("Her attacks")
                    .Text("<b>Webs:</b> they do not kill, but you can hardly move for 6 seconds. Then she jumps on you.")
                    .Text("<b>Pounce:</b> she jumps to the big circle. Leave it.")
                    .Text("<b>Leg stabs:</b> when you are close, spikes come down on the small circles.")
                    .Text("<b>Poison:</b> green pools that stay for 9 seconds. Do not land in them.")
                    .Text("<b>Roofs:</b> she jumps on a roof and shoots webs from up there.");
            p.Text("<b>One hit and you are dead.</b> Harder cuts do more damage, with no limit.")
                .Header("Reward")
                .Text(BossPay(which + 2, ", also those who did not get a cut in"))
                .Text(Small("It has more health when more players have DoggoLeveling. Broken houses and trees come back after a while. Everyone needs 1.33 or newer, or they see something else than you."));
        }

        /// <summary>The commander of the camp: see Rebels.cs.</summary>
        private static void RuskPage(PageBuilder p)
        {
            const EntryFlags host = EntryFlags.MasterOnly | EntryFlags.InRoomOnly;
            p.Text(Frost.Status).Id("BossStatus")
                .Trigger("Go and listen to Captain Rusk", () => Frost.Summon(Frost.Commander), "Start").Flags(host).When(() => !Frost.Here).Tip("Takes everybody to the parade ground.")
                .Trigger("Send her away", () => Frost.Dismiss(), "Send away").Flags(host).When(() => Frost.Here)
                .Trigger("Take me there", () => Frost.GoThere(), "Go").When(() => Rebels.Here)
                .Header("How to beat her")
                .Text("The bell of Foxwood Camp rings. Her soldiers come out of their houses, and she comes out on the balcony of the office. Then she speaks: somebody ate her plum cake. She thinks it was you. " + Paint("Only on the Training map.", Orange) + " If the camp is off, it is switched on first.")
                .Text("<b>1. Her soldiers:</b> 24 of them, and 8 more for every other player. Each has a " + Paint("health bar", Gold) + ": two or three cuts, or two bullets. One strong cut of 1,000 is enough. A hit also stops their strike.")
                .Text("They lift their sword before they strike: step back, or go up. Only four at once go for the same player.")
                .Text("<b>The pistol:</b> in this fight your " + Paint("flare gun is a pistol", Gold) + ". 8 shots. To reload, point it at the ground for 2 seconds, or refill your gas or blades.")
                .Text("<b>2. Captain Rusk:</b> her coat is too thick for blades and bullets, until she " + Paint("staggers", Gold) + ". Then hit her as hard as you can.")
                .Text("Make her stagger: " + Paint("dodge her lunge", Gold) + ", or shoot the " + Paint("three brass buckles", Gold) + " off her coat.")
                .Header("Her attacks")
                .Text("<b>Lunge:</b> a red strip on the ground shows her way. Get out of it.")
                .Text("<b>Pistol:</b> a red line follows you, then it stands still, and she shoots. Move to the side at that moment. Below half of her health she shoots three times.")
                .Text("<b>Help:</b> twice she points and calls six more soldiers.")
                .Text("<b>One hit and you are dead</b>, but you come back to the yard. Harder cuts do more damage, with no limit.")
                .Header("Reward")
                .Text(BossPay(Frost.Commander, ", also those who did not hit her"))
                .Text(Small("Everyone in the fight needs 1.94 or newer. Quest and PC players can fight together."));
        }

        /// <summary>The real Beast Titan of the game: see BeastTitan.cs.</summary>
        private static void ApePage(PageBuilder p)
        {
            const EntryFlags host = EntryFlags.MasterOnly | EntryFlags.InRoomOnly;
            p.Text(Frost.Status).Id("BossStatus")
                .Trigger("Summon the Beast Titan", () => Frost.Summon(Frost.BeastTitan), "Summon").Flags(host).When(() => !Frost.Taken(Frost.BeastTitan)).Tip("On every normal map, in every version of the game. PC and Quest players see the same fight.")
                .Trigger("Send him away", () => Frost.DismissOne(Frost.BeastTitan), "Send away").Flags(host).When(() => Kit.Is(Frost.BeastTitan - Frost.BeastTitan))
                .Trigger("Take me there", () => Frost.GoThere(), "Go").When(() => Ape.Here)
                .Text("Or with a flare: press B with the flare gun in your hand until its ring is " + Paint("brown", Orange) + ", and shoot. He comes 3 seconds later. A " + Paint("green", Green) + " flare sends him away. Only the host's flares do this.")
                .Header("Tell him what to do").When(() => Ape.Here)
                .Trigger("Come to me", () => Ape.Order(-1), "Come").Flags(host).When(() => Ape.Here)
                .Trigger("Slam the ground", () => Ape.Order(Ape.Slam), "Slam").Flags(host).When(() => Ape.Here)
                .Trigger("Swing his arms", () => Ape.Order(Ape.Sweep), "Swing").Flags(host).When(() => Ape.Here)
                .Trigger("Snatch upwards", () => Ape.Order(Ape.Grab), "Snatch").Flags(host).When(() => Ape.Here)
                .Trigger("Throw something", () => Ape.Order(Ape.Pick), "Throw").Flags(host).When(() => Ape.Here)
                .Header("How to beat him")
                .Text("He is 22 metres tall and has 7,000 health, and " + Paint("75% more for every other player", Gold) + " who has DoggoLeveling. Every cut hurts him, wherever it lands, and harder cuts do more damage, with no limit.")
                .Text("<b>Arms and legs:</b> a " + Paint("cut of 1,000 or more", Gold) + " takes off an arm or a leg, and so do a few weaker ones on the same spot. They grow back after a while, and he throws the ones that lie around. Without his right arm he throws with his left. Without both legs he is down: then " + Paint("only his nape counts", Orange) + ", and he holds a hand over it. Cut that hand off first.")
                .Text("<b>His eyes:</b> a cut like that across his eyes stops him for a while.")
                .Text("<b>Round two:</b> the first time his health is gone he falls down and calls " + Paint("four titans", Orange) + ". While he is down you can cut his nape, once his hand is off it: that health he won't have in round two. When the titans are dead, he gets up with all of his limbs. Now beat him for good.")
                .Header("His attacks")
                .Text("<b>Slam:</b> both fists come down when you are close to him on the ground.")
                .Text("<b>Sweep:</b> an arm goes along the ground, wide. Go up, or get behind him.")
                .Text("<b>Snatch:</b> when you are close and high up, he reaches for you.")
                .Text("<b>Rocks:</b> when you are far away. He tears a boulder out of the ground and throws it, or crushes it and throws the rubble. Move to the side when he throws.")
                .Text("<b>His own limbs:</b> he picks up an arm or a leg you cut off, and throws that.")
                .Text("<b>One hit and you are dead.</b>")
                .Header("Reward")
                .Text(BossPay(Frost.BeastTitan, ""))
                .Header("Credit")
                .Text(Ape.Credit)
                .Text(Small("Everyone in the fight needs 1.86 or newer."));
        }

        /// <summary>The Attack Titan: see AttackTitan.cs.</summary>
        private static void ErenPage(PageBuilder p)
        {
            const EntryFlags host = EntryFlags.MasterOnly | EntryFlags.InRoomOnly;
            p.Text(Frost.Status).Id("BossStatus")
                .Trigger("Summon the Attack Titan", () => Frost.Summon(Frost.AttackTitan), "Summon").Flags(host).When(() => !Frost.Taken(Frost.AttackTitan)).Tip("On every normal map, in every version of the game. PC and Quest players see the same fight.")
                .Trigger("Send him away", () => Frost.DismissOne(Frost.AttackTitan), "Send away").Flags(host).When(() => Kit.Is(Frost.AttackTitan - Frost.BeastTitan))
                .Trigger("Take me there", () => Frost.GoThere(), "Go").When(() => Eren.Here)
                .Text("Or with a flare: press B with the flare gun in your hand until its ring is " + Paint("gold", Gold) + ", and shoot. He comes 3 seconds later. A " + Paint("green", Green) + " flare sends him away. Only the host's flares do this.")
                .Header("Tell him what to do").When(() => Eren.Here)
                .Trigger("Come to me", () => Eren.Order(-1), "Come").Flags(host).When(() => Eren.Here)
                .Trigger("Haymaker", () => Eren.Order(Eren.Hook), "Punch").Flags(host).When(() => Eren.Here)
                .Trigger("Jab, cross and hook", () => Eren.Order(Eren.Combo), "Combo").Flags(host).When(() => Eren.Here)
                .Trigger("Shoulder charge", () => Eren.Order(Eren.Charge), "Charge").Flags(host).When(() => Eren.Here)
                .Trigger("Both fists into the ground", () => Eren.Order(Eren.Hammer), "Slam").Flags(host).When(() => Eren.Here)
                .Trigger("Spinning kick", () => Eren.Order(Eren.Spin), "Kick").Flags(host).When(() => Eren.Here)
                .Trigger("Flying kick", () => Eren.Order(Eren.Jump), "Jump").Flags(host).When(() => Eren.Here)
                .Trigger("Stomp", () => Eren.Order(Eren.Stomp), "Stomp").Flags(host).When(() => Eren.Here)
                .Header("How to beat him")
                .Text("He is 22 metres tall, and it is three fights in one. You have " + Paint("7 minutes", Gold) + ". Every player more makes it a bit longer.")
                .Text("<b>1. His legs.</b> Cut his legs " + Paint("5 times", Gold) + " and he falls.")
                .Text("<b>2. Crystal.</b> He gets up with hard crystal on his calves, his ankles and his nape. Hit one leg 3 times with " + Paint("1,100 or more", Gold) + ": come fast. Weaker hits do nothing. Then the leg is bare: cut it " + Paint("5 to 10 times in 25 seconds", Orange) + ", or it gets hard again. He does not limp then: he gets wilder. Then the other leg. He falls, and " + Paint("one hit of 1,100 or more on his nape", Orange) + " breaks the last crystal. A thunder spear can do that too. A weaker hit does not: he stands up and his legs heal slowly. Until they are hard again, cut a leg 3 times and he falls again, or hit his nape while he stands.")
                .Text("<b>3. Berserk.</b> When the nape breaks, a blast throws everyone away. Glowing lines run over his body, he is much faster and hits " + Paint("3 to 6 times in a row", Orange) + ". He does not go down by himself: do " + Paint("5,000 damage to his legs", Gold) + ", and 1,500 more for each other player in the server. Then " + Paint("his back glows below the nape", Orange) + ": only that counts, for 6 seconds.")
                .Text("<b>Nobody hits him for a minute?</b> Then he gets slow, until somebody has hit him again.")
                .Header("His attacks")
                .Text("<b>On the ground near him:</b> he stomps, sweeps a leg around, and brings both fists down. The wave throws you back. Go up.")
                .Text("<b>In front of him in the air:</b> jab, cross and hook, a haymaker, an uppercut, a heel kick and a spinning kick. Get behind him. Even a near miss throws you back.")
                .Text("<b>20 to 35 metres away:</b> a flying kick or a shoulder charge. He ducks first: then move to the side.")
                .Text("<b>While he is berserk:</b> five fast punches and a great one. Five new attacks too: six fists into the ground, a great leap, a bite, the back of his fist, and a rock he throws at you. Waves and fire run over the ground.")
                .Text("<b>One hit and you are dead.</b>")
                .Header("Reward")
                .Text(BossPay(Frost.AttackTitan, ""))
                .Header("Credit")
                .Text(Eren.Credit)
                .Text(Small("Everyone in the fight needs 1.93 or newer."));
        }

        /// <summary>The Rod Reiss Titan and the two Founding Titans: all on one kind of page.</summary>
        private static void GiantPage(PageBuilder p, int which, string flare, string ink, string credit)
        {
            const EntryFlags host = EntryFlags.MasterOnly | EntryFlags.InRoomOnly;
            p.Text(Frost.Status).Id("BossStatus")
                .Trigger("Summon the " + BossName(which), () => Frost.Summon(which), "Summon").Flags(host).When(() => !Frost.Taken(which)).Tip("On every normal map.")
                .Trigger("Send it away", () => Frost.DismissOne(which), "Send away").Flags(host).When(() => Kit.Is(which - Frost.BeastTitan))
                .Trigger("Take me there", () => Frost.GoThere(), "Go").When(() => Kit.Is(which - Frost.BeastTitan))
                .Text(() => "The orange flare calls: " + Paint(Kit.Giants[Kit.Giant], Gold)).Id("GiantWho")
                .Trigger("Choose this one for the flare", () => Kit.Giant = which - Frost.RodTitan, "Choose").When(() => Kit.GiantNow != which)
                .Text("Or with a flare: press B with the flare gun in your hand until its ring is " + Paint(flare, ink) + ", and shoot. Rod Reiss, Ymir and Eren share it, and only one of them can be here at a time. A " + Paint("green", Green) + " flare sends it away. Only the host's flares do this.")
                .Header("How to beat it")
                .Text(BossText(which))
                .Text("You have 12 minutes. <b>If it gets you, you are dead.</b>")
                .Header("Reward")
                .Text(BossPay(which, ""))
                .Header("Credit")
                .Text(credit)
                .Text(Small("Everyone in the fight needs 1.97 or newer."));
        }
        private static string BossText(int which) => QuestMenu.TextOf(which);

        /// <summary>The Colossal Titan: see ColossalTitan.cs.</summary>
        private static void ColossalPage(PageBuilder p)
        {
            const EntryFlags host = EntryFlags.MasterOnly | EntryFlags.InRoomOnly;
            p.Text(Frost.Status).Id("BossStatus")
                .Trigger("Summon the Colossal Titan", () => Frost.Summon(Frost.ColossalTitan), "Summon").Flags(host).When(() => !Frost.Taken(Frost.ColossalTitan)).Tip("On every normal map. Keep away: he comes with an explosion.")
                .Trigger("Send him away", () => Frost.DismissOne(Frost.ColossalTitan), "Send away").Flags(host).When(() => Kit.Is(Frost.ColossalTitan - Frost.BeastTitan))
                .Trigger("Take me there", () => Frost.GoThere(), "Go").When(() => Colossal.Here)
                .Text("Or with a flare: press B with the flare gun in your hand until its ring is " + Paint("pink", "#FF5CA8") + ", and shoot. He comes 3 seconds later. A " + Paint("green", Green) + " flare sends him away. Only the host's flares do this.")
                .Header("How to beat him")
                .Text("He is " + Paint("107 metres tall", Gold) + ". Hook on to him, climb up his back, and " + Paint("cut his nape", Gold) + ". Or cut his ankles until he falls on his knees: then it is only half as high, he keeps still, and your cuts do " + Paint("two and a half times as much", Gold) + ". Nothing else of him can be hurt.")
                .Text("He often lets out " + Paint("hot steam", Orange) + ", and short gusts of it. Get off him, or you burn. He explodes when he comes, and " + Paint("twice more", Orange) + ": he glows, and you have 5 seconds to get 60 metres away. Further out it doesn't kill, but it throws you far.")
                .Text("<b>His last attack</b> comes when he has less than 15% health. Smoke hides him. After 10 seconds it glows orange, and 10 seconds later all of it explodes: get " + Paint("more than 130 metres away", Orange) + ". Then he falls on his knees, and you can finish him.")
                .Header("What he does")
                .Text("He is slow, but when his feet or fists come down, " + Paint("waves run over the ground and rocks rain down", Orange) + ". Stay in the air. Wide sweeps low over the ground, kicks through houses, claps and grabs for those who fly, and burning rubble for those who are far away. With less than 60% health he gets faster.")
                .Text("In Shiganshina he tears houses out of the town and throws them. An " + Paint("orange circle on the ground", Orange) + " shows where one lands: get out of it.")
                .Header("Health")
                .Text("You have 12 minutes. <b>If he gets you, you are dead.</b>")
                .Header("Reward")
                .Text(BossPay(Frost.ColossalTitan, ""))
                .Header("Credit")
                .Text(Colossal.Credit)
                .Text(Small("Everyone in the fight needs 1.93 or newer."));
        }

        /// <summary>The Jaw Titan: see JawTitan.cs.</summary>
        private static void JawPage(PageBuilder p)
        {
            const EntryFlags host = EntryFlags.MasterOnly | EntryFlags.InRoomOnly;
            p.Text(Frost.Status).Id("BossStatus")
                .Text(() => "Who comes: " + Paint(Jaw.Who[Jaw.Picked], Gold)).Id("JawWho")
                .Trigger("Porco", () => Jaw.Picked = Jaw.Porco, "Choose").When(() => Jaw.Picked != Jaw.Porco).Tip("Runs on all fours, climbs, leaps and bites.")
                .Trigger("Falco", () => Jaw.Picked = Jaw.Falco, "Choose").When(() => Jaw.Picked != Jaw.Falco).Tip("Flies, dives with his claws, blows you away.")
                .Trigger("Summon the Jaw Titan", () => Frost.Summon(Frost.JawTitan), "Summon").Flags(host).When(() => !Frost.Taken(Frost.JawTitan)).Tip("On every normal map. PC and Quest players see the same fight.")
                .Trigger("Send him away", () => Frost.DismissOne(Frost.JawTitan), "Send away").Flags(host).When(() => Kit.Is(Frost.JawTitan - Frost.BeastTitan))
                .Trigger("Take me there", () => Frost.GoThere(), "Go").When(() => Jaw.Here)
                .Text("Or with a flare: press B with the flare gun in your hand until its ring is " + Paint("blue", "#3C96FF") + ", and shoot. The one you chose comes 3 seconds later. A " + Paint("green", Green) + " flare sends him away. Only the host's flares do this.")
                .Header("Porco")
                .Text("Small and very fast. He bites and claws when you are near, and " + Paint("his mask is too hard to cut", Orange) + ". Then he jumps onto a tree or a wall, growls, and leaps at you: move to the side.")
                .Text("Cut his arms and legs until he falls. Or better: " + Paint("cut him with 300 or more while he hangs or flies", Gold) + ", and he falls at once. Then cut his nape.")
                .Header("Falco")
                .Text("He circles above you and " + Paint("dives with his claws first", Orange) + ". When he stops in the air, his wings blow you away. After a few times he lands to rest.")
                .Text("Cut him, " + Paint("his wings most of all", Gold) + ", and he crashes. Then cut his nape.")
                .Header("Both")
                .Text("At half of the health of his nape he gets furious. <b>If he gets you, you are dead.</b>")
                .Header("Reward")
                .Text(BossPay(Frost.JawTitan, ""))
                .Header("Credit")
                .Text(Jaw.Credit)
                .Text(Small("Everyone in the fight needs 1.93 or newer."));
        }

        // ---- hard bosses, two at once, the boss rush, trophies ----

        private static int pairWith;
        internal const string HardArmoured = "The game's own Armoured Titan, called by the host's black flare. Hard: he wears his armour, as in Fight for Shiganshina. Break the plates of a leg with thunder spears, cut behind his knee until he goes down, put 3 spears in his nape, then cut it. Everyone with the mod gets thunder spears while he is here.";
        private static string HardOnes() { string s = ""; for (int i = 0; i < DoggoLeveling.Records.Stats.Length; i++) if (Frost.HardOf(i)) s += (s.Length > 0 ? ", " : "") + BossName(i); return s.Length > 0 ? s : "none"; }
        /// <summary>What hard changes for this boss.</summary>
        internal static string HardText(int c) => c == Frost.AttackTitan ? "Hard: he goes berserk." : c == Frost.JawTitan ? "Normal: he roars before he leaps at you. Hard: much faster, and he leaps to where you are going." : c == Frost.ColossalTitan ? "Normal: half the health, less steam. Hard: far bigger explosions, much more smoke." : c > Frost.ColossalTitan ? "Hard: twice the health, faster, and less warning." : "Hard: twice the health, faster.";
        internal static string BossName(int i) => i == Frost.FounderTitan ? Founder.Name : i == Frost.YmirTitan ? Ymir.Name : i == Frost.RodTitan ? Rod.Name : i == Frost.ColossalTitan ? Colossal.Name : i == Frost.JawTitan ? Jaw.Name : i == Frost.AttackTitan ? Eren.Name : i == Frost.BeastTitan ? Ape.Name : i == Frost.Commander ? Rebels.Name : i < 2 ? Frost.Names[i] : Beasts.Name(i - 2);
        internal static string BossStat(int i) => i == Frost.FounderTitan ? Founder.Stat : i == Frost.YmirTitan ? Ymir.Stat : i == Frost.RodTitan ? Rod.Stat : i == Frost.ColossalTitan ? Colossal.Stat : i == Frost.JawTitan ? Jaw.Stat : i == Frost.AttackTitan ? Eren.Stat : i == Frost.BeastTitan ? Ape.Stat : i == Frost.Commander ? Rebels.Stat : i == 0 ? "frost" : i == 1 ? "mountain" : Beasts.Stat(i - 2);

        private static void BossesPage(MenuBuilder menu, PageBuilder p)
        {
            const EntryFlags host = EntryFlags.MasterOnly | EntryFlags.InRoomOnly;
            var beasts = new string[Beasts.Count - 2];       // the Wall Ripper and the Giant Lumberjack come alone
            for (int i = 0; i < beasts.Length; i++) beasts[i] = Beasts.Name(i);
            Banner(p, "frost");
            // who is here now: only there while a boss is
            Func<bool> none = () => !Frost.Here && !Frost.Rushing;
            p.Text(() => Paint("HERE NOW", Green) + "   " + Frost.Status()).Id("BossNow").When(() => !none())
                .Trigger("Take me to it", () => { if (Gym.Inside) Gym.Leave(); Frost.GoThere(); }, "Go").Id("BossGo").When(() => !none())
                .Trigger("Send it away", () => { if (Frost.Rushing) Frost.BossRush(); else Frost.Dismiss(); }, "Send away").Flags(host).Id("BossAway").When(() => !none())
                .Text(() => Small(!Photon.Pun.PhotonNetwork.InRoom ? "You are in no server. Host one first, it can be a private one." : Games.Host ? "Press Summon. You have 5 minutes, and every time the boss kills somebody costs 30 seconds." : "Only the host can summon a boss.")).Id("BossNone").When(none)
                .Text(() => Paint("Hard bosses: ", Orange) + HardOnes()).Id("HardList")
                .Trigger("Hard or normal: " + "the boss you chose last", () => { int k = Mathf.Clamp(Progress.Get("set_lastboss"), 0, DoggoLeveling.Records.Stats.Length - 1); Frost.SetHard(k, !Frost.HardOf(k)); }, "Change").Id("HardOn").Tip("Every boss has its own switch. Hard: more health, faster or with new attacks. It pays twice as much, and a golden trophy. In the menu from Quest it is beside each boss.")
                .Trigger("Armoured Titan of the black flare: hard or normal", () => Frost.SetHardArmoured(!Frost.HardOf(Frost.Armoured)), "Change").Id("HardArmoured").Tip(HardArmoured)
                .Text(() => (Shigan.Hard ? Paint("HERE NOW", Green) + "   " + Shigan.HardStatus() + "\n" : "") + Paint(Frost.HardOf(Frost.Armoured) ? "Hard. " : "Normal. ", Orange) + (Progress.Get("hard_armoured") > 0 ? Paint($"Beaten {Progress.Get("hard_armoured"):N0}x on hard. ", Gold) : "") + Small(HardArmoured)).Id("HardArmouredAbout")
                .SubPage("Boss rush and two at once", "bossrush").Pic("i_rush").Id("ToRush")
                .SubPage("Trophies, best times and the clock", "trophies").Pic("i_stats").Id("ToTrophies")
                .SubPage("Better bosses: a new look for the game's own", "betterbosses").Pic("i_custom").Id("ToLooks");
            var lines = new[]
            {
                "Break its 7 ice plates, then cut the glowing core in its nape.",
                "60 metres tall, with a forest on its back. Cut the 4 knots of roots on its elbows and knees, then its nape. Let go of it when the sap lights up!",
                "He swings through nine jungle trees and throws bananas. Cut the 4 golden rings on his wrists and ankles, then the red jewel in his crown.",
                "A giant bird. It dives, shoots feathers and calls lightning. Cut both wings, its tail and its crest, then the storm stone on its back.",
                "It swims under the ground: watch the dust. Cut its 4 glowing rings when it is out, then the purple stone on its tail.",
                "A giant spider. Her webs make you slow, then she jumps on you. Cut her 4 legs with the red bands, then the red mark on her back.",
                "Your blades do nothing to it. It spits barrels of powder: hit one, and it flies back into its mouth. The harder, the better.",
                "It burns, so nothing can cut it. Stand behind a pillar of ice: it crashes into it and its fire goes out. Then cut the stone on it.",
                "A memory game: its five runes light up one after the other. When it is on its knees, cut them in the same order.",
                "A duel: blades go through him. Stay close when he lifts his sword, and swing hard when it says NOW! Then you can cut him.",
                "It tears the back wall in two and waits outside. First cut the glowing napes of its titans, then tear its slabs off with your hooks.",
                "He sleeps in the giant house. Cut the glowing notch in both his boots, then pull a burning tree down on him.",
                "The bell rings, she speaks, and all her soldiers come: two or three hits for each. Your flare gun is a pistol. Dodge her lunge, or shoot the three buckles off her coat.",
                "The real one of the game. Cut off his arms and legs, and stay away when he throws. Or shoot a brown flare to call him.",
                "A boxer in three parts: cut his legs, break his crystal with hits of 1,100, then he goes berserk. Or shoot a golden flare to call him.",
                "Small and fast, and you choose who comes: Porco climbs, leaps and bites, Falco flies and dives. Or shoot a blue flare to call him.",
                "107 metres tall. Climb him and cut his nape, and get off him when he steams. Or shoot a pink flare to call him.",
                "The burning giant. He crawls, and the air around him is hot. When he rises up, hit his open belly. Or shoot an orange flare to call him.",
                "80 metres tall and silent. She makes spikes of bone grow out of the ground. Or shoot an orange flare to call her.",
                "260 metres long. Run along his spine to his nape, and jump when the spikes stand up. Or shoot an orange flare to call him."
            };
            var pages = new[] { "frost", "mountain", "monkey", "roc", "wyrm", "widow", "kraken", "ember", "golem", "samurai", "ripper", "jack", "rusk", "ape", "eren", "jaw", "colossal", "rod", "ymir", "founder" };
            var groups = new[] { new[] { 0, 1, 13, 14, 15, 16, 17, 18, 19 }, new[] { 2, 8, 9 }, new[] { 3, 4, 5, 6, 7 }, new[] { 10, 11, 12 } };
            var titles = new[] { "Titans", "Giants", "Beasts", "Only on one map" };
            var where = new Dictionary<int, string> { { 10, "Shiganshina" }, { 11, "Better Titan Forest" }, { 12, "Training" } };
            for (int g = 0; g < groups.Length; g++)
            {
                p.Header(Paint(titles[g], kindColours[g == 0 ? 5 : g == 1 ? 3 : g == 2 ? 2 : 1])).Id("BossKind" + g);
                foreach (int b in groups[g])
                {
                    int k = b;
                    string name = where.TryGetValue(k, out var map) ? $"<b>{BossName(k)}</b>  {Small(map)}" : $"<b>{BossName(k)}</b>";
                    p.Trigger(name, () => { Progress.Put("set_lastboss", k); Frost.Summon(k); }, "Summon").Flags(host).Id("Call" + k).When(() => !Frost.Taken(k) && !Frost.Rushing);
                    if (k < 2) p.Pic(k == 0 ? "i_frost" : "i_mountain");
                    p.Text(() =>
                    {
                        int n = Progress.Get(BossStat(k)), hard = Progress.Get("hard_" + BossStat(k));
                        string time = Records.Line(k);
                        return (n == 0 ? "" : Paint($"Beaten {n:N0}x", Gold) + (hard > 0 ? Paint($", {hard:N0}x on hard", Orange) : "") + (time.Length > 0 ? "   " + time : "") + "\n") + Small(lines[k]);
                    }).Id("CallAbout" + k)
                        .SubPage(Small("     Its attacks and how to beat it"), pages[k]).Id("CallHow" + k);
                }
            }
            p.Text(Warning("One hit and you are dead. Every player needs DoggoLeveling."));

            var q = menu.Page("bossrush", "Boss rush and two at once");
            q.Text(Frost.Status).Id("RushStatus")
                .Header("Two at once")
                .Text("The one you pick, and the Frost Titan next to it. Both have a bit less health. You get the reward for both.")
                .Choice("The other one", beasts, () => pairWith, i => pairWith = i).Inputs(ChoiceInput.Cycle | ChoiceInput.Dropdown).Id("PairWith").Flags(host)
                .Trigger("Summon both", () => Frost.SummonPair(2 + pairWith), "Summon").Flags(host).Id("Pair").When(() => !Frost.Here)
                .Header("Boss rush")
                .Text("Nine bosses, one after the other, with less health than normal. The clock runs until the last one is beaten. You get half of the reward for each, and " + Paint(N(Worth.Rush) + " coins and XP", Gold) + " more at the end. Twice as much on hard.")
                .Status("Your best time", () => Progress.Get("rush_best") > 0 ? $"{Progress.Get("rush_best") / 60}:{Progress.Get("rush_best") % 60:00}" : "none yet").Id("RushBest")
                .Trigger("Start the boss rush", () => Frost.BossRush(), "Start").Flags(host).Id("RushStart").When(() => !Frost.Rushing)
                .Trigger("Stop the boss rush", () => Frost.BossRush(), "Stop").Flags(host).Id("RushStop").When(() => Frost.Rushing)
                .Trigger("Send it away", () => Frost.Dismiss(), "Send away").Flags(host).When(() => Frost.Here && !Frost.Rushing);

            p = menu.Page("trophies", "Trophies and best times");
            p.Header("The clock")
                .Text("You have " + Paint("5 minutes", Gold) + " for each boss, 7 for the Attack Titan, 12 for the Colossal Titan and the three after him. The time runs on the handle of your sword, where the game shows its own. " + Paint("Every time the boss kills somebody costs 30 seconds", Orange) + ", with the Beast Titan and the Jaw Titan 1 minute. When it is over the boss goes away.").Id("ClockRule")
                .Choice("Colour of the timer", Records.Colours, Records.TimerColour, Records.SetTimerColour).Id("TimerColour")
                .Choice("Colour of the kills", Records.Colours, Records.KillsColour, Records.SetKillsColour).Id("KillsColour")
                .Text(Small("Your best time for each boss is kept: alone, together, and on hard. A gold star = you did it without dying. It doesn't count in the boss rush, with two at once, or if you missed more than half of the fight.")).Id("ClockInfo");
            for (int i = 0; i < Records.Stats.Length; i++) { int k = i; p.Status(BossName(k), () => Records.Line(k)).Id("Best" + k).When(() => Records.Line(k).Length > 0); }
            p.Status("Last fight", () => Records.Last).Id("LastFight").When(() => Records.Last.Length > 0);
            p.Header("World records").Text(Small("The best time of anyone you have met, and of anyone they have met: there is no server for this mod, so records go from player to player.")).Id("WorldInfo");
            for (int i = 0; i < Records.Stats.Length; i++) { int k = i; p.Text(() => $"<b>{BossName(k)}</b>\n" + Records.Table(k)).Id("World" + k).When(() => Enumerable.Range(0, 4).Any(j => WorldTimes.Time_(k * 4 + j) > 0)); }
            p.Header("Trophies");
            for (int i = 0; i <= Frost.FounderTitan; i++)
            {
                int k = i;
                p.Status(BossName(k), () =>
                {
                    int n = Progress.Get(BossStat(k)), hard = Progress.Get("hard_" + BossStat(k));
                    return n == 0 ? Paint("not beaten yet", Grey) : Paint($"beaten {n:N0}x", Gold) + (hard > 0 ? "   " + Paint($"hard {hard:N0}x", Orange) : "");
                }).Id("Trophy" + k);
            }
            p.Status("Armoured Titan", () => { int hard = Progress.Get("hard_armoured"); return hard == 0 ? Paint("not beaten on hard yet", Grey) : Paint($"hard {hard:N0}x", Orange); }).Id("TrophyArmoured");
            p.Text(Warning("Every player needs DoggoLeveling 1.33 or newer."));
        }

        // ---- quests, skills, prestige ----

        private static void QuestPage(PageBuilder p)
        {
            p.Header("Quests for today");
            for (int i = 0; i < Extra.Quests; i++)
            {
                int k = i;
                if (k == 3) p.Header("Quest for this week");
                p.Text(() => $"{Extra.QuestText(k)}  {Paint(Extra.QuestDone(k) ? "done" : $"+{Extra.QuestCoins(k):N0} coins and XP", Extra.QuestDone(k) ? Green : Gold)}").Id("QuestText" + k)
                    .Progress("Done", () => Extra.QuestHave(k) / (float)Extra.QuestGoal(k), () => $"{Extra.QuestHave(k):N0} / {Extra.QuestGoal(k):N0}").Id("Quest" + k);
            }
            p.Header("Skills")
                .Text(() => $"You have {Paint(Mathf.Max(0, Extra.Points).ToString(), Gold)} points. One for every 2 levels up to level 50, and 25 for each prestige.").Id("SkillPoints");
            for (int t = 0; t < Extra.Trees.Length; t++)
            {
                int k = t;
                p.Trigger(Extra.Trees[k], () => Extra.SkillBuy(k), "Next step").Id("Skill" + k).When(() => Extra.Skill(k) < Extra.Nodes)
                    .Status(Extra.Trees[k], () => Paint("All of it", Green)).Id("SkillFull" + k).When(() => Extra.Skill(k) >= Extra.Nodes)
                    .Text(() => Small($"{Extra.Skill(k)} of {Extra.Nodes}. " + (Extra.Skill(k) > 0 ? "Now: " + Extra.NodeTexts[k][Extra.Skill(k) - 1] + ". " : "") + (Extra.Skill(k) < Extra.Nodes ? $"Next, for {Extra.Skill(k) + 1} points: {Extra.NodeTexts[k][Extra.Skill(k)]}." : ""))).Id("SkillText" + k);
            }
            p.Trigger("Take all skill points back", () => Extra.SkillReset(), "Take back").Tip("Costs nothing.")
                .Text(Small("Skills work in the dungeon and on coins, so they never touch the leaderboard."))
                .Header("Prestige")
                .Status("Stars", () => $"{Extra.Prestige} / {Extra.PrestigeMost}").Id("Stars")
                .Text($"From level {Extra.PrestigeLevel} you can start at level 1 again. You get 10% more coins and XP for ever, {N(Worth.Prestige)} coins, 25 skill points and a star that others see. You keep everything else.")
                .Trigger("Prestige", () => Extra.PrestigeUp(), "Do it").Confirm("Start at level 1 again? You keep your coins, perks and everything you bought.")
                    .EnabledWhen(() => Progress.Level >= Extra.PrestigeLevel && Extra.Prestige < Extra.PrestigeMost, $"You need level {Extra.PrestigeLevel}");
        }

        // ---- hats, trails, kill effects, titles ----

        private static void StylePage(MenuBuilder menu, PageBuilder p)
        {
            p.Text("Players with DoggoLeveling 1.32 see your hat, your trail, your kill effect and your title. You see your own trail and kill effect.");
            for (int i = 0; i < Extra.Kinds.Length; i++)
            {
                int kind = i;
                p.SubPage(Extra.Kinds[kind], "style" + kind);
                var q = menu.Page("style" + kind, Extra.Kinds[kind]);
                if (kind == Extra.Title) q.Text(Small("Titles cost nothing: you earn them."));
                for (int k = 1; k < Extra.Looks[kind].Length; k++)
                {
                    int at = k;
                    var l = Extra.Looks[kind][at];
                    string id = $"Look{kind}_{at}";
                    if (Extra.Given(l)) q.Trigger(l.Name, () => Extra.Use(kind, at), "Wear").Id(id + "gift").When(() => Extra.Have(kind, at) && Extra.Worn(kind) != at);
                    if (l.Stat != null) q.Status(l.Name, () => $"{Mathf.Min(Progress.Get(l.Stat), l.Goal):N0} / {l.Goal:N0}").Id(id + "need").Tip(TitleHow(l.Id)).When(() => !Extra.Have(kind, at));
                    else q.Trigger(l.Name, () => Extra.Use(kind, at), $"{l.Price:N0} coins").Id(id + "buy").When(() => !Extra.Have(kind, at) && !Extra.Given(l)).EnabledWhen(() => Progress.Get("coins") >= l.Price, "Not enough coins yet");
                    q.Trigger(l.Name, () => Extra.Use(kind, at), "Wear").Id(id + "wear").When(() => !Extra.Given(l) && Extra.Have(kind, at) && Extra.Worn(kind) != at)
                        .Trigger(l.Name + "  " + Paint("on", Green), () => Extra.Use(kind, at), "Take off").Id(id + "off").When(() => Extra.Worn(kind) == at);
                }
            }
        }

        private static string TitleHow(string id)
        {
            switch (id)
            {
                case "slayer": return "Kill titans.";
                case "crawl": return "Kill crawlers.";
                case "diver": return "Get this far in the dungeon.";
                case "dragon": return "Beat the dragon in the last room of the dungeon.";
                case "king": return "Beat the Monkey King.";
                case "ghost": return "Beat the Ghost Samurai.";
                case "hunter": return "Beat big bosses.";
                case "night": return "Get this far in the dungeon on nightmare.";
                case "champ": return "Win team games.";
                case "rich": return "Have this many coins at once.";
                case "fast": return "Finish a boss rush.";
                default: return "Get a prestige star.";
            }
        }

        // ---- clan and gifts ----

        private static void ClanPage(PageBuilder p)
        {
            p.Header("Your clan")
                .Text(() => Extra.Clan.Length > 0 ? "You are in the clan [" + Extra.Clan + "]." : "You are in no clan.").Id("ClanNow")
                .Text("Friends and clans have their own pages in the menu of this mod: make a clan, join one, and see where your friends are.")
                .Trigger("Open friends", () => { ModMenu.Close(); QuestMenu.GoFriends(false); }, "Open")
                .Trigger("Open my clan", () => { ModMenu.Close(); QuestMenu.GoFriends(true); }, "Open")
                .Header("Goals for this week").When(() => Extra.Clan.Length > 0)
                .Text(() => { int kills = Extra.ClanKills(out int people); return $"[{Extra.Clan}] killed {kills:N0} titans this week, {people} {(people == 1 ? "player" : "players")} that you met."; }).Id("ClanKills").When(() => Extra.Clan.Length > 0);
            for (int i = 0; i < 3; i++)
            {
                int k = i;
                p.Status($"{Extra.ClanGoals[k]:N0} titans together", () => Extra.ClanGot(k) ? Paint($"+{Extra.ClanCoins[k]:N0}", Green) : Paint($"{Extra.ClanCoins[k]:N0} coins", Gold)).Id("ClanGoal" + k).When(() => Extra.Clan.Length > 0);
            }
            p.Header("Give coins")
                .Trigger("To", () => Extra.NextFriend(), "Next player").Flags(EntryFlags.InRoomOnly)
                .Status("Player", () => Extra.FriendName()).Id("GiftTo")
                .Choice("How much", Extra.GiftNames, () => Extra.GiftCoins, i => Extra.GiftCoins = i).Id("GiftCoins")
                .Trigger("Give them", () => Extra.Gift(), "Give").Flags(EntryFlags.InRoomOnly).Confirm("Give your coins away? You can't get them back.")
                .Text(Small("They need DoggoLeveling 1.32. Nobody can get more than 25,000 coins a day this way."));
        }

        private static void DungeonPage(PageBuilder p)
        {
            const EntryFlags host = EntryFlags.MasterOnly | EntryFlags.InRoomOnly;
            p.Text(Dungeon.Status).Id("DungeonStatus")
                .Trigger("Start the dungeon", () => { Games.Pick = Array.IndexOf(Games.Names, "Dungeon"); Games.Start(); }, "Start").Flags(host)
                .Trigger("Stop the game", () => Games.Stop("Game stopped"), "Stop").Flags(host)
                .Text(Small("It opens the dungeon and brings everyone in. You can also play it alone."))
                .Choice("Difficulty", Dungeon.HardNames, () => Dungeon.NextHard, i => Dungeon.NextHard = i).Id("Hard").Flags(host).Tip("Easy: weaker monsters and more hearts, less coins. Nightmare: the other way round, and traps hurt twice as much.")
                .Text(() => $"<b>Your best room:</b> easy {Progress.Get(Progress.Records[0])}, normal {Progress.Get(Progress.Records[1])}, nightmare {Progress.Get(Progress.Records[2])}").Id("BestRooms")
                .SubPage("Class, weapons, upgrades and potions", "arms").Id("ToArms")
                .Header("How to play")
                .Text("<b>Everyone plays together</b>, on foot. Hooks and gas are off inside. Each round is a new room: beat all monsters and the next door opens.")
                .Text("<b>You have 3 health</b>, and more with armour. At 0 you go back to the door and the team loses a heart. A cleared room makes you healthy again. No hearts left: the dungeon wins.")
                .Text("<b>Red circles</b> show where something is about to hit. <b>Hit a small monster while it swings</b> and its attack stops. A dead monster's attack is gone too.")
                .Text("<b>The boomerang</b> stuns monsters, and <b>thunder spears</b> work in here as well.")
                .Header("The monsters")
                .Text("<b>Goblin:</b> runs at you and stabs.  <b>Skeleton:</b> keeps away and throws bones.")
                .Text("<b>Slime:</b> hops on you. A dead one falls apart into two small ones.  <b>Mage:</b> puts magic circles under you and blinks away.")
                .Text("<b>Every third room has a boss:</b> the Goblin Chief, the Bone Knight or the Slime King. Every quarter of its health it gets dizzy: that is your chance. A beaten boss gives a heart back, and then the merchant comes.")
                .Text("<b>Room 30:</b> the Dragon. It breathes fire, lets fire fall down and flies at you. Beat it and you beat the dungeon.")
                .Header("The rooms")
                .Text("Every 5 rooms it looks different: the old dungeon, the jungle, the ice caves and the lava halls.")
                .Text("<b>Chests:</b> touch one to open it. Everyone finds their own things: coins, potions, bombs, knives or strength.")
                .Text("<b>Traps:</b> spikes come out of their plate, axes swing, a cracked floor falls when you stand on it, and pools burn.")
                .Text("<b>The shop:</b> hold your hand at something and pull the trigger. Ring the bell to go on.")
                .Header("Reward")
                .Text($"Everyone in the dungeon gets coins and XP for every room: {Paint(Worth.Room(1) + " of both", Gold)} for the first, a little more for each next one, and twice as much for a boss room. The dragon in the last room pays {Paint(N(Worth.Dragon), Gold)} on top. A quarter less on easy, half more on nightmare.")
                .Header("The room");
            MapRows(p, "dungeon", "dungeon");
            p.Text(Warning("Every player needs DoggoLeveling 1.32 or newer."));
        }

        private static void ArmsPage(PageBuilder p)
        {
            p.Text("These only work in the dungeon. You keep them for ever, and take one with you at a time.")
                .Text(() => "You have " + Paint(Progress.Get("coins").ToString("N0") + " coins", Gold)).Id("ArmCoins")
                .Header("My class")
                .Choice("Class", Arms.Classes, () => Arms.Class, i => Arms.Class = i).Id("Class")
                .Text(() => Small(Arms.ClassAbout[Arms.Class])).Id("ClassAbout")
                .Header("Potions, bombs and knives")
                .Text(Small("In the dungeon, with your other hand: trigger = the next one, hold the grip to take it, let go to throw. Hold a potion to your mouth."));
            for (int i = 0; i < Arms.Items.Length; i++)
            {
                int k = i;
                var item = Arms.Items[k];
                p.Trigger($"{item.Name}, {item.N} for {item.Price:N0} coins", () => Arms.BuyItem(k), "Buy").Id("BuyItem" + k).EnabledWhen(() => Arms.Room(k) && Progress.Get("coins") >= item.Price, "Not enough coins, or you can't carry more")
                    .Text(() => Small($"You have {Arms.Count(k)} of {item.Most}. {item.About}")).Id("HaveItem" + k);
            }
            p.Header("Weapons and spells");
            for (int i = 0; i < Arms.All.Length; i++)
            {
                int w = i;
                var arm = Arms.All[w];
                if (w > 0)
                    p.Trigger(arm.Name, () => Arms.Use(w), $"{arm.Price:N0} coins").Id("BuyArm" + w).Confirm($"Buy the {arm.Name}?").When(() => !Arms.Owns(w)).EnabledWhen(() => Progress.Get("coins") >= arm.Price, "Not enough coins yet");
                p.Trigger(arm.Name, () => Arms.Use(w), "Take it").Id("TakeArm" + w).When(() => Arms.Owns(w) && Arms.Mine != w)
                    .Status(arm.Name, () => Paint("In your hand", Green)).Id("HaveArm" + w).When(() => Arms.Owns(w) && Arms.Mine == w)
                    .Text(Small(arm.About)).Id("AboutArm" + w);
                var up = Arms.Ups[w];
                p.Trigger("Upgrade: " + up.Name, () => Arms.BuyUp(w), $"{up.Price:N0} coins").Id("BuyUp" + w).Confirm($"Buy {up.Name} for the {arm.Name}?").When(() => Arms.Owns(w) && !Arms.Better(w)).EnabledWhen(() => Progress.Get("coins") >= up.Price, "Not enough coins yet").Tip(up.About)
                    .Text(() => Small(Paint(up.Name, Green) + ". " + up.About)).Id("HaveUp" + w).When(() => Arms.Better(w));
            }
            p.Header("Shield")
                .Trigger("Shield", () => Arms.UseShield(), $"{Arms.ShieldPrice:N0} coins").Id("BuyShield").Confirm("Buy the shield?").When(() => !Arms.HasShield).EnabledWhen(() => Progress.Get("coins") >= Arms.ShieldPrice, "Not enough coins yet")
                .Trigger("Shield", () => Arms.UseShield(), "Take it").Id("TakeShield").When(() => Arms.HasShield && !Arms.WantsShield)
                .Trigger("Shield", () => Arms.UseShield(), "Leave it").Id("LeaveShield").When(() => Arms.HasShield && Arms.WantsShield)
                .Text(Small("On your other arm. Hold it towards an attack and nothing happens to you. It goes with the sword, the hammer and the staffs, not with the blades or the bow."))
                .Header("Armour")
                .Text(() => $"Your health: {Paint((3 + Arms.Armour).ToString(), Green)} of 6").Id("ArmourNow")
                .Trigger("One more health", () => Arms.BuyArmour(), "Buy").Id("BuyArmour").When(() => Arms.Armour < 3).EnabledWhen(() => Progress.Get("coins") >= Arms.ArmourPrice, "Not enough coins yet")
                .Text(() => Arms.Armour < 3 ? $"The next piece costs {Paint(Arms.ArmourPrice.ToString("N0") + " coins", Gold)}." : "You have all the armour.").Id("ArmourPrice");
        }

        // ---- zombies, castle, sports hall, parkour, lobby ----

        private static void StartRow(PageBuilder p, string game, string id) => p.Trigger("Start: " + game, () => { Games.Pick = Array.IndexOf(Games.Names, game); Games.Start(); }, "Start").Flags(EntryFlags.MasterOnly | EntryFlags.InRoomOnly).Id("Start" + id);
        private static void StopRow(PageBuilder p) => p.Trigger("Stop the game", () => Games.Stop("Game stopped"), "Stop").Flags(EntryFlags.MasterOnly | EntryFlags.InRoomOnly);

        private static void ZombiePage(PageBuilder p)
        {
            p.Text(Dungeon.Status).Id("ZombieStatus");
            StartRow(p, "Zombies", "Zombies");
            StopRow(p);
            p.Text(() => $"<b>Your best wave:</b> {Progress.Get("zombie_best")}").Id("ZombieBest")
                .Choice("Difficulty", Dungeon.HardNames, () => Dungeon.NextHard, i => Dungeon.NextHard = i).Id("ZombieHard").Flags(EntryFlags.MasterOnly | EntryFlags.InRoomOnly)
                .Header("How to play")
                .Text("Zombies climb out of the graves, and every wave is harder: more, faster, tougher, and from wave 4 on others come with them. Every fifth wave a boss comes too. There is no last wave.")
                .Text("<b>Points:</b> 10 for a hit, 60 for a kill and 100 for a wave. They are yours alone, and gone after the game.")
                .Text("<b>Doors:</b> hold your hand at one and pull the trigger. The two in front cost 750, the one at the back 1,000. Behind them are more things to buy, but zombies come from there too.")
                .Text("<b>On the bench at the start:</b> 2 bombs 300, 5 knives 200, a potion 400. <b>Behind the doors:</b> strength and full health.")
                .Text("Your weapons, armour and class from the dungeon work here too.")
                .Header("The graveyard");
            MapRows(p, "zombies", "graveyard");
        }

        private static void CastlePage(PageBuilder p)
        {
            p.Text(Dungeon.Status).Id("CastleStatus");
            StartRow(p, "Protect the castle", "Castle");
            StopRow(p);
            p.Text(() => $"<b>Your best wave:</b> {Progress.Get("castle_best")} of 12").Id("CastleBest")
                .Choice("Difficulty", Dungeon.HardNames, () => Dungeon.NextHard, i => Dungeon.NextHard = i).Id("CastleHard").Flags(EntryFlags.MasterOnly | EntryFlags.InRoomOnly)
                .Header("How to play")
                .Text("Monsters come through the gates and walk to the crystal. Stop them before they break it. Stand near one and it goes for you instead.")
                .Text("The crystal has 60 health and gets 6 back after each wave. Every fourth wave has a boss, and the last one is the Dragon.")
                .Text("When you go down you lose no heart here: only the crystal counts.")
                .Header("The castle");
            MapRows(p, "castle", "castle");
        }

        private static void HallPage(PageBuilder p)
        {
            p.Text(Games.Status).Id("HallGame");
            StartRow(p, "Football", "Football");
            p.Text(Small("Run into the ball or hit it with your hands. 5 goals win."));
            StartRow(p, "Volleyball", "Volleyball");
            p.Text(Small("Hit the ball over the net with your hands. It flies slower than a real one. 11 points win."));
            StartRow(p, "Bowling", "Bowling");
            p.Text(Small("Hold a grip button at the ball, swing your arm and let go. A strike gives 10 more, a spare 5 more."));
            StopRow(p);
            p.Text("All three also work alone, to practise.").Header("The hall");
            MapRows(p, "hall", "sports hall");
        }

        private static void ParkourPage(PageBuilder p)
        {
            p.Text(Gym.Status).Id("ParkStatus")
                .Text("Three courses over the slime. The clock starts when you leave the first place. The golden plates are checkpoints: when you fall in, you go back to the last one.");
            for (int i = 1; i <= 3; i++)
            {
                int c = i;
                p.Trigger($"{NewGames.Courses[c - 1]} course", () => NewGames.GoCourse(c), "Go there").Id("Course" + c)
                    .Status("Your best time", () => NewGames.BestTime(c)).Id("CourseBest" + c);
            }
            p.Header("Race");
            StartRow(p, "Parkour race", "Parkour");
            p.Choice("Course for the race", new[] { "One after the other", "Easy", "Medium", "Hard" }, () => Games.ParkCourse.Value, i => Games.ParkCourse.Value = i).Id("ParkCourse").Flags(EntryFlags.MasterOnly);
            StopRow(p);
            p.Header("The place");
            MapRows(p, "parkour", "parkour");
        }

        private static void LobbyPage(PageBuilder p)
        {
            p.Text("A place to wait and to show off, with a shooting range and your trophies.")
                .Text("<b>Shooting range:</b> stand at the counter and you hold your paint gun. The first target you hit starts 30 seconds. The middle of a target counts double.")
                .Status("Your best", () => NewGames.BestRange.ToString()).Id("RangeBest")
                .Text("<b>Trophies:</b> one for each big boss that you beat, and a golden one when you beat it on hard. Everyone sees their own.")
                .Header("The lobby");
            MapRows(p, "lobby", "lobby");
        }

        private static void ColosseumPage(PageBuilder p)
        {
            const EntryFlags host = EntryFlags.MasterOnly | EntryFlags.InRoomOnly;
            p.Text(Games.Status).Id("HillStatus")
                .Trigger("Start King of the hill", () => { Games.Pick = Array.IndexOf(Games.Names, "King of the hill"); Games.Start(); }, "Start").Flags(host)
                .Trigger("Stop the game", () => Games.Stop("Game stopped"), "Stop").Flags(host)
                .Header("King of the hill")
                .Text("Stand <b>alone</b> on the hill in the middle: two points each second. Everyone has blades, and a few hits knock you out and send you back to the edge.")
                .Int("Points to win", Games.HillPoints, 10, 200, 10).Id("HillPoints2")
                .Int("Health", Games.FightHealth, 1, 20).Id("HillHealth")
                .Text(Small("You can also start a Blade fight or Tag while everyone is in the colosseum."))
                .Header("The colosseum");
            MapRows(p, "colosseum", "colosseum");
            p.Text(Warning("Every player needs DoggoLeveling 1.27 or newer."));
        }

        private static void FortPage(PageBuilder p)
        {
            MapRows(p, "fort", "paintball fort");
            p.Text("A second paintball map: a tower in the middle, two yards with walls, stands to shoot from, and low walls to hide behind.")
                .Toggle("Play paintball games on the fort", Games.PaintFort).Id("FortGames")
                .Text(Warning("Every player needs DoggoLeveling 1.27 or newer."));
        }

        private static void FlagPage(PageBuilder p)
        {
            const EntryFlags host = EntryFlags.MasterOnly | EntryFlags.InRoomOnly;
            if (Ctf.Points == null) return;
            p.Text(Games.Status).Id("FlagStatus")
                .Trigger("Start capture the flag", () => { Games.Pick = Array.IndexOf(Games.Names, "Capture the flag"); Games.Start(); }, "Start").Flags(host)
                .Trigger("Stop the game", () => Games.Stop("Game stopped"), "Stop").Flags(host)
                .Text(Small("It opens the arena, makes two teams and brings everyone in."))
                .Header("How to play")
                .Text("<b>1.</b> Run into the other half and touch their flag. It goes on your back.")
                .Text("<b>2.</b> Carry it to the flag in your own base. Your own flag has to be home!")
                .Text("<b>3.</b> In your half you can knock them out by touching them. In their half they can do it to you.")
                .Text("<b>4.</b> Whoever is knocked out drops the flag. Touch your own dropped flag to send it home. After 20 seconds it goes by itself.")
                .Text(Small("A light in the sky shows where the flags are. If it is a draw at the end, the next flag wins."))
                .Header("Settings")
                .Int("Flags to win", Ctf.Points, 1, 10).Id("FlagPoints")
                .Int("Minutes", Games.Minutes, 1, 30).Id("FlagMinutes")
                .Toggle("Everyone has a paint gun", Ctf.Guns).Id("FlagGuns").Tip("A hit knocks them out, everywhere.")
                .Header("The arena");
            MapRows(p, "flags", "flag arena");
            p.Text(Warning("Every player needs DoggoLeveling 1.26 or newer."));
        }

        private static void PaintPage(PageBuilder p)
        {
            if (Paintball.Points == null) return;
            p.Text(Games.Status).Id("PaintGame");
            StartRow(p, "Paintball", "Paint");
            StartRow(p, "Gun game", "PaintGun");
            StopRow(p);
            p.Text(Small("Without a game it is everyone against everyone. Gun game: every second hit gives you the next gun."))
                .SubPage("Paint guns: pick or buy one", "guns").Id("ToGuns")
                .Header("How to play")
                .Text("<b>Trigger</b> shoots, <b>grip</b> reloads. The green bar on the gun is how much paint is left.")
                .Text("<b>A hit knocks the other player out:</b> paint on their screen, no gun for 3 seconds, and back to a start place. In a game the team gets a point.")
                .Text(Paintball.Best).Id("PaintBest").When(() => Gym.Here && Gym.Paints)
                .Header("Settings")
                .Int("Hits to win", Paintball.Points, 3, 100).Id("PaintPoints")
                .Toggle("Gun in my left hand", Paintball.LeftHanded)
                .Toggle("Games I host: everyone uses the Marker", Paintball.PlainGuns).Id("PaintPlain")
                .Header("The map");
            MapRows(p, "paint", "paintball map");
            p.SubPage("The second map: the fort", "fort").Pic("i_paint")
                .Text(Warning("Both players need DoggoLeveling 1.26 or newer."));
        }

        private static void GunsPage(PageBuilder p)
        {
            if (Paintball.Points == null) return;
            p.Text("Your gun on the paintball maps and at the shooting range.")
                .Text(() => "You have " + Paint(Progress.Get("coins").ToString("N0") + " coins", Gold)).Id("GunCoins");
            for (int i = 0; i < Paintball.Weapons.Length; i++)
            {
                int w = i;
                var gun = Paintball.Weapons[w];
                if (w > 0)
                    p.Trigger(gun.Name, () => Paintball.Use(w), $"{gun.Price:N0} coins").Id("BuyGun" + w).Confirm($"Buy the {gun.Name}?").When(() => !Paintball.Owns(w)).EnabledWhen(() => Progress.Get("coins") >= gun.Price, "Not enough coins yet");
                p.Trigger(gun.Name, () => Paintball.Use(w), "Take it").Id("TakeGun" + w).When(() => Paintball.Owns(w) && Paintball.Chosen != w)
                    .Status(gun.Name, () => Paint("In your hand", Green)).Id("HaveGun" + w).When(() => Paintball.Owns(w) && Paintball.Chosen == w)
                    .Text(Small(gun.About)).Id("AboutGun" + w);
            }
            p.Text(Small("Players with DoggoLeveling 1.27 see which gun you hold. The host of a game can decide that everyone uses the Marker."));
        }

        private static void GymPage(PageBuilder p)
        {
            if (Gym.Points == null) return;
            MapRows(p, "gym", "gym");
            p.Header("Dodgeball");
            GameRow(p, "Dodgeball", "Gym");
            StopRow(p);
            p.Header("Basketball: how to play")
                .Text("Hold a <b>grip</b> button near a ball to take it. Swing your hand and let go to throw.")
                .Text(() => $"The {Paint("red", "#FF6B66")} hoop gives points to Red, the {Paint("blue", "#6FA8FF")} hoop to Blue. 2 points, or 3 from behind the big line. First to {Gym.Points.Value} wins.").Id("GymRules")
                .Text(Small("Touch a ball in someone's hands and press grip to steal it. Hooks and gas are off inside."))
                .Header("Host")
                .Int("Points to win", Gym.Points, 2, 99)
                .Trigger("Score back to 0", () => Gym.ResetScore(), "Reset").Flags(EntryFlags.MasterOnly).When(() => Gym.Here)
                .Trigger("Balls back to the middle", () => Gym.ResetBalls(), "Reset").Flags(EntryFlags.MasterOnly).When(() => Gym.Here)
                .Header("My throws")
                .Float("Throw power", Gym.Power, 1f, 3.5f, 0.1f, "0.0")
                .Toggle("Aim help", Gym.Aim).Tip("Good throws at a hoop are nudged a little towards it.")
                .Text(Small("Only players with DoggoLeveling see the gym. You can also start Tag or another player game while everyone is in it."));
        }

        private static void RacesPage(PageBuilder p)
        {
            p.Text("Everyone can build a course and start a race. Players with DoggoLeveling see each other's checkpoints.")
                .Text(Races.Status).Id("RaceStatus")
                .Header("Race")
                .Trigger("Race with everyone here", () => Races.StartRace(true), "Start").Flags(EntryFlags.InRoomOnly).When(() => !Races.Racing)
                .Trigger("Race alone", () => Races.StartRace(false), "Start").When(() => !Races.Racing)
                .Trigger("Leave this race", () => Races.Leave(), "Leave").When(() => Races.Racing)
                .Trigger("End this race for everyone", () => Races.EndForAll(), "End").When(() => Races.CanEnd)
                .Header("My course on this map")
                .Status("Course", Races.Course)
                .Trigger("Hang 14 rings over the map", () => Races.Rings(), "Rings").Tip("A new course every time. It takes the place of yours.")
                .Trigger("Add a checkpoint where I am", () => Races.AddPoint(), "Add")
                .Trigger("Remove the last checkpoint", () => Races.RemovePoint(), "Remove")
                .Toggle("Show my checkpoints to everyone", () => Races.Shown, v => Races.Shown = v)
                .Float("Checkpoint size in metres", Races.Size, 2f, 25f, 1f, "0")
                .Trigger("Delete my course", () => Races.DeleteCourse(), "Delete").Confirm("Delete all your checkpoints and your best time on this map?");
        }

        private static void Weapon(PageBuilder p, string name, BepInEx.Configuration.ConfigEntry<bool> on, Buttons use) =>
            p.Header(name)
                .Toggle("Use the " + name, on)
                .Text(() => "Fires with " + Paint(use.ToString(), Gold)).Id("Now_" + name)
                .Choice("Button", Buttons.Names, use.Press).Inputs(ChoiceInput.Cycle | ChoiceInput.Dropdown).Id("Press_" + name)
                    .Tip("If the game uses this button too, both happen. Holding a second button avoids that.")
                .Choice("While holding", Buttons.Names, use.Hold).Inputs(ChoiceInput.Cycle | ChoiceInput.Dropdown).Id("Hold_" + name).Tip("None = just the button.")
                .KeyBindName("Keyboard key", use.Key).Id("Key_" + name);

        private static void ChatPage(PageBuilder p)
        {
            p.Text(Chat.History).Id("ChatText")
                .Text(() => Small(!Photon.Pun.PhotonNetwork.InRoom ? "You are in no server." : $"{Chat.Readers()} other player(s) here can read this. Only players with DoggoLeveling can.")).Id("ChatWho")
                .Separator()
                .TextField("Your message", () => Chat.Draft, s => Chat.Draft = s ?? "").MaxLength(Chat.Longest).Id("ChatDraft").When(() => Chat.On.Value)
                .Trigger("Send your message", () => Chat.Write(Chat.Draft), "Send").When(() => Chat.On.Value).EnabledWhen(() => Chat.Draft.Trim() != "", "Write something first");
            p.Header("Quick messages").When(() => Chat.On.Value);
            foreach (var q in Chat.Quick) { string s = q; p.Trigger(s, () => Chat.Write(s), "Send").Id("Quick_" + s).When(() => Chat.On.Value); }
            p.Header("Settings")
                .Toggle("Chat", Chat.On).Id("ChatOn").Tip("Off = you see no messages and send none.")
                .Text(Small("Messages are written by other players. Never tell anyone your real name, address, school or passwords. Mute whoever annoys you: pick them below."));
            p.List("Players", () => Photon.Pun.PhotonNetwork.InRoom ? Array.FindAll(Photon.Pun.PhotonNetwork.PlayerListOthers, Chat.Reads) : new Photon.Realtime.Player[0], x => Chat.Plain(Plugin.Clean(x.NickName), 20) + (Chat.Muted(x) ? "  (muted)" : ""))
                .Action("Mute", Chat.Mute, EntryFlags.None, x => !Chat.Muted(x)).Action("Hear again", Chat.Mute, EntryFlags.None, Chat.Muted).End().Id("ChatPlayers");
        }

        /// <summary>What is new, with a box to tick for each part. It opens by itself when there is something new.</summary>
        private static void UpdatesPage(PageBuilder p)
        {
            Func<bool> asks = () => Updater.Asks, quiet = () => !Updater.Asks;
            p.Text(Paint("Something new is out.", Green) + " Tick what you want.").Id("UpNew").When(asks);
            for (int i = 0; i < Parts.Count; i++)
            {
                int k = i;
                p.Toggle(Parts.Names[k], () => Updater.Ticked(k), x => Updater.Tick(k, x)).Id("Up" + Parts.Files[k]).When(() => Updater.Offered(k))
                    .Text(() => Small(Paint(Updater.New(k), Gold) + ", " + Updater.About(k))).Id("UpText" + Parts.Files[k]).When(() => Updater.Offered(k));
            }
            p.Text(() => "<b>What is new</b>\n" + Updater.News()).Id("UpNews").When(() => Updater.Asks && Updater.News() != "")
                .Trigger(Paint("Get what is ticked", Green), () => Updater.Get(), "Get it").Id("UpGet").When(asks)
                .Trigger(Paint("Not now", Orange), () => Updater.NotNow(), "Cancel").Id("UpNot").When(asks)
                .Text(() => "<b>DoggoLeveling:</b> " + Updater.Status()).Id("UpStatus").When(quiet)
                .Text(() => Updater.AllStatus()).Id("UpPartStatus").When(quiet)
                .Trigger("Look for something new", () => Updater.LookNow(), "Look").Id("UpLook").When(quiet)
                .Text(Small("Doggo Maps: better maps. Doggo Bosses: the bosses of the flares. Doggo Games: games for the host. Doggo Dungeon: the dungeon and more bosses. The rest of the mod works without them.")).Id("UpAbout");
        }

        private static void Settings(PageBuilder p)
        {
            Banner(p, "settings");
            p.Header("Quest menu")
                .Toggle("Use the Quest menu", () => QuestMenu.Wanted, QuestMenu.Set).Id("QuestMenu").Tip("The menu of the Quest version: a large board in front of you with pictures, instead of these pages. You can switch back in its Settings.")
                .Choice("It opens with", QuestMenu.Ways, () => QuestMenu.Way, i => QuestMenu.Way = i).Id("QuestMenuOpens")
                .KeyBindName("Or this key", QuestMenu.Key).Id("QuestMenuKey")
                .Toggle("Stick drift", () => QuestMenu.Drift, on => QuestMenu.Drift = on).Id("StickDrift").Tip("On: the joysticks do nothing in the Quest menu, point and pull the trigger.")
                .Header("Messages");
            p.Trigger("Size of the damage numbers", Cuts.NextSize, "Change").Id("DamageSize").Tip("The number you see when you hit something.").Text(() => Small("Now " + Cuts.SizeName())).Id("DamageSizeText");
            p.Toggle("Tips while you play", Notice.Tutorial).Id("Tutorial").Tip("Cards in front of you that say what to do in a fight, with the flares and with the weapons. Off = nothing pops up.");
            p.Toggle("Pop-up messages", Progress.Messages).Tip("Level-ups, challenges and awards on your screen while you play.")
                .Toggle("Small messages too", Notice.All).Tip("The number of every hit, what you switched on or off, and so on.")
                .Float("Loudness of this mod's sounds", Sfx.Volume, 0f, 1f, 0.1f, "0.0").Tip("Bosses, paintball, flags and the shop. 0 = silent.");
            p.Header("Updates")
                .Toggle("Look for new versions by itself", Updater.Wanted, Updater.Set).Id("AutoUpdate").Tip("When the game starts it looks on the GitHub page of this mod. If there is something new, a window opens and you choose what you want. Nothing about you is sent.")
                .Text(Updater.Status).Id("UpdateText")
                .SubPage("Updates and parts", Updater.Page).Id("ToUpdates");
            p.Header("Graphics")
                .Choice("Graphics level", Detail.Names, () => Detail.Level, Detail.Set).Inputs(ChoiceInput.Cycle | ChoiceInput.Dropdown).Id("Graphics").Tip("For the bosses, monsters, pets and arenas of this mod.")
                .Text(() => Small(Detail.About[Detail.Level])).Id("GraphicsAbout")
                .Toggle("Also the game's own graphics", Detail.GameToo).Id("GraphicsGame").Tip("Shadows, sharpness and distance of the whole game go along. Good = the game's own settings.");
            p.Header("Flares in your flare gun")
                .Text(Small("Press B with the flare gun in your hand to go from one to the next. The ones you untick are left out."));
            for (int i = 0; i < Flares.Titles.Length; i++) { int k = i; p.Toggle(Flares.Titles[k], () => Flares.Ticked(k), on => Flares.Tick(k, on)).Id("Flare" + k).Tip("Calls the " + Flares.Calls(k) + "."); }
            p.Toggle("Die from flares", () => Flares.Kill, on => Flares.Kill = on).Id("FlareDie").Tip("Hit by a flare: you are dead. Your own flare counts too: when you shoot at yourself, when it comes off the ground or a wall beside you, when it falls on you, and when it burns on the ground beside you. Only for you.");
            Weapon(p, "Boomerang", Boomerang.On, Boomerang.Use);
            p.Header("Thunder Spears").Toggle("Use the Thunder Spears", Spears.On);
#if !DOGGO_TEST
            if (Link.Race != null)
                p.Header("Playing with others").SubPage("What other players can do in your game", "others");
#endif
            p.Header("Start over")
                .Text("Sets your level, coins, stats, perks, weapons, handles, blades, capes, pets, challenges and awards back to zero.")
                .Trigger("Reset everything", () => Progress.Reset(), "Reset").Confirm("Reset EVERYTHING? Your level, coins, perks, weapons, handles, pets and awards will be gone.");
#if !DOGGO_TEST
            if (Link.Race == null) return;
            ModMenu.Menu(ModInfo.Guid, ModInfo.Name).Page("others", "Playing with others")
                .Text(() => Link.ExtrasHere ? "You have Doggo Extras, so its own switches count here. Only effects, races and being brought to the host still use these."
                    : "What players with Doggo mods can do in your game. Everything starts on: turn off what you don't want. Other players can see that you have this mod.")
                .Toggle("See their effects", Link.See)
                .Toggle("Accept refills and gas", Link.Help)
                .Toggle("Follow the host's titan health", Link.Rules)
                .Toggle("Join party games", Link.Party).Tip("In blade fights other players can kill you.")
                .Toggle("See checkpoints and join races", Link.Race)
                .Toggle("The host can bring me to them", Link.Bring);
#endif
        }
    }
}
