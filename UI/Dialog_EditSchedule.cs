using System;
using System.Collections.Generic;
using System.Linq;
using DynamicWorkSchedules.Data;
using RimWorld;
using UnityEngine;
using Verse;

namespace DynamicWorkSchedules.UI
{
    /// <summary>
    /// Dialog for creating or editing a single work schedule.
    /// Allows setting name, color, and work type priorities.
    /// </summary>
    public class Dialog_EditSchedule : Window
    {
        // The schedule being edited (null if creating new)
        private readonly TimeAssignmentDef existingDef;
        private readonly Action<TimeAssignmentDef> onComplete;

        // Editable fields
        private string scheduleName = "New Schedule";
        private Color scheduleColor = new Color(0.3f, 0.8f, 0.3f);
        private bool disableUnlisted = true;
        private string areaRestriction = null;
        private Dictionary<WorkTypeDef, int> priorities = new Dictionary<WorkTypeDef, int>();

        // UI state
        private Vector2 scrollPosition;
        private string errorMessage = "";

        // Layout
        private const float ROW_HEIGHT = 32f;
        private const float MARGIN = 10f;
        private const float PRIORITY_BUTTON_SIZE = 28f;

        public Dialog_EditSchedule(TimeAssignmentDef existing, Action<TimeAssignmentDef> onComplete)
        {
            this.existingDef = existing;
            this.onComplete = onComplete;
            
            this.forcePause = false;
            this.doCloseX = true;
            this.doCloseButton = false;
            this.closeOnClickedOutside = false;
            this.absorbInputAroundWindow = true;

            // Initialize from existing or defaults
            if (existing != null)
            {
                scheduleName = existing.label;
                scheduleColor = existing.color;
                
                var ext = ScheduleExtensionUtility.GetExtension(existing);
                if (ext != null)
                {
                    disableUnlisted = ext.disableUnlistedWorkTypes;
                    areaRestriction = ext.areaRestrictionLabel;
                    priorities = ext.GetAllPriorities();
                }
            }

            // Ensure all work types are in dictionary
            foreach (var workType in DefDatabase<WorkTypeDef>.AllDefs.OrderBy(w => w.naturalPriority))
            {
                if (!priorities.ContainsKey(workType))
                {
                    priorities[workType] = 0;
                }
            }
        }


        public override Vector2 InitialSize => new Vector2(500f, 680f);

        public override void DoWindowContents(Rect inRect)
        {
            float curY = 0f;

            // Title
            Text.Font = GameFont.Medium;
            string title = existingDef != null ? $"Edit: {existingDef.label}" : "Create New Schedule";
            Widgets.Label(new Rect(0, curY, inRect.width, 35f), title);
            Text.Font = GameFont.Small;
            curY += 40f;

            // Name field
            Widgets.Label(new Rect(0, curY, 100f, ROW_HEIGHT), "Name:");
            Rect nameRect = new Rect(100f, curY, inRect.width - 100f, 28f);
            scheduleName = Widgets.TextField(nameRect, scheduleName, 30);
            curY += ROW_HEIGHT + 5f;

            // Color picker with RGB sliders
            Widgets.Label(new Rect(0, curY, 100f, ROW_HEIGHT), "Color:");
            DrawColorPicker(new Rect(100f, curY, inRect.width - 100f, 90f));
            curY += 95f;

            // Disable unlisted toggle
            Rect toggleRect = new Rect(0, curY, inRect.width, ROW_HEIGHT);
            Widgets.CheckboxLabeled(toggleRect, "Disable unlisted work types", ref disableUnlisted);
            TooltipHandler.TipRegion(toggleRect, 
                "If checked, any work type not explicitly enabled will be disabled (priority 0).\n" +
                "If unchecked, unlisted types use the pawn's manual priority setting.");
            curY += ROW_HEIGHT + 5f;

            // Area restriction dropdown
            Widgets.Label(new Rect(0, curY, 100f, ROW_HEIGHT), "Area:");
            Rect areaButtonRect = new Rect(100f, curY, 200f, 28f);
            string areaButtonLabel = string.IsNullOrEmpty(areaRestriction) ? "Use pawn's default" : areaRestriction;
            if (Widgets.ButtonText(areaButtonRect, areaButtonLabel))
            {
                ShowAreaSelectionMenu();
            }
            TooltipHandler.TipRegion(areaButtonRect, 
                "Restrict pawns to a specific area during this schedule.\n" +
                "Areas are matched by name across all maps.");
            curY += ROW_HEIGHT + 10f;

            // Quick actions
            Rect quickRect = new Rect(0, curY, inRect.width, ROW_HEIGHT);
            DrawQuickActions(quickRect);
            curY += ROW_HEIGHT + 10f;

            // Work priorities header
            Widgets.Label(new Rect(0, curY, 200f, 25f), "Work Priorities:");
            Widgets.Label(new Rect(inRect.width - 150f, curY, 150f, 25f), "1=High  4=Low  -=Off");
            curY += 30f;

            // Priority list (scrollable)
            Rect listRect = new Rect(0, curY, inRect.width, inRect.height - curY - 80f);
            DrawPriorityList(listRect);

            // Error message
            if (!string.IsNullOrEmpty(errorMessage))
            {
                GUI.color = Color.red;
                Widgets.Label(new Rect(0, inRect.height - 70f, inRect.width, 25f), errorMessage);
                GUI.color = Color.white;
            }

            // Bottom buttons
            Rect buttonRect = new Rect(0, inRect.height - 40f, inRect.width, 35f);
            DrawBottomButtons(buttonRect);
        }

