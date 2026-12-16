using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using DocumentPortal.Data;
using DocumentPortal.Models.Teachers;
using DocumentPortal.Services.Tenancy;
using DocumentPortal.ViewModels.Teachers;
using Microsoft.EntityFrameworkCore;

namespace DocumentPortal.Services.Teachers
{
    public sealed record TeacherSubjectColumn(int SubjectId, string Code, string Name, string Abbreviation, string Color, bool IsActive, int TeacherCount);

    /// <summary>One teacher of the matrix; Cells maps the associated subjects to "is primary".</summary>
    public sealed record TeacherSubjectRow(
        int TeacherInstitutionId, string ShortCode, string DisplayName, string FullName, string Color, bool IsActive,
        IReadOnlyDictionary<int, bool> Cells);

    public sealed record TeacherSubjectMatrix(IReadOnlyList<TeacherSubjectColumn> Columns, IReadOnlyList<TeacherSubjectRow> Rows);

    /// <summary>Outcome of a matrix save: errors by teacher (TeacherInstitutionId as text).</summary>
    public sealed record TeacherSubjectsSaveResult(ServiceResult Result, IReadOnlyDictionary<string, string> RowErrors)
    {
        public bool Succeeded => Result.Succeeded;
    }

    public interface ITeacherSubjectsService
    {
        TeacherPermissions Permissions { get; }

        /// <summary>Columns: the active subjects, plus the inactive ones still associated. Rows: all the teachers of the institution.</summary>
        Task<ServiceResult<TeacherSubjectMatrix>> GetMatrixAsync();

        /// <summary>Saves the changed rows in one transaction (all or nothing). A new primary subject demotes the old one.</summary>
        Task<TeacherSubjectsSaveResult> SaveAsync(TeacherSubjectsSaveInput input);
    }

    public class TeacherSubjectsService : ITeacherSubjectsService
    {
        private readonly ApplicationDbContext _db;
        private readonly ITenantContext _tenant;

        public TeacherSubjectsService(ApplicationDbContext db, ITenantContext tenant)
        {
            _db = db;
            _tenant = tenant;
        }

        public TeacherPermissions Permissions => TeacherPermissions.For(_tenant);

        public async Task<ServiceResult<TeacherSubjectMatrix>> GetMatrixAsync()
        {
            if (!Permissions.CanView) return ServiceResult<TeacherSubjectMatrix>.Forbidden();
            var links = await _db.TeacherSubjects.AsNoTracking().Where(s => s.IsActive)
                .Select(s => new { s.TeacherInstitutionId, s.SubjectId, s.IsPrimary }).ToListAsync();
            var used = links.Select(l => l.SubjectId).ToHashSet();
            var counts = links.GroupBy(l => l.SubjectId).ToDictionary(g => g.Key, g => g.Count());
            var columns = (await _db.Subjects.AsNoTracking()
                    .Where(s => s.IsActive || used.Contains(s.Id))
                    .OrderBy(s => s.DisplayOrder).ThenBy(s => s.Name)
                    .ToListAsync())
                .Select(s => new TeacherSubjectColumn(s.Id, s.Code, s.Name, s.Abbreviation, s.Color, s.IsActive, counts.GetValueOrDefault(s.Id)))
                .ToList();
            var byTeacher = links.GroupBy(l => l.TeacherInstitutionId).ToDictionary(g => g.Key, g => g.ToDictionary(l => l.SubjectId, l => l.IsPrimary));
            var rows = await _db.TeacherInstitutions.AsNoTracking()
                .OrderBy(t => t.Teacher!.LastName).ThenBy(t => t.Teacher!.FirstName).ThenBy(t => t.ShortCode)
                .Select(t => new { t.Id, t.ShortCode, t.DisplayName, t.Teacher!.LastName, t.Teacher.FirstName, t.Color, t.IsActive })
                .ToListAsync();
            return ServiceResult<TeacherSubjectMatrix>.Ok(new TeacherSubjectMatrix(columns, rows.Select(t =>
                new TeacherSubjectRow(t.Id, t.ShortCode, t.DisplayName, $"{t.LastName} {t.FirstName}", t.Color, t.IsActive,
                    byTeacher.GetValueOrDefault(t.Id) ?? new Dictionary<int, bool>())).ToList()));
        }

