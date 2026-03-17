# AWG's Advanced Settings

> A comprehensive Quality of Life mod for **Schedule I** — 18 configurable gameplay multipliers, per-save configuration, an in-game settings panel, presets, and Safe Mode.

[![MelonLoader](https://img.shields.io/badge/MelonLoader-0.7.0-blue)](https://github.com/LavaGang/MelonLoader)
[![Game](https://img.shields.io/badge/Schedule%20I-latest-green)](https://store.steampowered.com/app/1579380/Schedule_I/)
[![Version](https://img.shields.io/badge/version-1.0.0-orange)](https://github.com/AWG9/AWGs-Advanced-Settings/releases)

---

## Features

- **18 Configurable Multipliers** across 8 categories
- **Per-Save Settings** — each save slot has its own independent config
- **In-Game Config Panel** — configure before starting a new save, no restarts needed
- **Presets** — Vanilla, Casual, Hustle, and Chaos
- **Safe Mode** — restricts sliders to stable ranges (enabled by default)
- **Color-Coded Stability Zones** — green / yellow / orange / red risk indicators

---

## Settings

### Inventory & Storage
| Setting | Description | Default |
|---------|-------------|---------|
| Stack Size | Multiplies max item stack count | 1.0× |
| Storage Size | Multiplies storage container slot count | 1.0× |

### Workers
| Setting | Description | Default |
|---------|-------------|---------|
| Movement Speed | Worker walking & pathfinding speed | 1.0× |
| Efficiency | Overall worker task completion rate | 1.0× |

### Property
| Setting | Description | Default |
|---------|-------------|---------|
| Employee Slots | Max employees per property | 1.0× |

### Production
| Setting | Description | Default |
|---------|-------------|---------|
| Station Speed | Drying racks, mixing stations, chemistry stations | 1.0× |
| Growth Speed | Plant / crop growth rate | 1.0× |

### Money Laundering
| Setting | Description | Default |
|---------|-------------|---------|
| Launder Speed | Speed of laundering operations | 1.0× |
| Launder Amount | Max amount per laundering operation | 1.0× |
| Bank Deposit | Deposit size per laundering cycle | 1.0× |
| Deposit Interval | Time between laundering completions | 1.0× |

### Economy
| Setting | Description | Default |
|---------|-------------|---------|
| Customer Budget | How much customers spend per week | 1.0× |
| XP Multiplier | Experience earned per action | 1.0× |

### Gambling
| Setting | Description | Default |
|---------|-------------|---------|
| Win Chance | Casino payout multiplier | 1.0× |
| Reward | Casino reward multiplier | 1.0× |
| Bet Amount | Casino bet size multiplier | 1.0× |

### Time
| Setting | Description | Default |
|---------|-------------|---------|
| Day Speed | How fast in-game time passes | 1.0× |

---

## Installation

### Via r2modman / Thunderstore Mod Manager (recommended)
1. Search for **AWG's Advanced Settings** in the mod manager
2. Click **Install**
3. Launch the game through the mod manager

### Manual
1. Install [MelonLoader 0.7.0](https://github.com/LavaGang/MelonLoader)
2. Place `ScheduleIQoLMod.dll` in `<game folder>/Mods/`
3. Launch the game

---

## How to Use

1. Launch Schedule I and click **New Game**
2. The **AWG's Advanced Settings** panel appears on the left of the setup screen
3. Adjust multipliers, pick a preset, or toggle Safe Mode
4. Click **Start Game** — settings are saved to that save slot automatically
5. Settings load automatically when you continue an existing save

---

## Configuration Files

Settings are stored as `qol_settings.json`:

| Location | Purpose |
|----------|---------|
| `<game>/UserData/ScheduleIQoLMod/qol_settings.json` | Global defaults |
| `<saves>/SaveGame_X/qol_settings.json` | Per-save overrides |

You can edit these JSON files directly while the game is not running.

---

## Safe Mode

Safe Mode (enabled by default) clamps multipliers to stable ranges:

| Category | Range |
|----------|-------|
| General settings | 0.5× – 2.0× |
| Laundering, XP, Gambling | 0.75× – 1.5× |

Disable Safe Mode in the panel to access the full **0.1× – 10.0×** range.

## Stability Zones

| Color | Range | Notes |
|-------|-------|-------|
| 🟢 Green | up to 1.5× | Safe — no issues expected |
| 🟡 Yellow | 1.5× – 2.5× | Moderate — generally stable |
| 🟠 Orange | 2.5× – 5.0× | High — may cause issues |
| 🔴 Red | above 5.0× | Extreme — expect instability |

---

## Building from Source

Requirements: **.NET 6 SDK**, **MelonLoader 0.7.0**, **Schedule I** installed via Steam.

```bash
cd "Schedule 1 Setting Mod"
dotnet build
# DLL is automatically copied to <game>/Mods/ on build
```

Game path is resolved from `$(GameDir)` in the `.csproj`. Edit it if your install path differs.

---

## Compatibility

- Requires **MelonLoader 0.7.0**
- Compatible with the latest version of Schedule I
- Works alongside other MelonLoader mods
- Does **not** modify save files — settings are stored in a separate JSON file

---

## Credits

Created by **AWG**
