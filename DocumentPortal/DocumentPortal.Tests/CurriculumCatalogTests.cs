using System.Text.Json.Nodes;
using DocumentPortal.Models;
using DocumentPortal.Models.Curriculum;
using DocumentPortal.Models.Institutions;
using DocumentPortal.Services;
using DocumentPortal.Services.Curriculum;
using DocumentPortal.ViewModels.Curriculum;
using Microsoft.EntityFrameworkCore;

namespace DocumentPortal.Tests
{
    /// <summary>
    /// Stage 4.1.3.A–F: the infrastructure of the national catalog of predefined plans (families, derived plans for the intensive
    /// and bilingual regimes, the preparatory grade, annual practice hours, unverified sources, the situation of a plan in a school
    /// year, the coexistence of old and new plans). Uses fictitious TEST plans written in a temporary folder, never the official files.
    /// </summary>
    public class CurriculumCatalogTests : IClassFixture<TestDatabase>
    {
        private readonly TestDatabase _db;
        public CurriculumCatalogTests(TestDatabase db) => _db = db;

        private const string Old = "TEST-LIC-OLD";
        private const string New = "TEST-LIC-NEW";
        private const string Intensive = "TEST-LIC-NEW-INT";
        private const string Bilingual = "TEST-LIC-NEW-BIL";
        private const string Preparatory = "TEST-PRI-CP";
        private const string Technical = "TEST-LIC-TEH";
        private static readonly string[] All = { Old, New, Intensive, Bilingual, Preparatory, Technical };

        // ------------------------------------------------------------------ fictitious files

        private static JsonObject Hours(params (string Component, JsonNode?[] ByGrade, byte[] Grades)[] parts)
        {
            var o = new JsonObject();
            foreach (var (component, values, grades) in parts)
            {
                var g = new JsonObject();
                for (var i = 0; i < grades.Length; i++) g[grades[i].ToString()] = values[i]?.DeepClone();
                o[component] = g;
            }
            return o;
        }

        private static JsonObject Same(byte[] grades, JsonNode value)
        {
            var o = new JsonObject();
            foreach (var g in grades) o[g.ToString()] = value.DeepClone();
            return o;
        }

        private static readonly byte[] Lic = { 9, 10, 11, 12 };

        private static JsonObject Plan(string code, string cycle, string? track, string? profile, string? spec, string regime, byte entry, byte[] grades,
            short? from, short? to, string number, string date, string[] components, string[] areas, JsonArray rows, JsonObject total, bool verified = true)
        {
            var f = new JsonObject
            {
                ["format"] = "protic-curriculum-template", ["formatVersion"] = 1, ["code"] = code, ["name"] = "Plan de test " + code,
                ["templateVersion"] = 1, ["dataVersion"] = 1, ["completeness"] = "complete",
                ["verification"] = verified ? new JsonObject { ["status"] = "verified" }
                    : new JsonObject { ["status"] = "unverified", ["issues"] = new JsonArray("TEST: modulele de specialitate nu sunt transcrise.") },
                ["source"] = new JsonObject
                {
                    ["documentName"] = "Ordin de test " + number, ["number"] = number, ["date"] = date, ["annex"] = "Anexa de test",
                    ["url"] = "https://example.org/test/" + code
                },
                ["classification"] = new JsonObject
                {
                    ["cycle"] = cycle, ["track"] = track, ["profile"] = profile, ["specialization"] = spec, ["form"] = "ZI", ["regime"] = regime, ["language"] = null
                },
                ["applicability"] = new JsonObject { ["entryGrade"] = entry, ["fromCohort"] = from, ["toCohort"] = to },
                ["grades"] = new JsonArray(grades.Select(g => (JsonNode?)JsonValue.Create(g)).ToArray()),
                ["components"] = new JsonArray(components.Select(c => (JsonNode?)JsonValue.Create(c)).ToArray()),
                ["areas"] = new JsonArray(areas.Select(a => (JsonNode?)JsonValue.Create(a)).ToArray()),
                ["rows"] = rows,
                ["references"] = new JsonObject { ["total"] = total }
            };
            return f;
        }

