using DocumentPortal.Models;
using DocumentPortal.Models.Institutions;
using DocumentPortal.Models.Subjects;
using DocumentPortal.Services;
using DocumentPortal.Services.Subjects;
using DocumentPortal.ViewModels.Infrastructure;
using DocumentPortal.ViewModels.Subjects;
using Microsoft.EntityFrameworkCore;

namespace DocumentPortal.Tests
{
    /// <summary>Stage 2.4: subjects, activity types and room compatibility.</summary>
    [Collection(DatabaseCollection.Name)]
    public class SubjectsTests
    {
        private readonly TestDatabase _db;
        public SubjectsTests(TestDatabase db) => _db = db;

        private const int Theory = 1, Lab = 2, Practice = 3;
        private const int General = 1, Info = 2, Chim = 3, Fiz = 4, Sport = 6;

        private sealed record School(int InstitutionId, User PlatformAdmin, User Admin, User Manager, User Secretariat, User Teacher);

        private async Task<School> SchoolAsync(ServiceProvider sp)
        {
            var platformAdmin = await _db.CreateUserAsync(TestData.Unique("padmin"), "Admin");
            var users = new Dictionary<string, User>();
            foreach (var role in new[]
                     {
                         InstitutionRoleCodes.InstitutionAdmin, InstitutionRoleCodes.TimetableManager,
                         InstitutionRoleCodes.Secretariat, InstitutionRoleCodes.Teacher
                     })
                users[role] = await _db.CreateUserAsync(TestData.Unique(role.ToLowerInvariant()[..4]));

            await using var scope = await UserScope.CreateAsync(sp, platformAdmin);
            var created = await scope.Institutions.CreateAsync(TestData.Institution());
            Assert.True(created.Succeeded, created.MessageKey);
            foreach (var (role, user) in users)
            {
                var added = await scope.Members.AddMemberAsync(created.Value, user.Username, new[] { role });
                Assert.True(added.Succeeded, added.MessageKey);
            }
            return new School(created.Value, platformAdmin, users[InstitutionRoleCodes.InstitutionAdmin],
                users[InstitutionRoleCodes.TimetableManager], users[InstitutionRoleCodes.Secretariat], users[InstitutionRoleCodes.Teacher]);
        }

        private static Task<UserScope> As(ServiceProvider sp, School school, User user) => UserScope.CreateAsync(sp, user, school.InstitutionId);

        private static SubjectInput Subject(string code, params int[] activities) => new()
        {
            Code = code, Name = "Disciplina " + code, Abbreviation = code[..Math.Min(code.Length, 6)], DifficultyLevel = 2,
            Color = "#DCE8FB", ActivityTypeIds = activities.ToList()
        };

        private static CompatibilityRowInput Row(int subjectId, int? activityTypeId, params (int RoomType, RoomRequirementLevel Level, bool Equipped)[] rules) =>
            new()
            {
                SubjectId = subjectId, ActivityTypeId = activityTypeId,
                RoomTypeIds = new List<int> { General, Info, Chim, Fiz, Sport },
                Rules = rules.Select(r => new CompatibilityRuleInput { RoomTypeId = r.RoomType, Level = (byte)r.Level, RequiresEquippedSeat = r.Equipped }).ToList()
            };

        private static async Task SaveRows(UserScope scope, params CompatibilityRowInput[] rows)
        {
            var result = await scope.Compatibility.SaveAsync(new CompatibilitySaveInput { Rows = rows.ToList() });
            Assert.True(result.Succeeded, result.Result.MessageKey + " " + string.Join("; ", result.RowErrors.Select(e => e.Key + ": " + e.Value)));
        }

        private static async Task<int> Ok(Task<ServiceResult<int>> call)
        {
            var result = await call;
            Assert.True(result.Succeeded, result.MessageKey);
            return result.Value;
        }

        private static async Task Ok(Task<ServiceResult> call)
        {
            var result = await call;
            Assert.True(result.Succeeded, result.MessageKey);
        }

        private static Task<int> Room(UserScope scope, string code, int type, int capacity, int? equipped = null) =>
            Ok(scope.Rooms.CreateAsync(new RoomInput { Code = code, Name = "Sala " + code, RoomTypeId = type, Capacity = capacity, EquippedSeats = equipped }));

