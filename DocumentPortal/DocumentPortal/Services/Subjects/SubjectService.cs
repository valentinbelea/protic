using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using DocumentPortal.Data;
using DocumentPortal.Data.Configurations.Subjects;
using DocumentPortal.Models.Subjects;
using DocumentPortal.Services.Institutions;
using DocumentPortal.Services.Tenancy;
using DocumentPortal.ViewModels.Subjects;
using Microsoft.EntityFrameworkCore;

namespace DocumentPortal.Services.Subjects
{
    public sealed record ActivityBadge(int Id, string Abbreviation, string Name, bool IsActive);

    /// <summary>Room type of a subject's rules; the strongest level over its rule sets.</summary>
    public sealed record RoomTypeBadge(int RoomTypeId, string Name, string Color, RoomRequirementLevel Level, bool RequiresEquippedSeat);

    public sealed record SubjectListItem(
        int Id, string Code, string Name, string Abbreviation, string? Description, DifficultyLevel Difficulty, string Color,
        int DisplayOrder, bool IsActive, IReadOnlyList<ActivityBadge> Activities, IReadOnlyList<RoomTypeBadge> RoomTypes, int Rules)
    {
        public bool HasActiveActivity => Activities.Any(a => a.IsActive);
    }

    public sealed record SubjectSummary(int Active, int Inactive, int WithoutRules, int WithoutActiveActivity);

    public sealed record SubjectListResult(IReadOnlyList<SubjectListItem> Items, SubjectSummary Summary);

    public interface ISubjectService
    {
        SubjectPermissions Permissions { get; }

        Task<ServiceResult<SubjectListResult>> ListAsync(SubjectFilter filter);
        Task<ServiceResult<Subject>> GetAsync(int id);
        /// <summary>A pastel color not yet used by the subjects of the institution (the palette repeats when all are used).</summary>
        Task<string> SuggestColorAsync();
        /// <summary>
        /// Creates a subject with its activity types. With <paramref name="copyRulesFrom"/>, the room rules of that
        /// subject are copied too (general rules and those of the activities kept).
        /// </summary>
        Task<ServiceResult<int>> CreateAsync(SubjectInput input, int? copyRulesFrom = null);
        /// <summary>Activity types removed from the subject lose their specific room rules.</summary>
        Task<ServiceResult> UpdateAsync(int id, SubjectInput input, byte[]? rowVersion);
        /// <summary>Refused while the subject has no active activity type.</summary>
        Task<ServiceResult> ActivateAsync(int id);
        Task<ServiceResult> DeactivateAsync(int id);
        /// <summary>Deletes the subject with its activities and room rules; refused once other data uses it.</summary>
        Task<ServiceResult> DeleteAsync(int id);
    }

    public class SubjectService : ISubjectService
    {
        private readonly ApplicationDbContext _db;
        private readonly ITenantContext _tenant;

        public SubjectService(ApplicationDbContext db, ITenantContext tenant)
        {
            _db = db;
            _tenant = tenant;
        }

        public SubjectPermissions Permissions => SubjectPermissions.For(_tenant);

        /// <summary>Light colors that keep the text readable, used for new subjects.</summary>
        public static readonly IReadOnlyList<string> Palette = new[]
        {
            "#DCE8FB", "#D6F0EE", "#F6DCEB", "#E4DDF7", "#DDF1D9", "#FFE2C7", "#E8F3C9", "#FFF1B8",
            "#EBDCCB", "#F8D7D3", "#D3ECF8", "#F1E4FA", "#FCE5D4", "#DFF3E8", "#F4EDC9", "#E2E6F5",
            "#FADADD", "#D9F2F2", "#EFE0D0", "#E6F4D7", "#F7E1F0", "#DDE4F0", "#FFEBD1", "#E0EEDB"
        };

