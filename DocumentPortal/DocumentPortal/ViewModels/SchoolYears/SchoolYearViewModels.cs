using System;
using System.Collections.Generic;
using DocumentPortal.Models.SchoolYears;
using DocumentPortal.Services.SchoolYears;

namespace DocumentPortal.ViewModels.SchoolYears
{
    public class SchoolYearFormModel
    {
        public int? Id { get; set; }
        public SchoolYearInput Input { get; set; } = new();
        /// <summary>Optimistic concurrency token (base64).</summary>
        public string? RowVersion { get; set; }
    }

    public class SchoolYearsIndexModel
    {
        public IReadOnlyList<SchoolYearListItem> Items { get; set; } = Array.Empty<SchoolYearListItem>();
        public SchoolYearPermissions Permissions { get; set; } = SchoolYearPermissions.None;
        public SchoolYearSelectionModel Selection { get; set; } = new(Array.Empty<SchoolYearOption>(), null);
    }

    public class CalendarPeriodFormModel
    {
        public int? Id { get; set; }
        public int SchoolYearId { get; set; }
        public CalendarPeriodInput Input { get; set; } = new();
        public string? RowVersion { get; set; }

        // Display only (filled by the controller, never trusted).
        public SchoolYear? Year { get; set; }
    }

    public class SchoolCalendarPageModel
    {
        public SchoolYearSelectionModel Selection { get; set; } = new(Array.Empty<SchoolYearOption>(), null);
        public SchoolYearPermissions Permissions { get; set; } = SchoolYearPermissions.None;
        public SchoolYear? Year { get; set; }
        public SchoolCalendar? Calendar { get; set; }
        public DateOnly Today { get; set; }

        /// <summary>Periods can be added, changed and deleted (manager, year not closed).</summary>
        public bool CanEdit => Year != null && Permissions.CanManage && Year.Status != SchoolYearStatus.Closed;
    }

    public class CalendarDayModel
    {
        public SchoolYear Year { get; set; } = null!;
        public CalendarDay Day { get; set; } = null!;
        public bool CanEdit { get; set; }
    }
}

namespace DocumentPortal.ViewModels.SchoolYears
{
    /// <summary>Button of the "More" menu of a school year (posted form with confirmation).</summary>
    public sealed record YearAction(int Id, string Action, string Label, string Confirm, bool Danger = false);
}