        public async Task<TeacherSubjectsSaveResult> SaveAsync(TeacherSubjectsSaveInput input)
        {
            var errors = new Dictionary<string, string>();
            if (!Permissions.CanManage) return new TeacherSubjectsSaveResult(ServiceResult.Forbidden(), errors);
            var rows = input.Rows ?? new List<TeacherSubjectsRowInput>();
            if (rows.Count == 0) return new TeacherSubjectsSaveResult(ServiceResult.Ok(), errors);

            var institutionId = _tenant.InstitutionId!.Value;
            var result = await InstitutionTx.RunAsync(_db, institutionId, async () =>
            {
                _db.ChangeTracker.Clear(); // start from the database state, not from entities tracked earlier
                var ids = rows.Select(r => r.TeacherInstitutionId).Distinct().ToList();
                var teachers = await _db.TeacherInstitutions.Include(t => t.Subjects)
                    .Where(t => ids.Contains(t.Id)).ToDictionaryAsync(t => t.Id);
                // Subjects of the active institution (query filter).
                var subjects = await _db.Subjects.AsNoTracking().ToDictionaryAsync(s => s.Id, s => s.IsActive);
                var now = DateTime.UtcNow;
                var promote = new List<TeacherSubject>();

                foreach (var row in rows)
                {
                    var key = row.TeacherInstitutionId.ToString();
                    if (errors.ContainsKey(key)) continue;
                    if (rows.Count(r => r.TeacherInstitutionId == row.TeacherInstitutionId) > 1) { errors[key] = "The row was sent twice."; continue; }
                    if (!teachers.TryGetValue(row.TeacherInstitutionId, out var teacher)) { errors[key] = "The requested item was not found."; continue; }
                    var decided = (row.SubjectIds ?? new()).ToHashSet();
                    var associated = (row.Associated ?? new()).ToHashSet();
                    if (decided.Any(s => !subjects.ContainsKey(s)) || associated.Any(s => !decided.Contains(s)))
                    {
                        errors[key] = "Choose the subjects from the list.";
                        continue;
                    }
                    if (row.PrimarySubjectId != null && !associated.Contains(row.PrimarySubjectId.Value))
                    {
                        errors[key] = "The primary subject must be one of the associated subjects.";
                        continue;
                    }
                    var current = teacher.Subjects;
                    if (associated.Any(s => !subjects[s] && current.All(c => c.SubjectId != s || !c.IsActive)))
                    {
                        errors[key] = "Inactive subjects cannot be associated.";
                        continue;
                    }

                    foreach (var link in current.Where(c => decided.Contains(c.SubjectId) && !associated.Contains(c.SubjectId)).ToList())
                        _db.TeacherSubjects.Remove(link);
                    foreach (var subjectId in associated)
                    {
                        var link = current.FirstOrDefault(c => c.SubjectId == subjectId);
                        if (link == null)
                        {
                            link = new TeacherSubject
                            {
                                TeacherInstitutionId = teacher.Id, SubjectId = subjectId, InstitutionId = institutionId,
                                IsActive = true, CreatedAt = now, CreatedByUserId = _tenant.UserId
                            };
                            _db.TeacherSubjects.Add(link);
                        }
                        else if (!link.IsActive)
                        {
                            link.IsActive = true;
                            link.UpdatedAt = now;
                            link.UpdatedByUserId = _tenant.UserId;
                        }
                        if (subjectId == row.PrimarySubjectId && !link.IsPrimary) promote.Add(link);
                    }
                    // A new primary demotes the old one; without a primary in the row, the primaries among its columns are demoted.
                    foreach (var link in current.Where(c => c.IsPrimary && c.SubjectId != row.PrimarySubjectId
                                                            && (row.PrimarySubjectId != null || decided.Contains(c.SubjectId))))
                    {
                        link.IsPrimary = false;
                        link.UpdatedAt = now;
                        link.UpdatedByUserId = _tenant.UserId;
                    }
                }

                if (errors.Count > 0)
                    return ServiceResult.Fail(ServiceErrorKind.Validation, "Some rows could not be saved. Correct the highlighted rows and try again.");
                // Demotions first, then the new primaries (one active primary per teacher at any moment).
                await _db.SaveChangesAsync();
                foreach (var link in promote)
                {
                    link.IsPrimary = true;
                    link.UpdatedAt = now;
                    link.UpdatedByUserId = _tenant.UserId;
                }
                if (promote.Count > 0) await _db.SaveChangesAsync();
                return ServiceResult.Ok();
            }, InstitutionTx.Conflict);
            return new TeacherSubjectsSaveResult(result, errors);
        }
    }
}
