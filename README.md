# Dynamic Work Schedules

A RimWorld mod that allows you to create custom work schedules with automatic work priority adjustments. Assign pawns to time-based schedules that dynamically change their work priorities throughout the day.

## Features

### ?? Custom Work Schedules
Create custom time assignments beyond the default Sleep/Work/Anything/Joy options. Each schedule can have its own:
- **Name** and **color** for easy identification
- **Work type priorities** (1-4 priority levels or disabled)
- **Area restrictions** to confine pawns to specific zones during that schedule

### ? Dynamic Priority Overrides
When a pawn enters a custom schedule time block, their work priorities automatically adjust:
- Set specific work types to high priority (e.g., "Research Focus" schedule prioritizes Research)
- Disable work types you don't want during certain hours
- Unlisted work types can either be disabled or fall back to manual priorities

### ?? Emergency Work Protection
Safety feature that ensures critical work types are never disabled by schedules:
- **Firefighting** - Pawns will always respond to fires
- **Patient** - Medical emergencies are always prioritized
- **PatientBedRest** - Injured pawns can always rest

### ?? Schedule-Based Area Restrictions
Optionally set area restrictions per schedule:
- Confine pawns to specific zones during work hours
- Set "Unrestricted" to remove area limits during certain schedules
- Leave empty to use the pawn's normal area settings

### ?? Save/Load Support
Custom schedules are persisted with your save game:
- Schedules survive save/load cycles
- Pawn schedule assignments are preserved
- World component handles serialization automatically

## Installation

1. Download the mod and extract to your RimWorld `Mods` folder
2. Enable "Dynamic Work Schedules" in the mod manager
3. Start or load a game

## Usage

### Creating a Schedule
1. Open the **Schedule** tab for any colonist
2. Click the **"Manage Schedules"** button (or access via mod settings)
3. Click **"Create New"** to open the schedule editor
4. Set a name, color, and configure work priorities
5. Save the schedule

### Assigning Schedules
1. In the Schedule tab, click on any time cell
2. Your custom schedules will appear alongside Sleep/Work/Anything/Joy
3. Assign the schedule to desired time blocks

### Editing or Deleting Schedules
1. Open the Manage Schedules dialog
2. Use **Edit** to modify an existing schedule
3. Use **Delete** to remove a schedule (affected pawns switch to "Anything")

## Configuration

Access mod settings via **Options ? Mod Settings ? Dynamic Work Schedules**:

| Setting | Description | Default |
|---------|-------------|---------|
| Enable emergency work protection | Always allow Firefighting and Patient work regardless of schedule | ? Enabled |
| Show schedule icon in colonist bar | Display current work schedule next to pawn portraits | ? Enabled |
| Interrupt jobs on schedule change | Force pawns to stop current job when their work schedule changes | ? Disabled |

## Technical Details

### How It Works
The mod uses Harmony patches to intercept work priority lookups:
- `Pawn_WorkSettings.GetPriority` - Returns schedule-specific priorities
- `Pawn_PlayerSettings.AreaRestrictionInPawnCurrentMap` - Applies schedule area restrictions
- `MainTabWindow_Schedule` - Adds UI for managing schedules

### Performance
- Extension lookups are cached for O(1) performance
- Minimal overhead during priority checks (called frequently by the game)
- Lazy initialization of priority dictionaries

### Compatibility
- Built for **.NET Framework 4.7.2**
- Uses **Harmony** for runtime patching
- Should be compatible with most other mods that don't heavily modify the schedule system

## Example Schedule Ideas

| Schedule Name | Description | Priority Setup |
|---------------|-------------|----------------|
| Research Focus | Morning research hours | Research: 1, Disable most others |
| Harvest Time | Prioritize growing/harvesting | Growing: 1, Plant Cutting: 2 |
| Construction Sprint | Building projects | Construction: 1, Hauling: 2 |
| Night Watch | Overnight security | Hunting: 1, Handle limited area |
| Kitchen Duty | Meal preparation shift | Cooking: 1, Hauling: 2 |

## Contributing

Contributions are welcome! Please feel free to submit issues or pull requests.

## License

This project is open source. See the license file for details.

## Acknowledgments

- Built for [RimWorld](https://rimworldgame.com/) by Ludeon Studios
- Uses [Harmony](https://github.com/pardeike/Harmony) for runtime patching
