using DocumentPortal.Models;
using DocumentPortal.Models.Infrastructure;
using DocumentPortal.Models.Institutions;
using DocumentPortal.Services;
using DocumentPortal.Services.Infrastructure;
using DocumentPortal.ViewModels.Infrastructure;
using Microsoft.Data.SqlClient;
using Microsoft.EntityFrameworkCore;

namespace DocumentPortal.Tests
{
    /// <summary>Stage 2.2: buildings, travel times, room types and rooms.</summary>
    [Collection(DatabaseCollection.Name)]
    public class InfrastructureTests
    {
        private readonly TestDatabase _db;
        public InfrastructureTests(TestDatabase db) => _db = db;

        private sealed record School(int InstitutionId, User Admin, User Manager, User Secretariat, User Teacher, User Viewer);

        private async Task<School> SchoolAsync(ServiceProvider sp)
        {
            var platformAdmin = await _db.CreateUserAsync(TestData.Unique("padmin"), "Admin");
            var users = new Dictionary<string, User>();
            foreach (var role in new[]
                     {
                         InstitutionRoleCodes.InstitutionAdmin, InstitutionRoleCodes.TimetableManager,
                         InstitutionRoleCodes.Secretariat, InstitutionRoleCodes.Teacher, InstitutionRoleCodes.Viewer
                     })
            {
                users[role] = await _db.CreateUserAsync(TestData.Unique(role.ToLowerInvariant()[..4]));
            }

            await using var scope = await UserScope.CreateAsync(sp, platformAdmin);
            var created = await scope.Institutions.CreateAsync(TestData.Institution());
            Assert.True(created.Succeeded, created.MessageKey);
            foreach (var (role, user) in users)
            {
                var added = await scope.Members.AddMemberAsync(created.Value, user.Username, new[] { role });
                Assert.True(added.Succeeded, added.MessageKey);
            }
            return new School(created.Value, users[InstitutionRoleCodes.InstitutionAdmin], users[InstitutionRoleCodes.TimetableManager],
                users[InstitutionRoleCodes.Secretariat], users[InstitutionRoleCodes.Teacher], users[InstitutionRoleCodes.Viewer]);
        }

        private static Task<UserScope> As(ServiceProvider sp, School school, User user) => UserScope.CreateAsync(sp, user, school.InstitutionId);

        private static int SystemType(string code) => RoomType.SystemTypes.Single(t => t.Code == code).Id;

        private static RoomInput Room(string code, int capacity = 30, int? buildingId = null, string type = "GENERAL") => new()
        {
            Code = code, Name = "Sala " + code, RoomTypeId = SystemType(type), Capacity = capacity,
            BuildingId = buildingId, Floor = 1, MaxConcurrentActivities = 1
        };

        private static async Task<int> CreateBuildingAsync(UserScope scope, string code)
        {
            var result = await scope.Buildings.CreateAsync(new BuildingInput { Code = code, Name = "Corp " + code });
            Assert.True(result.Succeeded, result.MessageKey);
            return result.Value;
        }

        private static async Task<int> CreateRoomAsync(UserScope scope, RoomInput input)
        {
            var result = await scope.Rooms.CreateAsync(input);
            Assert.True(result.Succeeded, result.MessageKey);
            return result.Value;
        }

        // ------------------------------------------------------------------ seed and room types

        [Fact]
        public async Task System_room_types_are_seeded_once_with_distinct_colors()
        {
            await using var db = _db.CreateContext();
            var types = await db.RoomTypes.IgnoreQueryFilters().Where(t => t.IsSystem).ToListAsync();
            var expected = new[] { "GENERAL", "INFO", "CHIM", "FIZ", "BIO", "SPORT", "TEREN", "MULTI", "ATELIER", "AMF" };
            Assert.All(expected, code => Assert.Single(types, t => t.Code == code));
            Assert.All(types, t => Assert.Null(t.InstitutionId));
            Assert.Equal(types.Count, types.Select(t => t.Color).Distinct().Count());
        }