        public async Task<ServiceResult<SubjectListResult>> ListAsync(SubjectFilter filter)
        {
            if (!Permissions.CanView) return ServiceResult<SubjectListResult>.Forbidden();
            var subjects = await _db.Subjects.AsNoTracking()
                .Include(s => s.ActivityTypes).ThenInclude(a => a.ActivityType)
                .Include(s => s.RoomRequirements).ThenInclude(r => r.RoomType)
                .OrderBy(s => s.DisplayOrder).ThenBy(s => s.Name)
                .ToListAsync();

            var items = subjects.Select(ToItem).ToList();
            var summary = new SubjectSummary(
                items.Count(i => i.IsActive), items.Count(i => !i.IsActive),
                items.Count(i => i.IsActive && i.Rules == 0), items.Count(i => i.IsActive && !i.HasActiveActivity));

            IEnumerable<SubjectListItem> q = items;
            if (!string.IsNullOrWhiteSpace(filter.Search))
            {
                var term = filter.Search.Trim();
                q = q.Where(i => i.Code.Contains(term, StringComparison.OrdinalIgnoreCase)
                                 || i.Name.Contains(term, StringComparison.OrdinalIgnoreCase)
                                 || i.Abbreviation.Contains(term, StringComparison.OrdinalIgnoreCase));
            }
            if (filter.ActivityTypeId != null) q = q.Where(i => i.Activities.Any(a => a.Id == filter.ActivityTypeId));
            if (filter.RoomTypeId != null) q = q.Where(i => i.RoomTypes.Any(r => r.RoomTypeId == filter.RoomTypeId));
            if (filter.Difficulty != null) q = q.Where(i => (int)i.Difficulty == filter.Difficulty);
            if (filter.Status == "active") q = q.Where(i => i.IsActive);
            else if (filter.Status == "inactive") q = q.Where(i => !i.IsActive);
            if (filter.WithoutRules) q = q.Where(i => i.Rules == 0);
            return ServiceResult<SubjectListResult>.Ok(new SubjectListResult(q.ToList(), summary));
        }

        private static SubjectListItem ToItem(Subject s) => new(
            s.Id, s.Code, s.Name, s.Abbreviation, s.Description, s.DifficultyLevel, s.Color, s.DisplayOrder, s.IsActive,
            s.ActivityTypes.Select(a => a.ActivityType!)
                .OrderBy(a => a.DisplayOrder).ThenBy(a => a.Name)
                .Select(a => new ActivityBadge(a.Id, a.Abbreviation, a.Name, a.IsActive)).ToList(),
            s.RoomRequirements.GroupBy(r => r.RoomTypeId)
                .Select(g => new RoomTypeBadge(g.Key, g.First().RoomType!.Name, g.First().RoomType!.Color,
                    g.Min(r => r.Level), g.Any(r => r.RequiresEquippedSeat)))
                .OrderBy(b => b.Level).ThenBy(b => b.Name).ToList(),
            s.RoomRequirements.Count);

        public async Task<ServiceResult<Subject>> GetAsync(int id)
        {
            if (!Permissions.CanView) return ServiceResult<Subject>.Forbidden();
            var subject = await _db.Subjects.AsNoTracking().Include(s => s.ActivityTypes).FirstOrDefaultAsync(s => s.Id == id);
            return subject == null ? ServiceResult<Subject>.NotFound() : ServiceResult<Subject>.Ok(subject);
        }

        public async Task<string> SuggestColorAsync()
        {
            var used = await _db.Subjects.Select(s => s.Color).ToListAsync();
            return Palette.FirstOrDefault(c => !used.Contains(c, StringComparer.OrdinalIgnoreCase)) ?? Palette[used.Count % Palette.Count];
        }

