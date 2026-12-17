using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using DocumentPortal.Data;
using DocumentPortal.Data.Configurations.Curriculum;
using DocumentPortal.Models.Curriculum;
using DocumentPortal.Services.Institutions;
using DocumentPortal.Services.Tenancy;
using DocumentPortal.ViewModels.Curriculum;
using Microsoft.EntityFrameworkCore;

namespace DocumentPortal.Services.Curriculum
{
    public sealed record MappingEntry(int LocalId, string Code, string Name, bool IsActive, int? StandardId, string? StandardCode,
        string? StandardName, MappingStatus Status, int? Suggested);

    public sealed class MappingPage
    {
        public StandardKind Kind { get; init; }
        public IReadOnlyList<MappingEntry> Rows { get; init; } = Array.Empty<MappingEntry>();
        public IReadOnlyList<StandardNomenclatureItem> Standard { get; init; } = Array.Empty<StandardNomenclatureItem>();
        public bool CanManage { get; init; }
        public static readonly StandardKind[] Kinds =
            { StandardKind.Cycle, StandardKind.Track, StandardKind.Profile, StandardKind.Specialization, StandardKind.StudyRegime, StandardKind.Subject };
    }

    /// <summary>Associations between the own nomenclature of the institution and the standard elements (one to one).</summary>
    public interface IStandardMappingService
    {
        Task<ServiceResult<MappingPage>> GetAsync(StandardKind kind);
        Task<ServiceResult<int>> SaveAsync(MappingsInput input);
    }

    public class StandardMappingService : IStandardMappingService
    {
        private readonly ApplicationDbContext _db;
        private readonly ITenantContext _tenant;

        public StandardMappingService(ApplicationDbContext db, ITenantContext tenant)
        {
            _db = db;
            _tenant = tenant;
        }

        private async Task<List<(int Id, string Code, string Name, bool Active, int? Std)>> LocalsAsync(StandardKind kind) => kind switch
        {
            StandardKind.Cycle => (await _db.EducationCycles.AsNoTracking().OrderBy(x => x.DisplayOrder).Select(x => new { x.Id, x.Code, x.Name, x.IsActive, x.StandardItemId }).ToListAsync())
                .Select(x => (x.Id, x.Code, x.Name, x.IsActive, x.StandardItemId)).ToList(),
            StandardKind.Track => (await _db.EducationTracks.AsNoTracking().OrderBy(x => x.DisplayOrder).Select(x => new { x.Id, x.Code, x.Name, x.IsActive, x.StandardItemId }).ToListAsync())
                .Select(x => (x.Id, x.Code, x.Name, x.IsActive, x.StandardItemId)).ToList(),
            StandardKind.Profile => (await _db.Profiles.AsNoTracking().OrderBy(x => x.DisplayOrder).Select(x => new { x.Id, x.Code, x.Name, x.IsActive, x.StandardItemId }).ToListAsync())
                .Select(x => (x.Id, x.Code, x.Name, x.IsActive, x.StandardItemId)).ToList(),
            StandardKind.Specialization => (await _db.Specializations.AsNoTracking().OrderBy(x => x.DisplayOrder).Select(x => new { x.Id, x.Code, x.Name, x.IsActive, x.StandardItemId }).ToListAsync())
                .Select(x => (x.Id, x.Code, x.Name, x.IsActive, x.StandardItemId)).ToList(),
            StandardKind.StudyRegime => (await _db.StudyRegimes.AsNoTracking().OrderBy(x => x.DisplayOrder).Select(x => new { x.Id, x.Code, x.Name, x.IsActive, x.StandardItemId }).ToListAsync())
                .Select(x => (x.Id, x.Code, x.Name, x.IsActive, x.StandardItemId)).ToList(),
            StandardKind.Subject => (await _db.Subjects.AsNoTracking().OrderBy(x => x.Name).Select(x => new { x.Id, x.Code, x.Name, x.IsActive, x.StandardItemId }).ToListAsync())
                .Select(x => (x.Id, x.Code, x.Name, x.IsActive, x.StandardItemId)).ToList(),
            _ => new()
        };

