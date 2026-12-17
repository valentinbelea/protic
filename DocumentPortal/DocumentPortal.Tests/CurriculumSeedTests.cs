using System.Text.Json.Nodes;
using DocumentPortal.Models;
using DocumentPortal.Models.Curriculum;
using DocumentPortal.Models.Institutions;
using DocumentPortal.Services;
using DocumentPortal.Services.Curriculum;
using DocumentPortal.ViewModels.Curriculum;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

namespace DocumentPortal.Tests
{
    /// <summary>
    /// Stage 4.1.3: synchronization of the global catalog with the framework plans of OMEC 4350/2025 (annexes 2–5).
    /// Uses the official files of the application (Data/Seed/Curriculum) and its own database, so the official plans
    /// never mix with the fictitious data of the other tests. The expected totals below are the acceptance values of
    /// the stage, written here independently of the files.
    /// </summary>
    public class CurriculumSeedTests : IClassFixture<TestDatabase>
    {
        private readonly TestDatabase _db;
        public CurriculumSeedTests(TestDatabase db) => _db = db;

        private const string MI = "RO-LIC-TEO-REAL-MI-4350-2025";
        private const string SN = "RO-LIC-TEO-REAL-SN-4350-2025";
        private const string SS = "RO-LIC-TEO-UMAN-SS-4350-2025";
        private const string FIL = "RO-LIC-TEO-UMAN-FIL-4350-2025";
        private static readonly string[] All = { MI, SN, SS, FIL };
        private const int TC = 1;
        private const int CS = 5;
        private const int CDEOS = 6;

        private static readonly SemaphoreSlim Sequential = new(1, 1);

        /// <summary>The folder of the predefined plans in the sources of the application.</summary>
        private static string SeedDirectory()
        {
            var dir = new DirectoryInfo(AppContext.BaseDirectory);
            while (dir != null)
            {
                var candidate = Path.Combine(dir.FullName, "DocumentPortal", "Data", "Seed", "Curriculum");
                if (Directory.Exists(candidate)) return candidate;
                dir = dir.Parent;
            }
            throw new DirectoryNotFoundException("Data/Seed/Curriculum");
        }

        /// <summary>A copy of the official files in a temporary folder, optionally changed.</summary>
        private static string CopySeed(Action<string, JsonObject>? change = null)
        {
            var target = Path.Combine(Path.GetTempPath(), "protic-seed-" + Guid.NewGuid().ToString("N")[..8]);
            Directory.CreateDirectory(target);
            var source = SeedDirectory();
            foreach (var file in Directory.EnumerateFiles(source, "*.json", SearchOption.AllDirectories))
            {
                // The folders are kept: the first one is the family of the plan.
                var path = Path.Combine(target, Path.GetRelativePath(source, file));
                Directory.CreateDirectory(Path.GetDirectoryName(path)!);
                if (string.Equals(Path.GetFileName(file), SeedFamily.FileName, StringComparison.OrdinalIgnoreCase))
                {
                    File.Copy(file, path);
                    continue;
                }
                var json = JsonNode.Parse(File.ReadAllText(file))!.AsObject();
                change?.Invoke(json["code"]!.GetValue<string>(), json);
                File.WriteAllText(path, json.ToJsonString());
            }
            return target;
        }

        /// <summary>
        /// Marks the source of a plan as verified, as an administrator would after checking it against the approved
        /// order: the official files of annexes 2–5 are still waiting for the text of OMEC 4152/2026.
        /// </summary>
        private static void Verify(string code, JsonObject json, string target)
        {
            if (code == target) json["verification"] = new JsonObject { ["status"] = "verified" };
        }

        private sealed class Session : IAsyncDisposable
        {
            public UserScope Scope { get; init; } = null!;
            public ICurriculumTemplateSeedService Seed { get; init; } = null!;
            public ValueTask DisposeAsync() => Scope.DisposeAsync();
        }

        private async Task<Session> AdminAsync(ServiceProvider sp, string? directory = null)
        {
            var admin = await _db.CreateUserAsync(TestData.Unique("padmin"), "Admin");
            var scope = await UserScope.CreateAsync(sp, admin);
            var seed = new CurriculumTemplateSeedService(scope.Db, scope.Tenant, new CurriculumSeedOptions { Directory = directory ?? SeedDirectory() });
            return new Session { Scope = scope, Seed = seed };
        }