        [Fact]
        public async Task Own_types_cannot_reuse_system_or_own_codes_and_system_types_are_read_only()
        {
            var sp = _db.BuildServices();
            var school = await SchoolAsync(sp);
            await using var scope = await As(sp, school, school.Admin);

            var clash = await scope.RoomTypes.CreateAsync(new RoomTypeInput { Code = "info", Name = "Informatica 2", Color = "#AABBCC" });
            Assert.False(clash.Succeeded);
            Assert.Equal("This code belongs to a system room type. Choose another code.", clash.MessageKey);

            var own = await scope.RoomTypes.CreateAsync(new RoomTypeInput { Code = "MUZ", Name = "Sală de muzică", Color = "#aabbcc" });
            Assert.True(own.Succeeded, own.MessageKey);
            var type = (await scope.RoomTypes.GetAsync(own.Value)).Value!;
            Assert.Equal("#AABBCC", type.Color);
            Assert.False(type.IsSystem);

            var duplicate = await scope.RoomTypes.CreateAsync(new RoomTypeInput { Code = "MUZ", Name = "Alta", Color = "#AABBCC" });
            Assert.False(duplicate.Succeeded);

            var editSystem = await scope.RoomTypes.UpdateAsync(SystemType("INFO"), new RoomTypeInput { Code = "INFO", Name = "X", Color = "#AABBCC" }, null);
            Assert.False(editSystem.Succeeded);
            Assert.Equal(ServiceErrorKind.Forbidden, editSystem.ErrorKind);
            Assert.False((await scope.RoomTypes.DeleteAsync(SystemType("INFO"))).Succeeded);
            Assert.False((await scope.RoomTypes.CreateSystemAsync(new RoomTypeInput { Code = "NEWSYS", Name = "X", Color = "#AABBCC" })).Succeeded);

            // Even bypassing the service, the DbContext refuses to write a system type for an institution user.
            var system = await scope.Db.RoomTypes.FirstAsync(t => t.Id == SystemType("INFO"));
            system.Name = "Hacked";
            await Assert.ThrowsAnyAsync<Exception>(() => scope.Db.SaveChangesAsync());
        }

        [Fact]
        public async Task Platform_admin_manages_system_types()
        {
            var sp = _db.BuildServices();
            var admin = await _db.CreateUserAsync(TestData.Unique("padmin"), "Admin");
            await using var scope = await UserScope.CreateAsync(sp, admin);
            var code = "S" + TestData.Unique("")[..6].ToUpperInvariant();
            var created = await scope.RoomTypes.CreateSystemAsync(new RoomTypeInput { Code = code, Name = "Sală test", Color = "#ABCDEF" });
            Assert.True(created.Succeeded, created.MessageKey);
            Assert.True((await scope.RoomTypes.UpdateSystemAsync(created.Value, new RoomTypeInput { Code = code, Name = "Sală test 2", Color = "#ABCDEF" }, null)).Succeeded);
            Assert.True((await scope.RoomTypes.SetSystemActiveAsync(created.Value, false)).Succeeded);
            var list = (await scope.RoomTypes.ListSystemAsync()).Value!;
            Assert.Contains(list, t => t.Id == created.Value && !t.IsActive && t.Name == "Sală test 2");

            // The same code twice is refused (filtered unique index on system codes).
            Assert.False((await scope.RoomTypes.CreateSystemAsync(new RoomTypeInput { Code = code, Name = "Dublură", Color = "#ABCDEF" })).Succeeded);
        }

        // ------------------------------------------------------------------ isolation