        // ------------------------------------------------------------------ evaluator

        private static RoomCandidate Candidate(int type, short capacity, short? equipped = null, bool active = true) => new(1, type, capacity, equipped, active);

        [Fact]
        public void Mandatory_types_exclude_every_other_type_and_preferred_rank_before_allowed()
        {
            var mandatory = new EffectiveRoomRules(RuleSource.General, new[]
            {
                new RoomRule(Info, RoomRequirementLevel.Mandatory, false), new RoomRule(Fiz, RoomRequirementLevel.Mandatory, false)
            });
            Assert.Equal(RoomEligibility.Preferred, RoomCompatibility.Evaluate(mandatory, Candidate(Info, 30), 25).Eligibility);
            Assert.Equal(RoomEligibility.Preferred, RoomCompatibility.Evaluate(mandatory, Candidate(Fiz, 30), 25).Eligibility);
            var general = RoomCompatibility.Evaluate(mandatory, Candidate(General, 30), 25);
            Assert.Equal(RoomEligibility.NotEligible, general.Eligibility);
            Assert.Equal(RoomIneligibility.IncompatibleType, general.Reasons);

            var mixed = new EffectiveRoomRules(RuleSource.General, new[]
            {
                new RoomRule(General, RoomRequirementLevel.Preferred, false), new RoomRule(Info, RoomRequirementLevel.Allowed, false)
            });
            Assert.Equal(RoomEligibility.Preferred, RoomCompatibility.Evaluate(mixed, Candidate(General, 30), 25).Eligibility);
            Assert.Equal(RoomEligibility.Eligible, RoomCompatibility.Evaluate(mixed, Candidate(Info, 30), 25).Eligibility);
            Assert.Equal(RoomIneligibility.IncompatibleType, RoomCompatibility.Evaluate(mixed, Candidate(Sport, 30), 25).Reasons);

            // Without rules: only a general classroom.
            var none = new EffectiveRoomRules(RuleSource.Default, Array.Empty<RoomRule>());
            Assert.Equal(RoomEligibility.Eligible, RoomCompatibility.Evaluate(none, Candidate(General, 30), 25).Eligibility);
            Assert.Equal(RoomEligibility.NotEligible, RoomCompatibility.Evaluate(none, Candidate(Info, 30), 25).Eligibility);

            Assert.NotNull(RoomCompatibility.ValidateSet(new[]
            {
                new RoomRule(Info, RoomRequirementLevel.Mandatory, false), new RoomRule(General, RoomRequirementLevel.Preferred, false)
            }));
            Assert.NotNull(RoomCompatibility.ValidateSet(new[]
            {
                new RoomRule(Info, RoomRequirementLevel.Allowed, false), new RoomRule(Info, RoomRequirementLevel.Preferred, false)
            }));
        }

        [Fact]
        public void Equipped_seats_replace_the_physical_capacity_and_unknown_equipped_seats_exclude_the_room()
        {
            var equipped = new EffectiveRoomRules(RuleSource.Specific, new[] { new RoomRule(Info, RoomRequirementLevel.Mandatory, true) });
            var enough = RoomCompatibility.Evaluate(equipped, Candidate(Info, 30, 26), 25);
            Assert.Equal(RoomEligibility.Preferred, enough.Eligibility);
            Assert.True(enough.UsesEquippedSeats);
            Assert.Equal(26, enough.EffectiveCapacity);

            Assert.Equal(RoomIneligibility.InsufficientEquippedSeats, RoomCompatibility.Evaluate(equipped, Candidate(Info, 30, 20), 25).Reasons);
            Assert.Equal(RoomIneligibility.InsufficientEquippedSeats, RoomCompatibility.Evaluate(equipped, Candidate(Info, 30), 25).Reasons);

            var physical = new EffectiveRoomRules(RuleSource.Specific, new[] { new RoomRule(Info, RoomRequirementLevel.Mandatory, false) });
            Assert.Equal(RoomEligibility.Preferred, RoomCompatibility.Evaluate(physical, Candidate(Info, 30), 25).Eligibility);
            Assert.Equal(RoomIneligibility.InsufficientCapacity, RoomCompatibility.Evaluate(physical, Candidate(Info, 20, 30), 25).Reasons);
            Assert.Equal(RoomIneligibility.Inactive | RoomIneligibility.InsufficientCapacity,
                RoomCompatibility.Evaluate(physical, Candidate(Info, 20, null, false), 25).Reasons);
        }