        private static async Task<T> Ok<T>(Task<ServiceResult<T>> call)
        {
            var result = await call;
            Assert.True(result.Succeeded, result.MessageKey + " " + string.Join(",", result.Args) + " " + string.Join("; ", result.Details.Select(d => d.Key)));
            return result.Value!;
        }

        private static async Task Ok(Task<ServiceResult> call)
        {
            var result = await call;
            Assert.True(result.Succeeded, result.MessageKey + " " + string.Join(",", result.Args) + " " + string.Join("; ", result.Details.Select(d => d.Key)));
        }

        private static string Describe(SeedEntry e) =>
            $"{e.Code}: {e.Status} {e.Action} " + string.Join("; ", e.Messages.Concat(e.Warnings).Select(m => m.Key + " " + string.Join(",", m.Args.Select(a => a is ServiceMessage sm ? sm.Key + "(" + string.Join(",", sm.Args) + ")" : a))));

        private static async Task<int> Id(UserScope s, string code, int version) =>
            await s.Db.CurriculumTemplates.Where(t => t.InstitutionId == null && t.Code == code && t.VersionNumber == version).Select(t => t.Id).SingleAsync();

        /// <summary>Hours of the plan by grade: TC, CS, CDEOȘ (min–max) and the total (min–max), from the saved content.</summary>
        private static (decimal Tc, decimal Cs, decimal CdMin, decimal CdMax, decimal Min, decimal Max) Totals(EditorDocument d, byte grade)
        {
            var tc = CurriculumMatrix.Component(d, grade, TC);
            var cs = CurriculumMatrix.Component(d, grade, CS);
            var cd = CurriculumMatrix.Component(d, grade, CDEOS);
            var all = CurriculumMatrix.Grade(d, grade);
            Assert.True(tc.IsFixed && cs.IsFixed);
            return (tc.Min, cs.Min, cd.Min, cd.Max, all.Min, all.Max);
        }