        [Fact]
        public async Task Institutions_do_not_see_or_change_each_others_infrastructure()
        {
            var sp = _db.BuildServices();
            var a = await SchoolAsync(sp);
            var b = await SchoolAsync(sp);

            int buildingA, roomA, typeA;
            await using (var scope = await As(sp, a, a.Admin))
            {
                buildingA = await CreateBuildingAsync(scope, "A");
                roomA = await CreateRoomAsync(scope, Room("101", buildingId: buildingA));
                typeA = (await scope.RoomTypes.CreateAsync(new RoomTypeInput { Code = "OWN", Name = "Propriu A", Color = "#AABBCC" })).Value;
            }

            await using (var scope = await As(sp, b, b.Admin))
            {
                Assert.Empty((await scope.Buildings.ListAsync()).Value!);
                Assert.Empty((await scope.Rooms.ListAsync(new RoomFilter())).Value!.Items);
                Assert.DoesNotContain((await scope.RoomTypes.ListAsync()).Value!, t => t.Id == typeA);
                Assert.Equal(ServiceErrorKind.NotFound, (await scope.Rooms.GetAsync(roomA)).ErrorKind);
                Assert.False((await scope.Rooms.SetActiveAsync(roomA, false)).Succeeded);
                Assert.False((await scope.Rooms.DeleteAsync(roomA)).Succeeded);
                Assert.False((await scope.Buildings.DeleteAsync(buildingA)).Succeeded);

                // The same code is allowed in another institution.
                await CreateRoomAsync(scope, Room("101"));
                await CreateBuildingAsync(scope, "A");
                Assert.True((await scope.RoomTypes.CreateAsync(new RoomTypeInput { Code = "OWN", Name = "Propriu B", Color = "#AABBCC" })).Succeeded);

                // References to the other institution's building or own type are refused.
                var withForeignBuilding = await scope.Rooms.CreateAsync(Room("102", buildingId: buildingA));
                Assert.False(withForeignBuilding.Succeeded);
                Assert.Equal("BuildingId", withForeignBuilding.Field);
                var withForeignType = Room("103");
                withForeignType.RoomTypeId = typeA;
                Assert.Equal("RoomTypeId", (await scope.Rooms.CreateAsync(withForeignType)).Field);

                // Travel times with a building of another institution.
                var own = (await scope.Buildings.ListAsync()).Value!.Single().Id;
                var save = await scope.Buildings.SaveTravelTimesAsync(new Dictionary<(int, int), short?> { [InfrastructureKeys.Pair(own, buildingA)] = 5 });
                Assert.False(save.Succeeded);
            }

            // The database refuses a room pointing to a building of another institution (composite foreign key).
            await using var db = _db.CreateContext();
            var roomB = await db.Rooms.IgnoreQueryFilters().FirstAsync(r => r.InstitutionId == b.InstitutionId && r.Code == "101");
            var ex = await Assert.ThrowsAnyAsync<Exception>(() =>
                db.Database.ExecuteSqlInterpolatedAsync($"UPDATE [Rooms] SET [BuildingId] = {buildingA} WHERE [Id] = {roomB.Id}"));
            Assert.Contains("FOREIGN KEY", ex.Message);
        }

        // ------------------------------------------------------------------ permissions

