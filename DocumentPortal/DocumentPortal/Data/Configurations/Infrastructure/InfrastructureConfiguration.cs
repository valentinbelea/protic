using System.Linq;
using DocumentPortal.Models.Infrastructure;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace DocumentPortal.Data.Configurations.Infrastructure
{
    public static class InfrastructureLimits
    {
        public const int BuildingCode = 20;
        public const int BuildingName = 100;
        public const int Address = 250;
        public const int Notes = 500;
        public const int RoomTypeCode = 30;
        public const int RoomTypeName = 100;
        public const int RoomTypeDescription = 300;
        public const int RoomCode = 20;
        public const int RoomName = 100;
        public const short MaxCapacity = 2000;
        public const short MinFloor = -10;
        public const short MaxFloor = 200;
        public const byte MaxConcurrent = 50;
        public const short MaxTravelMinutes = 240;
    }

    public class BuildingConfiguration : IEntityTypeConfiguration<Building>
    {
        public void Configure(EntityTypeBuilder<Building> b)
        {
            b.ToTable("Buildings");
            b.HasKey(x => x.Id);
            // Target of the composite foreign keys (rooms and distances stay in the building's institution).
            b.HasAlternateKey(x => new { x.Id, x.InstitutionId });
            b.Property(x => x.Code).HasMaxLength(InfrastructureLimits.BuildingCode).IsRequired();
            b.Property(x => x.Name).HasMaxLength(InfrastructureLimits.BuildingName).IsRequired();
            b.Property(x => x.Address).HasMaxLength(InfrastructureLimits.Address);
            b.Property(x => x.Notes).HasMaxLength(InfrastructureLimits.Notes);
            b.Property(x => x.IsActive).HasDefaultValue(true);
            b.Property(x => x.CreatedAt).HasColumnType("datetime2(0)");
            b.Property(x => x.UpdatedAt).HasColumnType("datetime2(0)");
            b.Property(x => x.RowVersion).IsRowVersion();

            b.HasOne<Models.Institutions.Institution>().WithMany()
                .HasForeignKey(x => x.InstitutionId).OnDelete(DeleteBehavior.Restrict);

            b.HasIndex(x => new { x.InstitutionId, x.Code }).IsUnique();
            b.HasIndex(x => new { x.InstitutionId, x.Name }).IsUnique();
        }
    }

    public class BuildingDistanceConfiguration : IEntityTypeConfiguration<BuildingDistance>
    {
        public void Configure(EntityTypeBuilder<BuildingDistance> b)
        {
            b.ToTable("BuildingDistances", t =>
            {
                // One row per pair: (A, B) with A < B; the diagonal is never stored.
                t.HasCheckConstraint("CK_BuildingDistances_Order", "[BuildingAId] < [BuildingBId]");
                t.HasCheckConstraint("CK_BuildingDistances_Minutes", $"[TravelMinutes] BETWEEN 0 AND {InfrastructureLimits.MaxTravelMinutes}");
            });
            b.HasKey(x => new { x.BuildingAId, x.BuildingBId });
            b.Property(x => x.UpdatedAt).HasColumnType("datetime2(0)");

            b.HasOne(x => x.BuildingA).WithMany()
                .HasForeignKey(x => new { x.BuildingAId, x.InstitutionId })
                .HasPrincipalKey(x => new { x.Id, x.InstitutionId })
                .OnDelete(DeleteBehavior.Cascade);
            b.HasOne(x => x.BuildingB).WithMany()
                .HasForeignKey(x => new { x.BuildingBId, x.InstitutionId })
                .HasPrincipalKey(x => new { x.Id, x.InstitutionId })
                .OnDelete(DeleteBehavior.NoAction); // SQL Server: a single cascade path

            b.HasIndex(x => x.InstitutionId);
        }
    }

    public class RoomTypeConfiguration : IEntityTypeConfiguration<RoomType>
    {
        public void Configure(EntityTypeBuilder<RoomType> b)
        {
            b.ToTable("RoomTypes", t =>
            {
                t.HasCheckConstraint("CK_RoomTypes_Scope",
                    "([IsSystem] = 1 AND [InstitutionId] IS NULL) OR ([IsSystem] = 0 AND [InstitutionId] IS NOT NULL)");
                t.HasCheckConstraint("CK_RoomTypes_Color", "[Color] LIKE '#[0-9A-Fa-f][0-9A-Fa-f][0-9A-Fa-f][0-9A-Fa-f][0-9A-Fa-f][0-9A-Fa-f]'");
            });
            b.HasKey(x => x.Id);
            b.Property(x => x.Code).HasMaxLength(InfrastructureLimits.RoomTypeCode).IsRequired();
            b.Property(x => x.Name).HasMaxLength(InfrastructureLimits.RoomTypeName).IsRequired();
            b.Property(x => x.Description).HasMaxLength(InfrastructureLimits.RoomTypeDescription);
            b.Property(x => x.Color).HasMaxLength(7).IsUnicode(false).IsFixedLength().IsRequired();
            b.Property(x => x.IsActive).HasDefaultValue(true);
            b.Property(x => x.CreatedAt).HasColumnType("datetime2(0)");
            b.Property(x => x.UpdatedAt).HasColumnType("datetime2(0)");
            b.Property(x => x.RowVersion).IsRowVersion();

            b.HasOne<Models.Institutions.Institution>().WithMany()
                .HasForeignKey(x => x.InstitutionId).OnDelete(DeleteBehavior.Restrict);

            // System codes are unique among system types; own codes are unique inside the institution.
            // An own code equal to a system code is refused by RoomTypeService.
            b.HasIndex(x => x.Code).IsUnique().HasFilter("[InstitutionId] IS NULL")
                .HasDatabaseName("UX_RoomTypes_SystemCode");
            b.HasIndex(x => new { x.InstitutionId, x.Code }).IsUnique().HasFilter("[InstitutionId] IS NOT NULL")
                .HasDatabaseName("UX_RoomTypes_InstitutionId_Code");

            // Idempotent seed: fixed ids, inserted once by the migration.
            b.HasData(RoomType.SystemTypes.Select(t => new
            {
                t.Id, InstitutionId = (int?)null, t.Code, t.Name, Description = (string?)null, t.Color,
                t.IsSystem, t.IsActive, t.CreatedAt, CreatedByUserId = (int?)null,
                UpdatedAt = (System.DateTime?)null, UpdatedByUserId = (int?)null
            }));
        }
    }

    public class RoomConfiguration : IEntityTypeConfiguration<Room>
    {
        public void Configure(EntityTypeBuilder<Room> b)
        {
            b.ToTable("Rooms", t =>
            {
                t.HasCheckConstraint("CK_Rooms_Capacity", $"[Capacity] BETWEEN 1 AND {InfrastructureLimits.MaxCapacity}");
                t.HasCheckConstraint("CK_Rooms_EquippedSeats", "[EquippedSeats] IS NULL OR ([EquippedSeats] >= 0 AND [EquippedSeats] <= [Capacity])");
                t.HasCheckConstraint("CK_Rooms_Floor", $"[Floor] IS NULL OR [Floor] BETWEEN {InfrastructureLimits.MinFloor} AND {InfrastructureLimits.MaxFloor}");
                t.HasCheckConstraint("CK_Rooms_MaxConcurrent", $"[MaxConcurrentActivities] BETWEEN 1 AND {InfrastructureLimits.MaxConcurrent}");
            });
            b.HasKey(x => x.Id);
            // Target of the composite keys of the classes (default room of the same institution).
            b.HasAlternateKey(x => new { x.Id, x.InstitutionId });
            b.Property(x => x.Code).HasMaxLength(InfrastructureLimits.RoomCode).IsRequired();
            b.Property(x => x.Name).HasMaxLength(InfrastructureLimits.RoomName).IsRequired();
            b.Property(x => x.Notes).HasMaxLength(InfrastructureLimits.Notes);
            b.Property(x => x.MaxConcurrentActivities).HasDefaultValue((byte)1);
            b.Property(x => x.IsActive).HasDefaultValue(true);
            b.Property(x => x.CreatedAt).HasColumnType("datetime2(0)");
            b.Property(x => x.UpdatedAt).HasColumnType("datetime2(0)");
            b.Property(x => x.RowVersion).IsRowVersion();

            b.HasOne<Models.Institutions.Institution>().WithMany()
                .HasForeignKey(x => x.InstitutionId).OnDelete(DeleteBehavior.Restrict);
            // The type is a system type or one of the institution's own types (checked by RoomService).
            b.HasOne(x => x.RoomType).WithMany()
                .HasForeignKey(x => x.RoomTypeId).OnDelete(DeleteBehavior.Restrict);
            // Composite key: the building, when set, belongs to the room's institution.
            b.HasOne(x => x.Building).WithMany()
                .HasForeignKey(x => new { x.BuildingId, x.InstitutionId })
                .HasPrincipalKey(x => new { x.Id, x.InstitutionId })
                .IsRequired(false)
                .OnDelete(DeleteBehavior.Restrict);

            b.HasIndex(x => new { x.InstitutionId, x.Code }).IsUnique();
            b.HasIndex(x => x.RoomTypeId);
        }
    }
}