        public async Task<ServiceResult<MappingPage>> GetAsync(StandardKind kind)
        {
            var p = CurriculumPermissions.For(_tenant);
            if (!p.CanView) return ServiceResult<MappingPage>.Forbidden();
            if (!MappingPage.Kinds.Contains(kind)) kind = StandardKind.Subject;
            var std = await StandardLookup.LoadAsync(_db);
            var locals = await LocalsAsync(kind);
            var options = locals.Select(l => new LocalOption(l.Id, l.Code, l.Name, l.Active, null, l.Std)).ToList();
            var rows = locals.Select(l =>
            {
                var s = l.Std != null && std.ById.TryGetValue(l.Std.Value, out var x) ? x : null;
                // Unassociated elements: the standard element with the same code is offered when nothing else claims it.
                var byCode = s == null ? std.Find(kind, l.Code) : null;
                var suggested = byCode != null && options.All(o => o.StandardItemId != byCode.Id) ? byCode.Id : (int?)null;
                var status = s != null ? MappingStatus.PreviouslyMapped : suggested != null ? MappingStatus.AutoByCode : MappingStatus.Missing;
                return new MappingEntry(l.Id, l.Code, l.Name, l.Active, s?.Id, s?.Code, s?.Name, status, suggested);
            }).ToList();
            return ServiceResult<MappingPage>.Ok(new MappingPage { Kind = kind, Rows = rows, Standard = std.OfKind(kind).ToList(), CanManage = p.CanManage });
        }

        /// <summary>Saves the associations of one kind (only the rows sent); a standard element is associated with one element at most.</summary>
        public async Task<ServiceResult<int>> SaveAsync(MappingsInput input)
        {
            var p = CurriculumPermissions.For(_tenant);
            if (!p.CanManage || _tenant.InstitutionId == null) return ServiceResult<int>.Forbidden();
            if (!MappingPage.Kinds.Contains(input.Kind)) return ServiceResult<int>.NotFound();
            return await InstitutionTx.RunAsync(_db, _tenant.InstitutionId.Value, async () =>
            {
                _db.ChangeTracker.Clear();
                var std = await StandardLookup.LoadAsync(_db);
                var locals = await LocalsAsync(input.Kind);
                var desired = locals.ToDictionary(l => l.Id, l => l.Std);
                foreach (var r in input.Rows.Where(r => desired.ContainsKey(r.LocalId)))
                {
                    if (r.StandardId != null && (!std.ById.TryGetValue(r.StandardId.Value, out var s) || s.Kind != input.Kind))
                        return ServiceResult<int>.Fail(ServiceErrorKind.Validation, CurriculumMessages.LocalInvalid);
                    desired[r.LocalId] = r.StandardId;
                }
                var duplicate = desired.Values.Where(v => v != null).GroupBy(v => v).FirstOrDefault(g => g.Count() > 1);
                if (duplicate != null)
                    return ServiceResult<int>.Fail(ServiceErrorKind.Validation, new ServiceMessage(CurriculumMessages.MappingDuplicate, std.ById[duplicate.Key!.Value].Name));
                var changed = locals.Where(l => desired[l.Id] != l.Std).ToList();
                if (changed.Count == 0) return ServiceResult<int>.Ok(0);
                // Two passes so that moving an association between two elements never violates the unique index.
                foreach (var l in changed) await SetAsync(input.Kind, l.Id, null);
                await _db.SaveChangesAsync();
                foreach (var l in changed.Where(l => desired[l.Id] != null)) await SetAsync(input.Kind, l.Id, desired[l.Id]);
                await _db.SaveChangesAsync();
                return ServiceResult<int>.Ok(changed.Count);
            }, InstitutionTx.Conflict<int>);
        }

