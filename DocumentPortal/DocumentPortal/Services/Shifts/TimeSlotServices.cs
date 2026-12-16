using System;
using System.Collections.Generic;
using System.Linq;
using DocumentPortal.Data.Configurations.Shifts;
using DocumentPortal.Models.Shifts;
using DocumentPortal.ViewModels.Shifts;

namespace DocumentPortal.Services.Shifts
{
    public enum RegenerationRowState { Same, Changed, Added, Removed, Fixed }

    /// <summary>One lesson of a regeneration: the current and the proposed interval.</summary>
    public sealed record RegenerationRow(int LessonNo, Interval? Current, Interval? Proposed, bool CurrentManual, bool ProposedManual,
        RegenerationRowState State);

    public sealed record RegenerationPlan(GenerationResult Result, IReadOnlyList<RegenerationRow> Rows)
    {
        public int ChangedCount => Rows.Count(r => r.State is RegenerationRowState.Changed or RegenerationRowState.Added or RegenerationRowState.Removed);
    }

    /// <summary>A problem of a program, at a lesson when <see cref="LessonNo"/> is set; the message takes <see cref="Args"/>.</summary>
    public sealed record SlotProblem(int? LessonNo, string MessageKey, params object[] Args);

    public sealed record SlotOverlap(int LessonA, Interval A, int LessonB, Interval B, int Minutes);

    /// <summary>Generation of the time slots of a shift (see <see cref="TimeSlotMath"/>).</summary>
    public interface ITimeSlotGenerationService
    {
        ProgramParams StandardParams(Shift shift);
        ProgramParams Params(ShiftInput input);
        GenerationResult Generate(ProgramParams p, IReadOnlyDictionary<int, Interval>? fixedSlots = null);
        /// <summary>
        /// New standard program for new parameters: with <see cref="RegenerationMode.KeepManual"/> the manually edited
        /// slots (read with the current parameters) stay fixed; the rows compare the current and the proposed slots.
        /// </summary>
        RegenerationPlan PlanStandard(Shift shift, ProgramParams newParams, RegenerationMode mode);
        /// <summary>Parameters of a custom day program read from its slots.</summary>
        ProgramParams DayParams(Shift shift, IReadOnlyList<SlotTime> daySlots);
    }

    public class TimeSlotGenerationService : ITimeSlotGenerationService
    {
        public ProgramParams StandardParams(Shift shift) => new(
            TimeSlotMath.Minutes(shift.StartTime), shift.LessonDurationMinutes, shift.BreakDurationMinutes, shift.MaxLessonsPerDay,
            shift.Breaks.ToDictionary(b => (int)b.AfterLessonNo, b => (int)b.DurationMinutes));

        public ProgramParams Params(ShiftInput input) => new(
            input.StartTime == null ? 0 : TimeSlotMath.Minutes(input.StartTime.Value), input.LessonDurationMinutes ?? 0,
            input.BreakDurationMinutes ?? 0, input.MaxLessonsPerDay ?? 0,
            input.SpecialBreaks.Where(b => b.AfterLessonNo != null && b.DurationMinutes != null)
                .GroupBy(b => b.AfterLessonNo!.Value).ToDictionary(g => g.Key, g => g.First().DurationMinutes!.Value));

        public GenerationResult Generate(ProgramParams p, IReadOnlyDictionary<int, Interval>? fixedSlots = null) =>
            TimeSlotMath.Generate(p, fixedSlots);

        public RegenerationPlan PlanStandard(Shift shift, ProgramParams newParams, RegenerationMode mode)
        {
            var current = Standard(shift);
            var fixedSlots = mode == RegenerationMode.KeepManual
                ? TimeSlotMath.FixedPoints(StandardParams(shift), current)
                : new Dictionary<int, Interval>();
            var result = TimeSlotMath.Generate(newParams, fixedSlots);
            return new RegenerationPlan(result, Compare(current, result.Slots));
        }

        public ProgramParams DayParams(Shift shift, IReadOnlyList<SlotTime> daySlots) => TimeSlotMath.Derive(daySlots, StandardParams(shift));

        internal static List<SlotTime> Standard(Shift shift) => Program(shift, null);

        internal static List<SlotTime> Program(Shift shift, int? day) => shift.TimeSlots
            .Where(t => t.DayOfWeek == day)
            .OrderBy(t => t.LessonNo)
            .Select(ToSlot).ToList();

        internal static SlotTime ToSlot(TimeSlot t) =>
            new(t.LessonNo, TimeSlotMath.Minutes(t.StartTime), TimeSlotMath.Minutes(t.EndTime), t.IsManuallyEdited);

