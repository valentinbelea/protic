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
    // Tracks → profiles → specializations form a hierarchy: a child cannot be activated while its parent is
    // inactive, deactivating a parent deactivates its active descendants, and a parent with children cannot be
    // deleted. Study regimes are independent.

    public interface IEducationTrackService
    {
        StructurePermissions Permissions { get; }
        Task<ServiceResult<IReadOnlyList<EducationTrackListItem>>> ListAsync();
        Task<ServiceResult<EducationTrack>> GetAsync(int id);
        Task<ServiceResult<int>> CreateAsync(EducationTrackInput input);
        Task<ServiceResult> UpdateAsync(int id, EducationTrackInput input, byte[]? rowVersion);
        Task<ServiceResult> ActivateAsync(int id);
        /// <summary>Also deactivates the active profiles of the track and their specializations.</summary>
        Task<ServiceResult> DeactivateAsync(int id);
        /// <summary>Only a track without profiles.</summary>
        Task<ServiceResult> DeleteAsync(int id);
    }

    public interface IProfileService
    {
        StructurePermissions Permissions { get; }
        Task<ServiceResult<IReadOnlyList<ProfileListItem>>> ListAsync(int? trackId = null);
        Task<ServiceResult<Profile>> GetAsync(int id);
        Task<ServiceResult<int>> CreateAsync(ProfileInput input);
        Task<ServiceResult> UpdateAsync(int id, ProfileInput input, byte[]? rowVersion);
        /// <summary>Refused while the track is inactive.</summary>
        Task<ServiceResult> ActivateAsync(int id);
        /// <summary>Also deactivates the active specializations of the profile.</summary>
        Task<ServiceResult> DeactivateAsync(int id);
        /// <summary>Only a profile without specializations.</summary>
        Task<ServiceResult> DeleteAsync(int id);
    }

    public interface ISpecializationService
    {
        StructurePermissions Permissions { get; }
        Task<ServiceResult<IReadOnlyList<SpecializationListItem>>> ListAsync(int? trackId = null, int? profileId = null);
        Task<ServiceResult<Specialization>> GetAsync(int id);
        Task<ServiceResult<int>> CreateAsync(SpecializationInput input);
        Task<ServiceResult> UpdateAsync(int id, SpecializationInput input, byte[]? rowVersion);
        /// <summary>Refused while the profile is inactive.</summary>
        Task<ServiceResult> ActivateAsync(int id);
        Task<ServiceResult> DeactivateAsync(int id);
        Task<ServiceResult> DeleteAsync(int id);
    }

    public interface IStudyRegimeService
    {
        StructurePermissions Permissions { get; }
        Task<ServiceResult<IReadOnlyList<StudyRegimeListItem>>> ListAsync();
        Task<ServiceResult<StudyRegime>> GetAsync(int id);
        Task<ServiceResult<int>> CreateAsync(StudyRegimeInput input);
        Task<ServiceResult> UpdateAsync(int id, StudyRegimeInput input, byte[]? rowVersion);
        Task<ServiceResult> SetActiveAsync(int id, bool isActive);
        Task<ServiceResult> DeleteAsync(int id);
    }

    internal static class Catalog
    {
        public static void Apply(NomenclatureInput input, DescribedEntity entity)
        {
            entity.Code = input.Code;
            entity.Name = input.Name;
            entity.Description = input.Description;
            if (input.DisplayOrder != null) entity.DisplayOrder = input.DisplayOrder.Value;
        }
    }

    public class EducationTrackService : StructureServiceBase, IEducationTrackService
    {
        public EducationTrackService(ApplicationDbContext db, ITenantContext tenant) : base(db, tenant) { }

        public async Task<ServiceResult<IReadOnlyList<EducationTrackListItem>>> ListAsync()
        {
            if (!Permissions.CanView) return ServiceResult<IReadOnlyList<EducationTrackListItem>>.Forbidden();
            var items = await Db.EducationTracks.AsNoTracking()
                .OrderBy(t => t.DisplayOrder).ThenBy(t => t.Name)
                .Select(t => new EducationTrackListItem(t.Id, t.Code, t.Name, t.Description, t.DisplayOrder, t.IsActive,
                    t.Cycles.OrderBy(c => c.EducationCycle!.DisplayOrder).Select(c => c.EducationCycleId).ToList(),
                    t.Cycles.OrderBy(c => c.EducationCycle!.DisplayOrder).Select(c => c.EducationCycle!.Name).ToList(),
                    Db.Profiles.Count(p => p.EducationTrackId == t.Id),
                    Db.Profiles.Count(p => p.EducationTrackId == t.Id && p.IsActive),
                    Db.Specializations.Count(s => s.Profile!.EducationTrackId == t.Id && s.IsActive)))
                .ToListAsync();
            return ServiceResult<IReadOnlyList<EducationTrackListItem>>.Ok(items);
        }

        public async Task<ServiceResult<EducationTrack>> GetAsync(int id)
        {
            if (!Permissions.CanView) return ServiceResult<EducationTrack>.Forbidden();
            var track = await Db.EducationTracks.AsNoTracking().Include(t => t.Cycles).FirstOrDefaultAsync(t => t.Id == id);
            return track == null ? ServiceResult<EducationTrack>.NotFound() : ServiceResult<EducationTrack>.Ok(track);
        }

        public async Task<ServiceResult<int>> CreateAsync(EducationTrackInput input)
        {
            if (!Permissions.CanManage) return ServiceResult<int>.Forbidden();
            input.Normalize();
            return await InTx(async () =>
            {
                var invalid = await CheckAsync(null, input);
                if (invalid != null) return ServiceResult<int>.From(invalid);
                var track = new EducationTrack();
                Created(track, input.DisplayOrder, await NextOrderAsync(Db.EducationTracks));
                Catalog.Apply(input, track);
                SetCycles(track, input.CycleIds);
                Db.EducationTracks.Add(track);
                await Db.SaveChangesAsync();
                return ServiceResult<int>.Ok(track.Id);
            }, InstitutionTx.Conflict<int>);
        }

        public async Task<ServiceResult> UpdateAsync(int id, EducationTrackInput input, byte[]? rowVersion)
        {
            if (!Permissions.CanManage) return ServiceResult.Forbidden();
            input.Normalize();
            return await InTx(async () =>
            {
                var track = await Db.EducationTracks.Include(t => t.Cycles).FirstOrDefaultAsync(t => t.Id == id);
                if (track == null) return ServiceResult.NotFound();
                if (Stale(rowVersion, track)) return InstitutionTx.Conflict();
                var invalid = await CheckAsync(id, input);
                if (invalid != null) return invalid;
                Catalog.Apply(input, track);
                SetCycles(track, input.CycleIds);
                Updated(track);
                await Db.SaveChangesAsync();
                return ServiceResult.Ok();
            }, InstitutionTx.Conflict);
        }

        public async Task<ServiceResult> ActivateAsync(int id)
        {
            if (!Permissions.CanManage) return ServiceResult.Forbidden();
            return await SetActiveAsync(Db.EducationTracks.Where(t => t.Id == id), true) == 0 ? ServiceResult.NotFound() : ServiceResult.Ok();
        }

        public async Task<ServiceResult> DeactivateAsync(int id)
        {
            if (!Permissions.CanManage) return ServiceResult.Forbidden();
            return await InTx(async () =>
            {
                if (!await Db.EducationTracks.AnyAsync(t => t.Id == id)) return ServiceResult.NotFound();
                await SetActiveAsync(Db.Specializations.Where(s => s.Profile!.EducationTrackId == id && s.IsActive), false);
                await SetActiveAsync(Db.Profiles.Where(p => p.EducationTrackId == id && p.IsActive), false);
                await SetActiveAsync(Db.EducationTracks.Where(t => t.Id == id), false);
                return ServiceResult.Ok();
            }, InstitutionTx.Conflict);
        }

        public async Task<ServiceResult> DeleteAsync(int id)
        {
            if (!Permissions.CanManage) return ServiceResult.Forbidden();
            var track = await Db.EducationTracks.FirstOrDefaultAsync(t => t.Id == id);
            if (track == null) return ServiceResult.NotFound();
            if (await Db.Profiles.AnyAsync(p => p.EducationTrackId == id))
                return ServiceResult.Fail(ServiceErrorKind.Conflict, "The track has profiles and cannot be deleted. Deactivate it instead.");
            return await RemoveAsync(track);
        }

        private async Task<ServiceResult?> CheckAsync(int? id, EducationTrackInput input)
        {
            if (await Db.EducationTracks.AnyAsync(t => t.Id != id && t.Code == input.Code)) return DuplicateCode();
            if (await Db.EducationTracks.AnyAsync(t => t.Id != id && t.Name == input.Name)) return DuplicateName();
            input.CycleIds = input.CycleIds.Distinct().ToList();
            // The query filter keeps only the cycles of the active institution.
            var known = await Db.EducationCycles.CountAsync(c => input.CycleIds.Contains(c.Id));
            if (known != input.CycleIds.Count)
                return ServiceResult.Fail(ServiceErrorKind.Validation, "Choose the cycles from the list.", "CycleIds");
            return null;
        }

        private void SetCycles(EducationTrack track, List<int> cycleIds)
        {
            track.Cycles.RemoveAll(c => !cycleIds.Contains(c.EducationCycleId));
            foreach (var cycleId in cycleIds.Where(c => track.Cycles.All(l => l.EducationCycleId != c)))
                track.Cycles.Add(new EducationTrackCycle { InstitutionId = InstitutionId, EducationCycleId = cycleId });
        }
    }

    public class ProfileService : StructureServiceBase, IProfileService
    {
        public ProfileService(ApplicationDbContext db, ITenantContext tenant) : base(db, tenant) { }

        public async Task<ServiceResult<IReadOnlyList<ProfileListItem>>> ListAsync(int? trackId = null)
        {
            if (!Permissions.CanView) return ServiceResult<IReadOnlyList<ProfileListItem>>.Forbidden();
            var query = Db.Profiles.AsNoTracking();
            if (trackId != null) query = query.Where(p => p.EducationTrackId == trackId);
            var items = await query
                .OrderBy(p => p.EducationTrack!.DisplayOrder).ThenBy(p => p.EducationTrack!.Name)
                .ThenBy(p => p.DisplayOrder).ThenBy(p => p.Name)
                .Select(p => new ProfileListItem(p.Id, p.Code, p.Name, p.Description, p.DisplayOrder, p.IsActive,
                    p.EducationTrackId, p.EducationTrack!.Name, p.EducationTrack.IsActive,
                    Db.Specializations.Count(s => s.ProfileId == p.Id),
                    Db.Specializations.Count(s => s.ProfileId == p.Id && s.IsActive)))
                .ToListAsync();
            return ServiceResult<IReadOnlyList<ProfileListItem>>.Ok(items);
        }

        public async Task<ServiceResult<Profile>> GetAsync(int id)
        {
            if (!Permissions.CanView) return ServiceResult<Profile>.Forbidden();
            var profile = await Db.Profiles.AsNoTracking().Include(p => p.EducationTrack).FirstOrDefaultAsync(p => p.Id == id);
            return profile == null ? ServiceResult<Profile>.NotFound() : ServiceResult<Profile>.Ok(profile);
        }

        public async Task<ServiceResult<int>> CreateAsync(ProfileInput input)
        {
            if (!Permissions.CanManage) return ServiceResult<int>.Forbidden();
            input.Normalize();
            return await InTx(async () =>
            {
                var invalid = await CheckAsync(null, input, true);
                if (invalid != null) return ServiceResult<int>.From(invalid);
                var profile = new Profile { EducationTrackId = input.EducationTrackId!.Value };
                Created(profile, input.DisplayOrder, await NextOrderAsync(Db.Profiles.Where(p => p.EducationTrackId == input.EducationTrackId)));
                Catalog.Apply(input, profile);
                Db.Profiles.Add(profile);
                await Db.SaveChangesAsync();
                return ServiceResult<int>.Ok(profile.Id);
            }, InstitutionTx.Conflict<int>);
        }

        public async Task<ServiceResult> UpdateAsync(int id, ProfileInput input, byte[]? rowVersion)
        {
            if (!Permissions.CanManage) return ServiceResult.Forbidden();
            input.Normalize();
            return await InTx(async () =>
            {
                var profile = await Db.Profiles.FirstOrDefaultAsync(p => p.Id == id);
                if (profile == null) return ServiceResult.NotFound();
                if (Stale(rowVersion, profile)) return InstitutionTx.Conflict();
                var invalid = await CheckAsync(id, input, profile.IsActive);
                if (invalid != null) return invalid;
                profile.EducationTrackId = input.EducationTrackId!.Value;
                Catalog.Apply(input, profile);
                Updated(profile);
                await Db.SaveChangesAsync();
                return ServiceResult.Ok();
            }, InstitutionTx.Conflict);
        }

        public async Task<ServiceResult> ActivateAsync(int id)
        {
            if (!Permissions.CanManage) return ServiceResult.Forbidden();
            return await InTx(async () =>
            {
                var profile = await Db.Profiles.AsNoTracking().Include(p => p.EducationTrack).FirstOrDefaultAsync(p => p.Id == id);
                if (profile == null) return ServiceResult.NotFound();
                if (!profile.EducationTrack!.IsActive)
                    return ServiceResult.Fail(ServiceErrorKind.Conflict, "The track of the profile is inactive. Activate the track first.");
                await SetActiveAsync(Db.Profiles.Where(p => p.Id == id), true);
                return ServiceResult.Ok();
            }, InstitutionTx.Conflict);
        }

        public async Task<ServiceResult> DeactivateAsync(int id)
        {
            if (!Permissions.CanManage) return ServiceResult.Forbidden();
            return await InTx(async () =>
            {
                if (!await Db.Profiles.AnyAsync(p => p.Id == id)) return ServiceResult.NotFound();
                await SetActiveAsync(Db.Specializations.Where(s => s.ProfileId == id && s.IsActive), false);
                await SetActiveAsync(Db.Profiles.Where(p => p.Id == id), false);
                return ServiceResult.Ok();
            }, InstitutionTx.Conflict);
        }

        public async Task<ServiceResult> DeleteAsync(int id)
        {
            if (!Permissions.CanManage) return ServiceResult.Forbidden();
            var profile = await Db.Profiles.FirstOrDefaultAsync(p => p.Id == id);
            if (profile == null) return ServiceResult.NotFound();
            if (await Db.Specializations.AnyAsync(s => s.ProfileId == id))
                return ServiceResult.Fail(ServiceErrorKind.Conflict, "The profile has specializations and cannot be deleted. Deactivate it instead.");
            return await RemoveAsync(profile);
        }

        private async Task<ServiceResult?> CheckAsync(int? id, ProfileInput input, bool active)
        {
            var track = await Db.EducationTracks.AsNoTracking().FirstOrDefaultAsync(t => t.Id == input.EducationTrackId);
            if (track == null) return ServiceResult.Fail(ServiceErrorKind.Validation, "Choose the track from the list.", "EducationTrackId");
            if (active && !track.IsActive)
                return ServiceResult.Fail(ServiceErrorKind.Validation, "The track is inactive. Choose an active track.", "EducationTrackId");
            if (await Db.Profiles.AnyAsync(p => p.Id != id && p.Code == input.Code)) return DuplicateCode();
            if (await Db.Profiles.AnyAsync(p => p.Id != id && p.EducationTrackId == input.EducationTrackId && p.Name == input.Name))
                return DuplicateName();
            return null;
        }
    }

    public class SpecializationService : StructureServiceBase, ISpecializationService
    {
        public SpecializationService(ApplicationDbContext db, ITenantContext tenant) : base(db, tenant) { }

        public async Task<ServiceResult<IReadOnlyList<SpecializationListItem>>> ListAsync(int? trackId = null, int? profileId = null)
        {
            if (!Permissions.CanView) return ServiceResult<IReadOnlyList<SpecializationListItem>>.Forbidden();
            var query = Db.Specializations.AsNoTracking();
            if (trackId != null) query = query.Where(s => s.Profile!.EducationTrackId == trackId);
            if (profileId != null) query = query.Where(s => s.ProfileId == profileId);
            var items = await query
                .OrderBy(s => s.Profile!.EducationTrack!.DisplayOrder).ThenBy(s => s.Profile!.EducationTrack!.Name)
                .ThenBy(s => s.Profile!.DisplayOrder).ThenBy(s => s.Profile!.Name)
                .ThenBy(s => s.DisplayOrder).ThenBy(s => s.Name)
                .Select(s => new SpecializationListItem(s.Id, s.Code, s.Name, s.ShortName, s.Description, s.DisplayOrder, s.IsActive,
                    s.ProfileId, s.Profile!.Name, s.Profile.IsActive, s.Profile.EducationTrackId, s.Profile.EducationTrack!.Name))
                .ToListAsync();
            return ServiceResult<IReadOnlyList<SpecializationListItem>>.Ok(items);
        }

        public async Task<ServiceResult<Specialization>> GetAsync(int id)
        {
            if (!Permissions.CanView) return ServiceResult<Specialization>.Forbidden();
            var item = await Db.Specializations.AsNoTracking().Include(s => s.Profile).ThenInclude(p => p!.EducationTrack)
                .FirstOrDefaultAsync(s => s.Id == id);
            return item == null ? ServiceResult<Specialization>.NotFound() : ServiceResult<Specialization>.Ok(item);
        }

        public async Task<ServiceResult<int>> CreateAsync(SpecializationInput input)
        {
            if (!Permissions.CanManage) return ServiceResult<int>.Forbidden();
            input.Normalize();
            return await InTx(async () =>
            {
                var invalid = await CheckAsync(null, input, true);
                if (invalid != null) return ServiceResult<int>.From(invalid);
                var item = new Specialization { ProfileId = input.ProfileId!.Value, ShortName = input.ShortName };
                Created(item, input.DisplayOrder, await NextOrderAsync(Db.Specializations.Where(s => s.ProfileId == input.ProfileId)));
                Catalog.Apply(input, item);
                Db.Specializations.Add(item);
                await Db.SaveChangesAsync();
                return ServiceResult<int>.Ok(item.Id);
            }, InstitutionTx.Conflict<int>);
        }

        public async Task<ServiceResult> UpdateAsync(int id, SpecializationInput input, byte[]? rowVersion)
        {
            if (!Permissions.CanManage) return ServiceResult.Forbidden();
            input.Normalize();
            return await InTx(async () =>
            {
                var item = await Db.Specializations.FirstOrDefaultAsync(s => s.Id == id);
                if (item == null) return ServiceResult.NotFound();
                if (Stale(rowVersion, item)) return InstitutionTx.Conflict();
                var invalid = await CheckAsync(id, input, item.IsActive);
                if (invalid != null) return invalid;
                item.ProfileId = input.ProfileId!.Value;
                item.ShortName = input.ShortName;
                Catalog.Apply(input, item);
                Updated(item);
                await Db.SaveChangesAsync();
                return ServiceResult.Ok();
            }, InstitutionTx.Conflict);
        }

        public async Task<ServiceResult> ActivateAsync(int id)
        {
            if (!Permissions.CanManage) return ServiceResult.Forbidden();
            return await InTx(async () =>
            {
                var item = await Db.Specializations.AsNoTracking().Include(s => s.Profile).FirstOrDefaultAsync(s => s.Id == id);
                if (item == null) return ServiceResult.NotFound();
                if (!item.Profile!.IsActive)
                    return ServiceResult.Fail(ServiceErrorKind.Conflict, "The profile of the specialization is inactive. Activate the profile first.");
                await SetActiveAsync(Db.Specializations.Where(s => s.Id == id), true);
                return ServiceResult.Ok();
            }, InstitutionTx.Conflict);
        }

        public async Task<ServiceResult> DeactivateAsync(int id)
        {
            if (!Permissions.CanManage) return ServiceResult.Forbidden();
            return await SetActiveAsync(Db.Specializations.Where(s => s.Id == id), false) == 0 ? ServiceResult.NotFound() : ServiceResult.Ok();
        }

        public async Task<ServiceResult> DeleteAsync(int id)
        {
            if (!Permissions.CanManage) return ServiceResult.Forbidden();
            var item = await Db.Specializations.FirstOrDefaultAsync(s => s.Id == id);
            return item == null ? ServiceResult.NotFound() : await RemoveAsync(item);
        }

        private async Task<ServiceResult?> CheckAsync(int? id, SpecializationInput input, bool active)
        {
            var profile = await Db.Profiles.AsNoTracking().FirstOrDefaultAsync(p => p.Id == input.ProfileId);
            if (profile == null) return ServiceResult.Fail(ServiceErrorKind.Validation, "Choose the profile from the list.", "ProfileId");
            if (active && !profile.IsActive)
                return ServiceResult.Fail(ServiceErrorKind.Validation, "The profile is inactive. Choose an active profile.", "ProfileId");
            if (await Db.Specializations.AnyAsync(s => s.Id != id && s.Code == input.Code)) return DuplicateCode();
            if (await Db.Specializations.AnyAsync(s => s.Id != id && s.ProfileId == input.ProfileId && s.Name == input.Name))
                return DuplicateName();
            return null;
        }
    }

    public class StudyRegimeService : StructureServiceBase, IStudyRegimeService
    {
        public StudyRegimeService(ApplicationDbContext db, ITenantContext tenant) : base(db, tenant) { }

        public async Task<ServiceResult<IReadOnlyList<StudyRegimeListItem>>> ListAsync()
        {
            if (!Permissions.CanView) return ServiceResult<IReadOnlyList<StudyRegimeListItem>>.Forbidden();
            var items = await Db.StudyRegimes.AsNoTracking()
                .OrderBy(r => r.DisplayOrder).ThenBy(r => r.Name)
                .Select(r => new StudyRegimeListItem(r.Id, r.Code, r.Name, r.Description, r.DisplayOrder, r.IsActive))
                .ToListAsync();
            return ServiceResult<IReadOnlyList<StudyRegimeListItem>>.Ok(items);
        }

        public async Task<ServiceResult<StudyRegime>> GetAsync(int id)
        {
            if (!Permissions.CanView) return ServiceResult<StudyRegime>.Forbidden();
            var item = await Db.StudyRegimes.AsNoTracking().FirstOrDefaultAsync(r => r.Id == id);
            return item == null ? ServiceResult<StudyRegime>.NotFound() : ServiceResult<StudyRegime>.Ok(item);
        }

        public async Task<ServiceResult<int>> CreateAsync(StudyRegimeInput input)
        {
            if (!Permissions.CanManage) return ServiceResult<int>.Forbidden();
            input.Normalize();
            return await InTx(async () =>
            {
                var invalid = await CheckAsync(null, input);
                if (invalid != null) return ServiceResult<int>.From(invalid);
                var item = new StudyRegime();
                Created(item, input.DisplayOrder, await NextOrderAsync(Db.StudyRegimes));
                Catalog.Apply(input, item);
                Db.StudyRegimes.Add(item);
                await Db.SaveChangesAsync();
                return ServiceResult<int>.Ok(item.Id);
            }, InstitutionTx.Conflict<int>);
        }

        public async Task<ServiceResult> UpdateAsync(int id, StudyRegimeInput input, byte[]? rowVersion)
        {
            if (!Permissions.CanManage) return ServiceResult.Forbidden();
            input.Normalize();
            return await InTx(async () =>
            {
                var item = await Db.StudyRegimes.FirstOrDefaultAsync(r => r.Id == id);
                if (item == null) return ServiceResult.NotFound();
                if (Stale(rowVersion, item)) return InstitutionTx.Conflict();
                var invalid = await CheckAsync(id, input);
                if (invalid != null) return invalid;
                Catalog.Apply(input, item);
                Updated(item);
                await Db.SaveChangesAsync();
                return ServiceResult.Ok();
            }, InstitutionTx.Conflict);
        }

        public async Task<ServiceResult> SetActiveAsync(int id, bool isActive)
        {
            if (!Permissions.CanManage) return ServiceResult.Forbidden();
            return await SetActiveAsync(Db.StudyRegimes.Where(r => r.Id == id), isActive) == 0 ? ServiceResult.NotFound() : ServiceResult.Ok();
        }

        public async Task<ServiceResult> DeleteAsync(int id)
        {
            if (!Permissions.CanManage) return ServiceResult.Forbidden();
            var item = await Db.StudyRegimes.FirstOrDefaultAsync(r => r.Id == id);
            return item == null ? ServiceResult.NotFound() : await RemoveAsync(item);
        }

        private async Task<ServiceResult?> CheckAsync(int? id, StudyRegimeInput input)
        {
            if (await Db.StudyRegimes.AnyAsync(r => r.Id != id && r.Code == input.Code)) return DuplicateCode();
            if (await Db.StudyRegimes.AnyAsync(r => r.Id != id && r.Name == input.Name)) return DuplicateName();
            return null;
        }
    }
}
