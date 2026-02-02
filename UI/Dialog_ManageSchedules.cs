using System.Collections.Generic;
using System.Linq;
using DynamicWorkSchedules.Data;
using RimWorld;
using UnityEngine;
using Verse;

namespace DynamicWorkSchedules.UI
{
    /// <summary>
    /// Main dialog window for managing custom work schedules.
    /// Accessible via the Schedule tab or a custom button.
    /// </summary>
    public class Dialog_ManageSchedules : Window
    {
        private Vector2 scrollPosition;
        private TimeAssignmentDef selectedSchedule;
        private string searchText = "";

        // Layout constants
        private const float ROW_HEIGHT = 35f;
        private const float BUTTON_HEIGHT = 30f;
        private const float MARGIN = 10f;

        public Dialog_ManageSchedules()
        {
            this.forcePause = false;
            this.doCloseX = true;
            this.doCloseButton = false;
            this.closeOnClickedOutside = false;
            this.absorbInputAroundWindow = true;
            this.draggable = true;
            this.resizeable = true;
        }

        public override Vector2 InitialSize => new Vector2(600f, 500f);

        public override void DoWindowContents(Rect inRect)
        {
            Text.Font = GameFont.Medium;
            Widgets.Label(new Rect(0, 0, inRect.width, 35f), "Manage Work Schedules");
            Text.Font = GameFont.Small;

            float curY = 40f;

            // Search/filter bar
            Rect searchRect = new Rect(0, curY, inRect.width - 120f, 28f);
            searchText = Widgets.TextField(searchRect, searchText);
            
            Rect createRect = new Rect(inRect.width - 110f, curY, 110f, 28f);
            if (Widgets.ButtonText(createRect, "Create New"))
            {
                Find.WindowStack.Add(new Dialog_EditSchedule(null, OnScheduleCreated));
            }
            curY += 35f;

            // Schedule list
            Rect listRect = new Rect(0, curY, inRect.width, inRect.height - curY - 45f);
            DrawScheduleList(listRect);

            // Bottom buttons
            Rect bottomRect = new Rect(0, inRect.height - 35f, inRect.width, 35f);
            DrawBottomButtons(bottomRect);
        }

        private void DrawScheduleList(Rect rect)
        {
            // Get all custom work schedules
            var allSchedules = DefDatabase<TimeAssignmentDef>.AllDefs
                .Where(d => ScheduleExtensionUtility.IsCustomWorkSchedule(d))
                .Where(d => string.IsNullOrEmpty(searchText) || 
                           d.label.ToLower().Contains(searchText.ToLower()))
                .OrderBy(d => d.label)
                .ToList();

            Widgets.DrawBoxSolid(rect, new Color(0.1f, 0.1f, 0.1f, 0.5f));
            Widgets.DrawBox(rect);

            float totalHeight = (allSchedules.Count + 1) * ROW_HEIGHT;
            Rect viewRect = new Rect(0, 0, rect.width - 20f, totalHeight);
            
            Widgets.BeginScrollView(rect, ref scrollPosition, viewRect);
            
            float curY = 0f;

            // Section header
            Text.Font = GameFont.Small;
            GUI.color = Color.yellow;
            Widgets.Label(new Rect(MARGIN, curY, viewRect.width, ROW_HEIGHT), 
                $"Work Schedules ({allSchedules.Count})");
            GUI.color = Color.white;
            curY += ROW_HEIGHT;

            foreach (var schedule in allSchedules)
            {
                DrawScheduleRow(new Rect(0, curY, viewRect.width, ROW_HEIGHT), schedule);
                curY += ROW_HEIGHT;
            }

            if (allSchedules.Count == 0)
            {
                GUI.color = Color.gray;
                Widgets.Label(new Rect(MARGIN, curY, viewRect.width, ROW_HEIGHT), 
                    "No custom schedules. Click 'Create New' to add one.");
                GUI.color = Color.white;
                curY += ROW_HEIGHT;
            }

            Widgets.EndScrollView();
        }