        internal static IReadOnlyList<RegenerationRow> Compare(IReadOnlyList<SlotTime> current, IReadOnlyList<SlotTime> proposed)
        {
            var count = Math.Max(current.Count == 0 ? 0 : current.Max(s => s.LessonNo), proposed.Count == 0 ? 0 : proposed.Max(s => s.LessonNo));
            var rows = new List<RegenerationRow>();
            for (var n = 1; n <= count; n++)
            {
                var c = current.FirstOrDefault(s => s.LessonNo == n);
                var p = proposed.FirstOrDefault(s => s.LessonNo == n);
                var state = c == null ? RegenerationRowState.Added
                    : p == null ? RegenerationRowState.Removed
                    : c.Start != p.Start || c.End != p.End ? RegenerationRowState.Changed
                    : p.IsManual ? RegenerationRowState.Fixed
                    : RegenerationRowState.Same;
                rows.Add(new RegenerationRow(n, c?.Interval, p?.Interval, c?.IsManual == true, p?.IsManual == true, state));
            }
            return rows;
        }
    }

    /// <summary>Rules of the shift parameters and of the time slots; real-time arithmetic for later stages.</summary>
    public interface ITimeSlotValidationService
    {
        /// <summary>First problem of the parameters (field names of <see cref="ShiftInput"/>), or null.</summary>
        (string Field, string MessageKey, object[] Args)? ValidateParams(ShiftInput input);
        (string Field, string MessageKey, object[] Args)? ValidateParams(ProgramParams p);
        /// <summary>Problems of a complete program (standard or a day): numbering, times, order, overlaps, midnight.</summary>
        IReadOnlyList<SlotProblem> ValidateProgram(IReadOnlyList<SlotTime> slots);
        /// <summary>Problems of a generation (fixed slots met by the computed ones, midnight).</summary>
        IReadOnlyList<SlotProblem> Describe(GenerationResult result);
        int Overlap(Interval a, Interval b);
        /// <summary>Pairs of lessons of two programs (e.g. two shifts on the same day) that overlap in real time.</summary>
        IReadOnlyList<SlotOverlap> FindOverlaps(IReadOnlyList<SlotTime> first, IReadOnlyList<SlotTime> second);
        int Gap(Interval first, Interval second);
        bool AreConsecutive(SlotTime a, SlotTime b);
        ProgramTotals Totals(IReadOnlyList<SlotTime> slots);
    }

    public class TimeSlotValidationService : ITimeSlotValidationService
    {
        public (string Field, string MessageKey, object[] Args)? ValidateParams(ShiftInput input)
        {
            if (input.StartTime == null) return (nameof(ShiftInput.StartTime), "The start time is required.", Array.Empty<object>());
            var duplicate = input.SpecialBreaks.Where(b => b.AfterLessonNo != null).GroupBy(b => b.AfterLessonNo).FirstOrDefault(g => g.Count() > 1);
            if (duplicate != null)
                return (nameof(ShiftInput.SpecialBreaks), "Two special breaks follow the same lesson ({0}).", new object[] { duplicate.Key! });
            if (input.SpecialBreaks.Any(b => b.AfterLessonNo == null || b.DurationMinutes == null))
                return (nameof(ShiftInput.SpecialBreaks), "Every special break needs the lesson it follows and its duration.", Array.Empty<object>());
            return ValidateParams(new TimeSlotGenerationService().Params(input));
        }

        public (string Field, string MessageKey, object[] Args)? ValidateParams(ProgramParams p)
        {
            if (p.LessonMinutes < 1 || p.LessonMinutes > ShiftLimits.MaxLessonMinutes)
                return (nameof(ShiftInput.LessonDurationMinutes), "The lesson duration must be between 1 and {0} minutes.", new object[] { ShiftLimits.MaxLessonMinutes });
            if (p.BreakMinutes < 0 || p.BreakMinutes > ShiftLimits.MaxBreakMinutes)
                return (nameof(ShiftInput.BreakDurationMinutes), "The break duration must be between 0 and {0} minutes.", new object[] { ShiftLimits.MaxBreakMinutes });
            if (p.LessonCount < 1 || p.LessonCount > ShiftLimits.MaxLessons)
                return (nameof(ShiftInput.MaxLessonsPerDay), "The number of lessons must be between 1 and {0}.", new object[] { ShiftLimits.MaxLessons });
            if (p.StartMinute < 0 || p.StartMinute > ShiftLimits.LastMinute)
                return (nameof(ShiftInput.StartTime), "The start time is not valid.", Array.Empty<object>());
            foreach (var (after, duration) in p.SpecialBreaks.OrderBy(kv => kv.Key))
            {
                if (after < 1 || after >= p.LessonCount)
                    return (nameof(ShiftInput.SpecialBreaks), "A special break must follow one of the lessons 1–{0} (no break follows the last lesson).",
                        new object[] { p.LessonCount - 1 });
                if (duration < 0 || duration > ShiftLimits.MaxBreakMinutes)
                    return (nameof(ShiftInput.SpecialBreaks), "The duration of a special break must be between 0 and {0} minutes.", new object[] { ShiftLimits.MaxBreakMinutes });
            }
            var end = TimeSlotMath.Generate(p).Slots.Last().End;
            if (end > ShiftLimits.LastMinute)
                return (nameof(ShiftInput.StartTime), "The program passes midnight: the last lesson would end at {0}.", new object[] { TimeSlotMath.Format(end % (24 * 60)) });
            return null;
        }

