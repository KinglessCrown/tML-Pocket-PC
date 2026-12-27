# tML-Pocket-PC

A desktop (Windows x64 & Linux x64) port of **tML-Pocket-Launcher**, bringing its multicore `tML-Pocket-Patches` and native Rust `tml_perf_core` SIMD kernels to PC.

## Quick Start (Windows x64)
1. Install **.NET 10 Desktop Runtime** (x64).
2. Extract `tML-Pocket-PC-win-x64.zip`.
3. Run **`TmlPocketPc.App.exe`** (GUI) or **`TmlPocketPc.exe`** (CLI).
4. Click **Auto-Detect Steam / GOG** (or point to `tModLoader.dll` and `Terraria/Content`), tune your **Performance & Multicore** settings, and click **Launch tML-Pocket-PC**.

## Quick Start (Linux x64)
1. Install **.NET 10 Runtime** (x64).
2. Extract `tML-Pocket-PC-linux-x64.tar.gz`.
3. Run `./launch.sh` (or `./TmlPocketPc.App`).

## CLI Usage
```
TmlPocketPc [--tml <path-to-tModLoader.dll>] [--content <path-to-Terraria/Content>] [--data <save-root>] [-- <extra tML args>]
```
