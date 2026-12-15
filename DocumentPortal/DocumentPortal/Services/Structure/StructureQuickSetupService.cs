using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using DocumentPortal.Data;
using DocumentPortal.Models.Structure;
using DocumentPortal.Services.Tenancy;
using DocumentPortal.ViewModels.Structure;
using Microsoft.EntityFrameworkCore;

namespace DocumentPortal.Services.Structure
{
    public enum QuickSetupKind { Cycle, Track, Profile, Specialization, StudyRegime }

    /// <summary>An item of the predefined structure: created, or skipped because its code or name already exists.</summary>
    public sealed record QuickSetupItem(QuickSetupKind Kind, string Code, string Name, string? Parent, bool Exists);

    public sealed record QuickSetupResult(IReadOnlyList<QuickSetupItem> Items)
    {
        public int ToCreate => Items.Count(i => !i.Exists);
        public int Existing => Items.Count(i => i.Exists);
    }

    /// <summary>
    /// "Quick setup": creates a usual structure of the Romanian education system (cycles, tracks with their profiles
    /// and common specializations, study regimes). Existing items (same code or name) are kept as they are; running
    /// it again creates only what is missing.
    /// </summary>
    public interface IStructureQuickSetupService
    {
        StructurePermissions Permissions { get; }
        Task<ServiceResult<QuickSetupResult>> PreviewAsync(QuickSetupInput input);
        Task<ServiceResult<QuickSetupResult>> ApplyAsync(QuickSetupInput input);
    }

    public class StructureQuickSetupService : StructureServiceBase, IStructureQuickSetupService
    {
        public StructureQuickSetupService(ApplicationDbContext db, ITenantContext tenant) : base(db, tenant) { }

        private sealed record CycleDef(string Code, string Name, byte From, byte To, string Color);
        private sealed record SpecDef(string Code, string Name, string ShortName);
        private sealed record ProfileDef(string Code, string Name, SpecDef[] Specializations);
        private sealed record TrackDef(string Code, string Name, ProfileDef[] Profiles);

        public const string HighSchoolCode = "LIC";

        private static readonly CycleDef Primary = new("PRI", "Primar", 0, 4, "#E2F0D9");
        private static readonly CycleDef LowerSecondary = new("GIM", "Gimnazial", 5, 8, "#DCE8FB");
        private static readonly CycleDef HighSchool = new(HighSchoolCode, "Liceal", 9, 12, "#F3E1F4");

        private static readonly TrackDef Theoretical = new("TEO", "Teoretică", new[]
        {
            new ProfileDef("REAL", "Real", new[]
            {
                new SpecDef("MI", "Matematică-informatică", "Mate-info"),
                new SpecDef("SN", "Științe ale naturii", "Șt. naturii")
            }),
            new ProfileDef("UMAN", "Umanist", new[]
            {
                new SpecDef("FIL", "Filologie", "Filologie"),
                new SpecDef("SS", "Științe sociale", "Șt. sociale")
            })
        });

        private static readonly TrackDef Technological = new("TEH", "Tehnologică", new[]
        {
            new ProfileDef("TEHNIC", "Tehnic", System.Array.Empty<SpecDef>()),
            new ProfileDef("SERV", "Servicii", System.Array.Empty<SpecDef>()),
            new ProfileDef("RNPM", "Resurse naturale și protecția mediului", System.Array.Empty<SpecDef>())
        });

        private static readonly TrackDef Vocational = new("VOC", "Vocațională", new[]
        {
            new ProfileDef("ART", "Artistic", System.Array.Empty<SpecDef>()),
            new ProfileDef("SPORT", "Sportiv", System.Array.Empty<SpecDef>()),
            new ProfileDef("PED", "Pedagogic", System.Array.Empty<SpecDef>()),
            new ProfileDef("TEOL", "Teologic", System.Array.Empty<SpecDef>()),
            new ProfileDef("MIL", "Militar", System.Array.Empty<SpecDef>())
        });

        private static readonly (string Code, string Name)[] Regimes =
        {
            ("NORMAL", "Normal"), ("INTENSIV", "Intensiv"), ("BILINGV", "Bilingv")
        };

        public async Task<ServiceResult<QuickSetupResult>> PreviewAsync(QuickSetupInput input)
        {
            if (!Permissions.CanManage) return ServiceResult<QuickSetupResult>.Forbidden();
            if (!input.Any) return Nothing();
            return ServiceResult<QuickSetupResult>.Ok(await RunAsync(input, apply: false));
        }

        public async Task<ServiceResult<QuickSetupResult>> ApplyAsync(QuickSetupInput input)
        {
            if (!Permissions.CanManage) return ServiceResult<QuickSetupResult>.Forbidden();
            if (!input.Any) return Nothing();
            return await InTx(async () => ServiceResult<QuickSetupResult>.Ok(await RunAsync(input, apply: true)),
                InstitutionTx.Conflict<QuickSetupResult>);
        }

        private static ServiceResult<QuickSetupResult> Nothing() =>
            ServiceResult<QuickSetupResult>.Fail(ServiceErrorKind.Validation, "Choose at least one item of the structure.");