        private static JsonObject Row(string? subject, string area, JsonObject hours, string? position = null, string? label = null, string? teacherGroup = null)
        {
            var r = new JsonObject { ["area"] = area, ["hours"] = hours };
            if (subject != null) r["subject"] = subject;
            if (position != null) { r["position"] = position; r["label"] = label; }
            if (teacherGroup != null) r["teacherGroup"] = teacherGroup;
            return r;
        }

        /// <summary>A plan derived from the new plan for an intensive or bilingual regime: only the differences, its own totals.</summary>
        private static JsonObject Derived(string code, string regime, string label)
        {
            var f = Plan(code, "LIC", null, null, null, regime, 9, Lic, null, null, "9002", "2025-06-01", Array.Empty<string>(), Array.Empty<string>(),
                new JsonArray(), Same(Lic, 13));
            f["extends"] = new JsonObject { ["code"] = New };
            f.Remove("rows");
            // Classification and applicability inherited from the base, except the regime.
            f["classification"] = new JsonObject { ["cycle"] = "LIC", ["form"] = "ZI", ["regime"] = regime };
            f.Remove("applicability");
            f.Remove("grades");
            f.Remove("components");
            f.Remove("areas");
            f["changes"] = new JsonObject
            {
                ["rows"] = new JsonArray(Row(null, "LC", Hours(("TC", Lic.Select(_ => (JsonNode?)5).ToArray(), Lic)), "LM1", label))
            };
            return f;
        }

        private static readonly Dictionary<string, (string Folder, Func<JsonObject> Make)> Files = new()
        {
            // Old liceu plan (generations up to 2025): fraction 0,5 and a CD hour.
            [Old] = ("TEST-FAM-LIC", () => Plan(Old, "LIC", "TEO", "REAL", "MI", "NORMAL", 9, Lic, null, 2025, "9001", "2009-01-15",
                new[] { "TC", "CD" }, new[] { "LC", "MSN" }, new JsonArray(
                    Row("LLR", "LC", Hours(("TC", Lic.Select(_ => (JsonNode?)4).ToArray(), Lic))),
                    Row("MATE", "MSN", Hours(("TC", Lic.Select(_ => (JsonNode?)3).ToArray(), Lic), ("CD", Lic.Select(_ => (JsonNode?)1).ToArray(), Lic))),
                    Row("INFO", "MSN", Hours(("TC", Lic.Select(_ => (JsonNode?)0.5m).ToArray(), Lic)))),
                Same(Lic, 8.5m))),
            // New liceu plan (generations from 2026).
            [New] = ("TEST-FAM-LIC", () => Plan(New, "LIC", "TEO", "REAL", "MI", "NORMAL", 9, Lic, 2026, null, "9002", "2025-06-01",
                new[] { "TC" }, new[] { "LC", "MSN" }, new JsonArray(
                    Row("LLR", "LC", Hours(("TC", Lic.Select(_ => (JsonNode?)4).ToArray(), Lic))),
                    Row("MATE", "MSN", Hours(("TC", Lic.Select(_ => (JsonNode?)4).ToArray(), Lic)))),
                Same(Lic, 8))),
            [Intensive] = ("TEST-FAM-LIC", () => Derived(Intensive, "INTENSIV", "Limba modernă 1 (intensiv)")),
            [Bilingual] = ("TEST-FAM-LIC", () => Derived(Bilingual, "BILINGV", "Limba modernă 1 (bilingv)")),
            // Primary: the preparatory grade (0) and grade I, taught by the teacher of the class.
            [Preparatory] = ("TEST-FAM-PRI", () => Plan(Preparatory, "PRI", null, null, null, "NORMAL", 0, new byte[] { 0, 1 }, 2026, null, "9003", "2013-02-26",
                new[] { "TC" }, new[] { "LC", "MSN" }, new JsonArray(
                    Row("LLR", "LC", Hours(("TC", new JsonNode?[] { 7, 7 }, new byte[] { 0, 1 })), teacherGroup: "INV"),
                    Row("MATE", "MSN", Hours(("TC", new JsonNode?[] { 4, 4 }, new byte[] { 0, 1 })), teacherGroup: "INV")),
                new JsonObject { ["0"] = 11, ["1"] = 11 })),
            // Technological: annual practice hours, never weekly; modules not transcribed (unverified).
            [Technical] = ("TEST-FAM-TEH", () => Plan(Technical, "LIC", "TEH", "TEHNIC", null, "NORMAL", 9, new byte[] { 9, 10 }, 2026, null, "9004", "2025-06-01",
                new[] { "TC", "CS" }, new[] { "LC", "TEH" }, new JsonArray(
                    Row("LLR", "LC", Hours(("TC", new JsonNode?[] { 3, 3 }, new byte[] { 9, 10 }))),
                    Row(null, "TEH", Hours(("CS", new JsonNode?[] { new JsonObject { ["annual"] = 90 }, new JsonObject { ["annual"] = 120 } }, new byte[] { 9, 10 })),
                        CurriculumPositions.Custom, "Instruire practică comasată")),
                new JsonObject { ["9"] = 3, ["10"] = 3 }, verified: false))
        };