        private void DrawScheduleRow(Rect rect, TimeAssignmentDef schedule)
        {
            // Highlight selected
            if (selectedSchedule == schedule)
            {
                Widgets.DrawBoxSolid(rect, new Color(0.3f, 0.3f, 0.5f, 0.5f));
            }
            else if (Mouse.IsOver(rect))
            {
                Widgets.DrawBoxSolid(rect, new Color(0.2f, 0.2f, 0.2f, 0.5f));
            }

            // Color indicator
            Rect colorRect = new Rect(rect.x + MARGIN, rect.y + 5f, 25f, rect.height - 10f);
            Widgets.DrawBoxSolid(colorRect, schedule.color);
            Widgets.DrawBox(colorRect);

            // Label
            Rect labelRect = new Rect(colorRect.xMax + MARGIN, rect.y, 200f, rect.height);
            Text.Anchor = TextAnchor.MiddleLeft;
            Widgets.Label(labelRect, schedule.label.CapitalizeFirst());
            Text.Anchor = TextAnchor.UpperLeft;

            // Priority summary
            var ext = ScheduleExtensionUtility.GetExtension(schedule);
            if (ext != null)
            {
                string summary = GetPrioritySummary(ext);
                Rect summaryRect = new Rect(labelRect.xMax, rect.y, 200f, rect.height);
                GUI.color = Color.gray;
                Text.Anchor = TextAnchor.MiddleLeft;
                Widgets.Label(summaryRect, summary);
                Text.Anchor = TextAnchor.UpperLeft;
                GUI.color = Color.white;
            }

            // Buttons
            float buttonX = rect.xMax - 140f;
            
            Rect editRect = new Rect(buttonX, rect.y + 3f, 60f, rect.height - 6f);
            if (Widgets.ButtonText(editRect, "Edit"))
            {
                Find.WindowStack.Add(new Dialog_EditSchedule(schedule, OnScheduleUpdated));
            }

            Rect deleteRect = new Rect(editRect.xMax + 5f, rect.y + 3f, 60f, rect.height - 6f);
            if (Widgets.ButtonText(deleteRect, "Delete"))
            {
                Find.WindowStack.Add(Dialog_MessageBox.CreateConfirmation(
                    $"Delete schedule '{schedule.label}'?\n\nAny pawns using this schedule will be switched to 'Anything'.",
                    () => DeleteSchedule(schedule),
                    destructive: true
                ));
            }

            // Click to select
            if (Widgets.ButtonInvisible(rect))
            {
                selectedSchedule = schedule;
            }
        }

        private string GetPrioritySummary(SchedulePriorityExtension ext)
        {
            var priorities = ext.GetAllPriorities();
            if (priorities.Count == 0)
                return "(no priorities set)";
            
            var top = priorities
                .Where(p => p.Value > 0)
                .OrderBy(p => p.Value)
                .Take(3)
                .Select(p => p.Key.labelShort ?? p.Key.defName);
            
            return string.Join(", ", top);
        }

        private void DrawBottomButtons(Rect rect)
        {
            float buttonWidth = 100f;
            
            Rect closeRect = new Rect(rect.xMax - buttonWidth, rect.y, buttonWidth, BUTTON_HEIGHT);
            if (Widgets.ButtonText(closeRect, "Close"))
            {
                Close();
            }

            Rect helpRect = new Rect(rect.x, rect.y, buttonWidth, BUTTON_HEIGHT);
            if (Widgets.ButtonText(helpRect, "Help"))
            {
                // Show all registered TimeAssignmentDefs for debugging
                var allDefs = DefDatabase<TimeAssignmentDef>.AllDefs.ToList();
                string defList = string.Join(", ", allDefs.Select(d => d.label));
                
                Find.WindowStack.Add(new Dialog_MessageBox(
                    "Work Schedules allow you to create custom time blocks that automatically " +
                    "change a pawn's work priorities.\n\n" +
                    "1. Create a new schedule with 'Create New'\n" +
                    "2. Set which work types are enabled and their priorities\n" +
                    "3. Assign the schedule to time slots in the Schedule tab\n\n" +
                    "After creating a schedule, click on any time cell in the Schedule tab " +
                    "to see your new schedule in the list of options.\n\n" +
                    $"Currently registered schedules ({allDefs.Count}): {defList}"
                ));
            }
        }

        private void OnScheduleCreated(TimeAssignmentDef newSchedule)
        {
            Log.Message($"[DynamicWorkSchedules] Created schedule: {newSchedule.label}");
        }

        private void OnScheduleUpdated(TimeAssignmentDef schedule)
        {
            Log.Message($"[DynamicWorkSchedules] Updated schedule: {schedule.label}");
        }

        private void DeleteSchedule(TimeAssignmentDef schedule)
        {
            var manager = GetScheduleManager();
            if (manager != null)
            {
                manager.DeleteSchedule(schedule);
                if (selectedSchedule == schedule)
                    selectedSchedule = null;
            }
        }

        private ScheduleManagerComponent GetScheduleManager()
        {
            return Find.World?.GetComponent<ScheduleManagerComponent>();
        }
    }
}