        // ------------------------------------------------------------------ subjects

        [Fact]
        public async Task Subjects_need_unique_codes_and_names_and_an_active_activity_type()
        {
            var sp = _db.BuildServices();
            var school = await SchoolAsync(sp);
            await using var scope = await As(sp, school, school.Secretariat);

            var id = await Ok(scope.Subjects.CreateAsync(Subject("MATE", Theory)));
            Assert.Equal("Code", (await scope.Subjects.CreateAsync(Subject("mate", Theory))).Field);
            var sameName = Subject("MATE2", Theory);
            sameName.Name = "Disciplina MATE";
            Assert.Equal("Name", (await scope.Subjects.CreateAsync(sameName)).Field);
            Assert.Equal("ActivityTypeIds", (await scope.Subjects.CreateAsync(Subject("FARA"))).Field);

            // An inactive subject may lose all its activities; it cannot be activated again without one.
            await Ok(scope.Subjects.DeactivateAsync(id));
            await Ok(scope.Subjects.UpdateAsync(id, Subject("MATE"), null));
            Assert.Equal(ServiceErrorKind.Conflict, (await scope.Subjects.ActivateAsync(id)).ErrorKind);
            await Ok(scope.Subjects.UpdateAsync(id, Subject("MATE", Theory), null));
            await Ok(scope.Subjects.ActivateAsync(id));
            Assert.Equal(ServiceErrorKind.Validation, (await scope.Subjects.UpdateAsync(id, Subject("MATE"), null)).ErrorKind);
        }

        [Fact]
        public async Task Specific_rules_replace_the_general_rules_and_removing_them_restores_inheritance()
        {
            var sp = _db.BuildServices();
            var school = await SchoolAsync(sp);
            await using var scope = await As(sp, school, school.Manager);
            var id = await Ok(scope.Subjects.CreateAsync(Subject("INFO", Theory, Lab)));

            Assert.Equal(RuleSource.Default, (await scope.RoomCheck.GetRulesAsync(id, Lab))!.Source);
            await SaveRows(scope, Row(id, null, (General, RoomRequirementLevel.Preferred, false), (Info, RoomRequirementLevel.Allowed, false)));
            var inherited = (await scope.RoomCheck.GetRulesAsync(id, Lab))!;
            Assert.Equal(RuleSource.General, inherited.Source);
            Assert.Equal(2, inherited.Rules.Count);

            await SaveRows(scope, Row(id, Lab, (Info, RoomRequirementLevel.Mandatory, true)));
            var specific = (await scope.RoomCheck.GetRulesAsync(id, Lab))!;
            Assert.Equal(RuleSource.Specific, specific.Source);
            Assert.Equal(Info, Assert.Single(specific.Rules).RoomTypeId);
            Assert.Equal(RuleSource.General, (await scope.RoomCheck.GetRulesAsync(id, Theory))!.Source);

            var matrix = (await scope.Compatibility.GetMatrixAsync()).Value!;
            var rows = matrix.Subjects.Single(s => s.Id == id).Rows;
            Assert.False(rows.Single(r => r.ActivityTypeId == Lab).Inherited);
            Assert.True(rows.Single(r => r.ActivityTypeId == Theory).Inherited);

            await SaveRows(scope, new CompatibilityRowInput { SubjectId = id, ActivityTypeId = Lab, Inherit = true });
            Assert.Equal(RuleSource.General, (await scope.RoomCheck.GetRulesAsync(id, Lab))!.Source);

            // Ambiguous sets are refused, all or nothing.
            var refused = await scope.Compatibility.SaveAsync(new CompatibilitySaveInput
            {
                Rows =
                {
                    Row(id, Lab, (Info, RoomRequirementLevel.Mandatory, true)),
                    Row(id, null, (Info, RoomRequirementLevel.Mandatory, false), (General, RoomRequirementLevel.Preferred, false))
                }
            });
            Assert.False(refused.Succeeded);
            Assert.Equal(new[] { $"{id}-g" }, refused.RowErrors.Keys);
            Assert.Equal(RuleSource.General, (await scope.RoomCheck.GetRulesAsync(id, Lab))!.Source);

            // Removing an activity removes its specific rules.
            await SaveRows(scope, Row(id, Lab, (Info, RoomRequirementLevel.Mandatory, true)));
            await Ok(scope.Subjects.UpdateAsync(id, Subject("INFO", Theory), null));
            Assert.False(await scope.Db.SubjectRoomRequirements.AnyAsync(r => r.SubjectId == id && r.ActivityTypeId == Lab));
            Assert.Equal(2, await scope.Db.SubjectRoomRequirements.CountAsync(r => r.SubjectId == id));
            // An activity not associated with the subject cannot get rules.
            Assert.False((await scope.Compatibility.SaveAsync(new CompatibilitySaveInput { Rows = { Row(id, Lab, (Info, RoomRequirementLevel.Allowed, false)) } })).Succeeded);
        }

