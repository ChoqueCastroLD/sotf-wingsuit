# Wingsuit

Craft a wingsuit, keep it in your backpack, and jump off anything high. Open the wings mid-fall and glide over the island: dive for speed, steer by looking, and flare at the last moment to land on your feet.

![Gliding high over the golf course, the red wings spread out to each side](screenshots/1-flight.png)

Single player and multiplayer. Every player needs the mod. Requires [RedLoader](https://github.com/ToniMacaroni/RedLoader) 0.8.6.

## Getting the suit

Put **8 cloth, 4 duct tape and 2 rope** on the crafting mat.

![The wingsuit as a crafting result on the mat](screenshots/4-crafting.png)

The suit is not worn: it sits folded in your backpack, beside the wetsuit, and it is always ready while you carry it.

![The folded red wingsuit on the backpack mat](screenshots/3-backpack.png)

## Flying

Fall from anywhere at least a few metres high, a cliff, a tree, a rooftop or a glider, and a small panel shows how to open the suit. Press **Jump** and the wings snap open.

| Key | What it does |
|---|---|
| Jump | Open the wings while falling |
| W / S | Nose down to dive and gain speed / nose up to slow down |
| A / D | Bank and turn. Looking to the side turns you too |
| Sprint | Tuck the arms in: less lift, much more speed |
| Jump (hold) | Flare: pull up hard and bleed off speed, to land |
| Crouch | Close the wings and fall |

The panel shows the keys you have bound in the game's settings, and hides when you land.

The suit flies like a real one: about two and a half metres forward for every metre down. You cannot climb for long, only trade height for speed and speed for a short pull-up. The faster you go, the louder the wind, the more the view shakes and widens, and the more the cloth flutters. Trees, rocks and buildings that rush past close by whoosh past your ears.

![Banking along the coast, the cliffs and the beach below](screenshots/2-coast.png)

## Landing

- **Slow and shallow, or flared:** you touch down and run it off, unhurt.
- **Too fast or too steep:** a hard landing knocks you down and hurts.
- **Into a tree, a cliff or the ground at full speed:** a crash, which can kill you.
- **Into water:** a splash. Only very fast dives hurt.

Normal fall damage does not apply while the suit is open, or just after you land with it.

## Multiplayer

Every player flies their own suit. Other players see your wings open, your body lie along the flight and bank into turns, and hear the wind as you pass. Landings, crashes and splashes are seen by everyone.

## Settings

In the mod settings menu:

- **Open by itself:** opens the wings without pressing Jump after a long enough fall (off by default).
- **Wind shake**, **Speed widens the view**, **Air streaks:** the feeling of speed, each can be turned off.
- **Controls legend:** show or hide the key panel.

## For other mods

Other mods can ask whether the player carries a suit, whether they are flying, and open the suit with a given speed (for jumping out of something that flies). The functions are shared through `AppDomain.CurrentDomain.GetData("wingsuit.api")`, so no reference to this mod is needed; see `Api.cs`.

## Install

Copy the contents of the zip into the game folder, so that `Mods/Wingsuit.dll` and `Mods/Wingsuit/manifest.json` end up in the game's `Mods` folder.

## Building

`dotnet build -c Release`. The project expects the game in the default Steam folder; pass `-p:GameDir=...` if yours is elsewhere. The release zip is written to `ReleaseBuild/`.

## License

MIT
