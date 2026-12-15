using System.Linq;
using DocumentPortal.Models.Infrastructure;
using DocumentPortal.Models.Institutions;
using DocumentPortal.Models.Subjects;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace DocumentPortal.Data.Configurations.Subjects
{
    public static class SubjectLimits
    {
        public const int Code = 20;
        public const int Name = 100;
        public const int Abbreviation = 10;
        public const int Description = 500;
        public const int MaxDisplayOrder = 9999;
        public const string ColorCheck = "LIKE '#[0-9A-Fa-f][0-9A-Fa-f][0-9A-Fa-f][0-9A-Fa-f][0-9A-Fa-f][0-9A-Fa-f]'";
    }

    public class SubjectConfiguration : IEntityTypeConfiguration<Subject>
    {
        public void Configure(EntityTypeBuilder<Subject> b)
        {
            b.ToTable("Subjects", t =>
            {
                t.HasCheckConstraint("CK_Subjects_Difficulty", "[DifficultyLevel] BETWEEN 1 AND 3");
                t.HasCheckConstraint("CK_Subjects_Color", "[Color] " + SubjectLimits.ColorCheck);
                t.HasCheckConstraint("CK_Subjects_DisplayOrder", $"[DisplayOrder] BETWEEN 0 AND {SubjectLimits.MaxDisplayOrder}");
            });
            b.HasKey(x => x.Id);
            // Target of the composite foreign keys that keep the children in the institution of the subject.
            b.HasAlternateKey(x => new { x.Id, x.InstitutionId });
            b.Property(x => x.Code).HasMaxLength(SubjectLimits.Code).IsRequired();
            b.Property(x => x.Name).HasMaxLength(SubjectLimits.Name).IsRequired();
            b.Property(x => x.Abbreviation).HasMaxLength(SubjectLimits.Abbreviation).IsRequired();
            b.Property(x => x.Description).HasMaxLength(SubjectLimits.Description);
            b.Property(x => x.DifficultyLevel).HasConversion<byte>();
            b.Property(x => x.Color).HasMaxLength(7).IsUnicode(false).IsFixedLength().IsRequired();
            b.Property(x => x.IsActive).HasDefaultValue(true);
            b.Property(x => x.CreatedAt).HasColumnType("datetime2(0)");
            b.Property(x => x.UpdatedAt).HasColumnType("datetime2(0)");
            b.Property(x => x.RowVersion).IsRowVersion();

            b.HasOne<Institution>().WithMany().HasForeignKey(x => x.InstitutionId).OnDelete(DeleteBehavior.Restrict);
            b.HasIndex(x => new { x.InstitutionId, x.Code }).IsUnique();
            b.HasIndex(x => new { x.InstitutionId, x.Name }).IsUnique();
        }
    }

    public class ActivityTypeConfiguration : IEntityTypeConfiguration<ActivityType>
    {
        public void Configure(EntityTypeBuilder<ActivityType> b)
        {
            b.ToTable("ActivityTypes", t =>
            {
                t.HasCheckConstraint("CK_ActivityTypes_Scope",
                    "([IsSystem] = 1 AND [InstitutionId] IS NULL) OR ([IsSystem] = 0 AND [InstitutionId] IS NOT NULL)");
                t.HasCheckConstraint("CK_ActivityTypes_DisplayOrder", $"[DisplayOrder] BETWEEN 0 AND {SubjectLimits.MaxDisplayOrder}");
            });
            b.HasKey(x => x.Id);
            b.Property(x => x.Code).HasMaxLength(SubjectLimits.Code).IsRequired();
            b.Property(x => x.Name).HasMaxLength(SubjectLimits.Name).IsRequired();
            b.Property(x => x.Abbreviation).HasMaxLength(SubjectLimits.Abbreviation).IsRequired();
            b.Property(x => x.Description).HasMaxLength(SubjectLimits.Description);
            b.Property(x => x.IsActive).HasDefaultValue(true);
            b.Property(x => x.CreatedAt).HasColumnType("datetime2(0)");
            b.Property(x => x.UpdatedAt).HasColumnType("datetime2(0)");
            b.Property(x => x.RowVersion).IsRowVersion();

            b.HasOne<Institution>().WithMany().HasForeignKey(x => x.InstitutionId).OnDelete(DeleteBehavior.Restrict);

            // Same uniqueness as the room types: system codes among system types, own codes inside the institution
            // (an own code equal to a system code is refused by ActivityTypeService).
            b.HasIndex(x => x.Code).IsUnique().HasFilter("[InstitutionId] IS NULL").HasDatabaseName("UX_ActivityTypes_SystemCode");
            b.HasIndex(x => new { x.InstitutionId, x.Code }).IsUnique().HasFilter("[InstitutionId] IS NOT NULL")
                .HasDatabaseName("UX_ActivityTypes_InstitutionId_Code");

            // Idempotent seed: fixed ids, inserted once by the migration.
            b.HasData(ActivityType.SystemTypes.Select(t => new
            {
                t.Id, InstitutionId = (int?)null, t.Code, t.Name, t.Abbreviation, Description = (string?)null,
                t.IsSystem, t.IsActive, t.DisplayOrder, t.CreatedAt, CreatedByUserId = (int?)null,
                UpdatedAt = (System.DateTime?)null, UpdatedByUserId = (int?)null
            }));
        }
    }

    public class SubjectActivityTypeConfiguration : IEntityTypeConfiguration<SubjectActivityType>
    {
        public void Configure(EntityTypeBuilder<SubjectActivityType> b)
        {
            b.ToTable("SubjectActivityTypes");
            b.HasKey(x => new { x.SubjectId, x.ActivityTypeId });
            b.Property(x => x.CreatedAt).HasColumnType("datetime2(0)");
            b.HasOne(x => x.Subject).WithMany(s => s.ActivityTypes)
                .HasForeignKey(x => new { x.SubjectId, x.InstitutionId })
                .HasPrincipalKey(s => new { s.Id, s.InstitutionId })
                .OnDelete(DeleteBehavior.Cascade);
            // System or own type of the same institution: checked by the services (system types have no institution).
            b.HasOne(x => x.ActivityType).WithMany()
                .HasForeignKey(x => x.ActivityTypeId).OnDelete(DeleteBehavior.Restrict);
            b.HasIndex(x => x.ActivityTypeId);
        }
    }

    public class SubjectRoomRequirementConfiguration : IEntityTypeConfiguration<SubjectRoomRequirement>
    {
        public void Configure(EntityTypeBuilder<SubjectRoomRequirement> b)
        {
            b.ToTable("SubjectRoomRequirements", t => t.HasCheckConstraint("CK_SubjectRoomRequirements_Level", "[Level] BETWEEN 1 AND 3"));
            b.HasKey(x => x.Id);
            b.Property(x => x.Level).HasConversion<byte>();
            b.Property(x => x.CreatedAt).HasColumnType("datetime2(0)");
            b.Property(x => x.UpdatedAt).HasColumnType("datetime2(0)");

            b.HasOne(x => x.Subject).WithMany(s => s.RoomRequirements)
                .HasForeignKey(x => new { x.SubjectId, x.InstitutionId })
                .HasPrincipalKey(s => new { s.Id, s.InstitutionId })
                .OnDelete(DeleteBehavior.Cascade);
            // A rule of an activity requires the activity to be associated with the subject. The key is not enforced
            // for general rules (ActivityTypeId null). No cascade (second path from Subjects): the services delete
            // the rules of an activity before removing it from the subject.
            b.HasOne<SubjectActivityType>().WithMany()
                .HasForeignKey(x => new { x.SubjectId, x.ActivityTypeId })
                .HasPrincipalKey(a => new { a.SubjectId, a.ActivityTypeId })
                .OnDelete(DeleteBehavior.NoAction);
            b.HasOne(x => x.RoomType).WithMany()
                .HasForeignKey(x => x.RoomTypeId).OnDelete(DeleteBehavior.Restrict);

            // One rule per room type in a rule set. Two filtered indexes, because the general set has ActivityTypeId null.
            b.HasIndex(x => new { x.SubjectId, x.RoomTypeId }).IsUnique().HasFilter("[ActivityTypeId] IS NULL")
                .HasDatabaseName("UX_SubjectRoomRequirements_General");
            b.HasIndex(x => new { x.SubjectId, x.ActivityTypeId, x.RoomTypeId }).IsUnique().HasFilter("[ActivityTypeId] IS NOT NULL")
                .HasDatabaseName("UX_SubjectRoomRequirements_Activity");
            b.HasIndex(x => x.RoomTypeId);
        }
    }
}