        private void DrawColorPicker(Rect rect)
        {
            float sliderHeight = 22f;
            float labelWidth = 25f;
            float sliderWidth = rect.width - 60f - labelWidth;
            float previewSize = 50f;
            
            // Color preview box
            Rect previewRect = new Rect(rect.x, rect.y, previewSize, previewSize);
            Widgets.DrawBoxSolid(previewRect, scheduleColor);
            Widgets.DrawBox(previewRect, 2);
            
            float slidersX = previewRect.xMax + MARGIN;
            float curY = rect.y;
            
            // Red slider
            GUI.color = new Color(1f, 0.5f, 0.5f);
            Widgets.Label(new Rect(slidersX, curY, labelWidth, sliderHeight), "R:");
            GUI.color = Color.white;
            float newR = Widgets.HorizontalSlider(
                new Rect(slidersX + labelWidth, curY + 4f, sliderWidth, sliderHeight),
                scheduleColor.r, 0f, 1f, false, null, null, null, -1f);
            Widgets.Label(new Rect(slidersX + labelWidth + sliderWidth + 5f, curY, 35f, sliderHeight), 
                Mathf.RoundToInt(newR * 255f).ToString());
            curY += sliderHeight + 4f;
            
            // Green slider
            GUI.color = new Color(0.5f, 1f, 0.5f);
            Widgets.Label(new Rect(slidersX, curY, labelWidth, sliderHeight), "G:");
            GUI.color = Color.white;
            float newG = Widgets.HorizontalSlider(
                new Rect(slidersX + labelWidth, curY + 4f, sliderWidth, sliderHeight),
                scheduleColor.g, 0f, 1f, false, null, null, null, -1f);
            Widgets.Label(new Rect(slidersX + labelWidth + sliderWidth + 5f, curY, 35f, sliderHeight), 
                Mathf.RoundToInt(newG * 255f).ToString());
            curY += sliderHeight + 4f;
            
            // Blue slider
            GUI.color = new Color(0.5f, 0.5f, 1f);
            Widgets.Label(new Rect(slidersX, curY, labelWidth, sliderHeight), "B:");
            GUI.color = Color.white;
            float newB = Widgets.HorizontalSlider(
                new Rect(slidersX + labelWidth, curY + 4f, sliderWidth, sliderHeight),
                scheduleColor.b, 0f, 1f, false, null, null, null, -1f);
            Widgets.Label(new Rect(slidersX + labelWidth + sliderWidth + 5f, curY, 35f, sliderHeight), 
                Mathf.RoundToInt(newB * 255f).ToString());
            
            // Apply new color
            scheduleColor = new Color(newR, newG, newB);
        }

        private void DrawQuickActions(Rect rect)
        {
            float buttonWidth = (rect.width - MARGIN * 3) / 4f;
            
            if (Widgets.ButtonText(new Rect(rect.x, rect.y, buttonWidth, rect.height), "Enable All"))
            {
                foreach (var key in priorities.Keys.ToList())
                {
                    priorities[key] = 3; // Default priority
                }
            }

            if (Widgets.ButtonText(new Rect(rect.x + buttonWidth + MARGIN, rect.y, buttonWidth, rect.height), "Disable All"))
            {
                foreach (var key in priorities.Keys.ToList())
                {
                    priorities[key] = 0;
                }
            }

            if (Widgets.ButtonText(new Rect(rect.x + (buttonWidth + MARGIN) * 2, rect.y, buttonWidth, rect.height), "Copy From..."))
            {
                ShowCopyFromMenu();
            }

            if (Widgets.ButtonText(new Rect(rect.x + (buttonWidth + MARGIN) * 3, rect.y, buttonWidth, rect.height), "Presets"))
            {
                ShowPresetsMenu();
            }
        }

