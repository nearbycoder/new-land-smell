<p align="center"><img src="press/logo.svg" width="720" alt="New Land Smell"></p>

You are a volcano. It is your first day, and there is nothing here but sea.

**[Play it in your browser](https://nearbycoder.github.io/new-land-smell/play/)** · **[Website](https://nearbycoder.github.io/new-land-smell/)** · **[Downloads](https://github.com/nearbycoder/new-land-smell/releases)**

Hold, and pressure builds. Let go, and you erupt, exactly as big as the pressure you saved. Point, and the lava runs there. It crusts, cools and becomes ground you own for ever. Rock turns to moss, moss to forest, and then somebody arrives in a canoe with a goat.

- **You shape the land by hand.** It is a real height field with real lava in it. Bays bring fish, ridges catch rain, flat ground makes farms, and a warm hollow makes a very popular spa.
- **Nobody is ever hurt.** They always get out in time, with luggage. Then they leave a review.
- **It ends.** Five acts, about three hours, and an authored ending. Afterwards you can stay awake for as long as you like.
- No ads, no purchases, no accounts, and nothing that punishes you for putting it down.

## Download

| | | |
| --- | --- | --- |
| [Windows](https://github.com/nearbycoder/new-land-smell/releases/download/v1.0.0/new-land-smell-1.0.0-windows.zip) | zip | Windows 10 or 11, 64-bit |
| [Mac](https://github.com/nearbycoder/new-land-smell/releases/download/v1.0.0/new-land-smell-1.0.0-mac.zip) | zip | Apple silicon, M1 or newer |
| [Linux](https://github.com/nearbycoder/new-land-smell/releases/download/v1.0.0/new-land-smell-1.0.0-linux.zip) | zip | 64-bit x86 |
| [Android](https://github.com/nearbycoder/new-land-smell/releases/download/v1.0.0/new-land-smell-1.0.0-android.apk) | apk | Android 8 or newer, 64-bit ARM |

None of these has a paid certificate, so Windows, Mac and Android ask once whether you mean it. The README in each zip says what to click. Checksums are in [SHA256SUMS.txt](https://github.com/nearbycoder/new-land-smell/releases/download/v1.0.0/SHA256SUMS.txt). On an iPhone or iPad, use the browser version.

## Controls

| | Mouse | Touch | Keyboard | Gamepad |
| --- | --- | --- | --- | --- |
| Build pressure, erupt | Hold and let go | Hold and let go | Hold Space | Hold A |
| Steer the lava | Point | Drag the finger that holds | WASD or arrows | Left stick |
| Turn the island | Right button and drag | Two fingers | Q and E | Right stick |
| Closer, further | Wheel | Pinch | | Triggers |

You never have to click fast. Holding too long does no harm.

## Build it

You need Unity 7000.0.0b2 with the modules for the platforms you want, on Linux.

```sh
tools/check.sh             # compiles the scripts in seconds, without opening the editor
tools/build.sh web         # or windows, mac, linux, android, all
tools/release.sh 1.0.0     # packs the downloads and the website into dist/
```

| Folder | What is in it |
| --- | --- |
| [`unity/Assets/Core`](unity/Assets/Core) | The rules: lava, life, people, prices. Plain C# with no Unity types |
| [`bot`](bot) | A robot that plays the whole game without a picture, to check the balance and that the ending can be reached |
| [`unity/Assets/Scripts`](unity/Assets/Scripts), [`Shaders`](unity/Assets/Shaders) | Everything you can see and hear |
| [`models`](models), [`audio`](audio) | The sources of every model, texture and sound |
| [`site`](site), [`trailer`](trailer), [`press`](press) | The website, the shot list for the trailer, and the press kit |

The design is in [`docs/DESIGN.md`](docs/DESIGN.md).

## Licence

MIT, see [LICENSE](LICENSE). Engine, fonts and tools are listed in [CREDITS.md](CREDITS.md). One of [eight small, finished games](https://nearbycoder.github.io/numbers-go-up/) about numbers going up.