        [Fact]
        public async Task The_four_annexes_are_imported_once_as_drafts_with_the_official_totals()
        {
            await Sequential.WaitAsync();
            try
            {
                await using var sp = _db.BuildServices();
                await using var s = await AdminAsync(sp);

                // Dry analysis: four new plans, nothing written.
                var entries = await Ok(s.Seed.AnalyzeAsync());
                Assert.Equal(4, entries.Count);
                // The other tests of the class may have already imported the plans and changed the social sciences plan (SS).
                foreach (var e in entries.Where(e => e.Code != SS)) Assert.True(e.Status is SeedStatus.New or SeedStatus.Existing, Describe(e));
                Assert.Equal(All.OrderBy(c => c), entries.Select(e => e.Code).OrderBy(c => c));
                Assert.Equal(new[] { "Anexa nr. 2", "Anexa nr. 3", "Anexa nr. 4", "Anexa nr. 5" },
                    entries.OrderBy(e => e.FileName).Select(e => e.Annex));
                Assert.All(entries, e => Assert.Equal(64, e.Hash.Length));

                var report = await Ok(s.Seed.ApplyAsync(All));
                Assert.Equal(0, report.Errors);
                var created = report.Inserted;
                Assert.True(created is 0 or 4);
                var untouched = created == 4 ? All : All.Where(c => c != SS).ToArray();

                // Totals of the acceptance table, computed from the saved content.
                var expected = new Dictionary<string, (decimal Tc, decimal Cs, decimal CdMin, decimal CdMax)[]>
                {
                    ["REAL"] = new[] { (19m, 8m, 1m, 3m), (20m, 8m, 1m, 3m), (14m, 14m, 2m, 5m), (13m, 13m, 3m, 6m) },
                    ["UMAN"] = new[] { (19m, 8m, 1m, 3m), (20m, 8m, 1m, 3m), (14m, 13m, 3m, 6m), (13m, 13m, 3m, 6m) }
                };
                foreach (var code in untouched)
                {
                    var id = await Id(s.Scope, code, 1);
                    var t = await s.Scope.Db.CurriculumTemplates.AsNoTracking().SingleAsync(x => x.Id == id);
                    // Imported as a draft, not official (another test of the class may have confirmed and published one since).
                    if (created == 4) Assert.Equal((CurriculumTemplateStatus.Draft, false), (t.Status, t.IsOfficial));
                    else Assert.True(t.Status == CurriculumTemplateStatus.Draft && !t.IsOfficial || t.ContentVerifiedAt != null || t.Status == CurriculumTemplateStatus.Published);
                    Assert.Null(t.InstitutionId);
                    Assert.Equal((byte)9, t.EntryGradeNumber);
                    Assert.Equal((short)2026, t.ApplicableFromCohortYear);
                    Assert.Null(t.ApplicableToCohortYear);
                    Assert.Equal(("LIC", "TEO", "ZI", "NORMAL"), (t.EducationCycleCode, t.EducationTrackCode, t.EducationFormCode, t.StudyRegimeCode));
                    Assert.Equal("4350", t.SourceDocumentNumber);
                    Assert.Equal(new DateTime(2025, 6, 20), t.SourceDocumentDate);
                    Assert.StartsWith("https://www.edu.ro/", t.SourceUrl);
                    Assert.NotNull(t.SourceContentHash);
                    if (created == 4) Assert.Null(t.ContentVerifiedAt);

                    var doc = (await Ok(s.Scope.Editor.LoadDocumentAsync(id))).Document;
                    Assert.Equal(new byte[] { 9, 10, 11, 12 }, doc.Grades);
                    Assert.Equal(new[] { TC, CS, CDEOS }, doc.Components);
                    for (byte g = 9; g <= 12; g++)
                    {
                        var (tc, cs, cdMin, cdMax) = expected[t.ProfileCode!][g - 9];
                        var got = Totals(doc, g);
                        Assert.Equal((tc, cs, cdMin, cdMax), (got.Tc, got.Cs, got.CdMin, got.CdMax));
                        Assert.Equal((tc + cs + cdMin, tc + cs + cdMax), (got.Min, got.Max));
                    }
                    // Area subtotals are reference totals, never rows: no double counting.
                    Assert.DoesNotContain(doc.Rows, r => r.StandardSubjectId == null && r.PositionCode == null);
                    Assert.Contains(doc.References, r => r.AreaId != null && r.ComponentId != null);
                    // The check of the editor finds no error and no difference from the official totals.
                    var check = await Ok(s.Scope.Validation.CheckAsync(id));
                    Assert.DoesNotContain(check.Issues, i => i.Severity == IssueSeverity.Error);
                    Assert.DoesNotContain(check.Issues, i => i.Key is CurriculumIssues.ReferenceIncomplete or CurriculumIssues.ReferenceExceeded);
                    // Generic modern languages, never concretized; the budgets are rows without subject.
                    Assert.Contains(doc.Rows, r => r.PositionCode == "LM1" && r.StandardSubjectId == null);
                    Assert.Contains(doc.Rows, r => r.PositionCode == "LM2" && r.StandardSubjectId == null);
                    Assert.Contains(doc.Rows, r => r.PositionCode == CurriculumPositions.Budget && r.Cells.Any(c => c.ComponentId == CDEOS && c.Kind == CurriculumValueKind.Range));
                }

                // Fractions (arts: 0,5 + 0,5), "does not apply" cells and intervals are kept as such.
                var mi = (await Ok(s.Scope.Editor.LoadDocumentAsync(await Id(s.Scope, MI, 1)))).Document;
                var std = await s.Scope.Db.StandardNomenclatureItems.AsNoTracking().Where(x => x.Kind == StandardKind.Subject).ToDictionaryAsync(x => x.Code, x => x.Id);
                var music = mi.Rows.Single(r => r.StandardSubjectId == std["MUZ"]);
                Assert.Equal(0.5m, music.Cells.Single(c => c.ComponentId == TC && c.Grade == 9).Weekly);
                Assert.Contains(mi.Rows.SelectMany(r => r.Cells), c => c.NotApplicable);
                // Informatică, TIC and Informatică și TIC stay distinct subjects where the plans give them.
                Assert.Contains(mi.Rows, r => r.StandardSubjectId == std["INFO"]);

                // A second analysis finds everything existing; a second run changes nothing.
                var again = await Ok(s.Seed.AnalyzeAsync());
                Assert.All(again.Where(e => untouched.Contains(e.Code)), e => Assert.True(e.Status == SeedStatus.Existing && e.Action == SeedAction.None, Describe(e)));
                var before = await s.Scope.Db.CurriculumTemplates.CountAsync();
                var subjectsBefore = await s.Scope.Db.StandardNomenclatureItems.CountAsync();
                var second = await Ok(s.Seed.ApplyAsync(untouched));
                Assert.Equal((0, 0, 0, untouched.Length, 0), (second.Inserted, second.NewVersions, second.UpdatedDrafts, second.Ignored, second.SubjectsAdded));
                Assert.Equal(before, await s.Scope.Db.CurriculumTemplates.CountAsync());
                Assert.Equal(subjectsBefore, await s.Scope.Db.StandardNomenclatureItems.CountAsync());
                // Standard subjects are never duplicated.
                Assert.Equal(await s.Scope.Db.StandardNomenclatureItems.Select(x => new { x.Kind, x.Code }).Distinct().CountAsync(), subjectsBefore);
            }
            finally
            {
                Sequential.Release();
            }
        }

