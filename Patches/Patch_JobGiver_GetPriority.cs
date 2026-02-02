using HarmonyLib;
using RimWorld;
using Verse;
using Verse.AI;

namespace DynamicWorkSchedules.Patches
{
    /// <summary>
    /// Prevents NotImplementedException when using custom TimeAssignmentDefs
    /// 
    /// The vanilla JobGiver_Work.GetPriority() method has a switch statement that only handles
    /// Anything, Work, Sleep, Joy, and Meditate. Any other TimeAssignmentDef throws but only started doing this with area restrictions for some reason?
    /// 
    /// This patch intercepts custom schedule types and returns an appropriate priority value
    /// so the ThinkTree can properly evaluate work vs other activities.
    /// </summary>
    [HarmonyPatch(typeof(JobGiver_Work), nameof(JobGiver_Work.GetPriority))]
    public static class Patch_JobGiver_Work_GetPriority
    {
        /// <summary>
        /// Prefix runs before the original method.
        /// Returns false to skip original (preventing the NotImplementedException).
        /// Returns true to let original run (for vanilla schedule types).
        /// </summary>
        [HarmonyPrefix]
        [HarmonyPriority(Priority.High)] // Run before other mods
        public static bool Prefix(Pawn pawn, ref float __result)
        {
            // Safety checks
            if (pawn?.timetable == null)
                return true; // Let vanilla handle

            TimeAssignmentDef currentAssignment = pawn.timetable.CurrentAssignment;
            
            if (currentAssignment == null)
                return true; // Let vanilla handle

            // Check if this is one of our custom schedules
            var extension = ScheduleExtensionUtility.GetExtension(currentAssignment);
            
            if (extension == null)
                return true; // Not our schedule, let vanilla handle

            // This IS our custom schedule - we need to return a priority value
            // and skip the original method to avoid NotImplementedException
            
            // Priority values determine ThinkTree behavior:
            // 9f = "Work" schedule (highest work priority)
            // 5.5f = "Anything" schedule (balanced)
            // 3f = "Sleep" schedule (low work priority)
            // 2f = "Joy" schedule (very low work priority)
            
            // For our work-focused schedules, treat them like "Work" (9f)
            // unless they allow joy/rest, then treat more like "Anything"

            // As allow joy/rest are always false this does not change anything for now but as mentioned above when we added area restrctions it started throwing a error
            
            if (extension.allowJoy || extension.allowRest)
            {
                __result = 5.5f; // Similar to "Anything"
            }
            else
            {
                __result = 9f; // Similar to "Work" - prioritize working
            }

            if (DynamicWorkSchedulesMod.DEBUG_MODE)
            {
                Log.Message($"[DynamicWorkSchedules] JobGiver_Work.GetPriority for {pawn.Name}: " +
                           $"Schedule '{currentAssignment.label}' -> {__result}");
            }

            return false; // Skip original method
        }
    }

    /// <summary>
    /// Patch for JobGiver_GetRest.GetPriority to handle custom schedules
    /// </summary>
    [HarmonyPatch(typeof(JobGiver_GetRest), nameof(JobGiver_GetRest.GetPriority))]
    public static class Patch_JobGiver_GetRest_GetPriority
    {
        [HarmonyPrefix]
        [HarmonyPriority(Priority.High)]
        public static bool Prefix(Pawn pawn, ref float __result)
        {
            if (pawn?.timetable == null)
                return true;

            TimeAssignmentDef currentAssignment = pawn.timetable.CurrentAssignment;
            if (currentAssignment == null)
                return true;

            var extension = ScheduleExtensionUtility.GetExtension(currentAssignment);
            if (extension == null)
                return true; // Not our schedule

            // For rest priority:
            // If schedule allows rest, treat like "Anything" or "Sleep"
            // If schedule is work-focused (no rest), treat like "Work" (low rest priority)
            
            
            if (extension.allowRest)
            {
                __result = 8f; // High rest priority (like Sleep schedule)
            }
            else
            {
                __result = 3f; // Low rest priority (like Work schedule - only rest when exhausted)
            }

            return false;
        }
    }
}
