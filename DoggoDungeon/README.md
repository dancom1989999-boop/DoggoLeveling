# Doggo Dungeon

The dungeon of [DoggoLeveling](../README.md) and the big bosses of the menu, as a mod of their own:
* the dungeon with its weapons
* the ten monster bosses: Monkey King, Storm Roc, Sand Wyrm, Widow Queen, Kraken, Ember Dragon, Stone Golem, Ghost Samurai, Wall Ripper and Giant Lumberjack
* the Mountain Titan and Captain Rusk

It needs DoggoLeveling 1.98.0 or newer. Normally you don't install it yourself: DoggoLeveling asks you and fetches it. By hand: unzip it and put the folder with `DoggoDungeon.dll` in `BepInEx/plugins`.

To play without it, delete the folder `DoggoDungeon-...` in `BepInEx/plugins`. The menu of DoggoLeveling then says "This needs Doggo Dungeon" where it is missing.

The dungeon is started like a game, so it needs Doggo Games too.

**How it hangs together:** `DungeonPlugin.cs` starts this mod, and `Here.cs` is what it hands over to DoggoLeveling.
