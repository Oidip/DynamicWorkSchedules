using System.Collections.Generic;
using HarmonyLib;
using RimWorld;
using Verse;

namespace DynamicWorkSchedules.Patches
{
    /// <summary>
    /// Overrides work priorities based on current schedule
    /// 
    /// This patch intercepts Pawn_WorkSettings.GetPriority() to return schedule-specific
    /// priorities instead of the manually-configured ones when a pawn is assigned to
    /// a custom work schedules.
    /// 
    /// This is called frequently (hundreds of times per second with multiple idle pawns)
    /// Cached extension lookups are used to prevent this getting outta hand.
    /// </summary>
    [HarmonyPatch(typeof(Pawn_WorkSettings), nameof(Pawn_WorkSettings.GetPriority))]
    public static class Patch_WorkSettings_GetPriority
    {
        /// <summary>
        /// Cached FieldRef for accessing the pawn field on Pawn_WorkSettings
        /// </summary>
        private static readonly AccessTools.FieldRef<Pawn_WorkSettings, Pawn> PawnFieldRef = 
            AccessTools.FieldRefAccess<Pawn_WorkSettings, Pawn>("pawn");

        /// <summary>
        /// Cached FieldRef for accessing the priorities DefMap on Pawn_WorkSettings
        /// </summary>
        private static readonly AccessTools.FieldRef<Pawn_WorkSettings, DefMap<WorkTypeDef, int>> PrioritiesFieldRef = 
            AccessTools.FieldRefAccess<Pawn_WorkSettings, DefMap<WorkTypeDef, int>>("priorities");

        /// <summary>
        /// Work types that should NEVER be disabled by schedules (safety feature).
        /// Prevents pawns from burning to death because "Research Focus" disabled firefighting.
        /// </summary>
        private static readonly HashSet<string> EMERGENCY_WORK_TYPES = new HashSet<string>
        {
            "Firefighting",
            "Patient",
            "PatientBedRest",
            "BasicWorker" // Sometimes includes critical survival tasks
        };

        /// <summary>
        /// Prefix intercepts priority lookups.
        /// </summary>
        /// <param name="__instance">The Pawn_WorkSettings instance</param>
        /// <param name="w">The WorkTypeDef being queried</param>
        /// <param name="__result">Output: the priority to return</param>
        /// <returns>False to skip original, true to run original</returns>
        [HarmonyPrefix]
        [HarmonyPriority(Priority.High)]
        public static bool Prefix(Pawn_WorkSettings __instance, WorkTypeDef w, ref int __result)
        {
            // Access the pawn via the cached field ref (faster than reflection)
            Pawn pawn = PawnFieldRef(__instance);
            
            // Safety checks
            if (pawn?.timetable == null)
                return true;

            TimeAssignmentDef currentAssignment = pawn.timetable.CurrentAssignment;
            
            if (currentAssignment == null)
                return true;

            // Get our extension (cached lookup)
            var extension = ScheduleExtensionUtility.GetExtension(currentAssignment);
            
            if (extension == null)
                return true; // Not our schedule

            // Emergency work protection
            if (DynamicWorkSchedulesMod.Settings.protectEmergencyWork && 
                EMERGENCY_WORK_TYPES.Contains(w.defName))
            {
                // For emergency work, always use manual priority (never disable)
                return true;
            }

            // Get the pawn's manual priority directly from the field to avoid recursion
            int manualPriority = 0;
            if (!extension.disableUnlistedWorkTypes)
            {
                var priorities = PrioritiesFieldRef(__instance);
                if (priorities != null)
                    manualPriority = priorities[w];
            }

            // Get the priority from our schedule
            __result = extension.GetPriority(w, manualPriority);

            if (DynamicWorkSchedulesMod.DEBUG_MODE)
            {
                Log.Message($"[DynamicWorkSchedules] {pawn.Name} GetPriority({w.defName}): " +
                           $"Schedule '{currentAssignment.label}' -> {__result}");
            }

            return false; // Skip original method
        }
    }

    /// <summary>
    /// Additional patch to handle the case where we DO want fallback to manual priority.
    /// This accesses the internal priorities field via reflection (cached).
    /// 
    /// Only needed if disableUnlistedWorkTypes = false on a schedule.
    /// </summary>
    [HarmonyPatch(typeof(Pawn_WorkSettings), nameof(Pawn_WorkSettings.GetPriority))]
    public static class Patch_WorkSettings_GetPriority_WithFallback
    {
        // This is an old implementation that supports fallback in a slightly different way
        // Uncomment and use instead of the above if fallback is needed
        
        /*
        private static AccessTools.FieldRef<Pawn_WorkSettings, DefMap<WorkTypeDef, int>> prioritiesField;
        
        static Patch_WorkSettings_GetPriority_WithFallback()
        {
            // Cache reflected field access
            prioritiesField = AccessTools.FieldRefAccess<Pawn_WorkSettings, DefMap<WorkTypeDef, int>>("priorities");
        }
        
        [HarmonyPrefix]
        public static bool Prefix(Pawn_WorkSettings __instance, WorkTypeDef w, ref int __result)
        {
            Pawn pawn = __instance.pawn;
            if (pawn?.timetable == null) return true;
            
            var extension = ScheduleExtensionUtility.GetExtension(pawn.timetable.CurrentAssignment);
            if (extension == null) return true;
            
            // Get manual priority directly from field to avoid recursion
            int manualPriority = 0;
            if (!extension.disableUnlistedWorkTypes)
            {
                var priorities = prioritiesField(__instance);
                if (priorities != null)
                    manualPriority = priorities[w];
            }
            
            __result = extension.GetPriority(w, manualPriority);
            return false;
        }
        */
    }
}