        /// <summary>Plans (and, with <paramref name="apply"/>, creates) the chosen items in order: cycles, tracks, profiles, specializations, regimes.</summary>
        private async Task<QuickSetupResult> RunAsync(QuickSetupInput input, bool apply)
        {
            var items = new List<QuickSetupItem>();

            // Cycles
            var cycles = await Db.EducationCycles.ToListAsync();
            var cycleOrder = await NextOrderAsync(Db.EducationCycles);
            foreach (var def in new[] { (input.Primary, Primary), (input.LowerSecondary, LowerSecondary), (input.HighSchool, HighSchool) }
                         .Where(c => c.Item1).Select(c => c.Item2))
            {
                var exists = cycles.Any(c => c.Code == def.Code || c.Name == def.Name);
                items.Add(new QuickSetupItem(QuickSetupKind.Cycle, def.Code, $"{def.Name} ({GradeNames.ShortName(def.From)}–{GradeNames.ShortName(def.To)})", null, exists));
                if (exists || !apply) continue;
                var cycle = new EducationCycle { Code = def.Code, Name = def.Name, GradeFrom = def.From, GradeTo = def.To, Color = def.Color };
                Created(cycle, null, cycleOrder);
                cycleOrder += OrderStep;
                for (var grade = def.From; grade <= def.To; grade++)
                    cycle.GradeLevels.Add(EducationCycleService.NewLevel(grade, InstitutionId, Tenant.UserId));
                Db.EducationCycles.Add(cycle);
                cycles.Add(cycle);
            }
            if (apply) await Db.SaveChangesAsync();

            // Tracks (new tracks are used by the high-school cycle, when there is one), profiles, specializations.
            var highSchool = cycles.FirstOrDefault(c => c.Code == HighSchoolCode);
            var tracks = await Db.EducationTracks.ToListAsync();
            var profiles = await Db.Profiles.ToListAsync();
            var specializations = await Db.Specializations.ToListAsync();
            var trackOrder = await NextOrderAsync(Db.EducationTracks);
            foreach (var def in new[] { (input.TheoreticalTrack, Theoretical), (input.TechnologicalTrack, Technological), (input.VocationalTrack, Vocational) }
                         .Where(t => t.Item1).Select(t => t.Item2))
            {
                var track = tracks.FirstOrDefault(t => t.Code == def.Code)
                            ?? tracks.FirstOrDefault(t => t.Name == def.Name);
                items.Add(new QuickSetupItem(QuickSetupKind.Track, def.Code, def.Name, highSchool?.Name ?? (input.HighSchool ? HighSchool.Name : null), track != null));
                if (track == null && apply)
                {
                    track = new EducationTrack { Code = def.Code, Name = def.Name };
                    Created(track, null, trackOrder);
                    trackOrder += OrderStep;
                    if (highSchool != null)
                        track.Cycles.Add(new EducationTrackCycle { InstitutionId = InstitutionId, EducationCycle = highSchool });
                    Db.EducationTracks.Add(track);
                    tracks.Add(track);
                }

                var profileOrder = OrderStep;
                foreach (var p in def.Profiles)
                {
                    var profile = profiles.FirstOrDefault(x => x.Code == p.Code)
                                  ?? (track == null ? null : profiles.FirstOrDefault(x => x.EducationTrack == track && x.Name == p.Name));
                    items.Add(new QuickSetupItem(QuickSetupKind.Profile, p.Code, p.Name, def.Name, profile != null));
                    if (profile == null && apply)
                    {
                        profile = new Profile { Code = p.Code, Name = p.Name, EducationTrack = track };
                        Created(profile, null, profileOrder);
                        profile.IsActive = track!.IsActive;
                        Db.Profiles.Add(profile);
                        profiles.Add(profile);
                    }
                    profileOrder += OrderStep;

                    var specOrder = OrderStep;
                    foreach (var s in p.Specializations)
                    {
                        var exists = specializations.Any(x => x.Code == s.Code)
                                     || (profile != null && specializations.Any(x => x.Profile == profile && x.Name == s.Name));
                        items.Add(new QuickSetupItem(QuickSetupKind.Specialization, s.Code, s.Name, p.Name, exists));
                        if (!exists && apply)
                        {
                            var spec = new Specialization { Code = s.Code, Name = s.Name, ShortName = s.ShortName, Profile = profile };
                            Created(spec, null, specOrder);
                            spec.IsActive = profile!.IsActive;
                            Db.Specializations.Add(spec);
                            specializations.Add(spec);
                        }
                        specOrder += OrderStep;
                    }
                }
            }

            // Study regimes
            if (input.StudyRegimes)
            {
                var regimes = await Db.StudyRegimes.ToListAsync();
                var order = await NextOrderAsync(Db.StudyRegimes);
                foreach (var (code, name) in Regimes)
                {
                    var exists = regimes.Any(r => r.Code == code || r.Name == name);
                    items.Add(new QuickSetupItem(QuickSetupKind.StudyRegime, code, name, null, exists));
                    if (exists || !apply) continue;
                    var regime = new StudyRegime { Code = code, Name = name };
                    Created(regime, null, order);
                    order += OrderStep;
                    Db.StudyRegimes.Add(regime);
                }
            }

            if (apply) await Db.SaveChangesAsync();
            return new QuickSetupResult(items);
        }
    }
}
