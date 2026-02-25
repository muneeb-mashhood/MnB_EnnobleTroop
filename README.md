# MnB_EnnobleTroop

A Mount & Blade II: Bannerlord mod that injects noble troop promotion paths into standard culture troop trees.

## What this repo does

This mod adds a noble-branch upgrade option to selected culture troop lines, so players can reach noble progression from regular culture trees.

### Explicit mappings included

- Empire: `imperial_infantryman -> imperial_vigla_recruit`
- Aserai: `aserai_mameluke_soldier -> aserai_youth`
- Sturgia: `sturgian_warrior -> sturgian_warrior_son`
- Vlandia: `vlandian_spearman -> vlandian_gallant`
- Battania: `battanian_skirmisher -> battanian_highborn_warrior`
- Khuzait: `khuzait_raider -> khuzait_qanqli`

### Runtime behavior

- Registers a campaign behavior and applies mappings on session launch.
- Uses safe link insertion logic (adds links only when needed / not already present).
- Supports fallback culture handling when explicit mapping is not present.
- Optional validation logging to:
  - `Documents\Mount and Blade II Bannerlord\Configs\ModLogs\MnB_EnnobleTroop.validation.log`

## Repo layout

- `Core/` — C# runtime logic (`EnnobleTroopSubModule`, behavior, mapping table)
- `_Module/` — Bannerlord module files (`SubModule.xml`, `ModuleData/*`)
- `.vscode/build-release.ps1` — build + deploy to local Bannerlord `Modules` path
- `_Workshop/` — Steam workshop create/update helper scripts

## Prerequisites

- Windows
- Bannerlord installed
- .NET SDK with `net48` targeting support
- Access to your Bannerlord `Modules` directory

## Environment setup

This repo uses a local `.env` file for machine-specific paths.

1. Copy `.env.sample` to `.env`
2. Edit values for your machine:

```dotenv
GAME_DIR=Path\To\Steam\steamapps\common\Mount & Blade II Bannerlord
GAME_MODULE_DIR=Path\To\Steam\steamapps\common\Mount & Blade II Bannerlord\Modules\MnB_EnnobleTroop
MOD_ROOT=Path\To\Steam\steamapps\common\Mount & Blade II Bannerlord\Modules\MnB_EnnobleTroop
```

> `.env` is gitignored. `.env.sample` is committed.

## Build and deploy

### Recommended (main script)

Run the VS Code task `build release x64` (uses `.vscode/build-release.ps1`).

What it does:
- Builds `MnB_EnnobleTroop.csproj` in Release
- Copies `SubModule.xml` and `ModuleData/*` to your module folder
- Copies output binaries to `bin/Win64_Shipping_Client`

If Bannerlord is running and a file is locked, re-run after closing the game.

### Direct command (PowerShell)

From repo root:

```powershell
powershell -NoProfile -ExecutionPolicy Bypass -File .vscode\build-release.ps1
```

## Workshop deployment

- Create item: `_Workshop/WorkshopCreate.bat`
- Update item: `_Workshop/WorkshopUpdate.bat`

Both scripts load `.env` from this repo and invoke Bannerlord’s workshop uploader:
`%GAME_DIR%\bin\Win64_Shipping_Client\TaleWorlds.MountAndBlade.SteamWorkshop.exe`

## Notes

- This mod applies changes at runtime (session launch), not by permanently rewriting base game files.
- Keep `_Module/ModuleData/ennobletroop.settings.json` under version control for config defaults.
