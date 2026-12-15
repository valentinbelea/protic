using DocumentPortal.Models;
using DocumentPortal.Models.Institutions;
using DocumentPortal.Models.Structure;
using DocumentPortal.Services;
using DocumentPortal.Services.Structure;
using DocumentPortal.ViewModels.Structure;
using Microsoft.Data.SqlClient;
using Microsoft.EntityFrameworkCore;

namespace DocumentPortal.Tests
{
    /// <summary>Stage 2.3: education cycles, grade levels, tracks, profiles, specializations, study regimes.</summary>
    [Collection(DatabaseCollection.Name)]
    public class StructureTests
    {
        private readonly TestDatabase _db;
        public StructureTests(TestDatabase db) => _db = db;

        private sealed record School(int InstitutionId, User Admin, User Manager, User Secretariat, User Teacher, User Director);

        private async Task<School> SchoolAsync(ServiceProvider sp)
        {
            var platformAdmin = await _db.CreateUserAsync(TestData.Unique("padmin"), "Admin");
            var users = new Dictionary<string, User>();
            foreach (var role in new[]
                     {
                         InstitutionRoleCodes.InstitutionAdmin, InstitutionRoleCodes.TimetableManager,
                         InstitutionRoleCodes.Secretariat, InstitutionRoleCodes.Teacher, InstitutionRoleCodes.Director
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
                users[InstitutionRoleCodes.Secretariat], users[InstitutionRoleCodes.Teacher], users[InstitutionRoleCodes.Director]);
        }

        private static Task<UserScope> As(ServiceProvider sp, School school, User user) => UserScope.CreateAsync(sp, user, school.InstitutionId);

        private static EducationCycleInput Cycle(string code, int from, int to) =>
            new() { Code = code, Name = "Ciclu " + code, GradeFrom = from, GradeTo = to, Color = "#DCE8FB" };

        private static async Task<int> Ok(Task<ServiceResult<int>> call)
        {
            var result = await call;
            Assert.True(result.Succeeded, result.MessageKey);
            return result.Value;
        }

        private static async Task Ok<T>(Task<ServiceResult<T>> call)
        {
            var result = await call;
            Assert.True(result.Succeeded, result.MessageKey);
        }

        private static async Task Ok(Task<ServiceResult> call)
        {
            var result = await call;
            Assert.True(result.Succeeded, result.MessageKey);
        }

        private static async Task<List<GradeLevel>> LevelsAsync(UserScope scope, int cycleId) =>
            await scope.Db.GradeLevels.AsNoTracking().Where(l => l.EducationCycleId == cycleId).OrderBy(l => l.GradeNumber).ToListAsync();

        // ------------------------------------------------------------------ cycles and levels

        [Fact]
        public async Task Creating_a_cycle_generates_its_levels_with_default_names()
        {
            var sp = _db.BuildServices();
            var school = await SchoolAsync(sp);
            await using var scope = await As(sp, school, school.Manager);

            var primary = await Ok(scope.Cycles.CreateAsync(Cycle("pri", 0, 4)));
            var lower = await Ok(scope.Cycles.CreateAsync(Cycle("GIM", 5, 8)));

            var levels = await LevelsAsync(scope, primary);
            Assert.Equal(new byte[] { 0, 1, 2, 3, 4 }, levels.Select(l => l.GradeNumber));
            Assert.Equal("Clasa pregătitoare", levels[0].DisplayName);
            Assert.Equal("P", levels[0].ShortName);
            Assert.Equal("Clasa I", levels[1].DisplayName);
            Assert.Equal("Clasa a IV-a", levels[4].DisplayName);
            Assert.All(levels, l => Assert.Equal(school.InstitutionId, l.InstitutionId));

            var gim = await LevelsAsync(scope, lower);
            Assert.Equal("Clasa a V-a", gim[0].DisplayName);
            Assert.Equal("V", gim[0].ShortName);

            var list = (await scope.Cycles.ListAsync()).Value!;
            Assert.Equal(new[] { "PRI", "GIM" }, list.Select(c => c.Code));
            Assert.True(list[1].DisplayOrder > list[0].DisplayOrder);
        }

        [Fact]
        public async Task Cycle_codes_names_and_intervals_are_validated()
        {
            var sp = _db.BuildServices();
            var school = await SchoolAsync(sp);
            await using var scope = await As(sp, school, school.Admin);
            await Ok(scope.Cycles.CreateAsync(Cycle("LIC", 9, 12)));

            var reversed = await scope.Cycles.CreateAsync(Cycle("X", 8, 5));
            Assert.Equal("GradeTo", reversed.Field);
            var tooHigh = await scope.Cycles.CreateAsync(Cycle("Y", 9, 15));
            Assert.Equal("GradeTo", tooHigh.Field);
            var code = await scope.Cycles.CreateAsync(Cycle("lic", 9, 13));
            Assert.Equal("Code", code.Field);
            var name = await scope.Cycles.CreateAsync(new EducationCycleInput { Code = "LIC2", Name = "Ciclu LIC", GradeFrom = 9, GradeTo = 13, Color = "#FFFFFF" });
            Assert.Equal("Name", name.Field);

            // Overlapping intervals are allowed (e.g. day and extended high school).
            await Ok(scope.Cycles.CreateAsync(new EducationCycleInput { Code = "LICX", Name = "Liceal extins", GradeFrom = 9, GradeTo = 13, Color = "#FFFFFF" }));
        }

        [Fact]
        public async Task Changing_the_interval_adds_levels_keeps_ids_and_never_deletes()
        {
            var sp = _db.BuildServices();
            var school = await SchoolAsync(sp);
            await using var scope = await As(sp, school, school.Manager);
            var id = await Ok(scope.Cycles.CreateAsync(Cycle("GIM", 5, 8)));
            var before = await LevelsAsync(scope, id);

            // Renamed level keeps its name when the interval changes.
            var sixth = before.Single(l => l.GradeNumber == 6);
            await Ok(scope.Cycles.UpdateLevelAsync(sixth.Id, new GradeLevelInput { DisplayName = "Clasa a VI-a (renumită)", ShortName = "6", DisplayOrder = 70 }, null));

            var preview = (await scope.Cycles.PreviewRangeAsync(id, 6, 9)).Value!;
            Assert.Equal(new byte[] { 9 }, preview.Added);
            Assert.Equal(new byte[] { 5 }, preview.Outside.Select(o => o.GradeNumber));
            Assert.Empty(await scope.Db.GradeLevels.Where(l => l.EducationCycleId == id && l.GradeNumber == 9).ToListAsync());

            var input = Cycle("GIM", 6, 9);
            var saved = await scope.Cycles.UpdateAsync(id, input, null);
            Assert.True(saved.Succeeded, saved.MessageKey);

            var after = await LevelsAsync(scope, id);
            Assert.Equal(new byte[] { 5, 6, 7, 8, 9 }, after.Select(l => l.GradeNumber));
            foreach (var old in before) Assert.Contains(after, l => l.Id == old.Id && l.GradeNumber == old.GradeNumber);
            Assert.False(after.Single(l => l.GradeNumber == 5).IsActive);
            Assert.True(after.Single(l => l.GradeNumber == 9).IsActive);
            Assert.Equal("Clasa a VI-a (renumită)", after.Single(l => l.GradeNumber == 6).DisplayName);

            // The level outside cannot be activated; it can be deleted. Levels inside cannot be deleted.
            var fifth = after.Single(l => l.GradeNumber == 5);
            Assert.Equal(ServiceErrorKind.Conflict, (await scope.Cycles.SetLevelActiveAsync(fifth.Id, true)).ErrorKind);
            Assert.Equal(ServiceErrorKind.Conflict, (await scope.Cycles.DeleteLevelAsync(sixth.Id)).ErrorKind);

            // Back to 5–9: the level outside is reactivated (same id), nothing is duplicated.
            var back = (await scope.Cycles.PreviewRangeAsync(id, 5, 9)).Value!;
            Assert.Empty(back.Added);
            Assert.Equal(new[] { fifth.Id }, back.Reactivated.Select(r => r.Id));
            await Ok(scope.Cycles.UpdateAsync(id, Cycle("GIM", 5, 9), null));
            var again = await LevelsAsync(scope, id);
            Assert.Equal(5, again.Count);
            Assert.True(again.Single(l => l.Id == fifth.Id).IsActive);

            // Shrinking while keeping the levels outside active.
            var keep = Cycle("GIM", 5, 8);
            keep.DeactivateOutside = false;
            await Ok(scope.Cycles.UpdateAsync(id, keep, null));
            var ninth = (await LevelsAsync(scope, id)).Single(l => l.GradeNumber == 9);
            Assert.True(ninth.IsActive);
            await Ok(scope.Cycles.DeleteLevelAsync(ninth.Id));
            Assert.Equal(4, (await LevelsAsync(scope, id)).Count);
        }

        [Fact]
        public async Task Stale_row_version_is_refused()
        {
            var sp = _db.BuildServices();
            var school = await SchoolAsync(sp);
            await using var scope = await As(sp, school, school.Manager);
            var id = await Ok(scope.Cycles.CreateAsync(Cycle("PRI", 0, 4)));
            var cycle = (await scope.Cycles.GetAsync(id)).Value!;
            await Ok(scope.Cycles.UpdateAsync(id, Cycle("PRI", 0, 4), cycle.RowVersion));
            var stale = await scope.Cycles.UpdateAsync(id, Cycle("PRI", 1, 4), cycle.RowVersion);
            Assert.Equal(ServiceErrorKind.Conflict, stale.ErrorKind);
        }

        // ------------------------------------------------------------------ tracks, profiles, specializations

        [Fact]
        public async Task Track_profile_and_specialization_hierarchy_rules()
        {
            var sp = _db.BuildServices();
            var school = await SchoolAsync(sp);
            await using var scope = await As(sp, school, school.Admin);
            var lic = await Ok(scope.Cycles.CreateAsync(Cycle("LIC", 9, 12)));
            var licx = await Ok(scope.Cycles.CreateAsync(Cycle("LICX", 9, 13)));

            var teo = await Ok(scope.Tracks.CreateAsync(new EducationTrackInput { Code = "teo", Name = "Teoretică", CycleIds = new() { lic, licx, lic } }));
            var track = (await scope.Tracks.ListAsync()).Value!.Single();
            Assert.Equal(new[] { lic, licx }, track.CycleIds);

            await Ok(scope.Tracks.UpdateAsync(teo, new EducationTrackInput { Code = "TEO", Name = "Teoretică", CycleIds = new() { licx } }, null));
            Assert.Equal(new[] { licx }, (await scope.Tracks.ListAsync()).Value!.Single().CycleIds);

            var real = await Ok(scope.Profiles.CreateAsync(new ProfileInput { Code = "REAL", Name = "Real", EducationTrackId = teo }));
            var mi = await Ok(scope.Specializations.CreateAsync(new SpecializationInput { Code = "MI", Name = "Matematică-informatică", ShortName = "Mate-info", ProfileId = real }));

            // Specialization: the track is deduced from the profile.
            var spec = (await scope.Specializations.ListAsync()).Value!.Single();
            Assert.Equal(teo, spec.TrackId);
            Assert.Equal("Teoretică", spec.TrackName);
            Assert.Single((await scope.Specializations.ListAsync(trackId: teo)).Value!);
            Assert.Empty((await scope.Specializations.ListAsync(profileId: real + 1000)).Value!);

            // Codes unique in the institution, names unique under the parent.
            Assert.Equal("Code", (await scope.Specializations.CreateAsync(new SpecializationInput { Code = "mi", Name = "Alta", ProfileId = real })).Field);
            Assert.Equal("Name", (await scope.Specializations.CreateAsync(new SpecializationInput { Code = "MI2", Name = "Matematică-informatică", ProfileId = real })).Field);

            // Parents with children cannot be deleted.
            Assert.Equal(ServiceErrorKind.Conflict, (await scope.Tracks.DeleteAsync(teo)).ErrorKind);
            Assert.Equal(ServiceErrorKind.Conflict, (await scope.Profiles.DeleteAsync(real)).ErrorKind);

            // Deactivating the track deactivates its profiles and specializations.
            await Ok(scope.Tracks.DeactivateAsync(teo));
            Assert.False((await scope.Profiles.GetAsync(real)).Value!.IsActive);
            Assert.False((await scope.Specializations.GetAsync(mi)).Value!.IsActive);

            // Children cannot be activated while the parent is inactive; activation is not cascaded.
            Assert.Equal(ServiceErrorKind.Conflict, (await scope.Profiles.ActivateAsync(real)).ErrorKind);
            await Ok(scope.Tracks.ActivateAsync(teo));
            Assert.False((await scope.Profiles.GetAsync(real)).Value!.IsActive);
            Assert.Equal(ServiceErrorKind.Conflict, (await scope.Specializations.ActivateAsync(mi)).ErrorKind);
            await Ok(scope.Profiles.ActivateAsync(real));
            await Ok(scope.Specializations.ActivateAsync(mi));

            // An active profile cannot be moved under an inactive track.
            var voc = await Ok(scope.Tracks.CreateAsync(new EducationTrackInput { Code = "VOC", Name = "Vocațională" }));
            await Ok(scope.Tracks.DeactivateAsync(voc));
            var moved = await scope.Profiles.UpdateAsync(real, new ProfileInput { Code = "REAL", Name = "Real", EducationTrackId = voc }, null);
            Assert.Equal("EducationTrackId", moved.Field);

            // Deleting bottom-up works.
            await Ok(scope.Specializations.DeleteAsync(mi));
            await Ok(scope.Profiles.DeleteAsync(real));
            await Ok(scope.Tracks.DeleteAsync(teo));

            // Deleting a cycle removes its levels and the links to tracks.
            var gim = await Ok(scope.Tracks.CreateAsync(new EducationTrackInput { Code = "X", Name = "X", CycleIds = new() { lic } }));
            await Ok(scope.Cycles.DeleteAsync(lic));
            Assert.Empty(await scope.Db.GradeLevels.Where(l => l.EducationCycleId == lic).ToListAsync());
            Assert.Empty((await scope.Tracks.GetAsync(gim)).Value!.Cycles);
        }

        [Fact]
        public async Task Study_regimes_crud()
        {
            var sp = _db.BuildServices();
            var school = await SchoolAsync(sp);
            await using var scope = await As(sp, school, school.Manager);
            var id = await Ok(scope.Regimes.CreateAsync(new StudyRegimeInput { Code = "intensiv", Name = "Intensiv", Description = "  " }));
            var regime = (await scope.Regimes.GetAsync(id)).Value!;
            Assert.Equal("INTENSIV", regime.Code);
            Assert.Null(regime.Description);
            Assert.Equal("Code", (await scope.Regimes.CreateAsync(new StudyRegimeInput { Code = "INTENSIV", Name = "Alt" })).Field);
            await Ok(scope.Regimes.SetActiveAsync(id, false));
            Assert.False((await scope.Regimes.GetAsync(id)).Value!.IsActive);
            await Ok(scope.Regimes.DeleteAsync(id));
            Assert.Empty((await scope.Regimes.ListAsync()).Value!);
        }

        // ------------------------------------------------------------------ quick setup

        [Fact]
        public async Task Quick_setup_creates_the_usual_structure_and_is_idempotent()
        {
            var sp = _db.BuildServices();
            var school = await SchoolAsync(sp);
            await using var scope = await As(sp, school, school.Manager);
            // An existing regime with the same code is kept as it is.
            await Ok(scope.Regimes.CreateAsync(new StudyRegimeInput { Code = "BILINGV", Name = "Bilingv (engleză)" }));

            var all = new QuickSetupInput
            {
                Primary = true, LowerSecondary = true, HighSchool = true,
                TheoreticalTrack = true, TechnologicalTrack = true, VocationalTrack = true, StudyRegimes = true
            };
            var preview = (await scope.QuickSetup.PreviewAsync(all)).Value!;
            Assert.Equal(1, preview.Existing);
            Assert.Empty(await scope.Db.EducationCycles.ToListAsync());

            var applied = (await scope.QuickSetup.ApplyAsync(all)).Value!;
            Assert.Equal(preview.ToCreate, applied.ToCreate);

            var cycles = (await scope.Cycles.ListAsync()).Value!;
            Assert.Equal(new[] { "PRI", "GIM", "LIC" }, cycles.Select(c => c.Code));
            Assert.Equal(5, cycles[0].Levels.Count);
            Assert.Equal(4, cycles[2].Levels.Count);
            var tracks = (await scope.Tracks.ListAsync()).Value!;
            Assert.Equal(new[] { "TEO", "TEH", "VOC" }, tracks.Select(t => t.Code));
            Assert.All(tracks, t => Assert.Equal(new[] { cycles[2].Id }, t.CycleIds));
            Assert.Equal(10, (await scope.Profiles.ListAsync()).Value!.Count);
            var specs = (await scope.Specializations.ListAsync()).Value!;
            Assert.Equal(new[] { "MI", "SN", "FIL", "SS" }, specs.Select(s => s.Code));
            Assert.All(specs, s => Assert.Equal("Teoretică", s.TrackName));
            var regimes = (await scope.Regimes.ListAsync()).Value!;
            Assert.Equal(3, regimes.Count);
            Assert.Equal("Bilingv (engleză)", regimes.Single(r => r.Code == "BILINGV").Name);

            // Second run: nothing new.
            var again = (await scope.QuickSetup.ApplyAsync(all)).Value!;
            Assert.Equal(0, again.ToCreate);
            Assert.Equal(3, (await scope.Cycles.ListAsync()).Value!.Count);
            Assert.Equal(10, (await scope.Profiles.ListAsync()).Value!.Count);

            Assert.Equal(ServiceErrorKind.Validation, (await scope.QuickSetup.ApplyAsync(new QuickSetupInput())).ErrorKind);
        }

        // ------------------------------------------------------------------ rights and isolation

        [Fact]
        public async Task Only_admin_and_timetable_manager_change_the_structure()
        {
            var sp = _db.BuildServices();
            var school = await SchoolAsync(sp);
            int cycleId;
            await using (var admin = await As(sp, school, school.Admin))
                cycleId = await Ok(admin.Cycles.CreateAsync(Cycle("PRI", 0, 4)));

            foreach (var user in new[] { school.Secretariat, school.Teacher, school.Director })
            {
                await using var scope = await As(sp, school, user);
                Assert.True(scope.Cycles.Permissions.CanView);
                Assert.False(scope.Cycles.Permissions.CanManage);
                Assert.Single((await scope.Cycles.ListAsync()).Value!);
                Assert.Equal(ServiceErrorKind.Forbidden, (await scope.Cycles.CreateAsync(Cycle("GIM", 5, 8))).ErrorKind);
                Assert.Equal(ServiceErrorKind.Forbidden, (await scope.Cycles.SetActiveAsync(cycleId, false)).ErrorKind);
                Assert.Equal(ServiceErrorKind.Forbidden, (await scope.Tracks.CreateAsync(new EducationTrackInput { Code = "T", Name = "T" })).ErrorKind);
                Assert.Equal(ServiceErrorKind.Forbidden, (await scope.Regimes.CreateAsync(new StudyRegimeInput { Code = "R", Name = "R" })).ErrorKind);
                Assert.Equal(ServiceErrorKind.Forbidden, (await scope.QuickSetup.ApplyAsync(new QuickSetupInput { Primary = true })).ErrorKind);
            }
        }

        [Fact]
        public async Task Structure_is_isolated_per_institution()
        {
            var sp = _db.BuildServices();
            var a = await SchoolAsync(sp);
            var b = await SchoolAsync(sp);
            int cycleA, trackA, profileA;
            await using (var scope = await As(sp, a, a.Admin))
            {
                cycleA = await Ok(scope.Cycles.CreateAsync(Cycle("LIC", 9, 12)));
                trackA = await Ok(scope.Tracks.CreateAsync(new EducationTrackInput { Code = "TEO", Name = "Teoretică", CycleIds = new() { cycleA } }));
                profileA = await Ok(scope.Profiles.CreateAsync(new ProfileInput { Code = "REAL", Name = "Real", EducationTrackId = trackA }));
            }

            await using (var scope = await As(sp, b, b.Admin))
            {
                // Same codes are allowed in another institution.
                var cycleB = await Ok(scope.Cycles.CreateAsync(Cycle("LIC", 9, 12)));
                Assert.Single((await scope.Cycles.ListAsync()).Value!);
                Assert.Equal(ServiceErrorKind.NotFound, (await scope.Cycles.GetAsync(cycleA)).ErrorKind);
                Assert.Equal(ServiceErrorKind.NotFound, (await scope.Cycles.SetActiveAsync(cycleA, false)).ErrorKind);
                Assert.Equal(ServiceErrorKind.NotFound, (await scope.Tracks.DeleteAsync(trackA)).ErrorKind);

                // Links and parents of another institution are refused by the services...
                Assert.Equal("CycleIds", (await scope.Tracks.CreateAsync(new EducationTrackInput { Code = "TEO", Name = "Teoretică", CycleIds = new() { cycleA } })).Field);
                Assert.Equal("EducationTrackId", (await scope.Profiles.CreateAsync(new ProfileInput { Code = "REAL", Name = "Real", EducationTrackId = trackA })).Field);
                Assert.Equal("ProfileId", (await scope.Specializations.CreateAsync(new SpecializationInput { Code = "MI", Name = "MI", ProfileId = profileA })).Field);
                Assert.Single((await scope.Cycles.ListAsync()).Value!, c => c.Id == cycleB);
            }

            // ...and by the database (composite foreign keys on Id + InstitutionId).
            await using var db = _db.CreateContext();
            var trackB = await db.EducationTracks.IgnoreQueryFilters().Where(t => t.InstitutionId == b.InstitutionId).Select(t => t.Id).FirstOrDefaultAsync();
            await Assert.ThrowsAsync<SqlException>(() => db.Database.ExecuteSqlInterpolatedAsync(
                $"INSERT INTO [GradeLevels] ([InstitutionId],[EducationCycleId],[GradeNumber],[DisplayName],[ShortName],[DisplayOrder],[IsActive],[CreatedAt]) VALUES ({b.InstitutionId},{cycleA},13,N'X',N'X',0,1,SYSUTCDATETIME())"));
            await Assert.ThrowsAsync<SqlException>(() => db.Database.ExecuteSqlInterpolatedAsync(
                $"INSERT INTO [Profiles] ([InstitutionId],[EducationTrackId],[Code],[Name],[DisplayOrder],[IsActive],[CreatedAt]) VALUES ({b.InstitutionId},{trackA},N'Z',N'Z',0,1,SYSUTCDATETIME())"));
            var cycleOfB = await db.EducationCycles.IgnoreQueryFilters().Where(c => c.InstitutionId == b.InstitutionId).Select(c => c.Id).FirstAsync();
            await Assert.ThrowsAsync<SqlException>(() => db.Database.ExecuteSqlInterpolatedAsync(
                $"INSERT INTO [EducationTrackCycles] ([InstitutionId],[EducationTrackId],[EducationCycleId]) VALUES ({a.InstitutionId},{trackA},{cycleOfB})"));
            // CHECK constraints: interval, grade number.
            await Assert.ThrowsAsync<SqlException>(() => db.Database.ExecuteSqlInterpolatedAsync(
                $"UPDATE [EducationCycles] SET [GradeFrom] = 12, [GradeTo] = 9 WHERE [Id] = {cycleA}"));
            await Assert.ThrowsAsync<SqlException>(() => db.Database.ExecuteSqlInterpolatedAsync(
                $"UPDATE [GradeLevels] SET [GradeNumber] = 15 WHERE [EducationCycleId] = {cycleA} AND [GradeNumber] = 12"));
            Assert.True(trackB == 0);
        }
    }
}