        public async Task<ServiceResult<int>> CreateAsync(SubjectInput input, int? copyRulesFrom = null)
        {
            if (!Permissions.CanManageSubjects) return ServiceResult<int>.Forbidden();
            input.Normalize();
            var institutionId = _tenant.InstitutionId!.Value;
            return await InstitutionTx.RunAsync(_db, institutionId, async () =>
            {
                _db.ChangeTracker.Clear(); // start from the database state, not from entities tracked earlier
                var invalid = await CheckAsync(null, input, mustHaveActive: true);
                if (invalid != null) return ServiceResult<int>.From(invalid);
                Subject? source = null;
                if (copyRulesFrom != null)
                {
                    source = await _db.Subjects.AsNoTracking().Include(s => s.RoomRequirements).FirstOrDefaultAsync(s => s.Id == copyRulesFrom);
                    if (source == null) return ServiceResult<int>.NotFound();
                }

                var now = DateTime.UtcNow;
                var subject = new Subject
                {
                    InstitutionId = institutionId, IsActive = true, CreatedAt = now, CreatedByUserId = _tenant.UserId,
                    DisplayOrder = input.DisplayOrder ?? await NextOrderAsync()
                };
                Apply(input, subject);
                foreach (var activityTypeId in input.ActivityTypeIds)
                    subject.ActivityTypes.Add(new SubjectActivityType
                    {
                        InstitutionId = institutionId, ActivityTypeId = activityTypeId, CreatedAt = now, CreatedByUserId = _tenant.UserId
                    });
                _db.Subjects.Add(subject);
                await _db.SaveChangesAsync();

                if (source != null)
                {
                    // Copy of the source rules, for the general set and for the activities the copy keeps.
                    foreach (var r in source.RoomRequirements.Where(r => r.ActivityTypeId == null || input.ActivityTypeIds.Contains(r.ActivityTypeId.Value)))
                        _db.SubjectRoomRequirements.Add(new SubjectRoomRequirement
                        {
                            InstitutionId = institutionId, SubjectId = subject.Id, ActivityTypeId = r.ActivityTypeId, RoomTypeId = r.RoomTypeId,
                            Level = r.Level, RequiresEquippedSeat = r.RequiresEquippedSeat, CreatedAt = now, CreatedByUserId = _tenant.UserId
                        });
                    await _db.SaveChangesAsync();
                }
                return ServiceResult<int>.Ok(subject.Id);
            }, InstitutionTx.Conflict<int>);
        }

        public async Task<ServiceResult> UpdateAsync(int id, SubjectInput input, byte[]? rowVersion)
        {
            if (!Permissions.CanManageSubjects) return ServiceResult.Forbidden();
            input.Normalize();
            return await InstitutionTx.RunAsync(_db, _tenant.InstitutionId!.Value, async () =>
            {
                _db.ChangeTracker.Clear(); // start from the database state, not from entities tracked earlier
                var subject = await _db.Subjects.Include(s => s.ActivityTypes).FirstOrDefaultAsync(s => s.Id == id);
                if (subject == null) return ServiceResult.NotFound();
                if (rowVersion != null && !rowVersion.SequenceEqual(subject.RowVersion)) return InstitutionTx.Conflict();
                var invalid = await CheckAsync(id, input, mustHaveActive: subject.IsActive);
                if (invalid != null) return invalid;

                var now = DateTime.UtcNow;
                var removed = subject.ActivityTypes.Where(a => !input.ActivityTypeIds.Contains(a.ActivityTypeId)).Select(a => a.ActivityTypeId).ToList();
                if (removed.Count > 0)
                {
                    // The specific rules of the removed activities go first (they reference the association).
                    await _db.SubjectRoomRequirements
                        .Where(r => r.SubjectId == id && r.ActivityTypeId != null && removed.Contains(r.ActivityTypeId.Value))
                        .ExecuteDeleteAsync();
                    subject.ActivityTypes.RemoveAll(a => removed.Contains(a.ActivityTypeId));
                }
                foreach (var activityTypeId in input.ActivityTypeIds.Where(a => subject.ActivityTypes.All(x => x.ActivityTypeId != a)))
                    subject.ActivityTypes.Add(new SubjectActivityType
                    {
                        InstitutionId = subject.InstitutionId, ActivityTypeId = activityTypeId, CreatedAt = now, CreatedByUserId = _tenant.UserId
                    });
                Apply(input, subject);
                if (input.DisplayOrder != null) subject.DisplayOrder = input.DisplayOrder.Value;
                subject.UpdatedAt = now;
                subject.UpdatedByUserId = _tenant.UserId;
                await _db.SaveChangesAsync();
                return ServiceResult.Ok();
            }, InstitutionTx.Conflict);
        }