        [Fact]
        public async Task Room_check_groups_rooms_with_reasons()
        {
            var sp = _db.BuildServices();
            var school = await SchoolAsync(sp);
            await using var scope = await As(sp, school, school.Admin);
            var id = await Ok(scope.Subjects.CreateAsync(Subject("INFO", Theory, Lab)));
            await SaveRows(scope,
                Row(id, null, (General, RoomRequirementLevel.Preferred, false), (Info, RoomRequirementLevel.Allowed, false)),
                Row(id, Lab, (Info, RoomRequirementLevel.Mandatory, true)));
            var classroom = await Room(scope, "S1", General, 30);
            var lab = await Room(scope, "L1", Info, 30, 28);
            var smallLab = await Room(scope, "L2", Info, 30, 20);
            var unknownLab = await Room(scope, "L3", Info, 30);
            var gym = await Room(scope, "G1", Sport, 60);

            var labCheck = (await scope.RoomCheck.CheckAsync(new RoomCheckInput { SubjectId = id, ActivityTypeId = Lab, StudentCount = 25 })).Value!;
            Assert.Equal(new[] { lab }, labCheck.Preferred.Select(r => r.RoomId));
            Assert.Empty(labCheck.Eligible);
            Assert.Equal(RoomIneligibility.InsufficientEquippedSeats, labCheck.NotEligible.Single(r => r.RoomId == smallLab).Evaluation.Reasons);
            Assert.Equal(RoomIneligibility.InsufficientEquippedSeats, labCheck.NotEligible.Single(r => r.RoomId == unknownLab).Evaluation.Reasons);
            Assert.Equal(RoomIneligibility.IncompatibleType, labCheck.NotEligible.Single(r => r.RoomId == classroom).Evaluation.Reasons);

            var theory = (await scope.RoomCheck.CheckAsync(new RoomCheckInput { SubjectId = id, ActivityTypeId = Theory, StudentCount = 25 })).Value!;
            Assert.Equal(new[] { classroom }, theory.Preferred.Select(r => r.RoomId));
            Assert.Equal(new[] { smallLab, lab, unknownLab }.OrderBy(x => x), theory.Eligible.Select(r => r.RoomId).OrderBy(x => x));
            Assert.Equal(new[] { gym }, theory.NotEligible.Select(r => r.RoomId));

            Assert.False((await scope.RoomCheck.CheckAsync(new RoomCheckInput { SubjectId = id, ActivityTypeId = Practice, StudentCount = 25 })).Succeeded);
        }

