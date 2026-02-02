using System.Collections.Generic;
using System.Linq;
using RimWorld;
using RimWorld.Planet;
using Verse;
using UnityEngine;

namespace DynamicWorkSchedules.Data
{
    /// <summary>
    /// WorldComponent that persists user-created schedules across save/load.
    /// 
    /// !!!!This reconstructs TimeAssignmentDefs during LoadingVars phase!!!!
    /// BEFORE the Pawn_TimetableTracker tries to resolve its schedule references.
    /// </summary>
    public class ScheduleManagerComponent : WorldComponent
    {
        /// <summary>
        /// Serializable data for custom schedules
        /// </summary>
        private List<CustomScheduleData> savedSchedules = new List<CustomScheduleData>();

        /// <summary>
        /// Runtime-only: tracks which Defs we've injected into the database
        /// </summary>
        [Unsaved]
        private HashSet<string> injectedDefNames = new HashSet<string>();


        public ScheduleManagerComponent(World world) : base(world)
        {
            Log.Message("[DynamicWorkSchedules] ScheduleManagerComponent created for world.");
        }

        /// <summary>
        /// Save/Load logic
        /// </summary>
        public override void ExposeData()
        {
            base.ExposeData();

            Log.Message($"[DynamicWorkSchedules] ExposeData called, mode: {Scribe.mode}, savedSchedules count: {savedSchedules?.Count ?? 0}");

            // Serialize our custom schedules
            Scribe_Collections.Look(ref savedSchedules, "customSchedules", LookMode.Deep);

            // Ensure list is never null
            if (savedSchedules == null)
                savedSchedules = new List<CustomScheduleData>();

            Log.Message($"[DynamicWorkSchedules] After Scribe_Collections, savedSchedules count: {savedSchedules.Count}");

            // !!!!During load, reconstruct Defs IMMEDIATELY!!!!
            // This happens during LoadingVars, before PostLoadInit resolves references
            if (Scribe.mode == LoadSaveMode.LoadingVars)
            {
                ReconstructScheduleDefs();
            }
        }

        /// <summary>
        /// Reconstructs TimeAssignmentDefs from saved data
        /// </summary>
        private void ReconstructScheduleDefs()
        {
            if (DynamicWorkSchedulesMod.DEBUG_MODE)
            {
                Log.Message($"[DynamicWorkSchedules] Reconstructing {savedSchedules.Count} custom schedules...");
            }

            foreach (var data in savedSchedules)
            {
                // Check if def already exists (mod preset or duplicate save)
                if (DefDatabase<TimeAssignmentDef>.GetNamedSilentFail(data.defName) != null)
                {
                    if (DynamicWorkSchedulesMod.DEBUG_MODE)
                    {
                        Log.Message($"[DynamicWorkSchedules] Def '{data.defName}' already exists, skipping");
                    }
                    continue;
                }

                // Reconstruct the def
                TimeAssignmentDef def = data.ToDef();
                
                if (def != null)
                {
                    // Inject into database
                    DefDatabase<TimeAssignmentDef>.Add(def);
                    
                    // Generate short hash (required for some lookups)
                    def.shortHash = (ushort)(def.defName.GetHashCode() & 0xFFFF);
                    
                    // Register in our cache
                    var ext = def.GetModExtension<SchedulePriorityExtension>();
                    if (ext != null)
                    {
                        ScheduleExtensionUtility.RegisterSchedule(def, ext);
                    }
                    
                    injectedDefNames.Add(data.defName);
                    
                    if (DynamicWorkSchedulesMod.DEBUG_MODE)
                    {
                        Log.Message($"[DynamicWorkSchedules] Reconstructed def '{data.defName}'");
                    }
                }
            }
        }


