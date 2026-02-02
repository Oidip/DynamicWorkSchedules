using System.Linq;
using HarmonyLib;
using RimWorld;
using Verse;

namespace DynamicWorkSchedules.Patches
{
    /// <summary>
    /// - Pawn_PlayerSettings.AreaRestrictionInPawnCurrentMap - gets the area on current map
    /// - The pawn field is internal, need reflection
    /// 
    /// Areas are per-map, so store area by LABEL in the schedule,
    /// then look up the matching area on the current map at runtime?
    /// </summary>
    public static class AreaRestrictionResearch
    {
        /// <summary>
        /// Test method to understand the API - explores available properties
        /// </summary>
        public static void ExploreAPI(Pawn pawn)
        {
            if (pawn?.playerSettings == null) return;

            // Get area manager for the pawn's map
            if (pawn.Map != null)
            {
                AreaManager areaManager = pawn.Map.areaManager;
                
                // Get the "Home" area (built-in)
                Area_Home homeArea = areaManager.Home;
                
                // Iterate all allowed areas
                foreach (var area in areaManager.AllAreas)
                {
                    // area.Label gives the name
                    string areaLabel = area.Label;
                    
                    // Check if it's an allowed area (player-defined)
                    if (area is Area_Allowed allowedArea)
                    {
                        Log.Message($"Found allowed area: {areaLabel}");
                    }
                }
            }
        }
    }
    
    /// <summary>
    /// Patch to override area restriction based on current schedule.
    /// This patches the AreaRestrictionInPawnCurrentMap getter.
    /// </summary>
    [HarmonyPatch(typeof(Pawn_PlayerSettings), nameof(Pawn_PlayerSettings.AreaRestrictionInPawnCurrentMap), MethodType.Getter)]
    public static class Patch_PlayerSettings_AreaRestriction
    {
        /// <summary>
        /// Cached FieldRef for accessing the pawn field on Pawn_PlayerSettings
        /// </summary>
        private static readonly AccessTools.FieldRef<Pawn_PlayerSettings, Pawn> PawnFieldRef = 
            AccessTools.FieldRefAccess<Pawn_PlayerSettings, Pawn>("pawn");

        [HarmonyPostfix]
        public static void Postfix(Pawn_PlayerSettings __instance, ref Area __result)
        {
            // Get the pawn from player settings via reflection
            Pawn pawn = PawnFieldRef(__instance);
            if (pawn?.timetable == null) return;
            
            // Get current schedule
            TimeAssignmentDef currentAssignment = pawn.timetable.CurrentAssignment;
            if (currentAssignment == null) return;
            
            // Get our extension
            var extension = ScheduleExtensionUtility.GetExtension(currentAssignment);
            if (extension == null) return;
            
            // Check if this schedule has an area restriction
            string areaLabel = extension.areaRestrictionLabel;
            if (string.IsNullOrEmpty(areaLabel)) return;
            
            // Special case: "Unrestricted" means no area restriction
            if (areaLabel == "Unrestricted")
            {
                __result = null;
                return;
            }
            
            // Find the area by label on the pawn's current map
            if (pawn.Map?.areaManager == null) return;
            
            foreach (var area in pawn.Map.areaManager.AllAreas)
            {
                if (area.Label == areaLabel)
                {
                    __result = area;
                    return;
                }
            }
            
            // Area not found on this map - keep original restriction
            if (DynamicWorkSchedulesMod.DEBUG_MODE)
            {
                Log.Warning($"[DynamicWorkSchedules] Area '{areaLabel}' not found on map for schedule '{currentAssignment.label}'");
            }
        }
    }
}
