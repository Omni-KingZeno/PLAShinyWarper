# PLAShinyWarper

![License](https://img.shields.io/badge/License-AGPLv3-blue.svg)
![GitHub Downloads (all assets, all releases)](https://img.shields.io/github/downloads/Omni-KingZeno/PLAShinyWarper/total)

## About

A standalone 64-bit Windows (`.NET 10` WinForms) companion application for **Pokémon Legends: Arceus (v1.1.1)** on a modded Nintendo Switch running `sys-botbase` (Wi-Fi) or `usb-botbase` (USB).

Combines live warping (on foot and on all 5 Ride Pokémon), time & weather editing, overworld shiny radar, an interactive 2D Hisui map, Mass Outbreak / Massive Mass Outbreak (MO/MMO) scanning & path permutation (`PermuteMMO`), an automated shiny hunting bot, a 25-preset multi-spawner permuter, a Space-Time Distortion scanner/trigger, an `EtumrepMMO` group seed reverser, a live wild battle viewer, and shaking tree / ore crystal / box landmark scanning into one offline-capable desktop app.

---

## Support Server
Please refer to the [Wiki](https://github.com/Omni-KingZeno/PLAShinyWarper/wiki) first for usage information and help, since most questions are answered there. If you have looked and need additional help, you can join the dedicated Discord server below!

[<img src="https://canary.discordapp.com/api/guilds/1581074858270523495/widget.png?style=banner2">](https://discord.gg/56cWRKEAX3)

---

## Features

- **Connection & Safety Controls:** Unified **Wi-Fi (`sys-botbase`) / USB (`usb-botbase`)** dropdown selector (switching the input between IP and USB Port), live player coordinate readout, Pokédex & Shiny Charm roll sync status, configurable `TP Y+` offset, Invincible Trainer toggle, and automatic disabling of Switch-dependent buttons and teleport actions when disconnected.
- **Warper & Environment (Tab 1):** Saved positions (`positions.txt`), free warp D-pad, Time of Day read/write + period presets, Weather overrides, instant Space-Time Distortion trigger, and virtual controller detach. Reading and writing player coordinates works seamlessly both **on foot** and while riding **any of the 5 Ride Pokémon** (Wyrdeer, Ursaluna, Basculegion, Sneasler, Braviary).
- **Live Shinies & Map (Tab 2):** 1:1 square interactive 2D Hisui map (`0..1024 × 0..1024`) with cursor-anchored scroll-wheel zoom and drag-pan, bulk RAM spawner radar (regular spawns, static alphas, legends/genies, MO/MMO outbreaks, and distortions), shiny advance lookahead, auto-poll, and double-click/right-click teleporting.
- **Outbreaks & MMO Permuter (Tab 3):** Scans all 5 Hisui areas for MO & MMO outbreaks, syncs live Pokédex & Shiny Charm rolls, evaluates direct Wave 1 + Bonus Wave spawns, runs `PermuteMMO` pathfinding with behavior-aware multi-battle filtering for docile/skittish species, and includes a built-in **MMO Trace Recorder** for step-by-step live diagnostics.
- **Auto Shiny Hunter (Tab 4):** Automated hunting bot supporting `LiveRadarMonitor`, `OutbreakMmoReset`, `StaticAlphaReset` (configurable advance lookahead + Jubilife return/re-enter reset), `DistortionReset` (automated game-restart scanning), and `WarpLoop` modes with species/shiny/alpha/square filters plus auto-teleport, Invincible, and HOME-on-match options.
- **Multi-Spawners & Distortions (Tab 5):** All 25 multi-spawner presets (with live Group ID seed reading, manual seed entry, and `A1`/`A2` despawn pathing) plus Space-Time Distortion scanning, triggering, and teleporting.
- **Seed Reverser & Battle Viewer (Tab 6):** `EtumrepMMO` Z3-backed group seed reversal from `.pa8` files, live battle wilds, or live box ranges (supporting MO/MMO and Multi-Spawn modes), plus a live wild battle viewer and `.pa8` dumper.
- **Trees & Landmarks (Tab 7):** Live RAM and offline `main` save scanning of save block `0x0A49F0EF` for shaking trees, ore crystals, and crates/boxes across all 5 Hisui areas — displaying `SHAKING` and `SPARKLING` (5% rare-item) states, shiny/species/type/unmapped filters, shiny advance lookahead (`Next ★`), map plotting, double-click teleporting, and bundled encounter catalogs.
- **100% Offline Assets:** Bundled Hisui Pokédex sprites (`Non-Shiny` & `Shiny`), map icons, reference spawner JSONs, and landmark catalogs (`Resources/Landmarks/*.json`) — runtime radar reads directly from Switch RAM.

---

## Requirements

- **OS:** Windows 10 / 11 (64-bit / `x64` required for Z3 and `PLA-SeedFinder_64.dll`).
- **Runtime:** [.NET 10 Desktop Runtime (x64)](https://dotnet.microsoft.com/download/dotnet/10.0).
- **Console:** Modded Nintendo Switch running:
  - **Pokémon Legends: Arceus v1.1.1** (`Title ID: 01001F5010DFA800`, `Build ID: AEE8F150DDA1B5A8`)
  - **sys-botbase** (Wi-Fi, TCP port `6000`) **or** **usb-botbase** (USB with `libusbK` driver/filter for `VID 0x057E`, `PID 0x3000`).

---

## Building from Source

Requires the **.NET 10 SDK** and the sibling repositories `PermuteMMO` and `EtumrepMMO` cloned beside `PLAShinyWarper`:

```text
repos/
  PLAShinyWarper/
  PermuteMMO/
  EtumrepMMO/
```

```powershell
dotnet restore PLAShinyWarper.sln
dotnet build PLAShinyWarper.sln -c Release -p:Platform=x64
```

Output is generated at `PLAShinyWarper\bin\x64\Release\net10.0-windows\`.

---

## Attributions & Credits

- **[PLAWarper](https://github.com/Omni-KingZeno/PLAWarper)** — Original warping base & `positions.txt` / `config.txt` format.
- **[NHSE.Injection](https://github.com/kwsch/NHSE)** (kwsch) — `sys-botbase` / `usb-botbase` RAM read/write interface.
- **[PermuteMMO](https://github.com/kwsch/PermuteMMO)** (kwsch) — Outbreak/MMO block structures, encounter tables, and permutation engine.
- **[EtumrepMMO](https://github.com/kwsch/EtumrepMMO)** (kwsch) — Z3-backed group seed reversal library (`PLA-SeedFinder_64.dll`).
- **[PKHeX.Core](https://github.com/kwsch/PKHeX)** (kwsch) — `PA8`, `Xoroshiro128Plus`, species/nature tables, and Pokédex save parsing.
- **[NotForkBot.NET](https://github.com/zyro670/NotForkBot.NET)** — Multi-spawner presets, distortion tables/coordinates, static alpha & legend tables, and PLA 1.1.1 patches.
- **[PLA-Live-Map](https://github.com/Lincoln-LM/PLA-Live-Map)** — Spawner data JSONs, map icons, and live spawner/battle layout.
- **[CaptureSight](https://github.com/zaksabeast/CaptureSight)** — PLA live wild battle pointer reference.
- **[pkNX](https://github.com/kwsch/pkNX)** — Landmark encounter catalogs & reward table dumps.
- **[sys-botbase](https://github.com/olliz0r/sys-botbase)** / **[usb-botbase](https://github.com/Koi-3088/USB-Botbase)** — Switch RAM read/write and virtual controller backend.

## License

Licensed under the [GNU Affero General Public License v3.0](LICENSE).

