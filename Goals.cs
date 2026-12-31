// The lists: every daily challenge and every award. To add one, add a line.
// Challenges are saved by their id and goal, so lines can be added or moved without breaking anyone's save.
using System;
using System.Collections.Generic;
using UnityEngine;

namespace DoggoLeveling
{
    internal sealed class Challenge
    {
        internal string Id, Text;
        internal int[] Goals;
        internal int Key;           // what goes in the save; never reuse one
        internal string Say(int goal) => string.Format(Text, goal);
    }

    internal sealed class Award
    {
        internal string Id, Group, Name, How;
        internal int Goal, Coins;
        internal Func<int> Value;
        internal bool Done => Value() >= Goal;
        private string got, paid;
        internal bool Got => Progress.Get(got ?? (got = "got_" + Id)) == 1;
        /// <summary>The coins were given. Stays when the award is taken away, so they are never given twice.</summary>
        internal string PaidKey => paid ?? (paid = "paid_" + Id);
    }

    internal static class Goals
    {
        internal static readonly Challenge[] Challenges =
        {
            C(1, "kills", "Kill {0} titans", 15, 25, 40, 60, 80),
            C(2, "crawlers", "Kill {0} crawlers", 3, 6, 10, 15),
            C(3, "abnormals", "Kill {0} abnormals", 5, 10, 15, 20),
            C(4, "normals", "Kill {0} normal titans", 10, 20, 35, 50),
            C(5, "hard", "Get {0} kills with 600 force or more", 5, 10, 15, 25),
            C(6, "heavy", "Get {0} kills with 1000 force or more", 3, 5, 8, 12),
            C(7, "force", "Get a kill with {0} force", 800, 1000, 1200, 1400),
            C(8, "combo", "Reach a x{0} combo", 3, 4, 6, 8, 10),
            C(9, "life", "Get {0} kills in one life", 8, 12, 20, 30),
            C(10, "life_cr", "Kill {0} crawlers in one life", 2, 4, 6),
            C(11, "life_ab", "Kill {0} abnormals in one life", 3, 5, 8),
            C(12, "doubles", "Kill 2 titans within 3 seconds, {0} times", 2, 4, 6, 10),
            C(13, "rush", "Kill {0} titans within 2 minutes", 5, 8, 12, 15),
            C(14, "boss", "Be there when a boss dies ({0}x)", 1, 2, 3),
            C(15, "online", "Kill {0} titans in multiplayer", 15, 30, 50),
            C(16, "solo", "Kill {0} titans playing solo", 15, 30, 50),
            C(17, "boom", "Kill {0} titans with the boomerang", 3, 6, 10, 15),
            C(20, "spear", "Kill {0} titans with thunder spears", 5, 10, 15, 25),
            C(18, "xp", "Earn {0} XP from kills", 300, 600, 1000, 1500),
            C(19, "mix", "In one life: {0} normal, {0} abnormal, {0} crawler kills", 1, 2, 3)
        };

        private static Challenge C(int key, string id, string text, params int[] goals) => new Challenge { Key = key, Id = id, Text = text, Goals = goals };

        internal static readonly string[] Groups = { "Titan kills", "Crawlers and abnormals", "Bosses", "Skill", "Solo and multiplayer", "Levels and perks", "Challenges", "Coins and weapons", "Style", "Dedication" };