        [Fact]
        public async Task Roles_decide_who_manages_what()
        {
            var sp = _db.BuildServices();
            var school = await SchoolAsync(sp);

            await using (var scope = await As(sp, school, school.Secretariat))
            {
                Assert.True(scope.Rooms.Permissions.CanManageRooms);
                Assert.False(scope.Rooms.Permissions.CanManageRoomTypes);
                var building = await CreateBuildingAsync(scope, "S");
                await CreateRoomAsync(scope, Room("S1", buildingId: building));
                var type = await scope.RoomTypes.CreateAsync(new RoomTypeInput { Code = "SEC", Name = "X", Color = "#AABBCC" });
                Assert.Equal(ServiceErrorKind.Forbidden, type.ErrorKind);
            }

            await using (var scope = await As(sp, school, school.Manager))
            {
                Assert.True(scope.Rooms.Permissions.CanManageRoomTypes);
                Assert.True((await scope.RoomTypes.CreateAsync(new RoomTypeInput { Code = "MGR", Name = "X", Color = "#AABBCC" })).Succeeded);
            }

            foreach (var user in new[] { school.Teacher, school.Viewer })
            {
                await using var scope = await As(sp, school, user);
                Assert.True(scope.Rooms.Permissions.CanView);
                Assert.False(scope.Rooms.Permissions.CanManageRooms);
                Assert.Single((await scope.Rooms.ListAsync(new RoomFilter())).Value!.Items);
                Assert.True((await scope.Buildings.GetTravelTimesAsync()).Succeeded);
                Assert.Equal(ServiceErrorKind.Forbidden, (await scope.Rooms.CreateAsync(Room("T1"))).ErrorKind);
                Assert.Equal(ServiceErrorKind.Forbidden, (await scope.Buildings.CreateAsync(new BuildingInput { Code = "T", Name = "T" })).ErrorKind);
                Assert.Equal(ServiceErrorKind.Forbidden,
                    (await scope.Buildings.SaveTravelTimesAsync(new Dictionary<(int, int), short?>())).ErrorKind);
            }

            // A user without a role in the institution sees nothing.
            var outsider = await _db.CreateUserAsync(TestData.Unique("out"));
            await using (var scope = await UserScope.CreateAsync(sp, outsider, school.InstitutionId))
            {
                Assert.False(scope.Rooms.Permissions.CanView);
                Assert.Equal(ServiceErrorKind.Forbidden, (await scope.Rooms.ListAsync(new RoomFilter())).ErrorKind);
            }
        }

        // ------------------------------------------------------------------ capacities

        [Fact]
        public async Task Room_capacities_are_validated_in_the_service_and_the_database()
        {
            var sp = _db.BuildServices();
            var school = await SchoolAsync(sp);
            await using var scope = await As(sp, school, school.Manager);

            async Task<string?> Field(Action<RoomInput> change)
            {
                var input = Room(TestData.Unique("R")[..9]);
                change(input);
                var result = await scope.Rooms.CreateAsync(input);
                Assert.False(result.Succeeded);
                return result.Field;
            }

            Assert.Equal("Capacity", await Field(r => r.Capacity = 0));
            Assert.Equal("EquippedSeats", await Field(r => { r.Capacity = 20; r.EquippedSeats = 21; }));
            Assert.Equal("EquippedSeats", await Field(r => r.EquippedSeats = -1));
            Assert.Equal("MaxConcurrentActivities", await Field(r => r.MaxConcurrentActivities = 0));
            Assert.Equal("Floor", await Field(r => r.Floor = -11));

            var ok = Room("LAB1", capacity: 28);
            ok.EquippedSeats = 28;
            ok.Floor = -1;
            ok.MaxConcurrentActivities = 2;
            var id = await CreateRoomAsync(scope, ok);
            Assert.False((await scope.Rooms.CreateAsync(Room("lab1"))).Succeeded); // unique code (case-insensitive input)

            // CHECK constraints guard the same rules in the database.
            await using var db = _db.CreateContext();
            await Assert.ThrowsAsync<SqlException>(() => db.Database.ExecuteSqlInterpolatedAsync($"UPDATE [Rooms] SET [EquippedSeats] = 29 WHERE [Id] = {id}"));
            await Assert.ThrowsAsync<SqlException>(() => db.Database.ExecuteSqlInterpolatedAsync($"UPDATE [Rooms] SET [Capacity] = 0 WHERE [Id] = {id}"));
            await Assert.ThrowsAsync<SqlException>(() => db.Database.ExecuteSqlInterpolatedAsync($"UPDATE [Rooms] SET [MaxConcurrentActivities] = 0 WHERE [Id] = {id}"));
        }