        /// <summary>
        /// Creates a new custom schedule and registers it
        /// </summary>
        public TimeAssignmentDef CreateSchedule(string label, Color color, 
            Dictionary<WorkTypeDef, int> priorities, bool disableUnlisted = true, 
            string areaRestriction = null)
        {
            // Generate unique defName
            string defName = "CustomSchedule_" + System.Guid.NewGuid().ToString("N").Substring(0, 8);
            
            // Create the data object
            var data = new CustomScheduleData
            {
                defName = defName,
                label = label,
                colorR = color.r,
                colorG = color.g,
                colorB = color.b,
                disableUnlistedWorkTypes = disableUnlisted,
                allowJoy = false, // maybe have this configuralbe later
                allowRest = false, // samesies
                areaRestrictionLabel = areaRestriction,
                priorities = priorities.Select(kvp => new WorkPriorityData
                {
                    workTypeDefName = kvp.Key.defName,
                    priority = kvp.Value
                }).ToList()
            };

            // Create the actual Def
            TimeAssignmentDef def = data.ToDef();
            
            // Register it
            DefDatabase<TimeAssignmentDef>.Add(def);
            def.shortHash = (ushort)(def.defName.GetHashCode() & 0xFFFF);
            
            var ext = def.GetModExtension<SchedulePriorityExtension>();
            ScheduleExtensionUtility.RegisterSchedule(def, ext);
            
            // Track for saving
            savedSchedules.Add(data);
            injectedDefNames.Add(defName);

            Log.Message($"[DynamicWorkSchedules] Created new schedule '{label}' ({defName}), savedSchedules now has {savedSchedules.Count} entries");
            
            return def;
        }

        /// <summary>
        /// Updates an existing custom schedule
        /// </summary>
        public void UpdateSchedule(TimeAssignmentDef def, string newLabel, Color newColor,
            Dictionary<WorkTypeDef, int> newPriorities, bool disableUnlisted, string areaRestriction = null)
        {
            // Find the saved data
            var data = savedSchedules.Find(s => s.defName == def.defName);
            if (data == null)
            {
                Log.Warning($"[DynamicWorkSchedules] Cannot update '{def.defName}' - not a custom schedule");
                return;
            }

            // Update saved data
            data.label = newLabel;
            data.colorR = newColor.r;
            data.colorG = newColor.g;
            data.colorB = newColor.b;
            data.disableUnlistedWorkTypes = disableUnlisted;
            data.areaRestrictionLabel = areaRestriction;
            data.priorities = newPriorities.Select(kvp => new WorkPriorityData
            {
                workTypeDefName = kvp.Key.defName,
                priority = kvp.Value
            }).ToList();

            // Update the live def
            def.label = newLabel;
            def.color = newColor;
            
            var ext = def.GetModExtension<SchedulePriorityExtension>();
            if (ext != null)
            {
                ext.disableUnlistedWorkTypes = disableUnlisted;
                ext.areaRestrictionLabel = areaRestriction;
                ext.ClearPriorities();
                foreach (var kvp in newPriorities)
                {
                    ext.SetPriority(kvp.Key, kvp.Value);
                }
            }

            Log.Message($"[DynamicWorkSchedules] Updated schedule '{newLabel}'");
        }

        /// <summary>
        /// Deletes a custom schedule
        /// </summary>
        public bool DeleteSchedule(TimeAssignmentDef def)
        {
            // Check if this is a custom schedule by looking in savedSchedules (persisted)
            if (!savedSchedules.Any(s => s.defName == def.defName))
            {
                Log.Warning($"[DynamicWorkSchedules] Cannot delete '{def.defName}' - not a custom schedule");
                return false;
            }

            // Check if any pawn is using this schedule
            foreach (var map in Find.Maps)
            {
                foreach (var pawn in map.mapPawns.FreeColonists)
                {
                    if (pawn.timetable != null)
                    {
                        for (int hour = 0; hour < 24; hour++)
                        {
                            if (pawn.timetable.GetAssignment(hour) == def)
                            {
                                // Replace with "Anything"
                                pawn.timetable.SetAssignment(hour, TimeAssignmentDefOf.Anything);
                            }
                        }
                    }
                }
            }

            // Remove from tracking
            savedSchedules.RemoveAll(s => s.defName == def.defName);
            injectedDefNames.Remove(def.defName);
            ScheduleExtensionUtility.UnregisterSchedule(def);

            // Can't easily remove from DefDatabase, but I don't think unused Defs hurt??
            // The def will be orphaned until game restart
            
            Log.Message($"[DynamicWorkSchedules] Deleted schedule '{def.label}'");
            return true;
        }

