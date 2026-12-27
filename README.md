# Autumn (fork: GPU rendering + 7 languages)

A whole year that lives on your Windows desktop. Leaves, petals, snow, and rain fall across the
screen and settle on the top edges of your real windows and on the taskbar. The seasons, the time of
day, and the weather follow your calendar and clock, and the desktop remembers everything between
runs.

It's one small program with no image or sound files and no dependencies, and it's completely
offline. It never reads what's on your screen, only where your windows are.

This is a fork of [pratikgpt/autumn](https://github.com/pratikgpt/autumn) (MIT). All credit for the
original idea, artwork and simulation goes to its author.

## What this fork adds

- **GPU rendering.** The frames are still painted by the original blitter, bit for bit, but they are
  now presented by `autumn_gpu.dll` through Direct3D 11 + DirectComposition (`autumn_gpu.dll` ships
  next to `Autumn.exe`). That moves the desktop composition off `dwm.exe` (software) onto the GPU:
  CPU load drops from roughly 20% to a few percent. If the DLL or the GPU is unavailable, Autumn
  falls back to the original presentation path automatically. Source: `present.cpp`
  (`build_dll.bat` rebuilds it with MinGW-w64).
- **Languages: English, Italiano, Español, Deutsch, 中文, 日本語, 한국어.** Pick one from
  **Language** in the tray menu (the choice is saved in `almanac.txt`). The first run follows the
  Windows display language. Menu, Almanac, secrets, journal notes and notifications are translated,
  and dates use the chosen language's format. CJK languages use a system CJK font for the Almanac.
- **Status panel & advanced settings.** **Panel…** in the tray menu opens a small window with live
  diagnostics (backend, fps/frame timings, leaves, weather/wind, and the whole audio pipeline: device,
  opens, loop gaps, underruns, write failures, mute stretches, device stalls) with **Copy state** and
  **Reset counters**, plus live sliders for leaf density, fall speed, wind strength, rain
  intensity/slant, snow amount/style, master/rain/wind volume and a 30 fps cap. Settings are saved in
  `almanac.txt`.
- **Release automation.** A GitHub Actions workflow builds `Autumn.exe` on Windows and attaches it,
  together with `autumn_gpu.dll`, to the release — no PowerShell needed to use it.

## Download and run

Download `Autumn-windows-x64.zip` from the [latest release](https://github.com/An5675/autumn/releases/latest)
(it contains only `Autumn.exe`, `autumn_gpu.dll`, `README.md`, `LICENSE`), unpack it in a folder and
run `Autumn.exe` (keep `autumn_gpu.dll` next to it). You need Windows 10 or
11 and nothing else. The leaves start falling right away, and the menu is the maple leaf in the
notification area.

The exe isn't code-signed, so SmartScreen may say "Windows protected your PC". Click **More info**,
then **Run anyway**.

### One-click update

Double-click **`updater.bat`** in the repo folder: it downloads the latest `main` from this fork,
copies `src\` over the local one and rebuilds `Autumn.exe` with `build.ps1` (uses `git pull` instead
if the folder is a git clone).

### Build from source

With the C# compiler that ships inside Windows, in the repo folder run:

```
powershell -ExecutionPolicy Bypass -File build.ps1
```

This produces `Autumn.exe`. The GPU backend (`autumn_gpu.dll`) is already built and committed; to
rebuild it from `present.cpp` run `build_dll.bat` (needs MinGW-w64 `g++` in the PATH).

## The year

| | |
|---|---|
| **Spring** | Cherry petals and whole blossoms, April showers, butterflies, a dawn chorus of birdsong |
| **Summer** | Green leaves torn loose in thunderstorms, fireflies and crickets on warm nights |
| **Autumn** | Maple, oak, birch, and ginkgo leaves, gusts, rain, migrating geese, owls after dark |
| **Winter** | Snowfall that builds real snowdrifts, blizzards, icicles, frost on cold mornings, the rare aurora |

- **Seasons** follow the astronomical calendar. The hemisphere is guessed from the Windows time zone.
- **Day and night** come from the real position of the sun for roughly where you are, again guessed
  from the time zone. Everything takes on a golden light at sunrise and sunset and turns moonlit
  blue at night. The moon's phase is real too.
- **Weather** changes on its own every few minutes, with odds that depend on the season: clear,
  breezy, rain, thunderstorms, snow, and blizzards. Rain splashes on ledges, and wet window corners
  keep dripping after the shower stops. Lightning is a soft flash with a forked bolt, and the
  thunder arrives a few seconds later. Snow drifts deeper on the downwind side. Snow melts when it
  warms up.
- **Crickets** chirp faster on warmer nights, following Dolbear's law.

## Things to try

- **Drag a window slowly.** Its leaves and snow ride along with it. **Shake it** and they fly off.
  If it has icicles, they snap off and shatter.
- **Sweep the mouse fast** through a pile to kick it up. You'll hear a crunch. Sweep through snow
  to plow it.
- **Click a falling leaf** to catch it. Let go and it flutters away. The click still reaches the
  window underneath, so nothing breaks.
- **Hold the pointer still** for a moment. A leaf might land on it, snow might pile up on it, or a
  butterfly might perch there. On summer nights, fireflies gather around it.
- **Approach a perched bird slowly.** Move fast and it flies off.
- **Draw a quick circle with the mouse.** Try it.
- **On a frosty winter morning,** move the pointer over the frost to wipe it off.

## Controls

Right-click the maple leaf in the notification area. From there you can:

- open the **Almanac**
- preview any **Season**, **Weather**, or **Time of day**
- summon a gust
- choose more or fewer leaves
- set the sound to off, quiet, or full
- pause
- choose **Let it end**, which blows everything away and exits

Double-click the leaf to open the Almanac.

The **Almanac** is a small book about your desktop's year:

- today's sky: sunrise and sunset, the moon, the next meteor shower
- your tallies of leaves, snowflakes, birds, lightning, and more
- a journal of moments
- the **secrets** you've found, with hints for the rest

Sound is synthesized live and mixed by a small built-in audio engine. It goes quiet when you step
away from the computer, and it closes the audio device when it's silent, so it never keeps the PC
awake. Everything hides during fullscreen video, presentations, and games, and while the PC is
locked. On battery it runs at 30 fps.

```
Autumn.exe          start it (if it's already running, this summons a gust)
Autumn.exe --stop   end it with the farewell gust
```

Your year is saved in `%APPDATA%\Autumn\almanac.txt`: tallies, secrets, the journal, the leaves
and snow on your taskbar, and your settings. Nothing runs at login. To remove everything, delete
this folder and that one.

## How it works

- **Windows.** Each frame, `EnumWindows` and DWM's visible frame bounds list every top-level
  window in z-order. The visible stretches of their top edges become ledges. Window motion is
  smoothed, so gentle drags carry what's on a ledge and shakes throw it.
- **Rendering.** There is one click-through, per-pixel-alpha layered window per monitor.
  Everything is drawn by a hand-written blitter straight into a premultiplied DIB:
  - bilinear affine sprites, with light tinting and additive glow
  - anti-aliased lines and gradient columns
  - dirty pixels gathered on a tile grid and uploaded with `UpdateLayeredWindowIndirect`
  - frames paced to vblank with `DwmFlush`
- **Art.** Everything is drawn from geometry and code: polar keyframes for maples, serrated
  profiles, five-petal blossoms, birds, butterflies, geese seen from below, a snowman, diyas, fern
  frost, and dendrite snowflakes.
- **Sound.** A `waveOut` streaming mixer on its own thread. Rain, wind, crickets, and fire
  crackle are continuous generators. Crunches, thunder, birdsong, owls, geese, chimes, fireworks,
  and breaking ice are one-shots synthesized from noise, sines, envelopes, and filters.
- **Sky.** Low-precision solar position, mean lunation, a temperate climate curve, and a
  Markov chain for the weather.

<details>
<summary>Spoilers: every secret and how to preview it</summary>

There are 21 secrets. Hints are in the Almanac. To force an event on a running instance:

```
Autumn.exe --set season=winter weather=blizzard hour=23
Autumn.exe --set event=aurora        (also: meteor, rainbow, lightning, geese, birds, butterfly,
                                      monarchs, fireflies, whirlwind, heart, snowman, icicles,
                                      frost, diwali, newyear, halloween, christmas, away, year)
Autumn.exe --set season=follow weather=auto hour=real
```

Some things only happen on real dates:

- meteor showers: the Perseids, Orionids, Geminids, and others
- Diwali, on the new moon of Kartika, if you're in India, Nepal, or Sri Lanka
- New Year's midnight
- Halloween dusk
- Christmas
- the solstices and equinoxes

Find eight secrets and the Almanac lets you wind the whole year past in a minute.
</details>

## License

MIT. See [LICENSE](LICENSE).