        private static readonly JsonObject PrimaryFamily = new()
        {
            ["format"] = "protic-curriculum-family", ["formatVersion"] = 1, ["code"] = "TEST-FAM-PRI", ["name"] = "Familie de test, primar",
            ["stage"] = "4.1.3.E",
            ["coverage"] = new JsonArray(
                new JsonObject { ["code"] = Preparatory, ["title"] = "CP – I", ["status"] = "verified" },
                new JsonObject { ["code"] = "TEST-PRI-II", ["title"] = "II – IV", ["status"] = "missing-source", ["missing"] = "Anexa de test" })
        };

        /// <summary>The code of a plan in a test with its own plans ("TEST-…" becomes "TEST{tag}-…").</summary>
        private static string Tag(string code, string tag) => tag.Length == 0 ? code : code.Replace("TEST-", "TEST" + tag + "-");

        /// <summary>
        /// Writes the fictitious plans in a new folder. The tests of the class share their database: a test that must find the
        /// plans new gives a tag, so that its plans have their own codes.
        /// </summary>
        private static string Write(Func<string, bool>? include = null, Action<string, JsonObject>? change = null, string tag = "")
        {
            var dir = Path.Combine(Path.GetTempPath(), "protic-catalog-" + Guid.NewGuid().ToString("N")[..8]);
            foreach (var (code, (folder, make)) in Files)
            {
                if (include != null && !include(code)) continue;
                var json = make();
                json["code"] = Tag(code, tag);
                if (json["extends"] is JsonObject ext) ext["code"] = Tag(ext["code"]!.GetValue<string>(), tag);
                change?.Invoke(code, json);
                Directory.CreateDirectory(Path.Combine(dir, folder));
                File.WriteAllText(Path.Combine(dir, folder, Tag(code, tag) + ".json"), json.ToJsonString());
            }
            Directory.CreateDirectory(Path.Combine(dir, "TEST-FAM-PRI"));
            File.WriteAllText(Path.Combine(dir, "TEST-FAM-PRI", SeedFamily.FileName), PrimaryFamily.ToJsonString());
            return dir;
        }

        // ------------------------------------------------------------------ helpers

        private async Task<(UserScope Scope, CurriculumTemplateSeedService Seed)> AdminAsync(ServiceProvider sp, string dir)
        {
            var admin = await _db.CreateUserAsync(TestData.Unique("padmin"), "Admin");
            var scope = await UserScope.CreateAsync(sp, admin);
            return (scope, new CurriculumTemplateSeedService(scope.Db, scope.Tenant, new CurriculumSeedOptions { Directory = dir }));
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
            Assert.True(result.Succeeded, result.MessageKey + " " + string.Join(",", result.Args));
        }

        private static string Describe(SeedEntry e) =>
            $"{e.Code}: {e.Status} {e.Action} " + string.Join("; ", e.Messages.Concat(e.Warnings).Select(m => m.Key + " " + string.Join(",", m.Args)));

        private static Task<CurriculumTemplate> Load(UserScope s, string code) =>
            s.Db.CurriculumTemplates.AsNoTracking().Include(t => t.Grades).Include(t => t.Items)
                .Where(t => t.InstitutionId == null && t.Code == code).OrderByDescending(t => t.VersionNumber).FirstAsync();