        [Fact]
        public async Task Summary_and_filters_reflect_active_rooms()
        {
            var sp = _db.BuildServices();
            var school = await SchoolAsync(sp);
            await using var scope = await As(sp, school, school.Manager);
            var building = await CreateBuildingAsync(scope, "B");
            var lab = Room("L1", capacity: 24, buildingId: building, type: "INFO");
            lab.EquippedSeats = 20;
            await CreateRoomAsync(scope, lab);
            await CreateRoomAsync(scope, Room("C1", capacity: 30, buildingId: building));
            var inactive = await CreateRoomAsync(scope, Room("C2", capacity: 32));
            Assert.True((await scope.Rooms.SetActiveAsync(inactive, false)).Succeeded);

            var all = (await scope.Rooms.ListAsync(new RoomFilter())).Value!;
            Assert.Equal(3, all.Items.Count);
            Assert.Equal(2, all.Summary.ActiveRooms);
            Assert.Equal(54, all.Summary.TotalSeats);
            Assert.Equal(20, all.Summary.EquippedSeats);
            Assert.Equal(2, all.Summary.ByType.Count);

            Assert.Single((await scope.Rooms.ListAsync(new RoomFilter { BuildingId = 0 })).Value!.Items);
            Assert.Equal(2, (await scope.Rooms.ListAsync(new RoomFilter { BuildingId = building })).Value!.Items.Count);
            Assert.Single((await scope.Rooms.ListAsync(new RoomFilter { RoomTypeId = SystemType("INFO") })).Value!.Items);
            Assert.Single((await scope.Rooms.ListAsync(new RoomFilter { Status = "inactive" })).Value!.Items);
            Assert.Equal(2, (await scope.Rooms.ListAsync(new RoomFilter { MinCapacity = 30 })).Value!.Items.Count);
            Assert.Single((await scope.Rooms.ListAsync(new RoomFilter { Search = "L1" })).Value!.Items);

            var buildings = (await scope.Buildings.ListAsync()).Value!;
            Assert.Equal(2, buildings.Single().ActiveRooms);
            Assert.Equal(54, buildings.Single().ActiveCapacity);
        }

        // ------------------------------------------------------------------ bulk generation

        [Fact]
        public async Task Generation_previews_skips_existing_codes_and_creates_only_selected_codes_in_range()
        {
            var sp = _db.BuildServices();
            var school = await SchoolAsync(sp);
            await using var scope = await As(sp, school, school.Manager);
            await CreateRoomAsync(scope, Room("A103"));

            var input = new RoomGenerationInput
            {
                CodePrefix = "a", From = 101, To = 105, Digits = 3, NamePrefix = "Sala",
                RoomTypeId = SystemType("GENERAL"), Capacity = 30, Floor = 1, MaxConcurrentActivities = 1
            };
            var preview = (await scope.Rooms.PreviewAsync(input)).Value!;
            Assert.Equal(new[] { "A101", "A102", "A103", "A104", "A105" }, preview.Select(p => p.Code));
            Assert.Equal("Sala 101", preview[0].Name);
            Assert.True(preview.Single(p => p.Code == "A103").Exists);

            // A105 deselected, A103 exists (posted anyway), Z999 is outside the range (ignored).
            input.Selected = new List<string> { "A101", "A102", "A103", "a104", "Z999" };
            var result = await scope.Rooms.GenerateAsync(input);
            Assert.True(result.Succeeded, result.MessageKey);
            Assert.Equal(3, result.Value!.Created);
            Assert.Equal(1, result.Value.Skipped);

            var codes = (await scope.Rooms.ListAsync(new RoomFilter())).Value!.Items.Select(r => r.Code).OrderBy(c => c).ToList();
            Assert.Equal(new[] { "A101", "A102", "A103", "A104" }, codes);

            // Padding, limits.
            var padded = new RoomGenerationInput { From = 1, To = 2, Digits = 2, NamePrefix = "Lab", RoomTypeId = SystemType("INFO"), Capacity = 20, MaxConcurrentActivities = 1 };
            Assert.Equal(new[] { "01", "02" }, (await scope.Rooms.PreviewAsync(padded)).Value!.Select(p => p.Code));
            padded.To = 500;
            Assert.False((await scope.Rooms.PreviewAsync(padded)).Succeeded);
            padded.To = 0;
            Assert.Equal("To", (await scope.Rooms.PreviewAsync(padded)).Field);
            padded.To = 2;
            padded.EquippedSeats = 21;
            Assert.Equal("EquippedSeats", (await scope.Rooms.PreviewAsync(padded)).Field);
            padded.EquippedSeats = null;
            padded.Selected = new List<string>();
            Assert.False((await scope.Rooms.GenerateAsync(padded)).Succeeded);
        }

