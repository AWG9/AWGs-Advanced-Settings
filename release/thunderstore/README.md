# Schedule I QoL Mod

A comprehensive Quality of Life mod for **Schedule I** that lets you customize 17 gameplay modifiers with per-save configuration.

## Features

- **17 Configurable Settings** across 8 categories
- **Per-Save Settings** - each save file has its own config
- **In-Game Config Panel** - configure settings when creating a new save
- **Presets** - Vanilla, Casual, Hustle, and Chaos presets
- **Safe Mode** - restricts values to stable ranges (enabled by default)
- **Color-Coded Stability Zones** - green/yellow/orange/red indicators

## Settings

### Inventory & Storage
| Setting | Description | Default |
|---------|-------------|---------|
| Stack Size | Multiplies max item stack count | 1.0x |
| Storage Size | Multiplies storage container slot count | 1.0x |

### Workers
| Setting | Description | Default |
|---------|-------------|---------|
| Movement Speed | Worker walking/pathfinding speed | 1.0x |
| Efficiency | Overall worker task completion rate | 1.0x |

### Property
| Setting | Description | Default |
|---------|-------------|---------|
| Employee Slots | Max employees per property | 1.0x |

### Production
| Setting | Description | Default |
|---------|-------------|---------|
| Station Speed | Processing speed for drying racks, mixing stations, etc. | 1.0x |
| Growth Speed | Plant/crop growth rate | 1.0x |

### Money Laundering
| Setting | Description | Default |
|---------|-------------|---------|
| Launder Speed | Speed of laundering operations | 1.0x |
| Launder Amount | Max amount laundered per operation | 1.0x |
| Bank Deposit | Deposit size per laundering operation | 1.0x |
| Deposit Interval | Time between laundering completions | 1.0x |

### Economy
| Setting | Description | Default |
|---------|-------------|---------|
| Customer Budget | How much customers spend per week | 1.0x |
| XP Multiplier | Experience points earned per action | 1.0x |

### Gambling
| Setting | Description | Default |
|---------|-------------|---------|
| Win Chance | Casino payout multiplier (win value) | 1.0x |
| Reward | Casino reward multiplier | 1.0x |
| Bet Amount | Casino bet size multiplier | 1.0x |

### Time
| Setting | Description | Default |
|---------|-------------|---------|
| Day Speed | How fast time passes (higher = faster days) | 1.0x |

## Installation

### With r2modman / Thunderstore Mod Manager
1. Search for "ScheduleIQoLMod" in the mod manager
2. Click Install
3. Launch the game through the mod manager

### Manual Install
1. Make sure [MelonLoader 0.7.0](https://github.com/LavaGang/MelonLoader) is installed
2. Place `ScheduleIQoLMod.dll` in your game's `Mods` folder
3. Launch the game

## How to Use

1. Start the game and click **New Game**
2. On the save setup screen, the **QoL Settings** panel appears on the left
3. Adjust sliders, pick a preset, or toggle Safe Mode
4. Click **Start Game** - your settings are saved to that save file
5. Settings load automatically when you continue a save

## Configuration

Settings are stored as `qol_settings.json`:
- **Per-save**: Inside each save folder (`SaveGame_X/qol_settings.json`)
- **Global defaults**: In `UserData/ScheduleIQoLMod/qol_settings.json`

You can edit these JSON files directly if you prefer.

## Safe Mode

Safe Mode (enabled by default) restricts all multipliers to stable ranges:
- **General settings**: 0.5x - 2.0x
- **Critical settings** (laundering, XP, gambling): 0.75x - 1.5x

Disable Safe Mode in the config panel to access the full 0.1x - 10.0x range.

## Stability Zones

The config panel color-codes values by risk level:
- **Green** (up to 1.5x) - Safe, no issues expected
- **Yellow** (1.5x - 2.5x) - Moderate, generally stable
- **Orange** (2.5x - 5.0x) - High, may cause issues
- **Red** (above 5.0x) - Extreme, expect instability

## Compatibility

- Requires **MelonLoader 0.7.0**
- Compatible with Schedule I (latest version)
- Works alongside other MelonLoader mods
- Does not modify save files (settings stored in a separate JSON file)

## Credits

Created by **AWG**
