# tML-Pocket-PC v0.6.0

Desktop (Windows x64 & Linux x64) port of **tML-Pocket-Launcher**, featuring its multicore `tML-Pocket-Patches`, native Rust `tml_perf_core` SIMD kernels, and the official themed Avalonia desktop UI.

## Features
- **Self-Contained Runtime:** No separate .NET 10 install required.
- **Official Icons & 3 Skins:** Embedded app icon (`.exe`, window, installer, Linux `.desktop`) + Forest, tModLoader Blue, and Liquid Glass themes.
- **Play & Instance Profiles:** Auto-detect Steam/GOG, download latest tModLoader from GitHub, and isolate modpacks into separate profiles.
- **Mods & Steam Workshop Downloader:** Download `.tmod` files directly by Steam Workshop ID or URL, search/filter mods, and toggle `enabled.json`.
- **Full Performance Suite (All 34 `PerfConfig.json` Settings):** Flagship / Balanced / Low-End presets + every multicore, SIMD, culling, memory, and multiplayer flag.
- **Patches & ModConfig Editor:** Configure `TML_BUILTIN_PATCH_SETTINGS` and edit `ModConfigs/*.json` with JSON validation.
- **Worlds & Players Library:** View worlds/players and create one-click `.zip` save backups.
- **Benchmarks:** Live `[MobilePerfStats]` telemetry (`fps`, `1% low`, `p95`, `max`, `ram`) saved to CSV and `summary.json`.

## Quick Start
- **Windows:** Run **`tML-Pocket-PC-Setup-win-x64.exe`** (installer) or extract `tML-Pocket-PC-win-x64.zip` and run `TmlPocketPc.App.exe`.
- **Linux:** Extract `tML-Pocket-PC-linux-x64.tar.gz` and run `./launch.sh`.