        [Fact]
        public async Task Published_versions_and_institutional_copies_are_never_changed()
        {
            await Sequential.WaitAsync();
            try
            {
                await using var sp = _db.BuildServices();
                await using (var s = await AdminAsync(sp)) await Ok(s.Seed.ApplyAsync(All));
                int v1;
                string hashV1;
                // The official file of the plan is not verified yet: its content can never be confirmed.
                await using (var s = await AdminAsync(sp))
                {
                    v1 = await Id(s.Scope, SS, 1);
                    var t = await s.Scope.Db.CurriculumTemplates.AsNoTracking().SingleAsync(x => x.Id == v1);
                    if (t.Status == CurriculumTemplateStatus.Draft)
                    {
                        Assert.False(string.IsNullOrEmpty(t.SourceIssues));
                        Assert.Equal(CurriculumSeedMessages.ConfirmUnverified, (await s.Seed.ConfirmContentAsync(v1, true)).MessageKey);
                        Assert.Equal(CurriculumSeedMessages.ConfirmRequired, (await s.Scope.Templates.PublishAsync(v1)).MessageKey);
                    }
                }
                // Once the file is verified, the unchanged draft is updated in place and can be confirmed.
                var verified = CopySeed((code, json) => Verify(code, json, SS));
                await using (var s = await AdminAsync(sp, verified))
                {
                    var t = await s.Scope.Db.CurriculumTemplates.AsNoTracking().SingleAsync(x => x.Id == v1);
                    if (t.Status == CurriculumTemplateStatus.Draft)
                    {
                        var entry = (await Ok(s.Seed.AnalyzeAsync())).Single(e => e.Code == SS);
                        Assert.True(entry.Action == SeedAction.UpdateDraft, Describe(entry));
                        await Ok(s.Seed.ApplyAsync(SS));
                        Assert.Null((await s.Scope.Db.CurriculumTemplates.AsNoTracking().SingleAsync(x => x.Id == v1)).SourceIssues);
                        Assert.Equal(1, await s.Scope.Db.CurriculumTemplates.CountAsync(x => x.InstitutionId == null && x.Code == SS));
                    }
                }
                await using (var s = await AdminAsync(sp, verified))
                {
                    // No publishing nor official mark before the content is confirmed.
                    var t = await s.Scope.Db.CurriculumTemplates.AsNoTracking().SingleAsync(x => x.Id == v1);
                    if (t.Status == CurriculumTemplateStatus.Draft)
                    {
                        Assert.Equal(CurriculumSeedMessages.ConfirmRequired, (await s.Scope.Templates.PublishAsync(v1)).MessageKey);
                        Assert.Equal(CurriculumSeedMessages.ConfirmRequired, (await s.Scope.Templates.SetOfficialAsync(v1, true)).MessageKey);
                        await Ok(s.Seed.ConfirmContentAsync(v1, true));
                        await Ok(s.Scope.Templates.PublishAsync(v1, markOfficial: true));
                    }
                    t = await s.Scope.Db.CurriculumTemplates.AsNoTracking().SingleAsync(x => x.Id == v1);
                    Assert.Equal(CurriculumTemplateStatus.Published, t.Status);
                    Assert.True(t.IsOfficial);
                    hashV1 = t.SourceContentHash!;
                }

                // An institution takes over the published plan.
                int copy;
                var platformAdmin = await _db.CreateUserAsync(TestData.Unique("padmin"), "Admin");
                var manager = await _db.CreateUserAsync(TestData.Unique("mgr"));
                int institution;
                await using (var p = await UserScope.CreateAsync(sp, platformAdmin))
                {
                    institution = await Ok(p.Institutions.CreateAsync(TestData.Institution()));
                    await Ok(p.Members.AddMemberAsync(institution, manager.Username, new[] { InstitutionRoleCodes.InstitutionAdmin }));
                }
                await using (var m = await UserScope.CreateAsync(sp, manager, institution))
                {
                    var preview = await Ok(m.Takeover.PreviewAsync(new TakeoverInput { TemplateId = v1 }));
                    var input = new TakeoverInput
                    {
                        TemplateId = v1, Code = "PLAN-SS", Name = "Științe sociale",
                        Rows = preview.Rows.Where(r => r.SelectedId == null).Select(r => new TakeoverRowInput { Kind = r.Kind, StandardId = r.StandardId, Create = true }).ToList()
                    };
                    copy = await Ok(m.Takeover.ConfirmAsync(input));
                }
                string Snapshot(CurriculumTemplate t) => string.Join(";", t.Items.OrderBy(i => i.RowNumber).ThenBy(i => i.CurriculumComponentId)
                    .Select(i => $"{i.RowNumber}/{i.CurriculumComponentId}:" + string.Join(",", i.Hours.OrderBy(h => h.CurriculumTemplateGradeId)
                        .Select(h => $"{h.IsNotApplicable}/{h.WeeklyHours}/{h.MinWeeklyHours}/{h.MaxWeeklyHours}"))));
                string copyBefore;
                await using (var m = await UserScope.CreateAsync(sp, manager, institution))
                    copyBefore = Snapshot(await m.Db.CurriculumTemplates.AsNoTracking().Include(t => t.Items).ThenInclude(i => i.Hours).SingleAsync(t => t.Id == copy));

                // The file changes (a corrected value): a new Draft version, the published one untouched.
                var changed = CopySeed((code, json) =>
                {
                    if (code != SS) return;
                    Verify(code, json, SS);
                    json["notes"]!.AsArray().Add(new JsonObject { ["title"] = "Test", ["source"] = "Test", ["text"] = "Precizare de test." });
                });
                await using (var s = await AdminAsync(sp, changed))
                {
                    var entry = (await Ok(s.Seed.AnalyzeAsync())).Single(e => e.Code == SS);
                    Assert.True(entry.Status == SeedStatus.ContentChanged && entry.Action == SeedAction.CreateVersion && entry.CatalogVersion == 2, Describe(entry));
                    var result = await Ok(s.Seed.ApplyAsync(SS));
                    Assert.True(result.Applied);
                    Assert.Equal(2, result.Version);
                    var v2 = await s.Scope.Db.CurriculumTemplates.AsNoTracking().SingleAsync(t => t.Id == result.TemplateId);
                    Assert.Equal(CurriculumTemplateStatus.Draft, v2.Status);
                    Assert.Equal(v1, v2.PreviousVersionId);
                    Assert.False(v2.IsOfficial);
                    var old = await s.Scope.Db.CurriculumTemplates.AsNoTracking().SingleAsync(t => t.Id == v1);
                    Assert.Equal((CurriculumTemplateStatus.Published, hashV1), (old.Status, old.SourceContentHash));
                    Assert.DoesNotContain("Precizare de test.", old.Notes);

                    // Repeated: the new draft is recognized; the file applied again changes nothing.
                    Assert.Equal(SeedStatus.Existing, (await Ok(s.Seed.AnalyzeAsync())).Single(e => e.Code == SS).Status);

                    // A draft changed in the application is never overwritten by the file.
                    var edited = CopySeed((code, json) =>
                    {
                        if (code != SS) return;
                        Verify(code, json, SS);
                        json["notes"]!.AsArray().Add(new JsonObject { ["title"] = "Test", ["source"] = "Test", ["text"] = "Altă precizare de test." });
                    });
                    await using var s2 = await AdminAsync(sp, edited);
                    var upd = (await Ok(s2.Seed.AnalyzeAsync())).Single(e => e.Code == SS);
                    Assert.True(upd.Action == SeedAction.UpdateDraft, Describe(upd));
                    var header = s.Scope.Templates.ToInput(await s.Scope.Db.CurriculumTemplates.AsNoTracking().Include(t => t.Grades).SingleAsync(t => t.Id == v2.Id));
                    header.Description = "Descriere modificată în aplicație";
                    await Ok(s.Scope.Templates.UpdateAsync(v2.Id, header));
                    var kept = (await Ok(s2.Seed.AnalyzeAsync())).Single(e => e.Code == SS);
                    Assert.True(kept.Status == SeedStatus.ContentChanged && kept.Action == SeedAction.None, Describe(kept));
                    Assert.False((await Ok(s2.Seed.ApplyAsync(SS))).Applied);
                }

                await using (var m = await UserScope.CreateAsync(sp, manager, institution))
                    Assert.Equal(copyBefore, Snapshot(await m.Db.CurriculumTemplates.AsNoTracking().Include(t => t.Items).ThenInclude(i => i.Hours).SingleAsync(t => t.Id == copy)));
            }
            finally
            {
                Sequential.Release();
            }
        }