        /// <summary>
        /// Checks if a TimeAssignmentDef is a user-created custom schedule
        /// </summary>
        public bool IsCustomSchedule(TimeAssignmentDef def)
        {
            return def != null && savedSchedules.Any(s => s.defName == def.defName);
        }

        /// <summary>
        /// Gets all user-created custom schedules
        /// </summary>
        public IEnumerable<TimeAssignmentDef> GetCustomSchedules()
        {
            foreach (var defName in injectedDefNames)
            {
                var def = DefDatabase<TimeAssignmentDef>.GetNamedSilentFail(defName);
                if (def != null)
                    yield return def;
            }
        }

        /// <summary>
        /// Static access to the current world's component
        /// </summary>
        public static ScheduleManagerComponent Current
        {
            get
            {
                if (Find.World == null) return null;
                return Find.World.GetComponent<ScheduleManagerComponent>();
            }
        }
    }

    /// <summary>
    /// Serializable data structure for a custom schedule
    /// </summary>
    public class CustomScheduleData : IExposable
    {
        public string defName;
        public string label;
        public float colorR, colorG, colorB;
        public bool disableUnlistedWorkTypes = true;
        public bool allowJoy = false;
        public bool allowRest = false;
        public string areaRestrictionLabel = null;
        public List<WorkPriorityData> priorities = new List<WorkPriorityData>();

        public void ExposeData()
        {
            Scribe_Values.Look(ref defName, "defName");
            Scribe_Values.Look(ref label, "label");
            Scribe_Values.Look(ref colorR, "colorR");
            Scribe_Values.Look(ref colorG, "colorG");
            Scribe_Values.Look(ref colorB, "colorB");
            Scribe_Values.Look(ref disableUnlistedWorkTypes, "disableUnlisted", true);
            Scribe_Values.Look(ref allowJoy, "allowJoy", false);
            Scribe_Values.Look(ref allowRest, "allowRest", false);
            Scribe_Values.Look(ref areaRestrictionLabel, "areaRestriction", null);
            Scribe_Collections.Look(ref priorities, "priorities", LookMode.Deep);
            
            if (priorities == null)
                priorities = new List<WorkPriorityData>();
        }

        /// <summary>
        /// Converts this data to a live TimeAssignmentDef
        /// </summary>
        public TimeAssignmentDef ToDef()
        {
            var def = new TimeAssignmentDef
            {
                defName = this.defName,
                label = this.label,
                color = new Color(colorR, colorG, colorB),
                allowRest = this.allowRest,
                allowJoy = this.allowJoy
            };

            // Create and attach our extension
            var ext = new SchedulePriorityExtension
            {
                disableUnlistedWorkTypes = this.disableUnlistedWorkTypes,
                allowJoy = this.allowJoy,
                allowRest = this.allowRest,
                areaRestrictionLabel = this.areaRestrictionLabel,
                priorities = new List<WorkPriorityEntry>()
            };

            // Convert priority data
            foreach (var p in priorities)
            {
                var workType = DefDatabase<WorkTypeDef>.GetNamedSilentFail(p.workTypeDefName);
                if (workType != null)
                {
                    ext.priorities.Add(new WorkPriorityEntry
                    {
                        workType = workType,
                        priority = p.priority
                    });
                }
                else if (DynamicWorkSchedulesMod.DEBUG_MODE)
                {
                    Log.Warning($"[DynamicWorkSchedules] Unknown work type '{p.workTypeDefName}' in schedule '{label}'");
                }
            }

            // Attach extension
            def.modExtensions = new List<DefModExtension> { ext };

            return def;
        }
    }

    /// <summary>
    /// Serializable work priority entry
    /// </summary>
    public class WorkPriorityData : IExposable
    {
        public string workTypeDefName;
        public int priority;

        public void ExposeData()
        {
            Scribe_Values.Look(ref workTypeDefName, "workType");
            Scribe_Values.Look(ref priority, "priority");
        }
    }
}