        private static bool Applies(CurriculumTemplate t, int year, byte grade, string regime = "NORMAL") =>
            CurriculumTemplateEligibilityService.EvaluateStatic(EligibilityTemplate.Of(t), new EligibilityQuery
            {
                SchoolYearStartYear = year, GradeNumber = grade, CycleCode = "LIC", TrackCode = "TEO", ProfileCode = "REAL", SpecializationCode = "MI",
                StudyRegimeCode = regime, EducationFormCode = "ZI"
            }).IsEligible;

        // ------------------------------------------------------------------ tests

        [Fact]
        public async Task The_catalog_families_are_imported_once_with_derived_regimes_the_preparatory_grade_and_annual_practice()
        {
            await using var sp = _db.BuildServices();
            const string tag = "A";
            string T(string code) => Tag(code, tag);
            var dir = Write(tag: tag);
            var (scope, seed) = await AdminAsync(sp, dir);
            await using var s = scope;

            // Families: one per folder, with the coverage of the manifest when it exists.
            var overview = await Ok(seed.OverviewAsync());
            Assert.Equal(new[] { "TEST-FAM-LIC", "TEST-FAM-PRI", "TEST-FAM-TEH" }, overview.Families.Select(f => f.Code).OrderBy(c => c));
            var pri = overview.Families.Single(f => f.Code == "TEST-FAM-PRI");
            Assert.Equal((2, 1), (pri.Planned, pri.MissingSource));
            Assert.Equal(4, overview.Families.Single(f => f.Code == "TEST-FAM-LIC").Planned);
            Assert.Empty(overview.Orphans);
            foreach (var e in overview.Entries) Assert.True(e.Status == SeedStatus.New && e.Action == SeedAction.Create, Describe(e));
            Assert.Equal(T(New), overview.Entries.Single(e => e.Code == T(Intensive)).BaseCode);
            Assert.NotNull(overview.Entries.Single(e => e.Code == T(Technical)).SourceIssues);

            var report = await Ok(seed.ApplyAsync(All.Select(T)));
            Assert.Equal((6, 0), (report.Inserted, report.Errors));

            // Derived regimes: complete, independent matrices (base rows + the changes), their own totals, the base unchanged.
            foreach (var code in new[] { Intensive, Bilingual })
            {
                var t = await Load(s, T(code));
                Assert.Equal(("LIC", "TEO", "REAL", "MI", (short?)2026), (t.EducationCycleCode, t.EducationTrackCode, t.ProfileCode, t.SpecializationCode, t.ApplicableFromCohortYear));
                Assert.Null(t.TeachingLanguageCode);
                var doc = (await Ok(s.Editor.LoadDocumentAsync(t.Id))).Document;
                Assert.Equal(3, doc.Rows.Count);
                Assert.Contains(doc.Rows, r => r.PositionCode == CurriculumPositions.ModernLanguage1);
                foreach (var g in Lic) Assert.Equal(13m, CurriculumMatrix.Grade(doc, g).Min);
                Assert.Equal(4, doc.References.Count);
                var check = await Ok(s.Validation.CheckAsync(t.Id));
                Assert.DoesNotContain(check.Issues, i => i.Severity == IssueSeverity.Error);
            }
            Assert.Equal("INTENSIV", (await Load(s, T(Intensive))).StudyRegimeCode);
            Assert.Equal("BILINGV", (await Load(s, T(Bilingual))).StudyRegimeCode);
            var baseDoc = (await Ok(s.Editor.LoadDocumentAsync((await Load(s, T(New))).Id))).Document;
            Assert.Equal(2, baseDoc.Rows.Count);

            // Fractions are kept.
            var oldDoc = (await Ok(s.Editor.LoadDocumentAsync((await Load(s, T(Old))).Id))).Document;
            Assert.Equal(8.5m, CurriculumMatrix.Grade(oldDoc, 9).Min);
            Assert.Contains(oldDoc.Rows.SelectMany(r => r.Cells), c => c.Weekly == 0.5m);

            // The preparatory grade is grade 0 of primary; the rows keep the group of the teacher of the class.
            var cp = await Load(s, T(Preparatory));
            Assert.Equal((byte)0, cp.EntryGradeNumber);
            Assert.Equal(new byte[] { 0, 1 }, cp.Grades.Select(g => g.GradeNumber).OrderBy(g => g));
            Assert.All(cp.Items, i => Assert.Equal("INV", i.TeacherGroupCode));
            var cpDoc = (await Ok(s.Editor.LoadDocumentAsync(cp.Id))).Document;
            Assert.All(cpDoc.Rows, r => Assert.Equal("INV", r.TeacherGroup));
            Assert.Equal(11m, CurriculumMatrix.Grade(cpDoc, 0).Min);

            // Annual practice hours stay annual: never in the weekly totals.
            var teh = await Load(s, T(Technical));
            var tehDoc = (await Ok(s.Editor.LoadDocumentAsync(teh.Id))).Document;
            var practice = tehDoc.Rows.Single(r => r.PositionCode == CurriculumPositions.Custom);
            Assert.All(practice.Cells, c => Assert.Equal(CurriculumValueKind.Annual, c.Kind));
            var g9 = CurriculumMatrix.Grade(tehDoc, 9);
            Assert.Equal((3m, 3m, 90), (g9.Min, g9.Max, g9.Annual));
            Assert.Equal(120, CurriculumMatrix.Grade(tehDoc, 10).Annual);

            // An unverified source: imported as a draft, its content can be neither confirmed nor published.
            Assert.False(string.IsNullOrEmpty(teh.SourceIssues));
            Assert.Equal(CurriculumSeedMessages.ConfirmUnverified, (await seed.ConfirmContentAsync(teh.Id, true)).MessageKey);
            Assert.Equal(CurriculumSeedMessages.ConfirmRequired, (await s.Templates.PublishAsync(teh.Id)).MessageKey);
            Assert.Equal(CurriculumTemplateStatus.Draft, (await Load(s, T(Technical))).Status);

            // Repeated synchronization: nothing new, nothing duplicated.
            var count = await s.Db.CurriculumTemplates.CountAsync();
            var again = await Ok(seed.AnalyzeAsync());
            Assert.All(again, e => Assert.True(e.Status == SeedStatus.Existing && e.Action == SeedAction.None, Describe(e)));
            var second = await Ok(seed.ApplyAsync(All.Select(T)));
            Assert.Equal((0, 0, 0, 6), (second.Inserted, second.NewVersions, second.UpdatedDrafts, second.Ignored));
            Assert.Equal(count, await s.Db.CurriculumTemplates.CountAsync());

            // A teacher group edited in the application is kept when the row is saved again.
            // (the editor of the page does not send the group: it comes from the saved row).
            var editor = (await Ok(s.Editor.LoadDocumentAsync(cp.Id))).Document;
            foreach (var r in editor.Rows) r.TeacherGroup = null;
            editor.Rows[0].Cells.Single(c => c.Grade == 1).Weekly = 6;
            editor.Rows[1].Cells.Single(c => c.Grade == 1).Weekly = 5;
            await Ok(s.Editor.SaveAsync(cp.Id, new EditorChanges { RowVersion = editor.RowVersion, Rows = editor.Rows }));
            Assert.All((await Load(s, T(Preparatory))).Items, i => Assert.Equal("INV", i.TeacherGroupCode));
        }

