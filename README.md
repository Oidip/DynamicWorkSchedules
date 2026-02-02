# Dynamic Work Schedules

A RimWorld mod that extends `TimeAssignmentDef` to support custom work schedules with dynamic priority overrides and area restrictions.

## Overview

Players can create custom schedule blocks (beyond Sleep/Work/Anything/Joy) that automatically adjust pawn work priorities and area restrictions when active.

## Project Structure

```
Source/
├── Core/
│   ├── DynamicWorkSchedulesMod.cs      # Mod entry point, settings
│   ├── SchedulePriorityExtension.cs    # DefModExtension for priority data
│   └── WorkScheduleDefOf.cs            # Def references
├── Data/
│   └── ScheduleManagerComponent.cs     # WorldComponent for persistence
├── Patches/
│   ├── Patch_WorkSettings_GetPriority.cs   # Priority override patch
│   ├── Patch_AreaRestriction.cs            # Area restriction patch
│   ├── Patch_ScheduleTab.cs                # UI injection patch
│   ├── Patch_TimetableTracker.cs           # Schedule change detection
│   └── Patch_JobGiver_GetPriority.cs       # Job system integration
└── UI/
    ├── Dialog_ManageSchedules.cs       # Schedule list/management window
    └── Dialog_EditSchedule.cs          # Schedule creation/editing window
```

## Architecture

### SchedulePriorityExtension

`DefModExtension` attached to `TimeAssignmentDef` instances. Stores:
- `priorities` - List of `WorkPriorityEntry` (WorkTypeDef → priority int)
- `disableUnlistedWorkTypes` - Whether unlisted work types default to disabled
- `areaRestrictionLabel` - Optional area name to enforce during this schedule

Priority lookups use a lazily-built `Dictionary<WorkTypeDef, int>` cache for O(1) access.

### ScheduleManagerComponent

`WorldComponent` responsible for:
- Serializing custom schedules via `ExposeData()` using `Scribe_Collections`
- Reconstructing `TimeAssignmentDef` instances during `LoadSaveMode.LoadingVars` (before pawn timetable references resolve)
- Runtime CRUD operations for schedules
- Injecting/removing defs from `DefDatabase<TimeAssignmentDef>`

### Harmony Patches

| Patch | Target | Purpose |
|-------|--------|---------|
| `Patch_WorkSettings_GetPriority` | `Pawn_WorkSettings.GetPriority` | Returns schedule-specific priority instead of manual priority |
| `Patch_AreaRestriction` | `Pawn_PlayerSettings.AreaRestrictionInPawnCurrentMap` | Overrides area restriction based on current schedule |
| `Patch_ScheduleTab` | `MainTabWindow_Schedule` | Injects "Manage Schedules" button into UI |
| `Patch_TimetableTracker` | `Pawn_TimetableTracker` | Detects schedule changes for job interruption |

### Priority Resolution Flow

```
Pawn_WorkSettings.GetPriority(WorkTypeDef)
    ↓
Patch_WorkSettings_GetPriority.Prefix
    ↓
pawn.timetable.CurrentAssignment → TimeAssignmentDef
    ↓
ScheduleExtensionUtility.GetExtension() → SchedulePriorityExtension (cached)
    ↓
extension.GetPriority(workType) → int (0-4)
```

Emergency work types (`Firefighting`, `Patient`, `PatientBedRest`) bypass schedule overrides when `protectEmergencyWork` setting is enabled.

### Save/Load Sequence

1. `ScheduleManagerComponent.ExposeData()` called during save/load
2. `Scribe_Collections.Look()` serializes `List<CustomScheduleData>`
3. On load (`LoadSaveMode.LoadingVars`): `ReconstructScheduleDefs()` rebuilds `TimeAssignmentDef` instances
4. Defs injected into `DefDatabase` before `Pawn_TimetableTracker` resolves schedule references

## Building

- Target: **.NET Framework 4.7.2**
- Dependencies: RimWorld assemblies, Harmony
- Output goes to `ModFiles/Assemblies/`

## Key Implementation Notes

- `GetPriority` is called frequently (hundreds/sec with idle pawns) - all lookups must be cached
- `TimeAssignmentDef` instances created at runtime need `shortHash` assigned via `ShortHashGiver`
- Area restrictions are stored by label string, resolved to `Area` at runtime per-map
- Extension cache uses `Dictionary<ushort, SchedulePriorityExtension>` keyed by `def.shortHash`

## Debug Mode

Set `DynamicWorkSchedulesMod.DEBUG_MODE = true` for verbose logging.