        public IReadOnlyList<SlotProblem> ValidateProgram(IReadOnlyList<SlotTime> slots)
        {
            var problems = new List<SlotProblem>();
            if (slots.Count < 1 || slots.Count > ShiftLimits.MaxLessons)
            {
                problems.Add(new SlotProblem(null, "A program has between 1 and {0} lessons.", ShiftLimits.MaxLessons));
                return problems;
            }
            var ordered = slots.OrderBy(s => s.LessonNo).ToList();
            for (var i = 0; i < ordered.Count; i++)
                if (ordered[i].LessonNo != i + 1)
                {
                    problems.Add(new SlotProblem(null, "The lessons must be numbered from 1 without gaps."));
                    return problems;
                }
            SlotTime? previous = null;
            foreach (var s in ordered)
            {
                if (s.Start < 0 || s.End > ShiftLimits.LastMinute)
                    problems.Add(new SlotProblem(s.LessonNo, "Lesson {0} must end before midnight.", s.LessonNo));
                else if (s.End <= s.Start)
                    problems.Add(new SlotProblem(s.LessonNo, "Lesson {0}: the end must be after the start.", s.LessonNo));
                else if (previous != null && s.Start < previous.End)
                    problems.Add(new SlotProblem(s.LessonNo, "Lesson {0} ({1}) overlaps lesson {2} ({3}).",
                        s.LessonNo, Range(s.Interval), previous.LessonNo, Range(previous.Interval)));
                previous = s;
            }
            return problems;
        }

        public IReadOnlyList<SlotProblem> Describe(GenerationResult result) => result.Conflicts.Select(c => c.Kind switch
        {
            ConflictKind.PastMidnight => new SlotProblem(c.LessonNo, "Lesson {0} would end after midnight.", c.LessonNo),
            _ when c.IsManual && c.OtherIsManual => new SlotProblem(c.LessonNo, "The manually edited lessons {0} ({1}) and {2} ({3}) overlap.",
                c.OtherLessonNo!, Range(c.Other!.Value), c.LessonNo, Range(c.Proposed)),
            _ when c.IsManual => new SlotProblem(c.LessonNo, "Lesson {0} would be {1}, but the manually edited lesson {2} starts at {3}.",
                c.OtherLessonNo!, Range(c.Other!.Value), c.LessonNo, TimeSlotMath.Format(c.Proposed.Start)),
            _ => new SlotProblem(c.LessonNo, "Lesson {0} would start at {1}, before the manually edited lesson {2} ({3}) ends.",
                c.LessonNo, TimeSlotMath.Format(c.Proposed.Start), c.OtherLessonNo!, Range(c.Other!.Value))
        }).ToList();

        public static string Range(Interval i) => $"{TimeSlotMath.Format(i.Start)}–{TimeSlotMath.Format(i.End)}";

        public int Overlap(Interval a, Interval b) => TimeSlotMath.Overlap(a, b);

        public IReadOnlyList<SlotOverlap> FindOverlaps(IReadOnlyList<SlotTime> first, IReadOnlyList<SlotTime> second) =>
            (from a in first
             from b in second
             let minutes = TimeSlotMath.Overlap(a.Interval, b.Interval)
             where minutes > 0
             select new SlotOverlap(a.LessonNo, a.Interval, b.LessonNo, b.Interval, minutes)).ToList();

        public int Gap(Interval first, Interval second) => TimeSlotMath.Gap(first, second);

        public bool AreConsecutive(SlotTime a, SlotTime b) => TimeSlotMath.AreConsecutive(a, b);

        public ProgramTotals Totals(IReadOnlyList<SlotTime> slots) => TimeSlotMath.Totals(slots);
    }
}
