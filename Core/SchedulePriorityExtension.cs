using System.Collections.Generic;
using System.Xml;
using Verse;
using RimWorld;

namespace DynamicWorkSchedules
{
    /// <summary>
    /// DefModExtension that attaches work priority configurations to TimeAssignmentDef.
    /// This allows both XML-defined presets and runtime-created schedules to carry priority data.
    /// </summary>
    public class SchedulePriorityExtension : DefModExtension
    {
        /// <summary>
        /// List of work type priorities. Serialized from XML.
        /// Format in XML:
        /// <priorities>
        ///     <Cooking>1</Cooking>
        ///     <Hauling>3</Hauling>
        /// </priorities>
        /// </summary>
        public List<WorkPriorityEntry> priorities = new List<WorkPriorityEntry>();

        /// <summary>
        /// If true, any work type not explicitly listed gets priority 0 (disabled).
        /// If false, unlisted work types fall back to the pawn's manual priority.
        /// </summary>
        public bool disableUnlistedWorkTypes = true;

        /// <summary>
        /// If true, this schedule allows joy-seeking behavior when recreation is low.
        /// Maps to TimeAssignmentDef behavior.
        /// </summary>
        public bool allowJoy = false;

        /// <summary>
        /// If true, this schedule allows rest-seeking when tired.
        /// </summary>
        public bool allowRest = false;

        /// <summary>
        /// Optional: Area restriction label for this schedule.
        /// When set, pawns on this schedule will be restricted to the area with this label.
        /// Special value "Unrestricted" removes area restrictions entirely.
        /// Empty/null means use the pawn's normal area setting.
        /// </summary>
        public string areaRestrictionLabel = null;

        /// <summary>
        /// Runtime cache - converted from List to Dictionary for O(1) lookup.
        /// Not serialized.
        /// </summary>
        [Unsaved]
        private Dictionary<WorkTypeDef, int> _priorityCache;

        [Unsaved]
        private bool _cacheBuilt = false;

        /// <summary>
        /// Gets the priority for a specific work type under this schedule.
        /// </summary>
        /// <param name="workType">The work type to query</param>
        /// <param name="manualPriority">The pawn's manually-set priority (fallback)</param>
        /// <returns>Priority 0-4 (0 = disabled)</returns>
        public int GetPriority(WorkTypeDef workType, int manualPriority)
        {
            if (!_cacheBuilt)
                BuildCache();

            if (_priorityCache.TryGetValue(workType, out int priority))
            {
                return priority;
            }

            // Work type not in our list
            return disableUnlistedWorkTypes ? 0 : manualPriority;
        }

        /// <summary>
        /// Checks if this extension has any priority data configured.
        /// </summary>
        public bool HasPriorityData()
        {
            return priorities != null && priorities.Count > 0;
        }

        /// <summary>
        /// Sets a priority for a work type. Used by the UI for runtime editing.
        /// </summary>
        public void SetPriority(WorkTypeDef workType, int priority)
        {
            // Update the list (for serialization)
            var existing = priorities.Find(p => p.workType == workType);
            if (existing != null)
            {
                if (priority <= 0)
                    priorities.Remove(existing);
                else
                    existing.priority = priority;
            }
            else if (priority > 0)
            {
                priorities.Add(new WorkPriorityEntry { workType = workType, priority = priority });
            }

            // Invalidate cache
            _cacheBuilt = false;
            _priorityCache = null;
        }

        /// <summary>
        /// Clears all priority settings.
        /// </summary>
        public void ClearPriorities()
        {
            priorities.Clear();
            _cacheBuilt = false;
            _priorityCache = null;
        }

        private void BuildCache()
        {
            _priorityCache = new Dictionary<WorkTypeDef, int>();
            
            if (priorities != null)
            {
                foreach (var entry in priorities)
                {
                    if (entry.workType != null)
                    {
                        _priorityCache[entry.workType] = entry.priority;
                    }
                    else if (DynamicWorkSchedulesMod.DEBUG_MODE)
                    {
                        Log.Warning($"[DynamicWorkSchedules] Null workType in priority entry");
                    }
                }
            }
            
            _cacheBuilt = true;
            
            if (DynamicWorkSchedulesMod.DEBUG_MODE)
            {
                Log.Message($"[DynamicWorkSchedules] Built priority cache with {_priorityCache.Count} entries");
            }
        }

        /// <summary>
        /// Creates a deep copy of this extension. Used when duplicating schedules.
        /// </summary>
        public SchedulePriorityExtension Copy()
        {
            var copy = new SchedulePriorityExtension
            {
                disableUnlistedWorkTypes = this.disableUnlistedWorkTypes,
                allowJoy = this.allowJoy,
                allowRest = this.allowRest,
                areaRestrictionLabel = this.areaRestrictionLabel,
                priorities = new List<WorkPriorityEntry>()
            };

            foreach (var entry in this.priorities)
            {
                copy.priorities.Add(new WorkPriorityEntry
                {
                    workType = entry.workType,
                    priority = entry.priority
                });
            }

            return copy;
        }

        /// <summary>
        /// Returns all configured priorities as a dictionary. Used by UI.
        /// </summary>
        public Dictionary<WorkTypeDef, int> GetAllPriorities()
        {
            if (!_cacheBuilt)
                BuildCache();
            
            return new Dictionary<WorkTypeDef, int>(_priorityCache);
        }
    }

    /// <summary>
    /// Single entry mapping a WorkTypeDef to a priority value.
    /// Supports custom XML loading for clean syntax.
    /// </summary>
    public class WorkPriorityEntry
    {
        public WorkTypeDef workType;
        public int priority;

        /// <summary>
        /// Custom XML loader enabling syntax like:
        /// <Cooking>1</Cooking>
        /// Instead of:
        /// <li><workType>Cooking</workType><priority>1</priority></li>
        /// </summary>
        public void LoadDataFromXmlCustom(XmlNode xmlRoot)
        {
            // The tag name is the WorkTypeDef defName
            DirectXmlCrossRefLoader.RegisterObjectWantsCrossRef(
                this, 
                "workType", 
                xmlRoot.Name
            );
            
            // The inner text is the priority value
            priority = ParseHelper.FromString<int>(xmlRoot.InnerText);
            
            // Clamp to valid range
            priority = UnityEngine.Mathf.Clamp(priority, 0, 4);
        }
    }
}