        public async Task<ServiceResult> ActivateAsync(int id)
        {
            if (!Permissions.CanManageSubjects) return ServiceResult.Forbidden();
            return await InstitutionTx.RunAsync(_db, _tenant.InstitutionId!.Value, async () =>
            {
                _db.ChangeTracker.Clear(); // start from the database state, not from entities tracked earlier
                if (!await _db.Subjects.AnyAsync(s => s.Id == id)) return ServiceResult.NotFound();
                if (!await _db.SubjectActivityTypes.AnyAsync(a => a.SubjectId == id && a.ActivityType!.IsActive))
                    return ServiceResult.Fail(ServiceErrorKind.Conflict,
                        "An active subject needs at least one active activity type. Edit the subject and choose one first.");
                await SetActiveAsync(id, true);
                return ServiceResult.Ok();
            }, InstitutionTx.Conflict);
        }

        public async Task<ServiceResult> DeactivateAsync(int id)
        {
            if (!Permissions.CanManageSubjects) return ServiceResult.Forbidden();
            return await SetActiveAsync(id, false) == 0 ? ServiceResult.NotFound() : ServiceResult.Ok();
        }

        private Task<int> SetActiveAsync(int id, bool isActive)
        {
            var now = DateTime.UtcNow;
            var userId = _tenant.UserId;
            return _db.Subjects.Where(s => s.Id == id).ExecuteUpdateAsync(s => s.SetProperty(x => x.IsActive, isActive)
                .SetProperty(x => x.UpdatedAt, now).SetProperty(x => x.UpdatedByUserId, userId));
        }

        public async Task<ServiceResult> DeleteAsync(int id)
        {
            if (!Permissions.CanManageSubjects) return ServiceResult.Forbidden();
            return await InstitutionTx.RunAsync(_db, _tenant.InstitutionId!.Value, async () =>
            {
                _db.ChangeTracker.Clear(); // start from the database state, not from entities tracked earlier
                var subject = await _db.Subjects.FirstOrDefaultAsync(s => s.Id == id);
                if (subject == null) return ServiceResult.NotFound();
                await _db.SubjectRoomRequirements.Where(r => r.SubjectId == id).ExecuteDeleteAsync();
                await _db.SubjectActivityTypes.Where(a => a.SubjectId == id).ExecuteDeleteAsync();
                _db.Subjects.Remove(subject);
                try
                {
                    await _db.SaveChangesAsync();
                }
                catch (DbUpdateException ex) when (!DbErrors.IsConcurrencyConflict(ex))
                {
                    // Later stages (teachers, curricula) reference subjects with restrictive keys.
                    return ServiceResult.Fail(ServiceErrorKind.Conflict, "The subject is used and cannot be deleted. Deactivate it instead.");
                }
                return ServiceResult.Ok();
            }, InstitutionTx.Conflict);
        }

        private async Task<int> NextOrderAsync()
        {
            var max = await _db.Subjects.MaxAsync(s => (int?)s.DisplayOrder) ?? 0;
            return Math.Min(max + 10, SubjectLimits.MaxDisplayOrder);
        }

        private async Task<ServiceResult?> CheckAsync(int? id, SubjectInput input, bool mustHaveActive)
        {
            if (await _db.Subjects.AnyAsync(s => s.Id != id && s.Code == input.Code))
                return ServiceResult.Fail(ServiceErrorKind.Validation, "A subject with this code already exists.", "Code");
            if (await _db.Subjects.AnyAsync(s => s.Id != id && s.Name == input.Name))
                return ServiceResult.Fail(ServiceErrorKind.Validation, "A subject with this name already exists.", "Name");
            // The query filter keeps the system types and the own types of the active institution.
            var types = await _db.ActivityTypes.AsNoTracking().Where(t => input.ActivityTypeIds.Contains(t.Id)).ToListAsync();
            if (types.Count != input.ActivityTypeIds.Count)
                return ServiceResult.Fail(ServiceErrorKind.Validation, "Choose the activity types from the list.", "ActivityTypeIds");
            if (mustHaveActive && !types.Any(t => t.IsActive))
                return ServiceResult.Fail(ServiceErrorKind.Validation, "Choose at least one active activity type.", "ActivityTypeIds");
            return null;
        }

        private static void Apply(SubjectInput input, Subject subject)
        {
            subject.Code = input.Code;
            subject.Name = input.Name;
            subject.Abbreviation = input.Abbreviation;
            subject.Description = input.Description;
            subject.DifficultyLevel = (DifficultyLevel)input.DifficultyLevel!.Value;
            subject.Color = input.Color;
        }
    }
}
