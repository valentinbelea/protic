using System;
using System.Collections.Generic;
using System.Linq;
using DocumentPortal.Data.Configurations.Shifts;

namespace DocumentPortal.Services.Shifts
{
    /// <summary>Times in minutes since midnight (0..1439).</summary>
    public readonly record struct Interval(int Start, int End)
    {
        public int Duration => End - Start;
        public static Interval From(TimeOnly start, TimeOnly end) => new(TimeSlotMath.Minutes(start), TimeSlotMath.Minutes(end));
    }

    /// <summary>Parameters of a program: the standard program of a shift, or a custom program of a day.</summary>
    public sealed record ProgramParams(int StartMinute, int LessonMinutes, int BreakMinutes, int LessonCount,
        IReadOnlyDictionary<int, int> SpecialBreaks)
    {
        /// <summary>Break that follows a lesson: the special one when defined, else the usual break.</summary>
        public int BreakAfter(int lessonNo) => SpecialBreaks.TryGetValue(lessonNo, out var d) ? d : BreakMinutes;
    }

    public sealed record SlotTime(int LessonNo, int Start, int End, bool IsManual)
    {
        public Interval Interval => new(Start, End);
        public int Duration => End - Start;
    }

    public enum ConflictKind
    {
        /// <summary>A slot starts before the previous one ends (a fixed slot meets a computed one, or two fixed slots).</summary>
        Overlap,
        /// <summary>The program would pass midnight.</summary>
        PastMidnight
    }

    /// <summary>
    /// Problem of a generated program: lesson <see cref="LessonNo"/> (proposed interval) conflicts with the previous lesson
    /// (<see cref="OtherLessonNo"/>). <see cref="IsManual"/> / <see cref="OtherIsManual"/> tell which ones are fixed.
    /// </summary>
    public sealed record GenerationConflict(ConflictKind Kind, int LessonNo, Interval Proposed, bool IsManual,
        int? OtherLessonNo, Interval? Other, bool OtherIsManual);

    public sealed record GenerationResult(IReadOnlyList<SlotTime> Slots, IReadOnlyList<GenerationConflict> Conflicts,
        IReadOnlyList<SlotTime> DroppedManual)
    {
        public bool Succeeded => Conflicts.Count == 0;
    }

    public sealed record ProgramTotals(int LessonMinutes, int BreakMinutes, int SpanMinutes, int? Start, int? End);

    /// <summary>
    /// The single calculation of the time slots (the same rules are implemented in wwwroot/js/shift-engine.js for the
    /// interactive editor; the server checks every saved program).
    ///
    /// Generation: lesson 1 starts at the start time; a lesson ends after the lesson duration; the next lesson starts after
    /// the break that follows (the special break replaces the usual one); no break follows the last lesson. Manually edited
    /// slots are fixed points: they keep their times and the following lessons continue after them.
    /// </summary>
    public static class TimeSlotMath
    {
        public static int Minutes(TimeOnly time) => time.Hour * 60 + time.Minute;
        public static TimeOnly Time(int minutes) => new(minutes / 60, minutes % 60);
        public static string Format(int minutes) => $"{minutes / 60:00}:{minutes % 60:00}";

        /// <summary>Generates the program; <paramref name="fixedSlots"/> (by lesson number) are kept as they are.</summary>
        public static GenerationResult Generate(ProgramParams p, IReadOnlyDictionary<int, Interval>? fixedSlots = null)
        {
            fixedSlots ??= new Dictionary<int, Interval>();
            var slots = new List<SlotTime>();
            var conflicts = new List<GenerationConflict>();
            var cursor = p.StartMinute;
            SlotTime? previous = null;
            for (var n = 1; n <= p.LessonCount; n++)
            {
                SlotTime slot = fixedSlots.TryGetValue(n, out var f)
                    ? new SlotTime(n, f.Start, f.End, true)
                    : new SlotTime(n, cursor, cursor + p.LessonMinutes, false);
                if (previous != null && slot.Start < previous.End)
                    conflicts.Add(new GenerationConflict(ConflictKind.Overlap, n, slot.Interval, slot.IsManual,
                        previous.LessonNo, previous.Interval, previous.IsManual));
                if (slot.End > ShiftLimits.LastMinute)
                    conflicts.Add(new GenerationConflict(ConflictKind.PastMidnight, n, slot.Interval, slot.IsManual, null, null, false));
                slots.Add(slot);
                previous = slot;
                cursor = slot.End + p.BreakAfter(n);
            }
            var dropped = fixedSlots.Where(kv => kv.Key > p.LessonCount)
                .Select(kv => new SlotTime(kv.Key, kv.Value.Start, kv.Value.End, true)).OrderBy(s => s.LessonNo).ToList();
            return new GenerationResult(slots, conflicts, dropped);
        }