        [Fact]
        public async Task Old_and_new_plans_coexist_in_2026_and_the_old_ones_end_with_the_last_generation()
        {
            await using var sp = _db.BuildServices();
            var dir = Write(c => c is Old or New or Intensive);
            var (scope, seed) = await AdminAsync(sp, dir);
            await using var s = scope;
            await Ok(seed.ApplyAsync(new[] { Old, New, Intensive }));
            foreach (var code in new[] { Old, New, Intensive })
            {
                var id = (await Load(s, code)).Id;
                if ((await Load(s, code)).Status != CurriculumTemplateStatus.Draft) continue;
                await Ok(seed.ConfirmContentAsync(id, true));
                await Ok(s.Templates.PublishAsync(id, markOfficial: true));
            }
            var old = await Load(s, Old);
            var @new = await Load(s, New);
            var intensive = await Load(s, Intensive);

            // 2026–2027: IX follows the new plan, X–XII the old one; 2029–2030: only the new plan.
            var expected = new Dictionary<int, (bool[] Old, bool[] New)>
            {
                [2025] = (new[] { true, true, true, true }, new[] { false, false, false, false }),
                [2026] = (new[] { false, true, true, true }, new[] { true, false, false, false }),
                [2027] = (new[] { false, false, true, true }, new[] { true, true, false, false }),
                [2028] = (new[] { false, false, false, true }, new[] { true, true, true, false }),
                [2029] = (new[] { false, false, false, false }, new[] { true, true, true, true })
            };
            foreach (var (year, (o, n)) in expected)
            {
                Assert.Equal(o, Lic.Select(g => Applies(old, year, g)).ToArray());
                Assert.Equal(n, Lic.Select(g => Applies(@new, year, g)).ToArray());
                // A grade is never covered by both plans of the same regime.
                Assert.All(Lic, g => Assert.False(Applies(old, year, g) && Applies(@new, year, g)));
            }

            // The intensive plan only for classes of the intensive regime, with the generations of its base.
            Assert.True(Applies(intensive, 2026, 9, "INTENSIV"));
            Assert.False(Applies(intensive, 2026, 9));
            Assert.False(Applies(@new, 2026, 9, "INTENSIV"));
            Assert.False(Applies(intensive, 2026, 10, "INTENSIV"));

            // Situation of the plans in a school year.
            Assert.Equal(
                new[] { TemplateLifecycle.Current, TemplateLifecycle.Transitional, TemplateLifecycle.Transitional, TemplateLifecycle.Transitional, TemplateLifecycle.Historical },
                new[] { 2025, 2026, 2027, 2028, 2029 }.Select(y => CurriculumTemplateService.LifecycleOf(old, y)));
            Assert.Equal(
                new[] { TemplateLifecycle.Upcoming, TemplateLifecycle.Current, TemplateLifecycle.Current },
                new[] { 2025, 2026, 2029 }.Select(y => CurriculumTemplateService.LifecycleOf(@new, y)));
            Assert.Equal(TemplateLifecycle.Historical, CurriculumTemplateService.LifecycleOf(new CurriculumTemplate
            {
                Status = CurriculumTemplateStatus.Archived, EntryGradeNumber = 9
            }, 2026));
            Assert.Equal(TemplateLifecycle.InReview, CurriculumTemplateService.LifecycleOf(new CurriculumTemplate { Status = CurriculumTemplateStatus.Draft }, 2026));
            Assert.Equal(TemplateLifecycle.Custom, CurriculumTemplateService.LifecycleOf(new CurriculumTemplate { InstitutionId = 1, Status = CurriculumTemplateStatus.Published }, 2026));
            Assert.Equal("9001/2009", CurriculumTemplateService.OrderOf(old));

            // The catalog filtered by situation and by order.
            var transitional = await s.Templates.ListAsync(TemplateScope.Global, new TemplateFilter { SchoolYear = 2026, Lifecycle = "Transitional" });
            Assert.Contains(transitional.Items, c => c.Code == Old);
            Assert.DoesNotContain(transitional.Items, c => c.Code == New);
            Assert.All(transitional.Items, c => Assert.Equal(TemplateLifecycle.Transitional, c.Lifecycle));
            var byOrder = await s.Templates.ListAsync(TemplateScope.Global, new TemplateFilter { SchoolYear = 2026, Order = "9002/2025" });
            Assert.Contains(byOrder.Items, c => c.Code == New);
            Assert.Contains(byOrder.Items, c => c.Code == Intensive);
            Assert.All(byOrder.Items, c => Assert.Equal("9002/2025", c.Order));
            Assert.Contains("9001/2009", byOrder.Orders);
            Assert.Equal(2026, byOrder.ReferenceYear);
        }

