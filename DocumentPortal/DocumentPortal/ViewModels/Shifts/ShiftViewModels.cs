using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.Json;
using DocumentPortal.Models.SchoolYears;
using DocumentPortal.Models.Shifts;
using DocumentPortal.Services.SchoolYears;
using DocumentPortal.Services.Shifts;
using DocumentPortal.ViewModels.SchoolYears;

namespace DocumentPortal.ViewModels.Shifts
{
    public static class ShiftTabs
    {
        public const string Shifts = "shifts";
        public const string Editor = "editor";
        public const string Levels = "levels";

        public static string Normalize(string? tab) => tab is Editor or Levels ? tab : Shifts;
    }

    public static class ShiftDisplay
    {
        public static string Time(int minutes) => TimeSlotMath.Format(minutes);
        public static string Range(int start, int end) => $"{Time(start)}–{Time(end)}";
        public static string Range(Interval i) => Range(i.Start, i.End);
        public static string Duration(int minutes) => minutes < 60 ? $"{minutes} min" : minutes % 60 == 0 ? $"{minutes / 60} h" : $"{minutes / 60} h {minutes % 60:00}";
        public static string DayName(int isoDay) => CalendarDisplay.DayName(WorkingDays.FromIsoNumber(isoDay));
        public static string ShortDay(int isoDay) => CalendarDisplay.ShortDayName(WorkingDays.FromIsoNumber(isoDay));

        public static readonly JsonSerializerOptions Json = new(JsonSerializerDefaults.Web);

        /// <summary>Program of a shift for the timeline script: [lessonNo, start, end, manual].</summary>
        public static object Slots(IEnumerable<SlotTime> slots) =>
            slots.OrderBy(s => s.LessonNo).Select(s => new object[] { s.LessonNo, s.Start, s.End, s.IsManual }).ToList();

        /// <summary>Data of a shift used by the dialog preview and by the editor.</summary>
        public static object Data(Shift s)
        {
            var programs = new Dictionary<string, object> { ["0"] = Slots(TimeSlotGenerationService_Standard(s)) };
            foreach (var day in s.TimeSlots.Where(t => t.DayOfWeek != null).Select(t => (int)t.DayOfWeek!.Value).Distinct().OrderBy(d => d))
                programs[day.ToString()] = Slots(s.TimeSlots.Where(t => t.DayOfWeek == day).Select(ToSlot));
            return new
            {
                id = s.Id, code = s.Code, name = s.Name, color = s.Color, isActive = s.IsActive,
                rowVersion = Convert.ToBase64String(s.RowVersion),
                start = TimeSlotMath.Minutes(s.StartTime), lesson = (int)s.LessonDurationMinutes, brk = (int)s.BreakDurationMinutes,
                count = (int)s.MaxLessonsPerDay,
                specials = s.Breaks.OrderBy(b => b.AfterLessonNo).Select(b => new { after = (int)b.AfterLessonNo, duration = (int)b.DurationMinutes, name = b.Name }),
                programs
            };
        }

        private static IEnumerable<SlotTime> TimeSlotGenerationService_Standard(Shift s) =>
            s.TimeSlots.Where(t => t.DayOfWeek == null).Select(ToSlot);

        private static SlotTime ToSlot(TimeSlot t) =>
            new(t.LessonNo, TimeSlotMath.Minutes(t.StartTime), TimeSlotMath.Minutes(t.EndTime), t.IsManuallyEdited);
    }

    public sealed class ShiftPageModel
    {
        public string Tab { get; init; } = ShiftTabs.Shifts;
        public ShiftPermissions Permissions { get; init; } = new(false, false);
        public SchoolYearSelectionModel Selection { get; init; } = new(Array.Empty<SchoolYearOption>(), null);
        public ShiftYear? Year { get; init; }
        public bool CanEdit => Permissions.CanManage && Year is { IsClosed: false };
        public IReadOnlyList<ShiftCard> Cards { get; set; } = Array.Empty<ShiftCard>();
        /// <summary>Editor: every shift of the year (with slots) and the shift to select.</summary>
        public IReadOnlyList<Shift> Shifts { get; set; } = Array.Empty<Shift>();
        public int? SelectedShiftId { get; set; }
        public LevelMatrix? Matrix { get; set; }
    }

    public sealed class ShiftFormModel
    {
        public int? Id { get; set; }
        public int YearId { get; set; }
        /// <summary>Duplicate: the shift whose slots and custom days are copied.</summary>
        public int? SourceId { get; set; }
        public string? RowVersion { get; set; }
        public ShiftInput Input { get; set; } = new();

        public string? SourceName { get; set; }
        public ShiftYear? Year { get; set; }
        /// <summary>Edit: the current shift (slots compared with the preview, manual slots kept).</summary>
        public Shift? Current { get; set; }
        /// <summary>Duplicate: the source shift (its manual slots are kept as in an edit).</summary>
        public Shift? Source { get; set; }
        public bool IsNew => Id == null;
        public IReadOnlyList<int> CustomDays => Current?.TimeSlots.Where(t => t.DayOfWeek != null).Select(t => (int)t.DayOfWeek!.Value).Distinct().OrderBy(d => d).ToList()
                                                ?? new List<int>();
        public bool HasManual => Current?.TimeSlots.Any(t => t.DayOfWeek == null && t.IsManuallyEdited) == true;
    }

    public sealed class ShiftRegenerateFormModel
    {
        public int Id { get; set; }
        public string? RowVersion { get; set; }
        public RegenerationMode Mode { get; set; }
        public bool ResetCustomDays { get; set; }
        public RegenerationPreview? Preview { get; set; }
    }

    public sealed class ShiftCopyFormModel
    {
        public int YearId { get; set; }
        public ShiftCopyInput Input { get; set; } = new();
        public ShiftCopyPreview? Preview { get; set; }
    }
}
