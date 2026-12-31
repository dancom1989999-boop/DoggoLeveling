# Doggo Games

The games of [DoggoLeveling](../README.md) that the host of a room can start, as a mod of their own: paintball, capture the flag, dodgeball, the races and the other games.

It needs DoggoLeveling 1.98.0 or newer. Normally you don't install it yourself: DoggoLeveling asks you and fetches it. By hand: unzip it and put the folder with `DoggoGames.dll` in `BepInEx/plugins`.

To play without it, delete the folder `DoggoGames-...` in `BepInEx/plugins`. The menu of DoggoLeveling then says "This needs Doggo Games" where it is missing.

The games *Dungeon*, *Zombies* and *Protect the castle* need Doggo Dungeon too.

**How it hangs together:** DoggoLeveling has the menu, the places and the talking between players. `GamesPlugin.cs` starts this mod, and `Here.cs` is what it hands over to DoggoLeveling.
