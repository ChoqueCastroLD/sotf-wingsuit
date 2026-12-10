# Wingsuit

Craft a wingsuit, keep it in your backpack, and jump off anything high. Open the wings mid-fall and glide over the island: dive for speed, steer by looking, and flare at the last moment to land on your feet.

![Gliding over the forest toward the coast, both hands out at the edges of the view](screenshots/1-flight.png)

Single player and multiplayer. Every player needs the mod. Requires [RedLoader](https://github.com/ToniMacaroni/RedLoader) 0.8.6.

## Getting the suit

Put **5 cloth, 2 duct tape and 2 rope** on the crafting mat.

![The wingsuit as a crafting result on the mat](screenshots/4-crafting.png)

The suit is not worn: it sits folded in your backpack, beside the wetsuit, and it is always ready while you carry it.

![The folded red wingsuit on the backpack mat](screenshots/3-backpack.png)

## Flying

Fall from anywhere at least a few metres high, a cliff, a tree, a rooftop or a glider, and a prompt shows how to open the suit. Press **Jump** and the wings snap open.

You fly where you look. Look down to dive and gather speed, look up to climb on that speed until it runs out, look aside to turn. The keys only fine-tune.

| Key | What it does |
|---|---|
| Jump | Open the wings while falling; while flying, fold them and drop (Jump again to reopen) |
| Mouse | Steer: the flight follows your eyes |
| W / S | Tip the nose down / up a little |
| A / D | Turn a little to either side |
| Sprint (hold) | Push forward for more speed |
| Ctrl (hold) | Spread the wings wide to slow down, and to land softly |

The prompt shows the key you have bound in the game's settings, and goes away as soon as the wings open.

Speed is height and height is speed: a long dive lets you pull up and climb for a while, but a wingsuit only trades speed back for a little height. A pull-up never takes you more than a few metres above where the wings opened. A climb that goes on too long stalls you.

Your body lies flat along the flight, arms spread to stretch the wing cloth and legs apart for the tail wing; in first person the arms frame the view, swept back when you dive and spread wide when you brake. The faster you go, the louder the wind, the more the view shakes and widens, and the more the cloth flutters. Trees, rocks and buildings whoosh past your ears as you skim by them.

![Diving over a forested valley below the snowy mountains](screenshots/2-coast.png)

At top speed, and in a hard pull-up, thin trails of vapour stream off your wingtips. Low over the ground, a wrist altimeter starts to beep, faster and higher the sooner you would hit at the rate you are sinking: when it is a steady chirp, flare.

## Landing

- **Slow and shallow, or braking with Ctrl:** you touch down and run it off, unhurt.
- **Too fast or too steep:** a hard landing knocks you down and hurts.
- **Into a tree, a cliff or the ground at full speed:** a crash, which can kill you.
- **Into water:** a splash. Only very fast dives hurt.

Normal fall damage does not apply while the suit is open, or just after you land with it.

## Multiplayer

Every player flies their own suit. Other players see your wings open, your body lie along the flight and bank into turns, and hear the wind as you pass. Landings, crashes and splashes are seen by everyone.

Dedicated servers are supported: install the mod on the server and on every player. The server flies no one itself, it only passes each player's flight on to the others.

## Settings

In the mod settings menu:

- **Open by itself:** opens the wings without pressing Jump after a long enough fall (off by default).
- **Wind shake**, **Speed widens the view**, **Air streaks:** the feeling of speed, each can be turned off.
- **Wingtip trails:** vapour trails at high speed (yours and other players').
- **Audible altimeter:** the ground-proximity beeps.
- **Controls legend:** show or hide the open prompt.

## For other mods

Other mods can ask whether the player carries a suit, whether they are flying, and open the suit with a given speed (for jumping out of something that flies), and fold it at once (for a seat that catches the player mid-air, as in the [Wright Flyer](https://sotf-mods.com/)). The functions are shared through `AppDomain.CurrentDomain.GetData("wingsuit.api")`, so no reference to this mod is needed; see `Api.cs`.

## Install

Copy the contents of the zip into the game folder, so that `Mods/Wingsuit.dll` and `Mods/Wingsuit/manifest.json` end up in the game's `Mods` folder.

## Building

`dotnet build -c Release`. The project expects the game in the default Steam folder; pass `-p:GameDir=...` if yours is elsewhere. The release zip is written to `ReleaseBuild/`.

## License

MIT
