# Doggo Maps

The better maps of [DoggoLeveling](../README.md), as a mod of their own: Better Titan Forest, Foxwood Camp on Training, the old keep and Greywatch on Utgard, the new and the old Shiganshina, Crystal Caverns, and Deep Caverns: the same map with many more caves.

It needs DoggoLeveling 1.84.0 or newer. Normally you don't install it yourself: DoggoLeveling asks you and fetches it. By hand: unzip it and put the folder with `DoggoMaps.dll` in `BepInEx/plugins`.

You switch the maps in the menu of DoggoLeveling, under *Maps*. To play without them, delete the folder `DoggoMaps-...` in `BepInEx/plugins`.

The old Shiganshina, the houses and some pictures come from Attack on Quest and belong to its makers. They are used with their permission in this free mod.

**How it hangs together:** `Maps.cs` in DoggoLeveling says what the rest of the mod asks the maps (`MapsApi`). `MapsPlugin.cs` here answers. The caverns come from one file, `art/cave.pak`, which `quest/tools/cave` makes: `caves.py`, `cavemesh.py`, `cavepack.py`, and `cavetest.py` looks for holes in it.