        private async Task SetAsync(StandardKind kind, int id, int? standardId)
        {
            switch (kind)
            {
                case StandardKind.Cycle: (await _db.EducationCycles.FirstAsync(x => x.Id == id)).StandardItemId = standardId; break;
                case StandardKind.Track: (await _db.EducationTracks.FirstAsync(x => x.Id == id)).StandardItemId = standardId; break;
                case StandardKind.Profile: (await _db.Profiles.FirstAsync(x => x.Id == id)).StandardItemId = standardId; break;
                case StandardKind.Specialization: (await _db.Specializations.FirstAsync(x => x.Id == id)).StandardItemId = standardId; break;
                case StandardKind.StudyRegime: (await _db.StudyRegimes.FirstAsync(x => x.Id == id)).StandardItemId = standardId; break;
                case StandardKind.Subject: (await _db.Subjects.FirstAsync(x => x.Id == id)).StandardItemId = standardId; break;
            }
        }
    }

    public sealed record StandardItemRow(StandardNomenclatureItem Item, string? ParentName, int Usage);

    /// <summary>Platform administration of the standard nomenclature, the curricular components and areas.</summary>
    public interface IStandardNomenclatureService
    {
        bool CanManage { get; }
        Task<IReadOnlyList<StandardItemRow>> ListAsync(StandardKind kind);
        Task<StandardNomenclatureItem?> GetAsync(int id);
        Task<IReadOnlyList<StandardNomenclatureItem>> ParentsAsync(StandardKind kind);
        Task<ServiceResult<int>> SaveAsync(int? id, StandardItemInput input);
        Task<ServiceResult> SetActiveAsync(int id, bool active);

        Task<IReadOnlyList<CurriculumCatalogEntry>> ListEntriesAsync(bool components);
        Task<CurriculumCatalogEntry?> GetEntryAsync(bool components, int id);
        Task<ServiceResult<int>> SaveEntryAsync(bool components, int? id, CatalogEntryInput input);
        Task<ServiceResult> SetEntryActiveAsync(bool components, int id, bool active);
    }

    public class StandardNomenclatureService : IStandardNomenclatureService
    {
        public const string CodeExists = "The code is already used.";
        public const string NameExists = "The name is already used.";
        public const string ParentRequired = "Choose the parent element.";
        public const string GradesRequired = "Give the interval of grades of the cycle (0–14).";

        private readonly ApplicationDbContext _db;
        private readonly ITenantContext _tenant;

        public StandardNomenclatureService(ApplicationDbContext db, ITenantContext tenant)
        {
            _db = db;
            _tenant = tenant;
        }

        public bool CanManage => _tenant.IsPlatformAdmin;

        public async Task<IReadOnlyList<StandardItemRow>> ListAsync(StandardKind kind)
        {
            var items = await _db.StandardNomenclatureItems.AsNoTracking().Include(i => i.Parent)
                .Where(i => i.Kind == kind).OrderBy(i => i.DisplayOrder).ThenBy(i => i.Name).ToListAsync();
            var usage = new Dictionary<int, int>();
            if (kind == StandardKind.Subject)
                usage = await _db.CurriculumTemplateItems.IgnoreQueryFilters().Where(i => i.StandardSubjectId != null)
                    .GroupBy(i => i.StandardSubjectId!.Value).Select(g => new { g.Key, Count = g.Count() }).ToDictionaryAsync(x => x.Key, x => x.Count);
            return items.Select(i => new StandardItemRow(i, i.Parent?.Name, usage.GetValueOrDefault(i.Id))).ToList();
        }

        public Task<StandardNomenclatureItem?> GetAsync(int id) => _db.StandardNomenclatureItems.AsNoTracking().FirstOrDefaultAsync(i => i.Id == id);

        public async Task<IReadOnlyList<StandardNomenclatureItem>> ParentsAsync(StandardKind kind)
        {
            var parentKind = kind switch { StandardKind.Profile => StandardKind.Track, StandardKind.Specialization => StandardKind.Profile, _ => (StandardKind?)null };
            if (parentKind == null) return Array.Empty<StandardNomenclatureItem>();
            return await _db.StandardNomenclatureItems.AsNoTracking().Where(i => i.Kind == parentKind).OrderBy(i => i.DisplayOrder).ToListAsync();
        }