        private void DrawPriorityList(Rect rect)
        {
            Widgets.DrawBoxSolid(rect, new Color(0.1f, 0.1f, 0.1f, 0.5f));
            Widgets.DrawBox(rect);

            var workTypes = DefDatabase<WorkTypeDef>.AllDefs
                .Where(w => w.visible)
                .OrderByDescending(w => w.naturalPriority)
                .ToList();

            float totalHeight = workTypes.Count * ROW_HEIGHT;
            Rect viewRect = new Rect(0, 0, rect.width - 20f, totalHeight);

            Widgets.BeginScrollView(rect, ref scrollPosition, viewRect);

            float curY = 0f;
            foreach (var workType in workTypes)
            {
                DrawWorkTypeRow(new Rect(0, curY, viewRect.width, ROW_HEIGHT), workType);
                curY += ROW_HEIGHT;
            }

            Widgets.EndScrollView();
        }

        private void DrawWorkTypeRow(Rect rect, WorkTypeDef workType)
        {
            int currentPriority = priorities.TryGetValue(workType, out int p) ? p : 0;
            bool isEnabled = currentPriority > 0;

            // Highlight based on priority
            if (isEnabled)
            {
                float brightness = 0.1f + (5 - currentPriority) * 0.05f;
                Widgets.DrawBoxSolid(rect, new Color(0, brightness, 0, 0.3f));
            }

            // Work type icon (if available)
            float iconSize = ROW_HEIGHT - 4f;
            // Note: WorkTypeDef doesn't have icons in vanilla, but some mods add them
            
            // Work type label
            Text.Anchor = TextAnchor.MiddleLeft;
            Rect labelRect = new Rect(rect.x + MARGIN, rect.y, 200f, rect.height);
            
            string labelText = workType.labelShort ?? workType.label ?? workType.defName;
            if (!isEnabled)
                GUI.color = Color.gray;
            Widgets.Label(labelRect, labelText.CapitalizeFirst());
            GUI.color = Color.white;
            Text.Anchor = TextAnchor.UpperLeft;

            // Priority buttons: - 1 2 3 4
            float buttonsX = rect.xMax - (PRIORITY_BUTTON_SIZE * 5 + MARGIN * 4 + MARGIN);
            
            // Disable button (-)
            Rect disableRect = new Rect(buttonsX, rect.y + 2f, PRIORITY_BUTTON_SIZE, PRIORITY_BUTTON_SIZE);
            DrawPriorityButton(disableRect, workType, 0, "-", currentPriority == 0);
            
            // Priority 1-4 buttons
            for (int i = 1; i <= 4; i++)
            {
                Rect buttonRect = new Rect(
                    buttonsX + (PRIORITY_BUTTON_SIZE + MARGIN) * i, 
                    rect.y + 2f, 
                    PRIORITY_BUTTON_SIZE, 
                    PRIORITY_BUTTON_SIZE
                );
                DrawPriorityButton(buttonRect, workType, i, i.ToString(), currentPriority == i);
            }

            // Tooltip
            TooltipHandler.TipRegion(rect, workType.description ?? workType.label);
        }

        private void DrawPriorityButton(Rect rect, WorkTypeDef workType, int priority, string label, bool selected)
        {
            Color bgColor = selected 
                ? (priority == 0 ? new Color(0.5f, 0.2f, 0.2f) : new Color(0.2f, 0.4f, 0.2f))
                : new Color(0.2f, 0.2f, 0.2f);
            
            Widgets.DrawBoxSolid(rect, bgColor);
            Widgets.DrawBox(rect);

            Text.Anchor = TextAnchor.MiddleCenter;
            GUI.color = selected ? Color.white : Color.gray;
            Widgets.Label(rect, label);
            GUI.color = Color.white;
            Text.Anchor = TextAnchor.UpperLeft;

            if (Widgets.ButtonInvisible(rect))
            {
                priorities[workType] = priority;
            }
        }

        private void DrawBottomButtons(Rect rect)
        {
            float buttonWidth = 100f;
            
            // Cancel
            if (Widgets.ButtonText(new Rect(rect.x, rect.y, buttonWidth, rect.height), "Cancel"))
            {
                Close();
            }

            // Save
            if (Widgets.ButtonText(new Rect(rect.xMax - buttonWidth, rect.y, buttonWidth, rect.height), "Save"))
            {
                TrySave();
            }
        }

