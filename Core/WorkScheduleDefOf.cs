using System.Collections.Generic;
using RimWorld;
using Verse;

namespace DynamicWorkSchedules
{
    /// <summary>
    /// DefOf class providing compile-time references to our custom TimeAssignmentDefs.
    /// These are populated automatically by RimWorld's DefOf system at startup.
    /// </summary>
    [DefOf]
    public static class WorkScheduleDefOf
    {
        // Preset schedules defined in XML
        // These names must match the defName in your XML files
        
        /// <summary>
        /// Research-focused schedule - only research enabled
        /// </summary>
        [MayRequire("yourname.dynamicworkschedules")]
        public static TimeAssignmentDef Schedule_ResearchFocus;

        /// <summary>
        /// Cooking priority schedule
        /// </summary>
        [MayRequire("yourname.dynamicworkschedules")]
        public static TimeAssignmentDef Schedule_CookingPriority;

        /// <summary>
        /// Hauling priority schedule  
        /// </summary>
        [MayRequire("yourname.dynamicworkschedules")]
        public static TimeAssignmentDef Schedule_HaulingPriority;

        /// <summary>
        /// Cleaning focus schedule
        /// </summary>
        [MayRequire("yourname.dynamicworkschedules")]
        public static TimeAssignmentDef Schedule_CleaningFocus;

        static WorkScheduleDefOf()
        {
            DefOfHelper.EnsureInitializedInCtor(typeof(WorkScheduleDefOf));
        }
    }

    /// <summary>
    /// Utility class for working with schedule extensions
    /// </summary>
    public static class ScheduleExtensionUtility
    {
        /// <summary>
        /// Static cache mapping TimeAssignmentDef to its extension (if any).
        /// Avoids repeated GetModExtension calls which use reflection.
        /// </summary>
        private static Dictionary<TimeAssignmentDef, SchedulePriorityExtension> _extensionCache 
            = new Dictionary<TimeAssignmentDef, SchedulePriorityExtension>();

        /// <summary>
        /// Tracks schedules that have been deleted at runtime.
        /// These should not appear in UI even though the def still exists.
        /// </summary>
        private static HashSet<TimeAssignmentDef> _deletedSchedules = new HashSet<TimeAssignmentDef>();

        /// <summary>
        /// Checks if a TimeAssignmentDef is one of our custom work schedules.
        /// Returns false for deleted schedules.
        /// </summary>
        public static bool IsCustomWorkSchedule(TimeAssignmentDef def)
        {
            if (def == null) return false;
            if (_deletedSchedules.Contains(def)) return false;
            return GetExtension(def) != null;
        }

        /// <summary>
        /// Checks if a schedule has been deleted at runtime.
        /// </summary>
        public static bool IsDeleted(TimeAssignmentDef def)
        {
            return def != null && _deletedSchedules.Contains(def);
        }

        /// <summary>
        /// Gets the SchedulePriorityExtension for a TimeAssignmentDef, using cache.
        /// </summary>
        public static SchedulePriorityExtension GetExtension(TimeAssignmentDef def)
        {
            if (def == null) return null;

            if (!_extensionCache.TryGetValue(def, out var ext))
            {
                ext = def.GetModExtension<SchedulePriorityExtension>();
                _extensionCache[def] = ext; // Cache even if null
            }

            return ext;
        }

        /// <summary>
        /// Registers a new schedule in the cache. Called when creating runtime schedules.
        /// </summary>
        public static void RegisterSchedule(TimeAssignmentDef def, SchedulePriorityExtension ext)
        {
            _extensionCache[def] = ext;
        }

        /// <summary>
        /// Removes a schedule from cache and marks it as deleted.
        /// Called when deleting runtime schedules.
        /// </summary>
        public static void UnregisterSchedule(TimeAssignmentDef def)
        {
            _extensionCache.Remove(def);
            _deletedSchedules.Add(def);
        }

        /// <summary>
        /// Clears the entire cache and deleted set. Called on game restart.
        /// </summary>
        public static void ClearCache()
        {
            _extensionCache.Clear();
            _deletedSchedules.Clear();
        }

        /// <summary>
        /// Gets all TimeAssignmentDefs that have our extension attached.
        /// </summary>
        public static IEnumerable<TimeAssignmentDef> GetAllCustomSchedules()
        {
            foreach (var def in DefDatabase<TimeAssignmentDef>.AllDefs)
            {
                if (IsCustomWorkSchedule(def))
                    yield return def;
            }
        }
    }
}
