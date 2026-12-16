using System;
using System.Numerics;
using DocumentPortal.Data.Configurations.Teachers;
using DocumentPortal.Models.Teachers;
using DocumentPortal.ViewModels.Teachers;

namespace DocumentPortal.Services.Teachers
{
    /// <summary>Validation of the yearly values of a teacher, shared by the dialog, the norms grid and the copy.</summary>
    public static class TeacherYearRules
    {
        public sealed record Problem(string Field, string MessageKey);

        public static int WorkingDayCount(byte workingDaysMask) => BitOperations.PopCount(workingDaysMask);

        private static bool HalfStep(decimal value) => value * 2 == Math.Floor(value * 2);

        /// <summary>First problem of the values, or null. The field names are those of <see cref="TeacherYearInput"/>.</summary>
        public static Problem? Validate(TeacherYearInput v, byte workingDaysMask)
        {
            if (v.EmploymentType != null && !Enum.IsDefined(typeof(EmploymentType), (byte)v.EmploymentType.Value))
                return new(nameof(v.EmploymentType), "Choose the employment type from the list.");
            if (v.TeachingNormHours != null)
            {
                if (v.TeachingNormHours < 0 || v.TeachingNormHours > TeacherLimits.MaxWeeklyHours)
                    return new(nameof(v.TeachingNormHours), "The norm must be between 0 and 80 hours.");
                if (!HalfStep(v.TeachingNormHours.Value))
                    return new(nameof(v.TeachingNormHours), "Hours are entered in steps of 0.5.");
            }
            if (v.MaxWeeklyHours != null)
            {
                if (v.MaxWeeklyHours <= 0 || v.MaxWeeklyHours > TeacherLimits.MaxWeeklyHours)
                    return new(nameof(v.MaxWeeklyHours), "The weekly maximum must be greater than 0 and at most 80 hours.");
                if (!HalfStep(v.MaxWeeklyHours.Value))
                    return new(nameof(v.MaxWeeklyHours), "Hours are entered in steps of 0.5.");
                if (v.TeachingNormHours != null && v.MaxWeeklyHours < v.TeachingNormHours)
                    return new(nameof(v.MaxWeeklyHours), "The weekly maximum cannot be lower than the norm.");
            }
            if (v.MinDailyHours is < 1 or > TeacherLimits.MaxDailyHours)
                return new(nameof(v.MinDailyHours), "The daily limits must be between 1 and 16 hours.");
            if (v.MaxDailyHours is < 1 or > TeacherLimits.MaxDailyHours)
                return new(nameof(v.MaxDailyHours), "The daily limits must be between 1 and 16 hours.");
            if (v.MinDailyHours != null && v.MaxDailyHours != null && v.MinDailyHours > v.MaxDailyHours)
                return new(nameof(v.MinDailyHours), "The daily minimum cannot exceed the daily maximum.");
            if (v.MaxGapsPerDay is < 0 or > TeacherLimits.MaxGapsPerDay)
                return new(nameof(v.MaxGapsPerDay), "The gaps per day must be between 0 and 10.");
            if (v.MaxGapsPerWeek is < 0 or > TeacherLimits.MaxGapsPerWeek)
                return new(nameof(v.MaxGapsPerWeek), "The gaps per week must be between 0 and 50.");
            if (v.MaxGapsPerDay != null && v.MaxGapsPerWeek != null && v.MaxGapsPerDay > v.MaxGapsPerWeek)
                return new(nameof(v.MaxGapsPerDay), "The gaps per day cannot exceed the gaps per week.");
            if (v.DesiredFreeDays != null && (v.DesiredFreeDays < 0 || v.DesiredFreeDays >= WorkingDayCount(workingDaysMask)))
                return new(nameof(v.DesiredFreeDays), "The free days must be fewer than the working days of the school year.");
            if (v.Notes?.Length > TeacherLimits.Notes)
                return new(nameof(v.Notes), "The notes are too long.");
            return null;
        }

        public static void Apply(TeacherYearInput v, TeacherYearSetting s)
        {
            s.EmploymentType = v.EmploymentType == null ? null : (EmploymentType)v.EmploymentType.Value;
            s.TeachingNormHours = v.TeachingNormHours;
            s.MaxWeeklyHours = v.MaxWeeklyHours;
            s.MinDailyHours = (byte?)v.MinDailyHours;
            s.MaxDailyHours = (byte?)v.MaxDailyHours;
            s.MaxGapsPerDay = (byte?)v.MaxGapsPerDay;
            s.MaxGapsPerWeek = (byte?)v.MaxGapsPerWeek;
            s.DesiredFreeDays = (byte?)v.DesiredFreeDays;
            s.IsActive = v.IsActive;
            s.Notes = v.Notes;
        }

        public static TeacherYearInput ToInput(TeacherYearSetting? s) => s == null ? new TeacherYearInput() : new TeacherYearInput
        {
            EmploymentType = s.EmploymentType == null ? null : (int)s.EmploymentType.Value,
            TeachingNormHours = s.TeachingNormHours,
            MaxWeeklyHours = s.MaxWeeklyHours,
            MinDailyHours = s.MinDailyHours,
            MaxDailyHours = s.MaxDailyHours,
            MaxGapsPerDay = s.MaxGapsPerDay,
            MaxGapsPerWeek = s.MaxGapsPerWeek,
            DesiredFreeDays = s.DesiredFreeDays,
            IsActive = s.IsActive,
            Notes = s.Notes
        };

        public static bool SameValues(TeacherYearSetting s, TeacherYearInput v)
        {
            var current = ToInput(s);
            return current.EmploymentType == v.EmploymentType && current.TeachingNormHours == v.TeachingNormHours
                && current.MaxWeeklyHours == v.MaxWeeklyHours && current.MinDailyHours == v.MinDailyHours
                && current.MaxDailyHours == v.MaxDailyHours && current.MaxGapsPerDay == v.MaxGapsPerDay
                && current.MaxGapsPerWeek == v.MaxGapsPerWeek && current.DesiredFreeDays == v.DesiredFreeDays
                && current.IsActive == v.IsActive && current.Notes == v.Notes;
        }
    }
}