        [Fact]
        public async Task Invalid_and_incomplete_files_are_reported_and_never_imported()
        {
            await Sequential.WaitAsync();
            try
            {
                await using var sp = _db.BuildServices();
                var dir = CopySeed((code, json) =>
                {
                    switch (code)
                    {
                        case MI: // a value that no longer matches the official total of the grade
                            json["rows"]![0]!["hours"]!["TC"]!["9"] = 5;
                            break;
                        case SN:
                            json["completeness"] = "partial";
                            break;
                        case SS:
                            json["rows"]![0]!["subject"] = "NECUNOSCUT";
                            break;
                        case FIL:
                            json["code"] = "TEST-SEED-FIL";
                            json["rows"]![0]!["hours"]!["TC"]!["9"] = "3-x";
                            break;
                    }
                });
                await using var s = await AdminAsync(sp, dir);
                var entries = await Ok(s.Seed.AnalyzeAsync());
                var mi = entries.Single(e => e.Code == MI);
                Assert.True(mi.Status == SeedStatus.Invalid && mi.Messages.Any(m => m.Key == CurriculumSeedMessages.ReferenceMismatch), Describe(mi));
                Assert.Equal(SeedStatus.Incomplete, entries.Single(e => e.Code == SN).Status);
                var ss = entries.Single(e => e.Code == SS);
                Assert.True(ss.Status == SeedStatus.Invalid && ss.Messages.Any(m => m.Key == CurriculumSeedMessages.SubjectUndeclared), Describe(ss));
                var fil = entries.Single(e => e.Code == "TEST-SEED-FIL");
                Assert.True(fil.Status == SeedStatus.Invalid && fil.Messages.Any(m => m.Key == CurriculumSeedMessages.ValueInvalid), Describe(fil));

                var report = await Ok(s.Seed.ApplyAsync(entries.Select(e => e.Code)));
                Assert.Equal(4, report.Errors);
                Assert.False(await s.Scope.Db.CurriculumTemplates.AnyAsync(t => t.Code == "TEST-SEED-FIL"));
            }
            finally
            {
                Sequential.Release();
            }
        }

