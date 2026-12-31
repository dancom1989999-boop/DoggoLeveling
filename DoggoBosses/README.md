# Doggo Bosses

The bosses of [DoggoLeveling](../README.md) that come with a flare, as a mod of their own: the Beast Titan, the Attack Titan, the Jaw Titan, the Colossal Titan, the Rod Reiss Titan, and the Ymir and Eren Founding Titans.

It needs DoggoLeveling 1.98.0 or newer. Normally you don't install it yourself: DoggoLeveling asks you and fetches it. By hand: unzip it and put the folder with `DoggoBosses.dll` in `BepInEx/plugins`.

To play without it, delete the folder `DoggoBosses-...` in `BepInEx/plugins`. The menu of DoggoLeveling then says "This needs Doggo Bosses" where it is missing.

The host calls the bosses with flares, as before. Their pages are in the menu of DoggoLeveling, under *Bosses*.

## Credits
**Credit:** the bodies of both Jaw Titans are made from "AoT 4 - Porco Galliard Jaw Titan" and "aot 4 - falco jaw titan fv 3d model" by **HiGuys920** on Sketchfab, licence [CC BY 4.0](https://creativecommons.org/licenses/by/4.0/). Changed: new skeletons, mouths, wings, pictures and moves, and fewer triangles. [Porco](https://sketchfab.com/3d-models/aot-4-porco-galliard-jaw-titan-3d-model-38ba8a362dfb44c4bf402adee9188bcd), [Falco](https://sketchfab.com/3d-models/aot-4-falco-jaw-titan-fv-3d-model-09cc1dd0467344f9acc9a9d6b51f652e)

The Colossal Titan is made from "Colossal Titan" by **Falah3D** on Sketchfab ([here](https://sketchfab.com/3d-models/colossal-titan-a4e73ec043e646dc9138f8346165987a)), licence [CC BY 4.0](https://creativecommons.org/licenses/by/4.0/). Changed: new mesh, skeleton, pictures and moves.

The Rod Reiss Titan is made from "Rod Reiss Titan" by **Lightning McQueen productions**, the Ymir and Eren Founding Titans from "AoT 4 - Ymir Founding Titan (F.V) (3D Model)" and "AoT 4 - Eren Founding Titan (F.V) (3D Model)" by **HiGuys920**, and the Smiling Titan from "Aot Smiling Titan rig" by **Prime Slayer3D**, all on Sketchfab, licence [CC BY 4.0](https://creativecommons.org/licenses/by/4.0/). Changed: new meshes, skeletons, pictures and moves.

**Credit:** the Attack Titan's model, textures, animations and sounds are from Attack on Quest and are used with the permission of its makers. They are not mine, and they are not a release of the game.

**Credit:** the Beast Titan's model, textures, animations and voice were made by the makers of [Attack on Quest](https://aoq.itch.io/attack-on-quest) and are used here with their permission. They are not mine, and they are not a release of the game or its files.

**How it hangs together:** DoggoLeveling has the levels, the menu, the flares and the talking between players. `BossesPlugin.cs` starts this mod, and `Here.cs` is what it hands over to DoggoLeveling.