        [Fact]
        public async Task Duplicate_copies_activities_and_rules_and_delete_removes_everything()
        {
            var sp = _db.BuildServices();
            var school = await SchoolAsync(sp);
            await using var scope = await As(sp, school, school.Manager);
            var id = await Ok(scope.Subjects.CreateAsync(Subject("FIZ", Theory, Lab)));
            await SaveRows(scope, Row(id, null, (General, RoomRequirementLevel.Preferred, false)), Row(id, Lab, (Fiz, RoomRequirementLevel.Mandatory, false)));

            var copy = await Ok(scope.Subjects.CreateAsync(Subject("FIZ2", Theory, Lab), id));
            Assert.Equal(2, await scope.Db.SubjectRoomRequirements.CountAsync(r => r.SubjectId == copy));
            Assert.Equal(RuleSource.Specific, (await scope.RoomCheck.GetRulesAsync(copy, Lab))!.Source);
            var withoutLab = await Ok(scope.Subjects.CreateAsync(Subject("FIZ3", Theory), id));
            Assert.Equal(1, await scope.Db.SubjectRoomRequirements.CountAsync(r => r.SubjectId == withoutLab));

            await Ok(scope.Subjects.DeleteAsync(id));
            Assert.False(await scope.Db.SubjectActivityTypes.AnyAsync(a => a.SubjectId == id));
            Assert.False(await scope.Db.SubjectRoomRequirements.AnyAsync(r => r.SubjectId == id));
        }

        // ------------------------------------------------------------------ activity types

        [Fact]
        public async Task Own_activity_types_are_isolated_and_cannot_leave_a_subject_without_an_active_type()
        {
            var sp = _db.BuildServices();
            var school = await SchoolAsync(sp);
            var other = await SchoolAsync(sp);
            int own, subject;
            await using (var scope = await As(sp, school, school.Secretariat))
            {
                Assert.Equal("Code", (await scope.ActivityTypes.CreateAsync(new ActivityTypeInput { Code = "LAB", Name = "X", Abbreviation = "X" })).Field);
                own = await Ok(scope.ActivityTypes.CreateAsync(new ActivityTypeInput { Code = "OPT", Name = "Opțional", Abbreviation = "Opt" }));
                subject = await Ok(scope.Subjects.CreateAsync(Subject("ROB", own)));
                Assert.Equal(ServiceErrorKind.Conflict, (await scope.ActivityTypes.DeactivateAsync(own)).ErrorKind);
                Assert.Equal(ServiceErrorKind.Conflict, (await scope.ActivityTypes.DeleteAsync(own)).ErrorKind);
                Assert.Equal(ServiceErrorKind.Forbidden, (await scope.ActivityTypes.DeactivateAsync(Lab)).ErrorKind);

                await Ok(scope.Subjects.UpdateAsync(subject, Subject("ROB", own, Theory), null));
                await Ok(scope.ActivityTypes.DeactivateAsync(own));
            }
            await using (var scope = await As(sp, other, other.Admin))
            {
                Assert.DoesNotContain((await scope.ActivityTypes.ListAsync()).Value!, t => t.Id == own);
                Assert.Equal("ActivityTypeIds", (await scope.Subjects.CreateAsync(Subject("ROB", own))).Field);
                Assert.Equal(ServiceErrorKind.NotFound, (await scope.Subjects.DeleteAsync(subject)).ErrorKind);
                Assert.False((await scope.Compatibility.SaveAsync(new CompatibilitySaveInput { Rows = { Row(subject, null, (General, RoomRequirementLevel.Allowed, false)) } })).Succeeded);
                Assert.Equal("ROB", (await scope.Subjects.GetAsync(await Ok(scope.Subjects.CreateAsync(Subject("ROB", Theory))))).Value!.Code);
            }
            await using (var scope = await UserScope.CreateAsync(sp, school.PlatformAdmin))
            {
                // A system type used as the only active type of an active subject cannot be deactivated.
                var sole = await scope.Db.Subjects.IgnoreQueryFilters().Where(s => s.InstitutionId == school.InstitutionId && s.Code == "ROB").SingleAsync();
                Assert.True(sole.IsActive);
                Assert.Equal(ServiceErrorKind.Conflict, (await scope.ActivityTypes.SetSystemActiveAsync(Theory, false)).ErrorKind);
            }
        }