        [Fact]
        public async Task Only_the_platform_administrator_synchronizes()
        {
            await using var sp = _db.BuildServices();
            var user = await _db.CreateUserAsync(TestData.Unique("user"));
            await using var scope = await UserScope.CreateAsync(sp, user);
            var seed = new CurriculumTemplateSeedService(scope.Db, scope.Tenant, new CurriculumSeedOptions { Directory = SeedDirectory() });
            Assert.Equal(ServiceErrorKind.Forbidden, (await seed.AnalyzeAsync()).ErrorKind);
            Assert.Equal(ServiceErrorKind.Forbidden, (await seed.ApplyAsync(MI)).ErrorKind);
            Assert.Equal(ServiceErrorKind.Forbidden, (await seed.ConfirmContentAsync(1, true)).ErrorKind);
        }

        [Theory]
        [InlineData(2025, false, false, false, false)]
        [InlineData(2026, true, false, false, false)]
        [InlineData(2027, true, true, false, false)]
        [InlineData(2028, true, true, true, false)]
        [InlineData(2029, true, true, true, true)]
        public void The_plans_apply_progressively_from_the_generation_entering_grade_IX_in_2026(int year, bool ix, bool x, bool xi, bool xii)
        {
            // Art. 39–40 of the order, through the header of the imported plans (generation from 2026, entry grade IX).
            var plan = new EligibilityTemplate(CurriculumTemplateStatus.Published, "LIC", "TEO", "REAL", "MI", "NORMAL", "ZI", null, 9,
                new byte[] { 9, 10, 11, 12 }, 2026, null, null, null);
            bool Applies(byte grade) => CurriculumTemplateEligibilityService.EvaluateStatic(plan, new EligibilityQuery
            {
                SchoolYearStartYear = year, GradeNumber = grade, CycleCode = "LIC", TrackCode = "TEO", ProfileCode = "REAL", SpecializationCode = "MI",
                StudyRegimeCode = "NORMAL", EducationFormCode = "ZI"
            }).IsEligible;
            Assert.Equal((ix, x, xi, xii), (Applies(9), Applies(10), Applies(11), Applies(12)));
        }
    }
}