        /// <summary>Creates or edits an element; the code (referred to by templates) is set only at creation.</summary>
        public async Task<ServiceResult<int>> SaveAsync(int? id, StandardItemInput input)
        {
            if (!CanManage) return ServiceResult<int>.Forbidden();
            var name = CurriculumText.Trim(input.Name);
            if (name == null || name.Length > CurriculumLimits.StandardName)
                return ServiceResult<int>.Fail(ServiceErrorKind.Validation, CurriculumMessages.NameRequired, nameof(StandardItemInput.Name));
            StandardNomenclatureItem item;
            if (id == null)
            {
                var code = CurriculumText.Code(input.Code) ?? "";
                if (code.Length == 0 || code.Length > CurriculumLimits.StandardCode || !CurriculumText.ValidCode(code))
                    return ServiceResult<int>.Fail(ServiceErrorKind.Validation, CurriculumMessages.CodeInvalid, nameof(StandardItemInput.Code));
                if (await _db.StandardNomenclatureItems.AnyAsync(i => i.Kind == input.Kind && i.Code == code))
                    return ServiceResult<int>.Fail(ServiceErrorKind.Validation, CodeExists, nameof(StandardItemInput.Code));
                item = new StandardNomenclatureItem { Kind = input.Kind, Code = code, CreatedAt = DateTime.UtcNow, CreatedByUserId = _tenant.UserId };
                _db.StandardNomenclatureItems.Add(item);
            }
            else
            {
                var found = await _db.StandardNomenclatureItems.FirstOrDefaultAsync(i => i.Id == id);
                if (found == null) return ServiceResult<int>.NotFound();
                item = found;
                if (!string.IsNullOrEmpty(input.RowVersion)) _db.Entry(item).Property(x => x.RowVersion).OriginalValue = Convert.FromBase64String(input.RowVersion);
                item.UpdatedAt = DateTime.UtcNow;
                item.UpdatedByUserId = _tenant.UserId;
            }
            if (item.Kind is StandardKind.Profile or StandardKind.Specialization)
            {
                var parentKind = item.Kind == StandardKind.Profile ? StandardKind.Track : StandardKind.Profile;
                if (input.ParentId == null || !await _db.StandardNomenclatureItems.AnyAsync(i => i.Id == input.ParentId && i.Kind == parentKind))
                    return ServiceResult<int>.Fail(ServiceErrorKind.Validation, ParentRequired, nameof(StandardItemInput.ParentId));
                item.ParentId = input.ParentId;
            }
            else item.ParentId = null;
            if (item.Kind == StandardKind.Cycle)
            {
                if (input.GradeFrom is null or > 14 || input.GradeTo is null or > 14 || input.GradeFrom > input.GradeTo)
                    return ServiceResult<int>.Fail(ServiceErrorKind.Validation, GradesRequired, nameof(StandardItemInput.GradeFrom));
                item.GradeFrom = input.GradeFrom;
                item.GradeTo = input.GradeTo;
            }
            else
            {
                item.GradeFrom = null;
                item.GradeTo = null;
            }
            item.Name = name;
            item.ShortName = CurriculumText.Trim(input.ShortName);
            item.Description = CurriculumText.Trim(input.Description);
            item.DisplayOrder = Math.Clamp(input.DisplayOrder ?? item.DisplayOrder, 0, CurriculumLimits.MaxDisplayOrder);
            try
            {
                await _db.SaveChangesAsync();
            }
            catch (Exception ex) when (DbErrors.IsUniqueViolation(ex) || DbErrors.IsConcurrencyConflict(ex))
            {
                return InstitutionTx.Conflict<int>();
            }
            return ServiceResult<int>.Ok(item.Id);
        }

        public async Task<ServiceResult> SetActiveAsync(int id, bool active)
        {
            if (!CanManage) return ServiceResult.Forbidden();
            var item = await _db.StandardNomenclatureItems.FirstOrDefaultAsync(i => i.Id == id);
            if (item == null) return ServiceResult.NotFound();
            item.IsActive = active;
            item.UpdatedAt = DateTime.UtcNow;
            item.UpdatedByUserId = _tenant.UserId;
            await _db.SaveChangesAsync();
            return ServiceResult.Ok();
        }