        [Fact]
        public async Task Generation_is_transactional()
        {
            var sp = _db.BuildServices();
            var school = await SchoolAsync(sp);
            await using var scope = await As(sp, school, school.Manager);
            // A building deactivated after the dialog was opened: nothing is created.
            var building = await CreateBuildingAsync(scope, "X");
            Assert.True((await scope.Buildings.DeactivateAsync(building, DependentRoomsAction.None, null)).Succeeded);
            var input = new RoomGenerationInput
            {
                CodePrefix = "G", From = 1, To = 3, Digits = 1, NamePrefix = "Sala", RoomTypeId = SystemType("GENERAL"),
                BuildingId = building, Capacity = 30, MaxConcurrentActivities = 1, Selected = new List<string> { "G1", "G2", "G3" }
            };
            Assert.False((await scope.Rooms.GenerateAsync(input)).Succeeded);
            Assert.Empty((await scope.Rooms.ListAsync(new RoomFilter())).Value!.Items);
        }

        // ------------------------------------------------------------------ travel times

        [Fact]
        public async Task Travel_times_are_symmetric_with_one_row_per_pair()
        {
            var sp = _db.BuildServices();
            var school = await SchoolAsync(sp);
            await using var scope = await As(sp, school, school.Manager);
            var x = await CreateBuildingAsync(scope, "X");
            var y = await CreateBuildingAsync(scope, "Y");
            var z = await CreateBuildingAsync(scope, "Z");

            // Saved as (Y, X): stored once, read both ways.
            var save = await scope.Buildings.SaveTravelTimesAsync(new Dictionary<(int, int), short?>
            {
                [InfrastructureKeys.Pair(y, x)] = 7,
                [InfrastructureKeys.Pair(x, z)] = 0,
                [InfrastructureKeys.Pair(y, z)] = null
            });
            Assert.True(save.Succeeded, save.MessageKey);
            var matrix = (await scope.Buildings.GetTravelTimesAsync()).Value!;
            Assert.Equal((short)7, matrix.Get(x, y));
            Assert.Equal((short)7, matrix.Get(y, x));
            Assert.Equal((short)0, matrix.Get(z, x)); // zero is a real value
            Assert.Null(matrix.Get(y, z));             // empty = unknown, no row

            await using (var db = _db.CreateContext())
            {
                var rows = await db.BuildingDistances.IgnoreQueryFilters().Where(d => d.InstitutionId == school.InstitutionId).ToListAsync();
                Assert.Equal(2, rows.Count);
                Assert.All(rows, r => Assert.True(r.BuildingAId < r.BuildingBId));

                // The database refuses the reverse row and out-of-range minutes.
                var (lo, hi) = InfrastructureKeys.Pair(x, y);
                await Assert.ThrowsAsync<SqlException>(() => db.Database.ExecuteSqlInterpolatedAsync(
                    $"INSERT INTO [BuildingDistances] ([BuildingAId],[BuildingBId],[InstitutionId],[TravelMinutes],[UpdatedAt]) VALUES ({hi},{lo},{school.InstitutionId},5,SYSUTCDATETIME())"));
                await Assert.ThrowsAsync<SqlException>(() => db.Database.ExecuteSqlInterpolatedAsync(
                    $"UPDATE [BuildingDistances] SET [TravelMinutes] = 241 WHERE [BuildingAId] = {lo} AND [BuildingBId] = {hi}"));
            }

            // Updating, clearing, validation.
            Assert.True((await scope.Buildings.SaveTravelTimesAsync(new Dictionary<(int, int), short?> { [InfrastructureKeys.Pair(x, y)] = 9 })).Succeeded);
            Assert.Equal((short)9, (await scope.Buildings.GetTravelTimesAsync()).Value!.Get(y, x));
            Assert.True((await scope.Buildings.SaveTravelTimesAsync(new Dictionary<(int, int), short?> { [InfrastructureKeys.Pair(x, y)] = null })).Succeeded);
            Assert.Null((await scope.Buildings.GetTravelTimesAsync()).Value!.Get(x, y));
            Assert.False((await scope.Buildings.SaveTravelTimesAsync(new Dictionary<(int, int), short?> { [(x, x)] = 1 })).Succeeded);
            Assert.False((await scope.Buildings.SaveTravelTimesAsync(new Dictionary<(int, int), short?> { [InfrastructureKeys.Pair(x, y)] = 241 })).Succeeded);

            // Deleting a building (without rooms) deletes its travel times.
            Assert.True((await scope.Buildings.DeleteAsync(z)).Succeeded);
            await using (var db = _db.CreateContext())
            {
                Assert.False(await db.BuildingDistances.IgnoreQueryFilters().AnyAsync(d => d.BuildingAId == z || d.BuildingBId == z));
            }
        }