        [Fact]
        public async Task Removed_files_leave_their_templates_and_a_second_eligible_version_is_reported()
        {
            await using var sp = _db.BuildServices();
            var (scope, seed) = await AdminAsync(sp, Write(c => c is New or Bilingual));
            await using (scope)
            {
                await Ok(seed.ApplyAsync(new[] { New, Bilingual }));
                var t = await Load(scope, New);
                if (t.Status == CurriculumTemplateStatus.Draft)
                {
                    await Ok(seed.ConfirmContentAsync(t.Id, true));
                    await Ok(scope.Templates.PublishAsync(t.Id, markOfficial: true));
                }
            }

            // The bilingual file is removed; another file covers the same combination and generations as the published plan.
            var dir = Write(c => c is New);
            var copy = Files[New].Make();
            copy["code"] = "TEST-LIC-NEW-PILOT";
            File.WriteAllText(Path.Combine(dir, "TEST-FAM-LIC", "TEST-LIC-NEW-PILOT.json"), copy.ToJsonString());
            var (s2, seed2) = await AdminAsync(sp, dir);
            await using var s = s2;
            var overview = await Ok(seed2.OverviewAsync());
            // (the other tests of the class share the database: their plans are not in this folder either)
            Assert.Contains(overview.Orphans, o => o.Code == Bilingual && o.Status == CurriculumTemplateStatus.Draft);
            Assert.DoesNotContain(overview.Orphans, o => o.Code is New or "TEST-LIC-NEW-PILOT");
            await Ok(seed2.ApplyAsync(overview.Entries.Select(e => e.Code)));
            Assert.True(await s.Db.CurriculumTemplates.AnyAsync(t => t.Code == Bilingual)); // never deleted automatically

            var pilot = await Load(s, "TEST-LIC-NEW-PILOT");
            var check = await Ok(s.Validation.CheckAsync(pilot.Id));
            Assert.Contains(check.Issues, i => i.Key == CurriculumMessages.EligibleOverlap && i.Severity == IssueSeverity.Warning);
            Assert.DoesNotContain(check.Issues, i => i.Severity == IssueSeverity.Error);
        }

