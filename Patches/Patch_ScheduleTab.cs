using System.Collections.Generic;
using System.Linq;
using DynamicWorkSchedules.UI;
using HarmonyLib;
using RimWorld;
using UnityEngine;
using Verse;

namespace DynamicWorkSchedules.Patches
{
    /// <summary>
    /// Adds a custom schedule dropdown and "Manage" button to the Schedule tab.
    /// </summary>
    [HarmonyPatch(typeof(MainTabWindow_Schedule), nameof(MainTabWindow_Schedule.DoWindowContents))]
    public static class Patch_ScheduleTab
    {
        private static bool patchCalled = false;

        [HarmonyPostfix]
        public static void Postfix(MainTabWindow_Schedule __instance, Rect fillRect)
        {
            // Debug log on first call
            if (!patchCalled)
            {
                Log.Message("[DynamicWorkSchedules] DoWindowContents_Postfix called for first time!");
                patchCalled = true;
            }

            // Get all custom schedules
            var customSchedules = ScheduleExtensionUtility.GetAllCustomSchedules().ToList();
            
            // Get currently selected assignment from TimeAssignmentSelector (RimWorld 1.6 uses static class)
            TimeAssignmentDef selectedAssignment = TimeAssignmentSelector.selectedAssignment;
            bool isCustomSelected = customSchedules.Contains(selectedAssignment);
            
            // Position dropdown after vanilla buttons (Anything, Work, Recreation, Sleep, Meditate)
            // Meditate ends around x=467, so start after with some margin
            float dropdownX = 480f;
            float dropdownY = 0f;
            float dropdownWidth = 120f;
            float dropdownHeight = 25f;
            
            Rect dropdownRect = new Rect(dropdownX, dropdownY, dropdownWidth, dropdownHeight);
            
            // Determine button label
            string buttonLabel = isCustomSelected ? selectedAssignment.label.CapitalizeFirst() : "Custom...";
            
            // Draw dropdown button with color if custom is selected
            if (isCustomSelected)
            {
                Widgets.DrawBoxSolid(dropdownRect, selectedAssignment.color);
                Widgets.DrawBox(dropdownRect, 2);
            }
            
            Text.Anchor = TextAnchor.MiddleCenter;
            if (Widgets.ButtonText(dropdownRect, buttonLabel))
            {
                // Show dropdown menu with all custom schedules
                ShowScheduleDropdown(__instance, customSchedules);
            }
            Text.Anchor = TextAnchor.UpperLeft;
            
            TooltipHandler.TipRegion(dropdownRect, 
                "Select a custom work schedule to paint on the timetable.");
            
            // "Manage" button
            Rect manageRect = new Rect(dropdownRect.xMax + 5f, dropdownY, 60f, dropdownHeight);
            if (Widgets.ButtonText(manageRect, "Edit"))
            {
                Find.WindowStack.Add(new Dialog_ManageSchedules());
            }
            TooltipHandler.TipRegion(manageRect, "Manage all custom schedules");
        }
        
        private static void ShowScheduleDropdown(MainTabWindow_Schedule instance, List<TimeAssignmentDef> customSchedules)
        {
            var options = new List<FloatMenuOption>();
            
            if (customSchedules.Count == 0)
            {
                options.Add(new FloatMenuOption("No custom schedules. Click '+' to create one.", null));
            }
            else
            {
                foreach (var schedule in customSchedules)
                {
                    var localSchedule = schedule;
                    options.Add(new FloatMenuOption(
                        schedule.label.CapitalizeFirst(),
                        () =>
                        {
                            TimeAssignmentSelector.selectedAssignment = localSchedule;
                        },
                        extraPartWidth: 24f,
                        extraPartOnGUI: (Rect rect) =>
                        {
                            // Draw color swatch
                            Rect colorRect = new Rect(rect.x + 2f, rect.y + 2f, 20f, rect.height - 4f);
                            Widgets.DrawBoxSolid(colorRect, localSchedule.color);
                            Widgets.DrawBox(colorRect);
                            return false;
                        }
                    ));
                }
            }
            
            Find.WindowStack.Add(new FloatMenu(options));
        }
    }

    /// <summary>
    /// Alternative access point to the schedule manager
    /// </summary>
    public static class ScheduleManagerButton
    {
        public static void OpenScheduleManager()
        {
            if (Find.World == null)
            {
                Messages.Message("Cannot manage schedules without an active game.", MessageTypeDefOf.RejectInput);
                return;
            }

            Find.WindowStack.Add(new Dialog_ManageSchedules());
        }
    }
}