        [Fact]
        public async Task Permissions_follow_the_roles()
        {
            var sp = _db.BuildServices();
            var school = await SchoolAsync(sp);
            int id;
            await using (var scope = await As(sp, school, school.Secretariat))
            {
                id = await Ok(scope.Subjects.CreateAsync(Subject("BIO", Theory)));
                Assert.False(scope.Compatibility.Permissions.CanManageCompatibility);
                Assert.Equal(ServiceErrorKind.Forbidden,
                    (await scope.Compatibility.SaveAsync(new CompatibilitySaveInput { Rows = { Row(id, null, (General, RoomRequirementLevel.Allowed, false)) } })).Result.ErrorKind);
            }
            await using (var scope = await As(sp, school, school.Teacher))
            {
                Assert.True((await scope.Subjects.ListAsync(new SubjectFilter())).Succeeded);
                Assert.True((await scope.Compatibility.GetMatrixAsync()).Succeeded);
                Assert.Equal(ServiceErrorKind.Forbidden, (await scope.Subjects.CreateAsync(Subject("X", Theory))).ErrorKind);
                Assert.Equal(ServiceErrorKind.Forbidden, (await scope.Subjects.DeactivateAsync(id)).ErrorKind);
                Assert.Equal(ServiceErrorKind.Forbidden, (await scope.ActivityTypes.CreateAsync(new ActivityTypeInput { Code = "Y", Name = "Y", Abbreviation = "Y" })).ErrorKind);
                Assert.Equal(ServiceErrorKind.Forbidden, (await scope.SubjectCatalog.ApplyAsync(new[] { "MATE" })).ErrorKind);
            }
            await using (var scope = await As(sp, school, school.Admin))
            {
                Assert.Equal(ServiceErrorKind.Forbidden, (await scope.ActivityTypes.UpdateSystemAsync(Lab, new ActivityTypeInput { Code = "LAB", Name = "L", Abbreviation = "L" }, null)).ErrorKind);
            }
        }

        [Fact]
        public async Task Predefined_subjects_are_added_once_and_existing_subjects_are_left_alone()
        {
            var sp = _db.BuildServices();
            var school = await SchoolAsync(sp);
            await using var scope = await As(sp, school, school.Admin);
            var custom = Subject("MATE", Theory);
            custom.Name = "Matematică aplicată";
            var mateId = await Ok(scope.Subjects.CreateAsync(custom));

            var preview = (await scope.SubjectCatalog.PreviewAsync()).Value!;
            Assert.Equal(27, preview.Count);
            Assert.True(preview.Single(p => p.Subject.Code == "MATE").Exists);

            var codes = preview.Select(p => p.Subject.Code).ToList();
            var first = (await scope.SubjectCatalog.ApplyAsync(codes)).Value!;
            Assert.Equal(26, first.Created);
            Assert.Equal(1, first.Skipped);
            var again = (await scope.SubjectCatalog.ApplyAsync(codes)).Value!;
            Assert.Equal(0, again.Created);
            Assert.Equal(27, again.Skipped);
            Assert.Equal(27, await scope.Db.Subjects.CountAsync());
            Assert.Equal("Matematică aplicată", (await scope.Db.Subjects.SingleAsync(s => s.Id == mateId)).Name);

            var info = await scope.Db.Subjects.SingleAsync(s => s.Code == "INFO");
            var lab = (await scope.RoomCheck.GetRulesAsync(info.Id, Lab))!;
            Assert.Equal(RuleSource.Specific, lab.Source);
            Assert.True(Assert.Single(lab.Rules).RequiresEquippedSeat);
            var efs = await scope.Db.Subjects.Include(s => s.ActivityTypes).SingleAsync(s => s.Code == "EFS");
            Assert.Equal(Practice, Assert.Single(efs.ActivityTypes).ActivityTypeId);
            Assert.True((await scope.RoomCheck.GetRulesAsync(efs.Id, Practice))!.HasMandatory);
            // Valid rule sets everywhere.
            foreach (var group in await scope.Db.SubjectRoomRequirements.AsNoTracking().ToListAsync()
                         .ContinueWith(t => t.Result.GroupBy(r => (r.SubjectId, r.ActivityTypeId))))
                Assert.Null(RoomCompatibility.ValidateSet(group.Select(r => new RoomRule(r.RoomTypeId, r.Level, r.RequiresEquippedSeat))));
        }
    }
}
