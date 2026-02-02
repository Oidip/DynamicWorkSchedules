using System.Reflection;
using HarmonyLib;
using Verse;
using RimWorld;
using UnityEngine;

namespace DynamicWorkSchedules
{
    /// <summary>
    /// Main mod class - handles initialization and settings
    /// </summary>
    public class DynamicWorkSchedulesMod : Mod
    {
        public static DynamicWorkSchedulesMod Instance { get; private set; }
        public static ModSettings_DynamicWorkSchedules Settings { get; private set; }
        
        // Set to true during development for verbose logging
        internal static bool DEBUG_MODE = false;

        public DynamicWorkSchedulesMod(ModContentPack content) : base(content)
        {
            Instance = this;
            Settings = GetSettings<ModSettings_DynamicWorkSchedules>();
            
            Log.Message("[DynamicWorkSchedules] Mod instance created.");
        }

        public override string SettingsCategory()
        {
            return "Dynamic Work Schedules";
        }

        public override void DoSettingsWindowContents(Rect inRect)
        {
            Listing_Standard listing = new Listing_Standard();
            listing.Begin(inRect);
            
            listing.CheckboxLabeled("Enable emergency work protection", 
                ref Settings.protectEmergencyWork,
                "Always allow Firefighting and Patient work regardless of schedule");
            
            listing.CheckboxLabeled("Show schedule icon in colonist bar", 
                ref Settings.showScheduleIcon,
                "Display current work schedule next to pawn portraits");
            
            listing.CheckboxLabeled("Interrupt jobs on schedule change",
                ref Settings.interruptOnScheduleChange,
                "Force pawns to stop current job when their work schedule changes");
            
            listing.End();
            base.DoSettingsWindowContents(inRect);
        }
    }

    /// <summary>
    /// Mod settings - persisted in game config
    /// </summary>
    public class ModSettings_DynamicWorkSchedules : ModSettings
    {
        public bool protectEmergencyWork = true;
        public bool showScheduleIcon = true;
        public bool interruptOnScheduleChange = false;

        public override void ExposeData()
        {
            Scribe_Values.Look(ref protectEmergencyWork, "protectEmergencyWork", true);
            Scribe_Values.Look(ref showScheduleIcon, "showScheduleIcon", true);
            Scribe_Values.Look(ref interruptOnScheduleChange, "interruptOnScheduleChange", false);
            base.ExposeData();
        }
    }

    /// <summary>
    /// Static constructor bootstraps Harmony patches on game load
    /// </summary>
    [StaticConstructorOnStartup]
    public static class DynamicWorkSchedulesStartup
    {
        static DynamicWorkSchedulesStartup()
        {
            var harmony = new Harmony("com.dynamicworkschedules.rimworld");
            harmony.PatchAll(Assembly.GetExecutingAssembly());
            
            Log.Message($"[DynamicWorkSchedules] Harmony patches applied. " +
                        $"Patched {harmony.GetPatchedMethods().EnumerableCount()} methods.");
            
            // Validate that our patches hit the right targets
            ValidatePatches(harmony);
            
            // Check for mod conflicts
            CheckModCompatibility();
        }

        private static void ValidatePatches(Harmony harmony)
        {
            var patchedMethods = harmony.GetPatchedMethods();
            bool foundJobGiver = false;
            bool foundWorkSettings = false;
            bool foundTimetable = false;

            foreach (var method in patchedMethods)
            {
                if (method.DeclaringType == typeof(JobGiver_Work) && method.Name == "GetPriority")
                    foundJobGiver = true;
                if (method.DeclaringType == typeof(Pawn_WorkSettings) && method.Name == "GetPriority")
                    foundWorkSettings = true;
                if (method.DeclaringType == typeof(Pawn_TimetableTracker))
                    foundTimetable = true;
            }

            if (!foundJobGiver)
                Log.Warning("[DynamicWorkSchedules] Failed to patch JobGiver_Work.GetPriority!");
            if (!foundWorkSettings)
                Log.Warning("[DynamicWorkSchedules] Failed to patch Pawn_WorkSettings.GetPriority!");
            if (!foundTimetable)
                Log.Warning("[DynamicWorkSchedules] Failed to patch Pawn_TimetableTracker!");
        }

        private static void CheckModCompatibility()
        {
            // Check for Work Tab
            if (ModLister.GetActiveModWithIdentifier("fluffy.worktab") != null)
            {
                Log.Warning("[DynamicWorkSchedules] Work Tab detected! " +
                           "Some features may conflict. Priority override will attempt to run first.");
            }

            // Check for other schedule mods
            if (ModLister.GetActiveModWithIdentifier("maarxx.smarterscheduling") != null)
            {
                Log.Message("[DynamicWorkSchedules] Smarter Scheduling detected. Should be compatible.");
            }
        }
    }

    /// <summary>
    /// Clears static caches when returning to main menu to prevent duplicate entries on reload
    /// </summary>
    [HarmonyPatch(typeof(Game), nameof(Game.DeinitAndRemoveMap))]
    public static class Patch_ClearCacheOnUnload
    {
        [HarmonyPostfix]
        public static void Postfix()
        {
            // Only clear if this is the last map (returning to main menu)
            if (Find.Maps?.Count <= 1)
            {
                ScheduleExtensionUtility.ClearCache();
                if (DynamicWorkSchedulesMod.DEBUG_MODE)
                {
                    Log.Message("[DynamicWorkSchedules] Cleared extension cache on map unload.");
                }
            }
        }
    }

    /// <summary>
    /// Also clear cache when the game object is destroyed (backup)
    /// </summary>
    [HarmonyPatch(typeof(Game), nameof(Game.ClearCaches))]
    public static class Patch_ClearCacheOnGameClear
    {
        [HarmonyPostfix]
        public static void Postfix()
        {
            ScheduleExtensionUtility.ClearCache();
            if (DynamicWorkSchedulesMod.DEBUG_MODE)
            {
                Log.Message("[DynamicWorkSchedules] Cleared extension cache on game cache clear.");
            }
        }
    }
}
