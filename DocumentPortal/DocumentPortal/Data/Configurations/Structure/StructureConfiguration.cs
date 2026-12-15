using DocumentPortal.Models.Institutions;
using DocumentPortal.Models.Structure;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace DocumentPortal.Data.Configurations.Structure
{
    public static class StructureLimits
    {
        public const int Code = 20;
        public const int Name = 100;
        public const int Description = 500;
        public const int GradeDisplayName = 50;
        public const int GradeShortName = 10;
        public const int SpecializationShortName = 20;
        public const int MaxDisplayOrder = 9999;
    }

    /// <summary>Columns shared by every nomenclature (audit, order, state, concurrency).</summary>
    internal static class StructureMapping
    {
        public static void Common<T>(EntityTypeBuilder<T> b) where T : StructureEntity
        {
            b.HasKey(x => x.Id);
            // Target of composite foreign keys: children always stay in the institution of their parent.
            b.HasAlternateKey(x => new { x.Id, x.InstitutionId });
            b.Property(x => x.IsActive).HasDefaultValue(true);
            b.Property(x => x.CreatedAt).HasColumnType("datetime2(0)");
            b.Property(x => x.UpdatedAt).HasColumnType("datetime2(0)");
            b.Property(x => x.RowVersion).IsRowVersion();
        }

        public static string OrderCheck() =>
            $"[DisplayOrder] BETWEEN 0 AND {StructureLimits.MaxDisplayOrder}";
    }

    public class EducationCycleConfiguration : IEntityTypeConfiguration<EducationCycle>
    {
        public void Configure(EntityTypeBuilder<EducationCycle> b)
        {
            b.ToTable("EducationCycles", t =>
            {
                t.HasCheckConstraint("CK_EducationCycles_Grades",
                    $"[GradeFrom] >= {GradeNames.MinGrade} AND [GradeTo] <= {GradeNames.MaxGrade} AND [GradeFrom] <= [GradeTo]");
                t.HasCheckConstraint("CK_EducationCycles_Color", "[Color] LIKE '#[0-9A-Fa-f][0-9A-Fa-f][0-9A-Fa-f][0-9A-Fa-f][0-9A-Fa-f][0-9A-Fa-f]'");
                t.HasCheckConstraint("CK_EducationCycles_DisplayOrder", StructureMapping.OrderCheck());
            });
            StructureMapping.Common(b);
            b.Property(x => x.Code).HasMaxLength(StructureLimits.Code).IsRequired();
            b.Property(x => x.Name).HasMaxLength(StructureLimits.Name).IsRequired();
            b.Property(x => x.Color).HasMaxLength(7).IsUnicode(false).IsFixedLength().IsRequired();

            b.HasOne<Institution>().WithMany().HasForeignKey(x => x.InstitutionId).OnDelete(DeleteBehavior.Restrict);
            b.HasIndex(x => new { x.InstitutionId, x.Code }).IsUnique();
            b.HasIndex(x => new { x.InstitutionId, x.Name }).IsUnique();
        }
    }

    public class GradeLevelConfiguration : IEntityTypeConfiguration<GradeLevel>
    {
        public void Configure(EntityTypeBuilder<GradeLevel> b)
        {
            b.ToTable("GradeLevels", t =>
            {
                t.HasCheckConstraint("CK_GradeLevels_GradeNumber", $"[GradeNumber] BETWEEN {GradeNames.MinGrade} AND {GradeNames.MaxGrade}");
                t.HasCheckConstraint("CK_GradeLevels_DisplayOrder", StructureMapping.OrderCheck());
            });
            StructureMapping.Common(b);
            b.Property(x => x.DisplayName).HasMaxLength(StructureLimits.GradeDisplayName).IsRequired();
            b.Property(x => x.ShortName).HasMaxLength(StructureLimits.GradeShortName).IsRequired();

            b.HasOne(x => x.EducationCycle).WithMany(c => c.GradeLevels)
                .HasForeignKey(x => new { x.EducationCycleId, x.InstitutionId })
                .HasPrincipalKey(c => new { c.Id, c.InstitutionId })
                .OnDelete(DeleteBehavior.Cascade);
            b.HasIndex(x => new { x.EducationCycleId, x.GradeNumber }).IsUnique();
        }
    }

    public class EducationTrackConfiguration : IEntityTypeConfiguration<EducationTrack>
    {
        public void Configure(EntityTypeBuilder<EducationTrack> b)
        {
            b.ToTable("EducationTracks", t => t.HasCheckConstraint("CK_EducationTracks_DisplayOrder", StructureMapping.OrderCheck()));
            StructureMapping.Common(b);
            b.Property(x => x.Code).HasMaxLength(StructureLimits.Code).IsRequired();
            b.Property(x => x.Name).HasMaxLength(StructureLimits.Name).IsRequired();
            b.Property(x => x.Description).HasMaxLength(StructureLimits.Description);

            b.HasOne<Institution>().WithMany().HasForeignKey(x => x.InstitutionId).OnDelete(DeleteBehavior.Restrict);
            b.HasIndex(x => new { x.InstitutionId, x.Code }).IsUnique();
            b.HasIndex(x => new { x.InstitutionId, x.Name }).IsUnique();
        }
    }

    public class EducationTrackCycleConfiguration : IEntityTypeConfiguration<EducationTrackCycle>
    {
        public void Configure(EntityTypeBuilder<EducationTrackCycle> b)
        {
            b.ToTable("EducationTrackCycles");
            b.HasKey(x => new { x.EducationTrackId, x.EducationCycleId });
            // Both ends in the same institution; the link disappears with either end.
            b.HasOne(x => x.EducationTrack).WithMany(t => t.Cycles)
                .HasForeignKey(x => new { x.EducationTrackId, x.InstitutionId })
                .HasPrincipalKey(t => new { t.Id, t.InstitutionId })
                .OnDelete(DeleteBehavior.Cascade);
            b.HasOne(x => x.EducationCycle).WithMany()
                .HasForeignKey(x => new { x.EducationCycleId, x.InstitutionId })
                .HasPrincipalKey(c => new { c.Id, c.InstitutionId })
                .OnDelete(DeleteBehavior.Cascade);
        }
    }

    public class ProfileConfiguration : IEntityTypeConfiguration<Profile>
    {
        public void Configure(EntityTypeBuilder<Profile> b)
        {
            b.ToTable("Profiles", t => t.HasCheckConstraint("CK_Profiles_DisplayOrder", StructureMapping.OrderCheck()));
            StructureMapping.Common(b);
            b.Property(x => x.Code).HasMaxLength(StructureLimits.Code).IsRequired();
            b.Property(x => x.Name).HasMaxLength(StructureLimits.Name).IsRequired();
            b.Property(x => x.Description).HasMaxLength(StructureLimits.Description);

            b.HasOne(x => x.EducationTrack).WithMany()
                .HasForeignKey(x => new { x.EducationTrackId, x.InstitutionId })
                .HasPrincipalKey(t => new { t.Id, t.InstitutionId })
                .OnDelete(DeleteBehavior.Restrict);
            b.HasIndex(x => new { x.InstitutionId, x.Code }).IsUnique();
            b.HasIndex(x => new { x.EducationTrackId, x.Name }).IsUnique();
        }
    }

    public class SpecializationConfiguration : IEntityTypeConfiguration<Specialization>
    {
        public void Configure(EntityTypeBuilder<Specialization> b)
        {
            b.ToTable("Specializations", t => t.HasCheckConstraint("CK_Specializations_DisplayOrder", StructureMapping.OrderCheck()));
            StructureMapping.Common(b);
            b.Property(x => x.Code).HasMaxLength(StructureLimits.Code).IsRequired();
            b.Property(x => x.Name).HasMaxLength(StructureLimits.Name).IsRequired();
            b.Property(x => x.ShortName).HasMaxLength(StructureLimits.SpecializationShortName);
            b.Property(x => x.Description).HasMaxLength(StructureLimits.Description);

            b.HasOne(x => x.Profile).WithMany()
                .HasForeignKey(x => new { x.ProfileId, x.InstitutionId })
                .HasPrincipalKey(p => new { p.Id, p.InstitutionId })
                .OnDelete(DeleteBehavior.Restrict);
            b.HasIndex(x => new { x.InstitutionId, x.Code }).IsUnique();
            b.HasIndex(x => new { x.ProfileId, x.Name }).IsUnique();
        }
    }

    public class StudyRegimeConfiguration : IEntityTypeConfiguration<StudyRegime>
    {
        public void Configure(EntityTypeBuilder<StudyRegime> b)
        {
            b.ToTable("StudyRegimes", t => t.HasCheckConstraint("CK_StudyRegimes_DisplayOrder", StructureMapping.OrderCheck()));
            StructureMapping.Common(b);
            b.Property(x => x.Code).HasMaxLength(StructureLimits.Code).IsRequired();
            b.Property(x => x.Name).HasMaxLength(StructureLimits.Name).IsRequired();
            b.Property(x => x.Description).HasMaxLength(StructureLimits.Description);

            b.HasOne<Institution>().WithMany().HasForeignKey(x => x.InstitutionId).OnDelete(DeleteBehavior.Restrict);
            b.HasIndex(x => new { x.InstitutionId, x.Code }).IsUnique();
            b.HasIndex(x => new { x.InstitutionId, x.Name }).IsUnique();
        }
    }
}
