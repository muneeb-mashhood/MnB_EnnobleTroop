# MnB_EnnobleTroop (Bannerlord 1.3.15, Mod v1.1.0.0)

A Mount & Blade II: Bannerlord mod that injects noble troop promotion paths into standard culture troop trees.

---

## What This Mod Does

This mod adds a noble-branch upgrade option to selected culture troop lines, allowing players to reach noble troop progression from regular culture trees.

## Runtime Behavior

- Registers a campaign behavior and applies mappings on session launch.
- Uses safe link insertion logic (adds links only when needed).
- Supports fallback culture handling when an explicit mapping is not present.
- Optional validation logging to:  
  `Documents\Mount and Blade II Bannerlord\Configs\ModLogs\MnB_EnnobleTroop.validation.log`

### Fallback Behavior (When JSON Is Missing)

If `ennobletroop.mappings.json` is **missing or not found**, the mod automatically falls back to its built‑in default mappings:

- Empire: `imperial_infantryman -> imperial_vigla_recruit`
- Aserai: `aserai_mameluke_soldier -> aserai_youth`
- Sturgia: `sturgian_warrior -> sturgian_warrior_son`
- Vlandia: `vlandian_spearman -> vlandian_gallant`
- Battania: `battanian_skirmisher -> battanian_highborn_warrior`
- Khuzait: `khuzait_raider -> khuzait_qanqli`

#### WarSails (NavalDLC)
- Nord: `nord_drengr -> nord_ungmann`  
  > Applied only if WarSails (NavalDLC) is enabled.

If the JSON file **exists**, its mappings are used instead.

---

## Load Order

Place **MnB_EnnobleTroop** after mods that add or replace troop trees.

---

## Customizing Troop-to-Noble Mappings (JSON)

You can control which troops can upgrade to noble troops by editing:

`ModuleData/ennobletroop.mappings.json`

### How to Edit the JSON

- Open the file in any text editor (VS Code, Notepad++, etc.).
- Each entry in the `mappings` array defines one culture mapping:

```json
{
  "mappings": [
    { "cultureId": "empire", "sourceId": "imperial_infantryman", "targetId": "imperial_vigla_recruit" },
    { "cultureId": "nord", "sourceId": "nord_drengr", "targetId": "nord_ungmann" }
  ]
}
````

> Note: JSON does not allow trailing commas. Ensure the last entry has no comma.

*   `cultureId`: Culture string ID (e.g., `empire`, `nord`)
*   `sourceId`: Normal troop ID, e.g. Imperial Infantryman
*   `targetId`: Noble troop ID, e.g. Imperial Vigla
In simple words, sourceId is promote Imperial Infantryman to Imperial Vigla

### Adding Support for New Mods or Overhauls

*   Add new mappings for custom cultures (e.g., Realm of Thrones, Age of Men).
*   Update or remove mappings if a mod replaces vanilla troops.
*   Missing troops or cultures are skipped and logged as warnings (the game will not break).

### Tips

*   Always use exact string IDs from the mod’s XML files.
*   You may add as many mappings as needed.
*   Restart the game after editing for changes to apply.

***

## Notes

*   This mod applies changes at runtime (session launch), not by rewriting base game files.

***

## Repo Layout (For Contributors)

*   `Core/` — C# runtime logic (`EnnobleTroopSubModule`, behavior, mapping table)
*   `_Module/` — Bannerlord module files (`SubModule.xml`, `ModuleData/*`)
*   `.vscode/build-release.ps1` — build + deploy script
*   `_Workshop/` — Steam Workshop helper scripts

***

## Prerequisites (For Development)

*   Windows
*   Bannerlord installed
*   .NET SDK with `net48` targeting support
*   Access to Bannerlord `Modules` directory

***

## Environment Setup

This repo uses a local `.env` file for machine-specific paths.

1.  Copy `.env.sample` to `.env`
2.  Edit values for your machine:

```dotenv
GAME_DIR=Path\To\Steam\steamapps\common\Mount & Blade II Bannerlord
GAME_MODULE_DIR=Path\To\Steam\steamapps\common\Mount & Blade II Bannerlord\Modules\MnB_EnnobleTroop  # deploy target
MOD_ROOT=Path\To\Steam\steamapps\common\Mount & Blade II Bannerlord\Modules\MnB_EnnobleTroop         # repo root (usually same)
```

> `.env` is gitignored. `.env.sample` is committed.

***

## Build and Deploy

### Recommended (VS Code)

Run the task **`build release x64`**.

This will:

*   Build `MnB_EnnobleTroop.csproj` in Release
*   Copy `SubModule.xml` and `ModuleData/*`
*   Copy output binaries to `bin/Win64_Shipping_Client`

If Bannerlord is running, close it and re-run.

### Direct Command (PowerShell)

```powershell
powershell -NoProfile -ExecutionPolicy Bypass -File .vscode\build-release.ps1
```