        internal static List<Award> Awards()
        {
            var l = new List<Award>();
            string group = Groups[0];
            // The last number: the coins, and the same number of XP. By how long it takes: 100 for minutes, 500 for an hour or two, 1,000 for an evening, 5,000 and more for weeks.
            void A(string id, int goal, Func<int> value, string name, string how, int coins) => l.Add(new Award { Id = id, Group = group, Goal = goal, Value = value, Name = name, How = how, Coins = coins });
            Func<int> S(string stat) => () => Progress.Get(stat);

            var v = S("kills");
            A("first", 1, v, "First Blood", "Kill a titan", 100);
            A("k25", 25, v, "Getting Started", "Kill 25 titans", 100);
            A("k100", 100, v, "Hunter", "Kill 100 titans", 250);
            A("k250", 250, v, "Slayer", "Kill 250 titans", 500);
            A("k500", 500, v, "Veteran", "Kill 500 titans", 1000);
            A("k1000", 1000, v, "Thousand Cuts", "Kill 1,000 titans", 2000);
            A("k2000", 2000, v, "One-Man Army", "Kill 2,000 titans", 3000);
            A("k5000", 5000, v, "Walking Disaster", "Kill 5,000 titans", 5000);
            A("k10000", 10000, v, "Titans Fear You", "Kill 10,000 titans", 10000);
            A("k25000", 25000, v, "Extinction", "Kill 25,000 titans", 20000);
            v = S("normals");
            A("no100", 100, v, "Nothing Special", "Kill 100 normal titans", 100);
            A("no1000", 1000, v, "Business As Usual", "Kill 1,000 normal titans", 1000);
            A("no5000", 5000, v, "Assembly Line", "Kill 5,000 normal titans", 3000);

            group = Groups[1];
            v = S("crawlers");
            A("cr10", 10, v, "Watch Your Feet", "Kill 10 crawlers", 100);
            A("cr50", 50, v, "Bug Squasher", "Kill 50 crawlers", 500);
            A("cr150", 150, v, "Pest Control", "Kill 150 crawlers", 1000);
            A("cr500", 500, v, "Exterminator", "Kill 500 crawlers", 3000);
            A("cr1000", 1000, v, "Nothing Crawls", "Kill 1,000 crawlers", 5000);
            v = S("abnormals");
            A("ab25", 25, v, "Odd Ones Out", "Kill 25 abnormals", 100);
            A("ab100", 100, v, "Unpredictable", "Kill 100 abnormals", 500);
            A("ab300", 300, v, "Expect Anything", "Kill 300 abnormals", 1000);
            A("ab750", 750, v, "Chaos Tamer", "Kill 750 abnormals", 2000);
            A("ab2000", 2000, v, "The New Normal", "Kill 2,000 abnormals", 5000);
            v = S("best_life_cr");
            A("lcr5", 5, v, "Low Blow", "5 crawlers in one life", 500);
            A("lcr15", 15, v, "Bug Zapper", "15 crawlers in one life", 2000);
            v = S("best_life_ab");
            A("lab10", 10, v, "Weird Day", "10 abnormals in one life", 500);
            A("lab25", 25, v, "Magnet For Weird", "25 abnormals in one life", 2000);
            v = S("best_mix");
            A("mix1", 1, v, "Full Set", "A normal, an abnormal and a crawler in one life", 250);
            A("mix5", 5, v, "Collector Of Kinds", "5 of each kind in one life", 1000);
            A("mix10", 10, v, "Balanced Diet", "10 of each kind in one life", 3000);

            group = Groups[2];
            v = S("bosses");
            A("boss1", 1, v, "Giant Slayer", "Be there when a boss dies", 100);
            A("boss5", 5, v, "Bigger They Are", "5 boss kills", 250);
            A("boss10", 10, v, "Boss Hunter", "10 boss kills", 500);
            A("boss25", 25, v, "Raid Regular", "25 boss kills", 1000);
            A("boss50", 50, v, "Boss Nightmare", "50 boss kills", 2000);
            A("boss100", 100, v, "Final Boss", "100 boss kills", 3000);
            A("boss250", 250, v, "Boss Of Bosses", "250 boss kills", 7500);

            v = S("frost");
            A("fr1", 1, v, "Ice Breaker", "Beat the Frost Titan", 500);
            A("fr5", 5, v, "Cold Blooded", "Beat the Frost Titan 5 times", 1500);
            A("fr25", 25, v, "End Of Winter", "Beat the Frost Titan 25 times", 5000);
            v = S("mountain");
            A("mt1", 1, v, "Move Mountains", "Beat the Mountain Titan", 500);
            A("mt5", 5, v, "Lumberjack", "Beat the Mountain Titan 5 times", 1500);
            A("mt25", 25, v, "Peak Performance", "Beat the Mountain Titan 25 times", 5000);
            v = S("monkey");
            A("mk1", 1, v, "Banana Split", "Beat the Monkey King", 500);
            A("mk5", 5, v, "King Of The Jungle", "Beat the Monkey King 5 times", 1500);
            v = S("roc");
            A("rc1", 1, v, "Storm Chaser", "Beat the Storm Roc", 500);
            A("rc5", 5, v, "Clear Skies", "Beat the Storm Roc 5 times", 1500);
            v = S("wyrm");
            A("wy1", 1, v, "Worm On A Hook", "Beat the Sand Wyrm", 500);
            A("wy5", 5, v, "Dune Rider", "Beat the Sand Wyrm 5 times", 1500);
            v = S("widow");
            A("wd1", 1, v, "Squashed", "Beat the Widow Queen", 500);
            A("wd5", 5, v, "No More Webs", "Beat the Widow Queen 5 times", 1500);
            v = S("kraken");
            A("kr1", 1, v, "Calamari", "Beat the Kraken", 500);
            A("kr5", 5, v, "Powder Keg", "Beat the Kraken 5 times", 1500);
            v = S("ember");
            A("em1", 1, v, "Fire Fighter", "Beat the Ember Dragon", 500);
            A("em5", 5, v, "Cooled Down", "Beat the Ember Dragon 5 times", 1500);
            v = S("golem");
            A("go1", 1, v, "Rock Bottom", "Beat the Stone Golem", 500);
            A("go5", 5, v, "Set In Stone", "Beat the Stone Golem 5 times", 1500);
            v = S("samurai");
            A("sm1", 1, v, "Laid To Rest", "Beat the Ghost Samurai", 500);
            A("sm5", 5, v, "Nothing But Shadows", "Beat the Ghost Samurai 5 times", 1500);
            v = S("ripper");
            A("wr1", 1, v, "Not In My Town", "Beat the Wall Ripper", 750);
            A("wr5", 5, v, "Wall Of Fame", "Beat the Wall Ripper 5 times", 2000);
            v = S("jack");
            A("jk1", 1, v, "Timber!", "Beat the Giant Lumberjack", 750);
            A("jk5", 5, v, "Quiet Forest", "Beat the Giant Lumberjack 5 times", 2000);
            v = S("rusk");
            A("rk1", 1, v, "Who Ate The Cake?", "Beat Captain Rusk", 750);
            A("rk5", 5, v, "Not A Crumb Left", "Beat Captain Rusk 5 times", 2000);
            v = S("ape");
            A("ap1", 1, v, "What Would You Like To Drink?", "Beat the Beast Titan", 750);
            A("ap5", 5, v, "Pitcher's Mound", "Beat the Beast Titan 5 times", 2000);
            v = S("eren");
            A("er1", 1, v, "Keep Moving Forward", "Beat the Attack Titan", 750);
            A("er5", 5, v, "Down For The Count", "Beat the Attack Titan 5 times", 2000);
            v = S("jaw");
            A("jw1", 1, v, "All Bite", "Beat the Jaw Titan", 750);
            A("jw5", 5, v, "Nut Cracker", "Beat the Jaw Titan 5 times", 2000);
            v = S("colossal");
            A("cl1", 1, v, "Taller Than The Wall", "Beat the Colossal Titan", 750);
            A("cl5", 5, v, "The Bigger They Are", "Beat the Colossal Titan 5 times", 2000);
            v = S("rod");
            A("rr1", 1, v, "Hot Stuff", "Beat the Rod Reiss Titan", 1000);
            A("rr5", 5, v, "Belly Flop", "Beat the Rod Reiss Titan 5 times", 2500);
            v = S("ymir");
            A("ym1", 1, v, "Bone Collector", "Beat the Ymir Founding Titan", 1000);
            A("ym5", 5, v, "Back To Sand", "Beat the Ymir Founding Titan 5 times", 2500);
            v = S("founder");
            A("fo1", 1, v, "The End Of The Walk", "Beat the Eren Founding Titan", 1500);
            A("fo5", 5, v, "Rib Breaker", "Beat the Eren Founding Titan 5 times", 4000);

            group = Groups[3];
            v = S("best_force");
            A("f600", 600, v, "Clean Cut", "A kill with 600 force", 100);
            A("f800", 800, v, "Deep Cut", "A kill with 800 force", 100);
            A("hard", 1000, v, "Heavy Hand", "A kill with 1,000 force", 250);
            A("f1100", 1100, v, "Bone Breaker", "A kill with 1,100 force", 500);
            A("f1250", 1250, v, "Meteor", "A kill with 1,250 force", 750);
            A("f1400", Progress.TopForce, v, "Force Of Nature", "A kill with 1,400 force, the most there is", 1000);
            v = S("hard_kills");
            A("h50", 50, v, "Hard Hitter", "50 kills with 600 force", 250);
            A("h250", 250, v, "Wrecking Ball", "250 kills with 600 force", 500);
            A("h1000", 1000, v, "Unstoppable Force", "1,000 kills with 600 force", 2000);
            v = S("best_combo");
            A("combo5", 5, v, "On A Roll", "Reach a x5 combo", 100);
            A("combo10", 10, v, "Unstoppable", "Reach a x10 combo", 500);
            A("combo15", 15, v, "Blur", "Reach a x15 combo", 1000);
            A("combo20", 20, v, "Storm Of Blades", "Reach a x20 combo", 2000);
            A("combo30", 30, v, "Hurricane", "Reach a x30 combo", 3000);
            A("combo50", 50, v, "Never Ending", "Reach a x50 combo", 7500);
            v = S("doubles");
            A("d1", 1, v, "Two For One", "2 kills within 3 seconds", 100);
            A("d25", 25, v, "Double Trouble", "Do that 25 times", 250);
            A("d100", 100, v, "Seeing Double", "Do that 100 times", 500);
            A("d500", 500, v, "Twin Blades", "Do that 500 times", 2000);
            v = S("best_rush");
            A("r5", 5, v, "Quick Work", "5 kills within 2 minutes", 100);
            A("r10", 10, v, "Rush Hour", "10 kills within 2 minutes", 250);
            A("r20", 20, v, "Speed Demon", "20 kills within 2 minutes", 1000);
            A("r30", 30, v, "Fast Forward", "30 kills within 2 minutes", 2500);
            v = S("best_life");
            A("life10", 10, v, "Still Standing", "10 kills in one life", 250);
            A("life25", 25, v, "Survivor", "25 kills in one life", 1000);
            A("life50", 50, v, "Hard To Kill", "50 kills in one life", 2000);
            A("life100", 100, v, "Untouchable", "100 kills in one life", 3000);
            A("life200", 200, v, "Immortal", "200 kills in one life", 5000);
            A("life500", 500, v, "Death Forgot You", "500 kills in one life", 10000);

            group = Groups[4];
            v = S("online");
            A("on50", 50, v, "Team Player", "50 kills in multiplayer", 100);
            A("on250", 250, v, "Squad Leader", "250 kills in multiplayer", 500);
            A("on1000", 1000, v, "Star Of The Server", "1,000 kills in multiplayer", 1500);
            A("on3000", 3000, v, "Server Legend", "3,000 kills in multiplayer", 3000);
            v = S("solo");
            A("so50", 50, v, "Lone Wolf", "50 solo kills", 100);
            A("so250", 250, v, "Who Needs Friends", "250 solo kills", 500);
            A("so1000", 1000, v, "Alone Against All", "1,000 solo kills", 1500);
            A("so3000", 3000, v, "Solo Legend", "3,000 solo kills", 3000);
            v = S("wins");
            A("win1", 1, v, "Winner", "Win a team game", 250);
            A("win10", 10, v, "Winning Team", "Win 10 team games", 1000);
            A("win50", 50, v, "Champion", "Win 50 team games", 3000);
            v = S("dungeon_best");
            A("dg3", 3, v, "Dungeon Crawler", "Clear room 3 of the dungeon", 250);
            A("dg6", 6, v, "Knight Fall", "Clear room 6 of the dungeon", 500);
            A("dg12", 12, v, "Dungeon Master", "Clear room 12 of the dungeon", 1500);
            v = S("dragons");
            A("drg1", 1, v, "Dragon Down", "Beat the dragon in the last room of the dungeon", 5000);
            v = S("zombie_best");
            A("zo5", 5, v, "Rest In Peace", "Hold out for 5 waves of zombies", 500);
            A("zo10", 10, v, "Grave Digger", "Hold out for 10 waves of zombies", 1500);
            v = S("castles");
            A("ca1", 1, v, "Safe And Sound", "Protect the castle for all 12 waves", 2000);
            v = S("minibosses");
            A("mb1", 1, v, "Chief Problem", "Beat a mini boss in the dungeon", 250);
            A("mb10", 10, v, "Throne Taker", "Beat 10 mini bosses in the dungeon", 1000);
            v = S("paint_kos");
            A("pk10", 10, v, "Painter", "Knock out 10 players in paintball", 250);
            A("pk100", 100, v, "Paint Storm", "Knock out 100 players in paintball", 1500);

            group = Groups[5];
            v = () => Progress.Level;
            A("lvl5", 5, v, "Moving Up", "Reach level 5", 100);
            A("lvl10", 10, v, "Double Digits", "Reach level 10", 250);
            A("lvl20", 20, v, "Seasoned", "Reach level 20", 500);
            A("lvl35", 35, v, "Elite", "Reach level 35", 1000);
            A("lvl50", 50, v, "Halfway To Legend", "Reach level 50", 2000);
            A("lvl75", 75, v, "Legend", "Reach level 75", 3000);
            A("lvl100", 100, v, "Beyond Legend", "Reach level 100", 5000);
            A("lvl150", 150, v, "Off The Charts", "Reach level 150", 7500);
            A("lvl200", 200, v, "No Life", "Reach level 200", 10000);
            A("perk1", 1, () => Progress.PerkLevels, "First Upgrade", "Buy a perk", 100);
            A("perkall", Progress.PerkIds.Length, () => Progress.PerksAt(1), "One Of Each", "Own every perk at once", 500);
            A("perks", 1, () => Progress.PerksAt(Progress.MaxPerk), "Maxed Out", "Get a perk to its top level", 250);
            A("pl10", 10, () => Progress.PerkLevels, "Investor", "Own 10 perk levels at once", 250);
            A("pl25", 25, () => Progress.PerkLevels, "Well Equipped", "Own 25 perk levels at once", 500);
            A("pl50", 50, () => Progress.PerkLevels, "Powerhouse", "Own 50 perk levels at once", 1500);
            A("mx5", 5, () => Progress.PerksAt(Progress.MaxPerk), "High Five", "5 perks at their top level", 1000);
            A("mx10", 10, () => Progress.PerksAt(Progress.MaxPerk), "Perfect Ten", "10 perks at their top level", 2500);
            A("perkmax", Progress.PerkIds.Length, () => Progress.PerksAt(Progress.MaxPerk), "Fully Loaded", "Every perk at its top level", 7500);

            group = Groups[6];
            v = S("challenges");
            A("day1", 1, v, "Challenge Accepted", "Finish a challenge", 100);
            A("day10", 10, v, "Daily Grind", "Finish 10 challenges", 250);
            A("day25", 25, v, "Regular", "Finish 25 challenges", 500);
            A("day50", 50, v, "Dedicated", "Finish 50 challenges", 1000);
            A("day100", 100, v, "Challenge Hunter", "Finish 100 challenges", 2000);
            A("day250", 250, v, "Nothing Left To Prove", "Finish 250 challenges", 5000);
            A("day500", 500, v, "Challenge Master", "Finish 500 challenges", 7500);
            A("day1000", 1000, v, "Challenge Legend", "Finish 1,000 challenges", 15000);
            v = S("sweeps");
            A("sw1", 1, v, "Clean Sweep", "Finish all 3 at once", 250);
            A("sw10", 10, v, "Spotless", "Finish all 3, 10 times", 1000);
            A("sw50", 50, v, "Perfectionist", "Finish all 3, 50 times", 3000);
            A("sw100", 100, v, "Every Single One", "Finish all 3, 100 times", 5000);
            v = S("refreshes");
            A("ref1", 1, v, "Not That One", "Pay for new challenges", 100);
            A("ref25", 25, v, "Picky", "Pay for new challenges 25 times", 500);

            group = Groups[7];
            v = S("earned");
            A("co500", 500, v, "Pocket Money", "Earn 500 coins in total", 100);
            A("co2500", 2500, v, "Saving Up", "Earn 2,500 coins in total", 100);
            A("co10000", 10000, v, "Rich", "Earn 10,000 coins in total", 250);
            A("co50000", 50000, v, "Loaded", "Earn 50,000 coins in total", 500);
            A("co100000", 100000, v, "Coin Mountain", "Earn 100,000 coins in total", 1000);
            v = S("best_coins");
            A("bc1000", 1000, v, "Piggy Bank", "Have 1,000 coins at once", 100);
            A("bc5000", 5000, v, "Heavy Pockets", "Have 5,000 coins at once", 250);
            A("bc20000", 20000, v, "Dragon Hoard", "Have 20,000 coins at once", 500);
            v = S("spent");
            A("sp1000", 1000, v, "Shopper", "Spend 1,000 coins", 100);
            A("sp10000", 10000, v, "Big Spender", "Spend 10,000 coins", 250);
            v = S("lucky");
            A("lu1", 1, v, "Lucky You", "Get a Lucky Cut", 100);
            A("lu100", 100, v, "Born Lucky", "Get 100 Lucky Cuts", 500);
            v = S("boom");
            A("own", 1, S("own_boomerang"), "It Comes Back", "Buy the boomerang", 500);
            A("bo10", 10, v, "Good Arm", "10 boomerang kills", 250);
            A("bo100", 100, v, "Return To Sender", "100 boomerang kills", 1000);
            A("bo500", 500, v, "Master Thrower", "500 boomerang kills", 3000);
            v = S("best_throw");
            A("bt2", 2, v, "Two Birds", "Cut 2 titans with one throw", 250);
            A("bt3", 3, v, "Hat Trick", "Cut 3 titans with one throw", 1000);
            A("bt5", 5, v, "Bowling", "Cut 5 titans with one throw", 3000);
            v = S("spear");
            A("sk1", 1, () => Skins.Bought, "Looking Sharp", "Buy a grip or handle", 100);
            A("sk8", 8, () => Skins.Bought, "Fashion Hunter", "Buy 8 grips and handles", 250);
            A("sk13", 13, () => Skins.Bought, "Walking Showroom", "Buy 13 grips and handles", 500);
            A("sk20", 20, () => Skins.Bought, "Sharp Dresser", "Buy 20 grips and handles", 750);
            A("sk40", 40, () => Skins.Bought, "Fashion Icon", "Buy 40 grips and handles", 1500);
            A("sk75", 75, () => Skins.Bought, "Handle With Care", "Buy 75 grips and handles", 3000);
            A("ownsp", 1, S("own_spear"), "Thunderstruck", "Buy the thunder spears", 500);
            A("sp10", 10, v, "Boom Goes The Titan", "10 thunder spear kills", 250);
            A("sp100", 100, v, "Lightning Storm", "100 thunder spear kills", 1000);
            A("sp500", 500, v, "God Of Thunder", "500 thunder spear kills", 3000);
            A("pet1", 1, () => Pets.Bought, "Best Friends", "Buy a pet", 250);
            A("pet5", 5, () => Pets.Bought, "Animal Lover", "Buy 5 pets", 1000);
            A("petall", 11, () => Pets.Bought, "Zoo Keeper", "Buy 11 pets", 2500);
            A("petmax", 21, () => Pets.Bought, "Full House", "Buy all 21 pets", 7500);
            v = S("best_spear");
            A("bs3", 3, v, "Chain Reaction", "Kill 3 titans with one spear", 500);
            A("bs6", 6, v, "Clear The Area", "Kill 6 titans with one spear", 2000);

            group = Groups[8];
            v = S("triples");
            A("t1", 1, v, "Triple Threat", "3 kills within 5 seconds", 100);
            A("t25", 25, v, "Three Of A Kind", "Do that 25 times", 250);
            A("t100", 100, v, "Whirlwind", "Do that 100 times", 500);
            v = S("huge");
            A("hu10", 10, v, "Overkill", "10 kills with 1,200 force", 250);
            A("hu100", 100, v, "Way Too Much", "100 kills with 1,200 force", 500);
            A("hu500", 500, v, "Demolition", "500 kills with 1,200 force", 2000);
            v = S("hooked");
            A("hk25", 25, v, "Fully Hooked", "25 kills with both hooks attached", 100);
            A("hk250", 250, v, "Spider", "250 kills with both hooks attached", 500);
            A("hk1000", 1000, v, "Puppet Master", "1,000 kills with both hooks attached", 1500);
            v = S("dry");
            A("dry1", 1, v, "Running On Empty", "A kill with no gas left", 250);
            A("dry25", 25, v, "Who Needs Gas", "25 kills with no gas left", 1000);
            v = S("worn");
            A("worn1", 1, v, "Last Swing", "A kill with an almost broken blade", 100);
            A("worn50", 50, v, "Waste Nothing", "50 kills with an almost broken blade", 1000);
            v = S("night");
            A("ni1", 1, v, "Night Owl", "A kill between midnight and 5 am", 100);
            A("ni100", 100, v, "Go To Bed", "100 kills between midnight and 5 am", 500);
            v = S("early");
            A("ea1", 1, v, "Early Bird", "A kill between 5 and 8 am", 100);
            A("ea100", 100, v, "Titans For Breakfast", "100 kills between 5 and 8 am", 500);

            group = Groups[9];
            v = S("days");
            A("da3", 3, v, "Back For More", "Get kills on 3 days", 250);
            A("da10", 10, v, "Part Of The Squad", "Get kills on 10 days", 1000);
            A("da30", 30, v, "Second Home", "Get kills on 30 days", 3000);
            A("da100", 100, v, "Old Friend", "Get kills on 100 days", 10000);
            v = S("best_streak");
            A("st3", 3, v, "Warming Up", "Get kills 3 days in a row", 250);
            A("st7", 7, v, "Full Week", "Get kills 7 days in a row", 1000);
            A("st30", 30, v, "Full Month", "Get kills 30 days in a row", 5000);
            v = S("best_day");
            A("bd50", 50, v, "Good Day", "50 kills in one day", 250);
            A("bd150", 150, v, "Great Day", "150 kills in one day", 500);
            A("bd400", 400, v, "Cleared My Schedule", "400 kills in one day", 2000);
            Func<int> got = () => { int c = 0; foreach (var a in l) if (a.Got) c++; return c; };
            A("aw10", 10, got, "Award Winner", "Unlock 10 awards", 250);
            A("aw50", 50, got, "Trophy Shelf", "Unlock 50 awards", 1000);
            A("aw100", 100, got, "Trophy Room", "Unlock 100 awards", 2500);
            A("awall", l.Count, got, "Completionist", "Unlock every other award", 20000);
            return l;
        }
    }
}