        private IQueryable<CurriculumCatalogEntry> Entries(bool components) =>
            components ? _db.CurriculumComponents : _db.CurriculumAreas;

        public async Task<IReadOnlyList<CurriculumCatalogEntry>> ListEntriesAsync(bool components) =>
            await Entries(components).AsNoTracking().OrderBy(e => e.DisplayOrder).ThenBy(e => e.Name).ToListAsync();

        public Task<CurriculumCatalogEntry?> GetEntryAsync(bool components, int id) =>
            Entries(components).AsNoTracking().FirstOrDefaultAsync(e => e.Id == id);

        public async Task<ServiceResult<int>> SaveEntryAsync(bool components, int? id, CatalogEntryInput input)
        {
            if (!CanManage) return ServiceResult<int>.Forbidden();
            var code = CurriculumText.Code(input.Code) ?? "";
            if (code.Length == 0 || code.Length > CurriculumLimits.EntryCode || !CurriculumText.ValidCode(code))
                return ServiceResult<int>.Fail(ServiceErrorKind.Validation, CurriculumMessages.CodeInvalid, nameof(CatalogEntryInput.Code));
            var name = CurriculumText.Trim(input.Name);
            if (name == null || name.Length > CurriculumLimits.EntryName)
                return ServiceResult<int>.Fail(ServiceErrorKind.Validation, CurriculumMessages.NameRequired, nameof(CatalogEntryInput.Name));
            if (await Entries(components).AnyAsync(e => e.Code == code && e.Id != id))
                return ServiceResult<int>.Fail(ServiceErrorKind.Validation, CodeExists, nameof(CatalogEntryInput.Code));
            if (await Entries(components).AnyAsync(e => e.Name == name && e.Id != id))
                return ServiceResult<int>.Fail(ServiceErrorKind.Validation, NameExists, nameof(CatalogEntryInput.Name));
            CurriculumCatalogEntry entry;
            if (id == null)
            {
                entry = components ? new CurriculumComponent() : new CurriculumArea();
                entry.CreatedAt = DateTime.UtcNow;
                entry.CreatedByUserId = _tenant.UserId;
                entry.DisplayOrder = (await Entries(components).MaxAsync(e => (int?)e.DisplayOrder) ?? 0) + 10;
                _db.Add(entry);
            }
            else
            {
                var found = await Entries(components).FirstOrDefaultAsync(e => e.Id == id);
                if (found == null) return ServiceResult<int>.NotFound();
                entry = found;
                if (!string.IsNullOrEmpty(input.RowVersion)) _db.Entry(entry).Property(x => x.RowVersion).OriginalValue = Convert.FromBase64String(input.RowVersion);
                entry.UpdatedAt = DateTime.UtcNow;
                entry.UpdatedByUserId = _tenant.UserId;
            }
            entry.Code = code;
            entry.Name = name;
            entry.Description = CurriculumText.Trim(input.Description);
            if (input.DisplayOrder != null) entry.DisplayOrder = Math.Clamp(input.DisplayOrder.Value, 0, CurriculumLimits.MaxDisplayOrder);
            try
            {
                await _db.SaveChangesAsync();
            }
            catch (Exception ex) when (DbErrors.IsUniqueViolation(ex) || DbErrors.IsConcurrencyConflict(ex))
            {
                return InstitutionTx.Conflict<int>();
            }
            return ServiceResult<int>.Ok(entry.Id);
        }

        public async Task<ServiceResult> SetEntryActiveAsync(bool components, int id, bool active)
        {
            if (!CanManage) return ServiceResult.Forbidden();
            var entry = await Entries(components).FirstOrDefaultAsync(e => e.Id == id);
            if (entry == null) return ServiceResult.NotFound();
            entry.IsActive = active;
            entry.UpdatedAt = DateTime.UtcNow;
            entry.UpdatedByUserId = _tenant.UserId;
            await _db.SaveChangesAsync();
            return ServiceResult.Ok();
        }
    }
}