        /// <summary>
        /// Fixed points that reproduce existing slots with the given parameters: the slots marked manual, plus every slot
        /// that differs from the position the generation would give it.
        /// </summary>
        public static Dictionary<int, Interval> FixedPoints(ProgramParams p, IEnumerable<SlotTime> existing)
        {
            var result = new Dictionary<int, Interval>();
            var cursor = p.StartMinute;
            foreach (var s in existing.OrderBy(s => s.LessonNo))
            {
                if (s.LessonNo > p.LessonCount) break;
                var expected = new Interval(cursor, cursor + p.LessonMinutes);
                if (s.IsManual || s.Start != expected.Start || s.End != expected.End) result[s.LessonNo] = s.Interval;
                cursor = s.End + p.BreakAfter(s.LessonNo);
            }
            return result;
        }

        /// <summary>
        /// Parameters of a custom day program read back from its slots: first start, number of lessons, the most frequent
        /// lesson duration and break, and as special breaks the gaps that differ from that break.
        /// </summary>
        public static ProgramParams Derive(IReadOnlyList<SlotTime> slots, ProgramParams fallback)
        {
            var ordered = slots.OrderBy(s => s.LessonNo).ToList();
            if (ordered.Count == 0) return fallback;
            var lesson = Mode(ordered.Select(s => s.Duration), fallback.LessonMinutes);
            var gaps = ordered.Zip(ordered.Skip(1), (a, b) => (a.LessonNo, Gap: b.Start - a.End)).ToList();
            var brk = Mode(gaps.Select(g => g.Gap).Where(g => g >= 0), fallback.BreakMinutes);
            var specials = gaps.Where(g => g.Gap != brk && g.Gap >= 0).ToDictionary(g => g.LessonNo, g => g.Gap);
            return new ProgramParams(ordered[0].Start, lesson, brk, ordered.Count, specials);
        }

        private static int Mode(IEnumerable<int> values, int fallback)
        {
            // Most frequent value; on a tie, the one that appears first.
            var list = values.ToList();
            if (list.Count == 0) return fallback;
            return list.GroupBy(v => v).OrderByDescending(g => g.Count()).ThenBy(g => list.IndexOf(g.Key)).First().Key;
        }

        // ---- Real-time arithmetic ----

        /// <summary>Overlap in minutes of two intervals (0 when one ends exactly when the other starts).</summary>
        public static int Overlap(Interval a, Interval b) => Math.Max(0, Math.Min(a.End, b.End) - Math.Max(a.Start, b.Start));

        /// <summary>Free time between the end of the first interval and the start of the second (negative when they overlap).</summary>
        public static int Gap(Interval first, Interval second) => second.Start - first.End;

        /// <summary>Lessons that follow each other in the same program (by lesson number, whatever the break between them).</summary>
        public static bool AreConsecutive(SlotTime a, SlotTime b) => Math.Abs(a.LessonNo - b.LessonNo) == 1;

        public static ProgramTotals Totals(IReadOnlyList<SlotTime> slots)
        {
            var ordered = slots.OrderBy(s => s.LessonNo).ToList();
            if (ordered.Count == 0) return new ProgramTotals(0, 0, 0, null, null);
            var lessons = ordered.Sum(s => s.Duration);
            var breaks = ordered.Zip(ordered.Skip(1), (a, b) => Math.Max(0, b.Start - a.End)).Sum();
            var start = ordered.Min(s => s.Start);
            var end = ordered.Max(s => s.End);
            return new ProgramTotals(lessons, breaks, end - start, start, end);
        }
    }
}