        // ------------------------------------------------------------------ deactivation rules

        [Fact]
        public async Task Buildings_and_own_types_with_active_rooms_need_an_explicit_resolution()
        {
            var sp = _db.BuildServices();
            var school = await SchoolAsync(sp);
            await using var scope = await As(sp, school, school.Admin);
            var main = await CreateBuildingAsync(scope, "M");
            var annex = await CreateBuildingAsync(scope, "N");
            var room1 = await CreateRoomAsync(scope, Room("M1", buildingId: main));
            var room2 = await CreateRoomAsync(scope, Room("M2", buildingId: main));

            var refused = await scope.Buildings.DeactivateAsync(main, DependentRoomsAction.None, null);
            Assert.False(refused.Succeeded);
            Assert.False((await scope.Buildings.DeleteAsync(main)).Succeeded);

            Assert.True((await scope.Buildings.DeactivateAsync(main, DependentRoomsAction.MoveRooms, annex)).Succeeded);
            Assert.Equal(annex, (await scope.Rooms.GetAsync(room1)).Value!.BuildingId);

            Assert.True((await scope.Buildings.DeactivateAsync(annex, DependentRoomsAction.DeactivateRooms, null)).Succeeded);
            var room = (await scope.Rooms.GetAsync(room2)).Value!;
            Assert.False(room.IsActive);
            Assert.Equal(annex, room.BuildingId); // history kept: the room stays in its building
            // A room of an inactive building cannot be reactivated before the building.
            Assert.False((await scope.Rooms.SetActiveAsync(room2, true)).Succeeded);
            Assert.True((await scope.Buildings.ActivateAsync(annex)).Succeeded);
            Assert.True((await scope.Rooms.SetActiveAsync(room2, true)).Succeeded);

            // Own type: deactivation with rooms needs a resolution; system types cannot be deactivated here.
            var own = (await scope.RoomTypes.CreateAsync(new RoomTypeInput { Code = "OWN1", Name = "Propriu", Color = "#AABBCC" })).Value;
            var r3 = Room("M3");
            r3.RoomTypeId = own;
            var room3 = await CreateRoomAsync(scope, r3);
            Assert.False((await scope.RoomTypes.DeactivateAsync(own, DependentRoomsAction.None, null)).Succeeded);
            Assert.False((await scope.RoomTypes.DeleteAsync(own)).Succeeded);
            Assert.True((await scope.RoomTypes.DeactivateAsync(own, DependentRoomsAction.MoveRooms, SystemType("MULTI"))).Succeeded);
            Assert.Equal(SystemType("MULTI"), (await scope.Rooms.GetAsync(room3)).Value!.RoomTypeId);
            Assert.False((await scope.RoomTypes.DeactivateAsync(SystemType("GENERAL"), DependentRoomsAction.None, null)).Succeeded);
            Assert.True((await scope.RoomTypes.DeleteAsync(own)).Succeeded);
        }
    }
}
