using DocumentPortal.Data.Configurations.Subjects;
using DocumentPortal.Models.SchoolYears;
using DocumentPortal.Models.Shifts;
using DocumentPortal.Models.Structure;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace DocumentPortal.Data.Configurations.Shifts
{
    public static class ShiftLimits
    {
        public const int Code = 10;
        public const int Name = 50;
        public const int BreakName = 50;
        public const int Notes = 500;
        public const int MaxLessons = 14;
        public const int MaxLessonMinutes = 180;
        public const int MaxBreakMinutes = 180;
        public const int MaxDisplayOrder = 9999;
        /// <summary>Last minute of the day: a program may not pass midnight (23:59 is the latest end).</summary>
        public const int LastMinute = 23 * 60 + 59;
    }

    public class ShiftConfiguration : IEntityTypeConfiguration<Shift>
    {
        public void Configure(EntityTypeBuilder<Shift> b)
        {
            b.ToTable("Shifts", t =>
            {
                t.HasCheckConstraint("CK_Shifts_LessonDuration", $"[LessonDurationMinutes] BETWEEN 1 AND {ShiftLimits.MaxLessonMinutes}");
                t.HasCheckConstraint("CK_Shifts_BreakDuration", $"[BreakDurationMinutes] <= {ShiftLimits.MaxBreakMinutes}");
                t.HasCheckConstraint("CK_Shifts_MaxLessons", $"[MaxLessonsPerDay] BETWEEN 1 AND {ShiftLimits.MaxLessons}");
                t.HasCheckConstraint("CK_Shifts_Color", "[Color] " + SubjectLimits.ColorCheck);
                t.HasCheckConstraint("CK_Shifts_DisplayOrder", $"[DisplayOrder] BETWEEN 0 AND {ShiftLimits.MaxDisplayOrder}");
            });
            b.HasKey(x => x.Id);
            // Targets of the composite foreign keys (children stay in the shift's institution and year).
            b.HasAlternateKey(x => new { x.Id, x.InstitutionId });
            b.HasAlternateKey(x => new { x.Id, x.SchoolYearId, x.InstitutionId });
            b.Property(x => x.Code).HasMaxLength(ShiftLimits.Code).IsRequired();
            b.Property(x => x.Name).HasMaxLength(ShiftLimits.Name).IsRequired();
            b.Property(x => x.StartTime).HasColumnType("time(0)");
            b.Property(x => x.Color).HasMaxLength(7).IsUnicode(false).IsFixedLength().IsRequired();
            b.Property(x => x.IsActive).HasDefaultValue(true);
            b.Property(x => x.Notes).HasMaxLength(ShiftLimits.Notes);
            b.Property(x => x.CreatedAt).HasColumnType("datetime2(0)");
            b.Property(x => x.UpdatedAt).HasColumnType("datetime2(0)");
            b.Property(x => x.RowVersion).IsRowVersion();

            // A school year with shifts is not deleted (SchoolYearService refuses it).
            b.HasOne(x => x.SchoolYear).WithMany()
                .HasForeignKey(x => new { x.SchoolYearId, x.InstitutionId })
                .HasPrincipalKey(y => new { y.Id, y.InstitutionId })
                .OnDelete(DeleteBehavior.Restrict);

            b.HasIndex(x => new { x.SchoolYearId, x.Code }).IsUnique();
            b.HasIndex(x => new { x.SchoolYearId, x.Name }).IsUnique();
            b.HasIndex(x => new { x.SchoolYearId, x.InstitutionId });
        }
    }

    public class ShiftBreakConfiguration : IEntityTypeConfiguration<ShiftBreak>
    {
        public void Configure(EntityTypeBuilder<ShiftBreak> b)
        {
            b.ToTable("ShiftBreaks", t =>
            {
                t.HasCheckConstraint("CK_ShiftBreaks_AfterLessonNo", $"[AfterLessonNo] BETWEEN 1 AND {ShiftLimits.MaxLessons - 1}");
                t.HasCheckConstraint("CK_ShiftBreaks_Duration", $"[DurationMinutes] <= {ShiftLimits.MaxBreakMinutes}");
            });
            b.HasKey(x => x.Id);
            b.Property(x => x.Name).HasMaxLength(ShiftLimits.BreakName);
            b.HasOne(x => x.Shift).WithMany(s => s.Breaks)
                .HasForeignKey(x => new { x.ShiftId, x.InstitutionId })
                .HasPrincipalKey(s => new { s.Id, s.InstitutionId })
                .OnDelete(DeleteBehavior.Cascade);
            b.HasIndex(x => new { x.ShiftId, x.AfterLessonNo }).IsUnique();
        }
    }

    public class TimeSlotConfiguration : IEntityTypeConfiguration<TimeSlot>
    {
        public void Configure(EntityTypeBuilder<TimeSlot> b)
        {
            b.ToTable("TimeSlots", t =>
            {
                t.HasCheckConstraint("CK_TimeSlots_Times", "[EndTime] > [StartTime]");
                t.HasCheckConstraint("CK_TimeSlots_DayOfWeek", "[DayOfWeek] IS NULL OR [DayOfWeek] BETWEEN 1 AND 7");
                t.HasCheckConstraint("CK_TimeSlots_LessonNo", $"[LessonNo] BETWEEN 1 AND {ShiftLimits.MaxLessons}");
            });
            b.HasKey(x => x.Id);
            b.Property(x => x.StartTime).HasColumnType("time(0)");
            b.Property(x => x.EndTime).HasColumnType("time(0)");
            b.Property(x => x.IsActive).HasDefaultValue(true);
            b.Property(x => x.CreatedAt).HasColumnType("datetime2(0)");
            b.Property(x => x.UpdatedAt).HasColumnType("datetime2(0)");
            b.HasOne(x => x.Shift).WithMany(s => s.TimeSlots)
                .HasForeignKey(x => new { x.ShiftId, x.InstitutionId })
                .HasPrincipalKey(s => new { s.Id, s.InstitutionId })
                .OnDelete(DeleteBehavior.Cascade);
            // SQL Server treats NULLs as equal in a unique index, so one index (without the filter EF would add for a
            // nullable column) also makes the standard program (DayOfWeek NULL) unique per lesson.
            b.HasIndex(x => new { x.ShiftId, x.DayOfWeek, x.LessonNo }).IsUnique().HasFilter(null)
                .HasDatabaseName("UX_TimeSlots_Shift_Day_Lesson");
            b.HasIndex(x => new { x.ShiftId, x.InstitutionId });
        }
    }

    public class ShiftGradeLevelConfiguration : IEntityTypeConfiguration<ShiftGradeLevel>
    {
        public void Configure(EntityTypeBuilder<ShiftGradeLevel> b)
        {
            b.ToTable("ShiftGradeLevels");
            b.HasKey(x => new { x.ShiftId, x.GradeLevelId });
            b.Property(x => x.CreatedAt).HasColumnType("datetime2(0)");
            // The year is the shift's (composite key): one default shift per level and year.
            b.HasOne(x => x.Shift).WithMany(s => s.GradeLevels)
                .HasForeignKey(x => new { x.ShiftId, x.SchoolYearId, x.InstitutionId })
                .HasPrincipalKey(s => new { s.Id, s.SchoolYearId, s.InstitutionId })
                .OnDelete(DeleteBehavior.Restrict);
            // Level of the same institution; deleting a level drops its default shifts.
            b.HasOne(x => x.GradeLevel).WithMany()
                .HasForeignKey(x => new { x.GradeLevelId, x.InstitutionId })
                .HasPrincipalKey(l => new { l.Id, l.InstitutionId })
                .OnDelete(DeleteBehavior.Cascade);
            b.HasIndex(x => new { x.SchoolYearId, x.GradeLevelId }).IsUnique().HasDatabaseName("UX_ShiftGradeLevels_Year_Level");
            b.HasIndex(x => new { x.GradeLevelId, x.InstitutionId });
        }
    }
}