        [Fact]
        public async Task An_institution_copy_of_a_catalog_plan_is_invisible_to_other_institutions()
        {
            await using var sp = _db.BuildServices();
            int published;
            var (scope, seed) = await AdminAsync(sp, Write(c => c is New));
            await using (scope)
            {
                await Ok(seed.ApplyAsync(New));
                published = (await Load(scope, New)).Id;
                if ((await Load(scope, New)).Status == CurriculumTemplateStatus.Draft)
                {
                    await Ok(seed.ConfirmContentAsync(published, true));
                    await Ok(scope.Templates.PublishAsync(published, markOfficial: true));
                }
            }
            var platformAdmin = await _db.CreateUserAsync(TestData.Unique("padmin"), "Admin");
            var first = await _db.CreateUserAsync(TestData.Unique("mgr"));
            var second = await _db.CreateUserAsync(TestData.Unique("mgr"));
            int a, b;
            await using (var p = await UserScope.CreateAsync(sp, platformAdmin))
            {
                a = await Ok(p.Institutions.CreateAsync(TestData.Institution()));
                b = await Ok(p.Institutions.CreateAsync(TestData.Institution()));
                await Ok(p.Members.AddMemberAsync(a, first.Username, new[] { InstitutionRoleCodes.InstitutionAdmin }));
                await Ok(p.Members.AddMemberAsync(b, second.Username, new[] { InstitutionRoleCodes.InstitutionAdmin }));
            }
            int copy;
            await using (var m = await UserScope.CreateAsync(sp, first, a))
            {
                var preview = await Ok(m.Takeover.PreviewAsync(new TakeoverInput { TemplateId = published }));
                copy = await Ok(m.Takeover.ConfirmAsync(new TakeoverInput
                {
                    TemplateId = published, Code = "PLAN-TEST", Name = "Plan de test",
                    Rows = preview.Rows.Where(r => r.SelectedId == null).Select(r => new TakeoverRowInput { Kind = r.Kind, StandardId = r.StandardId, Create = true }).ToList()
                }));
                var own = await m.Templates.ListAsync(TemplateScope.Institution, new TemplateFilter());
                Assert.Contains(own.Items, c => c.Id == copy && c.Lifecycle == TemplateLifecycle.Custom);
            }
            await using (var m = await UserScope.CreateAsync(sp, second, b))
            {
                Assert.DoesNotContain((await m.Templates.ListAsync(TemplateScope.Institution, new TemplateFilter())).Items, c => c.Id == copy);
                Assert.DoesNotContain((await m.Templates.ListAsync(TemplateScope.NationalCatalog, new TemplateFilter())).Items, c => c.Id == copy);
                Assert.Contains((await m.Templates.ListAsync(TemplateScope.NationalCatalog, new TemplateFilter())).Items, c => c.Id == published);
                Assert.False((await m.Templates.GetAsync(copy)).Succeeded);
            }
        }
    }
}