        private void TrySave()
        {
            // Validate
            if (string.IsNullOrWhiteSpace(scheduleName))
            {
                errorMessage = "Name cannot be empty";
                return;
            }

            if (scheduleName.Length > 30)
            {
                errorMessage = "Name too long (max 30 characters)";
                return;
            }

            // Filter to only non-zero priorities
            var activePriorities = priorities
                .Where(kvp => kvp.Value > 0)
                .ToDictionary(kvp => kvp.Key, kvp => kvp.Value);

            if (activePriorities.Count == 0 && disableUnlisted)
            {
                errorMessage = "At least one work type must be enabled";
                return;
            }

            var manager = Find.World?.GetComponent<ScheduleManagerComponent>();
            if (manager == null)
            {
                errorMessage = "Error: Could not access schedule manager";
                return;
            }

            TimeAssignmentDef result;
            
            // Check if we're editing a deleted schedule - don't allow duplication
            if (existingDef != null && ScheduleExtensionUtility.IsDeleted(existingDef))
            {
                errorMessage = "This schedule has been deleted";
                return;
            }
            
            if (existingDef != null && manager.IsCustomSchedule(existingDef))
            {
                // Update existing
                manager.UpdateSchedule(existingDef, scheduleName, scheduleColor, activePriorities, disableUnlisted, areaRestriction);
                result = existingDef;
            }
            else
            {
                // Create new
                result = manager.CreateSchedule(scheduleName, scheduleColor, activePriorities, disableUnlisted, areaRestriction);
            }

            onComplete?.Invoke(result);
            Close();
        }

        private void ShowAreaSelectionMenu()
        {
            var options = new List<FloatMenuOption>();

            // Option: Use pawn's default (no override)
            options.Add(new FloatMenuOption("Use pawn's default", () =>
            {
                areaRestriction = null;
            }));

            // Option: Unrestricted (remove all restrictions)
            options.Add(new FloatMenuOption("Unrestricted (no area limit)", () =>
            {
                areaRestriction = "Unrestricted";
            }));

            // Get areas from the current map (if available)
            if (Find.CurrentMap?.areaManager != null)
            {
                foreach (var area in Find.CurrentMap.areaManager.AllAreas)
                {
                    // Only show allowed areas (player-defined zones)
                    if (area is Area_Allowed)
                    {
                        string label = area.Label;
                        options.Add(new FloatMenuOption(label, () =>
                        {
                            areaRestriction = label;
                        }));
                    }
                }
            }

            Find.WindowStack.Add(new FloatMenu(options));
        }

        private void ShowCopyFromMenu()
        {
            var options = new List<FloatMenuOption>();

            foreach (var schedule in ScheduleExtensionUtility.GetAllCustomSchedules())
            {
                if (schedule != existingDef)
                {
                    var ext = ScheduleExtensionUtility.GetExtension(schedule);
                    options.Add(new FloatMenuOption(schedule.label, () =>
                    {
                        if (ext != null)
                        {
                            priorities = ext.GetAllPriorities();
                            disableUnlisted = ext.disableUnlistedWorkTypes;
                        }
                    }));
                }
            }

            if (options.Count == 0)
            {
                options.Add(new FloatMenuOption("No other schedules to copy from", null));
            }

            Find.WindowStack.Add(new FloatMenu(options));
        }

        private void ShowPresetsMenu()
        {
            var options = new List<FloatMenuOption>
            {
                new FloatMenuOption("Research Only", () => ApplyPreset("Research")),
                new FloatMenuOption("Cooking Priority", () => ApplyPreset("Cooking", "Hauling")),
                new FloatMenuOption("Construction Focus", () => ApplyPreset("Construction", "Hauling")),
                new FloatMenuOption("Cleaning Focus", () => ApplyPreset("Cleaning", "Hauling")),
                new FloatMenuOption("Crafting Priority", () => ApplyPreset("Crafting", "Smithing", "Tailoring")),
                new FloatMenuOption("Medical Priority", () => ApplyPreset("Doctor", "Patient")),
                new FloatMenuOption("Farming Focus", () => ApplyPreset("Growing", "PlantCutting", "Hauling")),
            };

            Find.WindowStack.Add(new FloatMenu(options));
        }

        private void ApplyPreset(params string[] workTypeNames)
        {
            // Disable all first
            foreach (var key in priorities.Keys.ToList())
            {
                priorities[key] = 0;
            }

            // Enable specified types
            int priority = 1;
            foreach (var name in workTypeNames)
            {
                var workType = DefDatabase<WorkTypeDef>.GetNamedSilentFail(name);
                if (workType != null && priorities.ContainsKey(workType))
                {
                    priorities[workType] = Math.Min(priority, 4);
                    priority++;
                }
            }

            disableUnlisted = true;
        }
    }
}
