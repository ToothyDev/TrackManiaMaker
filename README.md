# TrackManiaMaker

> [!IMPORTANT]
> **This project is fully vibe coded.** The code, tests and documentation are written by AI (Claude Code), directed and
> play-tested by a human. I'd rather be open about that, so you can decide for yourself what you think of it.

Random, always drivable tracks for **TrackMania Nations Forever**. Pick a style and a length, get a real map file, and race it in
the game.

![The app showing a generated tech track from above, with its medal times](docs/images/app.png)

## Features

- **Eight styles:** tech, fullspeed, dirt, race, speed, obstacle, amplified and chaos.
- **Checked before it's built:** every track must pass geometry rules and a simulated run, with physics measured from real replays.
- **Real stunts:** loops, wallrides, pipes, jumps and ring checkpoints, built the way real maps build them.
- **Ready to race:** maps come with medal times and a thumbnail.
- **Repeatable:** the same style, length and seed give the same track (with the same generator version).

Only the Stadium environment, the one in Nations Forever, is supported. Scenery and multilap tracks are among the
[open issues](https://github.com/ToothyDev/TrackManiaMaker/issues).

## Getting started

1. Download the archive for Windows or Linux from the [releases page](https://github.com/ToothyDev/TrackManiaMaker/releases) and
   unpack it anywhere. There is nothing to install.
2. Start `TrackManiaMaker.Gui`. If Windows warns about an unknown app (the program isn't signed), choose **More info**, then
   **Run anyway**.
3. Choose **New Track**, then a style and a length. A seed is optional.
4. Press **Send to Game**. The map appears in the folder `TrackManiaMaker` of the game's track list.

If the app doesn't find your game folder, set it in **Settings**. At every start the app asks GitHub whether there is a newer
version; you can turn that off there too.

**To update,** close the app and unpack the new version to the same place, replacing the files. Your tracks and settings stay.

## Command line

The download also contains `trackmaniamaker`, which does the same from a terminal:

```
trackmaniamaker generate --environment Stadium --type fullspeed --seed 42 --time 45 --output track.spec.json
trackmaniamaker build track.spec.json --output track.Challenge.Gbx
```

Put the map in `Documents\TrackMania\Tracks\Challenges\` to play it. All commands: [docs/cli.md](docs/cli.md).

## How it works

```
generator → track description (JSON) → validator → builder → .Challenge.Gbx
```

The generator joins game blocks and ready-made elements such as loops, using data on how real maps combine them. The validator
checks that every piece fits and simulates the drive. Only then does the builder write the map, with
[GBX.NET](https://github.com/BigBang1112/gbx-net).

## Building from source

Needs the [.NET 10 SDK](https://dotnet.microsoft.com/download/dotnet/10.0).

```
dotnet build
dotnet test
dotnet run --project src/TrackManiaMaker.Gui
```

More: [building and releasing](docs/releasing.md), [track types](docs/track-types.md),
[track description format](docs/spec-format.md), [design decisions](docs/decisions/README.md).

## License

[GPL-3.0](LICENSE). The app's font is based on Gillius ADF No2 by Arkandis Digital Foundry
([GPL with font exception](src/TrackManiaMaker.Gui/Assets/Fonts/Gillius-COPYING.txt)); the globe uses coastlines from
[Natural Earth](https://www.naturalearthdata.com/) (public domain). The libraries used are listed in the
[third-party notices](THIRD-PARTY-NOTICES.txt). Nothing in the app is taken from the game.
