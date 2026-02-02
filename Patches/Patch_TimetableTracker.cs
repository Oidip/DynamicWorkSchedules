using System.Collections.Generic;
using System.Reflection;
using HarmonyLib;
using RimWorld;
using Verse;

namespace DynamicWorkSchedules.Patches
{
    /// <summary>
    /// Invalidates work priority cache when schedule changes
    /// 
    /// The game caches work givers for performance. When the hour changes from 13h to 14h
    /// and the pawn's schedule changes from "Work" to "ResearchFocus", the cache is stale.
    /// The pawn would continue their previous work until something else invalidates the cache.
    /// 
    /// This patch detects when a pawn's effective schedule changes and forces a cache rebuild.
    /// </summary>
    [HarmonyPatch(typeof(Pawn_TimetableTracker))]
    public static class Patch_TimetableTracker
    {
        /// <summary>
        /// Tracks the last known schedule for each pawn to detect changes.
        /// Using pawn's thingIDNumber as key for fast lookup.
        /// </summary>
        private static Dictionary<int, TimeAssignmentDef> _lastKnownSchedule 
            = new Dictionary<int, TimeAssignmentDef>();

        /// <summary>
        /// Cached FieldInfo for accessing the pawn field on Pawn_TimetableTracker
        /// </summary>
        private static readonly FieldInfo PawnFieldTimetable = AccessTools.Field(typeof(Pawn_TimetableTracker), "pawn");

        /// <summary>
        /// Patch SetAssignment - called when player manually changes a schedule slot
        /// </summary>
        [HarmonyPatch(nameof(Pawn_TimetableTracker.SetAssignment))]
        [HarmonyPostfix]
        public static void SetAssignment_Postfix(Pawn_TimetableTracker __instance, int hour, TimeAssignmentDef ta)
        {
            Pawn pawn = PawnFieldTimetable?.GetValue(__instance) as Pawn;
            if (pawn == null) return;

            // Check if this affects the CURRENT hour
            int currentHour = GenLocalDate.HourOfDay(pawn);
            if (hour == currentHour)
            {
                OnScheduleChanged(pawn, ta);
            }
        }

        /// <summary>
        /// Patch the getter for CurrentAssignment to detect hour-boundary changes.
        /// This is called frequently, so we track state to only act on actual changes.
        /// </summary>
        [HarmonyPatch("get_CurrentAssignment")]
        [HarmonyPostfix]
        public static void CurrentAssignment_Postfix(Pawn_TimetableTracker __instance, TimeAssignmentDef __result)
        {
            Pawn pawn = PawnFieldTimetable?.GetValue(__instance) as Pawn;
            if (pawn == null || __result == null) return;

            int pawnId = pawn.thingIDNumber;
            
            if (_lastKnownSchedule.TryGetValue(pawnId, out var lastSchedule))
            {
                if (lastSchedule != __result)
                {
                    // Schedule changed! (either hour changed or player edited)
                    _lastKnownSchedule[pawnId] = __result;
                    OnScheduleChanged(pawn, __result);
                }
            }
            else
            {
                // First time seeing this pawn
                _lastKnownSchedule[pawnId] = __result;
            }
        }

        /// <summary>
        /// Called when a pawn's effective schedule changes.
        /// </summary>
        private static void OnScheduleChanged(Pawn pawn, TimeAssignmentDef newSchedule)
        {
            if (pawn?.workSettings == null) return;

            bool wasCustom = _lastKnownSchedule.TryGetValue(pawn.thingIDNumber, out var old) 
                           && ScheduleExtensionUtility.IsCustomWorkSchedule(old);
            bool isCustom = ScheduleExtensionUtility.IsCustomWorkSchedule(newSchedule);

            // Only invalidate if entering or leaving a custom schedule
            // (Switching between vanilla schedules is handled by vanilla)
            if (wasCustom || isCustom)
            {
                // Force the work giver cache to rebuild
                pawn.workSettings.Notify_UseWorkPrioritiesChanged();

                if (DynamicWorkSchedulesMod.DEBUG_MODE)
                {
                    Log.Message($"[DynamicWorkSchedules] {pawn.Name} schedule changed to '{newSchedule.label}', " +
                               $"invalidated work cache");
                }

                // Optionally interrupt current job
                if (DynamicWorkSchedulesMod.Settings.interruptOnScheduleChange && 
                    pawn.jobs?.curJob != null)
                {
                    pawn.jobs.EndCurrentJob(Verse.AI.JobCondition.InterruptForced, true);
                    
                    if (DynamicWorkSchedulesMod.DEBUG_MODE)
                    {
                        Log.Message($"[DynamicWorkSchedules] Interrupted {pawn.Name}'s current job");
                    }
                }
            }
        }

        /// <summary>
        /// Cleanup when pawn is destroyed/despawned
        /// </summary>
        [HarmonyPatch(typeof(Pawn), nameof(Pawn.DeSpawn))]
        [HarmonyPostfix]
        public static void Pawn_DeSpawn_Postfix(Pawn __instance)
        {
            _lastKnownSchedule.Remove(__instance.thingIDNumber);
        }

        /// <summary>
        /// Clear tracking on game exit
        /// </summary>
        public static void ClearTracking()
        {
            _lastKnownSchedule.Clear();
        }
    }

    /// <summary>
    /// Patch to clear tracking data when exiting to main menu
    /// </summary>
    [HarmonyPatch(typeof(Game), nameof(Game.DeinitAndRemoveMap))]
    public static class Patch_Game_Deinit
    {
        [HarmonyPostfix]
        public static void Postfix()
        {
            Patch_TimetableTracker.ClearTracking();
            ScheduleExtensionUtility.ClearCache();
        }
    }
}
