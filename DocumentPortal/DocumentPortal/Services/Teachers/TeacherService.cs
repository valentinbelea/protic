using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Text;
using System.Threading.Tasks;
using DocumentPortal.Data;
using DocumentPortal.Data.Configurations.Teachers;
using DocumentPortal.Models.SchoolYears;
using DocumentPortal.Models.Teachers;
using DocumentPortal.Services.Subjects;
using DocumentPortal.Services.Tenancy;
using DocumentPortal.ViewModels.Teachers;
using Microsoft.EntityFrameworkCore;

namespace DocumentPortal.Services.Teachers
{
    public sealed record TeacherSubjectBadge(int SubjectId, string Abbreviation, string Name, string Color, bool IsPrimary, bool SubjectActive);

    /// <summary>Yearly values as shown in the list; the contract values are null when they are hidden.</summary>
    public sealed record TeacherYearView(
        EmploymentType? EmploymentType, decimal? TeachingNormHours, decimal? MaxWeeklyHours, byte? MinDailyHours, byte? MaxDailyHours,
        byte? MaxGapsPerDay, byte? MaxGapsPerWeek, byte? DesiredFreeDays, bool IsActive);

    public sealed record TeacherListItem(
        int Id, int TeacherId, string ShortCode, string DisplayName, string LastName, string FirstName, string? Title,
        string? Email, string? Phone, string Color, bool IsActive, string? Notes, bool HasAccount, string? Username,
        bool IsShared, bool IsOwn, bool PrivateVisible, IReadOnlyList<TeacherSubjectBadge> Subjects, TeacherYearView? Year, bool HasNorm)
    {
        public string FullName => $"{LastName} {FirstName}";
        public bool HasSubjects => Subjects.Count > 0;
    }

    public sealed record TeacherSummary(int Active, int Inactive, int WithNorm, int WithoutNorm, int WithoutSubjects, decimal TotalNormHours);

    public sealed record SchoolYearInfo(int Id, string Name, SchoolYearStatus Status, byte WorkingDaysMask)
    {
        public bool IsClosed => Status == SchoolYearStatus.Closed;
        public int WorkingDayCount => TeacherYearRules.WorkingDayCount(WorkingDaysMask);
    }

    public sealed record TeacherListResult(IReadOnlyList<TeacherListItem> Items, TeacherSummary Summary, SchoolYearInfo? Year);

    /// <summary>A teacher of the institution, with the identity, the subjects and the settings of the requested year.</summary>
    public sealed record TeacherDetails(
        TeacherInstitution Membership, Teacher Teacher, IReadOnlyList<TeacherSubject> Subjects, TeacherYearSetting? Setting,
        bool IsShared, string? Username, bool IsOwn);

    public sealed record LinkableUser(int UserId, string Username, int? TeacherInstitutionId, string? TeacherName);

    /// <summary>Data proposed in the dialog when a user account is chosen.</summary>
    public sealed record UserPrefill(
        int UserId, string? LastName, string? FirstName, string? Title, string? Email, string? Phone,
        bool HasIdentity, bool IdentityShared, bool AlreadyInInstitution);

    public sealed record TeacherSaveOutcome(int Id, bool ReusedIdentity, bool IdentityKept);

    public interface ITeacherService
    {
        TeacherPermissions Permissions { get; }

        /// <summary>The year if it belongs to the active institution.</summary>
        Task<SchoolYearInfo?> GetYearAsync(int? yearId);
        Task<ServiceResult<TeacherListResult>> ListAsync(TeacherFilter filter, int? yearId);
        Task<ServiceResult<TeacherDetails>> GetAsync(int id, int? yearId);
        /// <summary>Code from the initials (unique in the institution) and the compact name ("Popescu I.").</summary>
        Task<(string Code, string DisplayName)> SuggestAsync(string? lastName, string? firstName, int? exceptId = null);
        Task<string> SuggestColorAsync();
        /// <summary>Users with an active membership in the active institution (InstitutionAdmin only).</summary>
        Task<ServiceResult<IReadOnlyList<LinkableUser>>> ListLinkableUsersAsync();
        Task<ServiceResult<UserPrefill>> GetUserPrefillAsync(int userId);
        /// <summary>
        /// Adds a teacher to the institution, with the subjects and the settings of the year. With a user account that
        /// already has a teacher identity, that identity is reused (its common data is kept while other institutions use it).
        /// </summary>
        Task<ServiceResult<TeacherSaveOutcome>> CreateAsync(TeacherInput input, int? yearId);
        Task<ServiceResult> UpdateAsync(int id, TeacherInput input, int? yearId, byte[]? rowVersion);
        Task<ServiceResult> SetActiveAsync(int id, bool isActive);
        /// <summary>Removes the teacher from the institution with its subjects and norms; other institutions are not affected.</summary>
        Task<ServiceResult> RemoveAsync(int id);
    }

    public class TeacherService : ITeacherService
    {
        private readonly ApplicationDbContext _db;
        private readonly ITenantContext _tenant;

        public TeacherService(ApplicationDbContext db, ITenantContext tenant)
        {
            _db = db;
            _tenant = tenant;
        }

        public TeacherPermissions Permissions => TeacherPermissions.For(_tenant);

        private int InstitutionId => _tenant.InstitutionId!.Value;

        public async Task<SchoolYearInfo?> GetYearAsync(int? yearId)
        {
            if (yearId == null || _tenant.InstitutionId == null) return null;
            return await _db.SchoolYears.AsNoTracking().Where(y => y.Id == yearId)
                .Select(y => new SchoolYearInfo(y.Id, y.Name, y.Status, y.WorkingDaysMask)).FirstOrDefaultAsync();
        }

        /// <summary>Teachers of the list that also work in other institutions (only the fact is read, nothing else).</summary>
        private async Task<HashSet<int>> SharedAsync(IReadOnlyCollection<int> teacherIds)
        {
            var institutionId = InstitutionId;
            var ids = await _db.TeacherInstitutions.IgnoreQueryFilters()
                .Where(x => teacherIds.Contains(x.TeacherId) && x.InstitutionId != institutionId)
                .Select(x => x.TeacherId).Distinct().ToListAsync();
            return ids.ToHashSet();
        }

        public async Task<ServiceResult<TeacherListResult>> ListAsync(TeacherFilter filter, int? yearId)
        {
            var p = Permissions;
            if (!p.CanView) return ServiceResult<TeacherListResult>.Forbidden();
            var year = await GetYearAsync(yearId);
            var y = year?.Id ?? 0;
            var rows = await _db.TeacherInstitutions.AsNoTracking()
                .Include(t => t.Teacher).ThenInclude(t => t!.User)
                .Include(t => t.Subjects).ThenInclude(s => s.Subject)
                .Include(t => t.YearSettings.Where(s => s.SchoolYearId == y))
                .OrderBy(t => t.Teacher!.LastName).ThenBy(t => t.Teacher!.FirstName).ThenBy(t => t.ShortCode)
                .ToListAsync();
            var shared = await SharedAsync(rows.Select(r => r.TeacherId).ToList());

            var items = rows.Select(r =>
            {
                var isOwn = _tenant.UserId != null && r.Teacher!.UserId == _tenant.UserId;
                var visible = p.CanSeePrivate(isOwn);
                var s = r.YearSettings.FirstOrDefault();
                var hasNorm = s is { IsActive: true, TeachingNormHours: not null };
                return new TeacherListItem(
                    r.Id, r.TeacherId, r.ShortCode, r.DisplayName, r.Teacher!.LastName, r.Teacher.FirstName, r.Teacher.Title,
                    visible ? r.Teacher.Email : null, visible ? r.Teacher.Phone : null, r.Color, r.IsActive,
                    visible ? r.Notes : null, r.Teacher.UserId != null, p.CanSeeAll ? r.Teacher.User?.Username : null,
                    shared.Contains(r.TeacherId), isOwn, visible,
                    r.Subjects.Where(x => x.IsActive)
                        .OrderByDescending(x => x.IsPrimary).ThenBy(x => x.Subject!.DisplayOrder).ThenBy(x => x.Subject!.Name)
                        .Select(x => new TeacherSubjectBadge(x.SubjectId, x.Subject!.Abbreviation, x.Subject.Name, x.Subject.Color, x.IsPrimary, x.Subject.IsActive))
                        .ToList(),
                    s == null ? null : new TeacherYearView(
                        visible ? s.EmploymentType : null, visible ? s.TeachingNormHours : null, visible ? s.MaxWeeklyHours : null,
                        s.MinDailyHours, s.MaxDailyHours, s.MaxGapsPerDay, s.MaxGapsPerWeek, s.DesiredFreeDays, s.IsActive),
                    visible && hasNorm);
            }).ToList();

            // Norm figures only for the roles that see the contract data.
            var active = items.Where(i => i.IsActive).ToList();
            var withNorm = p.CanSeeAll ? active.Count(i => i.HasNorm) : 0;
            var summary = new TeacherSummary(active.Count, items.Count - active.Count, withNorm, p.CanSeeAll ? active.Count - withNorm : 0,
                active.Count(i => !i.HasSubjects),
                p.CanSeeAll ? active.Where(i => i.HasNorm).Sum(i => i.Year!.TeachingNormHours ?? 0) : 0);

            IEnumerable<TeacherListItem> q = items;
            if (!string.IsNullOrWhiteSpace(filter.Search))
            {
                var term = Fold(filter.Search.Trim());
                q = q.Where(i => Fold(i.FirstName).Contains(term) || Fold(i.LastName).Contains(term) || Fold(i.ShortCode).Contains(term)
                                 || Fold(i.DisplayName).Contains(term) || Fold(i.FullName).Contains(term) || Fold($"{i.FirstName} {i.LastName}").Contains(term));
            }
            if (filter.SubjectId != null) q = q.Where(i => i.Subjects.Any(s => s.SubjectId == filter.SubjectId));
            if (filter.Status == "active") q = q.Where(i => i.IsActive);
            else if (filter.Status == "inactive") q = q.Where(i => !i.IsActive);
            if (filter.WithoutSubjects) q = q.Where(i => !i.HasSubjects);
            // Filters on contract data and accounts are ignored for the roles that do not see them.
            if (p.CanSeeAll)
            {
                if (filter.EmploymentType != null) q = q.Where(i => (int?)i.Year?.EmploymentType == filter.EmploymentType);
                if (filter.WithoutNorm) q = q.Where(i => !i.HasNorm);
                if (filter.Account == "with") q = q.Where(i => i.HasAccount);
                else if (filter.Account == "without") q = q.Where(i => !i.HasAccount);
            }
            return ServiceResult<TeacherListResult>.Ok(new TeacherListResult(q.ToList(), summary, year));
        }

        /// <summary>Lower case without diacritics, for searching.</summary>
        internal static string Fold(string value)
        {
            var normalized = value.Normalize(NormalizationForm.FormD);
            var sb = new StringBuilder(normalized.Length);
            foreach (var c in normalized)
                if (CharUnicodeInfo.GetUnicodeCategory(c) != UnicodeCategory.NonSpacingMark) sb.Append(char.ToLowerInvariant(c));
            return sb.ToString();
        }

        public async Task<ServiceResult<TeacherDetails>> GetAsync(int id, int? yearId)
        {
            var p = Permissions;
            if (!p.CanView) return ServiceResult<TeacherDetails>.Forbidden();
            var y = yearId ?? 0;
            var ti = await _db.TeacherInstitutions.AsNoTracking()
                .Include(t => t.Teacher).ThenInclude(t => t!.User)
                .Include(t => t.Subjects).ThenInclude(s => s.Subject)
                .Include(t => t.YearSettings.Where(s => s.SchoolYearId == y))
                .FirstOrDefaultAsync(t => t.Id == id);
            if (ti == null) return ServiceResult<TeacherDetails>.NotFound();
            var isOwn = _tenant.UserId != null && ti.Teacher!.UserId == _tenant.UserId;
            var shared = (await SharedAsync(new[] { ti.TeacherId })).Count > 0;
            return ServiceResult<TeacherDetails>.Ok(new TeacherDetails(ti, ti.Teacher!, ti.Subjects, ti.YearSettings.FirstOrDefault(),
                shared, p.CanSeeAll ? ti.Teacher!.User?.Username : null, isOwn));
        }

        public async Task<(string Code, string DisplayName)> SuggestAsync(string? lastName, string? firstName, int? exceptId = null)
        {
            var last = (lastName ?? string.Empty).Trim();
            var first = (firstName ?? string.Empty).Trim();
            var display = ProposeDisplayName(last, first);
            var initials = Initials(last) + Initials(first);
            if (initials.Length == 0) return (string.Empty, display);
            var used = (await _db.TeacherInstitutions.Where(t => t.Id != exceptId).Select(t => t.ShortCode).ToListAsync())
                .ToHashSet(StringComparer.OrdinalIgnoreCase);
            var code = initials.Length > TeacherLimits.ShortCode - 2 ? initials[..(TeacherLimits.ShortCode - 2)] : initials;
            if (!used.Contains(code)) return (code, display);
            for (var n = 2; n < 100; n++)
                if (!used.Contains(code + n)) return (code + n, display);
            return (code, display);
        }

        /// <summary>Initials of a name ("Ana-Maria" → "AM"), without diacritics, upper case.</summary>
        internal static string Initials(string name) =>
            string.Concat(name.Split(new[] { ' ', '-' }, StringSplitOptions.RemoveEmptyEntries)
                .Select(part => Fold(part).FirstOrDefault(char.IsLetterOrDigit))
                .Where(c => c != default)).ToUpperInvariant();

        internal static string ProposeDisplayName(string last, string first)
        {
            if (last.Length == 0) return first;
            var initials = string.Concat(first.Split(new[] { ' ', '-' }, StringSplitOptions.RemoveEmptyEntries)
                .Select(part => char.ToUpperInvariant(part[0]) + "."));
            var value = initials.Length == 0 ? last : $"{last} {initials}";
            return value.Length > TeacherLimits.DisplayName ? value[..TeacherLimits.DisplayName] : value;
        }

        public async Task<string> SuggestColorAsync()
        {
            var used = await _db.TeacherInstitutions.Select(t => t.Color).ToListAsync();
            var palette = SubjectService.Palette;
            return palette.FirstOrDefault(c => !used.Contains(c, StringComparer.OrdinalIgnoreCase)) ?? palette[used.Count % palette.Count];
        }

        public async Task<ServiceResult<IReadOnlyList<LinkableUser>>> ListLinkableUsersAsync()
        {
            if (!Permissions.CanLinkAccounts) return ServiceResult<IReadOnlyList<LinkableUser>>.Forbidden();
            var users = await _db.UserInstitutions.AsNoTracking().Where(m => m.IsActive)
                .Select(m => new { m.UserId, m.User!.Username }).OrderBy(u => u.Username).ToListAsync();
            var linked = await _db.TeacherInstitutions.AsNoTracking().Where(t => t.Teacher!.UserId != null)
                .Select(t => new { UserId = t.Teacher!.UserId!.Value, t.Id, t.Teacher.LastName, t.Teacher.FirstName }).ToListAsync();
            return ServiceResult<IReadOnlyList<LinkableUser>>.Ok(users.Select(u =>
            {
                var t = linked.FirstOrDefault(l => l.UserId == u.UserId);
                return new LinkableUser(u.UserId, u.Username, t?.Id, t == null ? null : $"{t.LastName} {t.FirstName}");
            }).ToList());
        }

        private Task<bool> IsMemberAsync(int userId) => _db.UserInstitutions.AnyAsync(m => m.UserId == userId && m.IsActive);

        public async Task<ServiceResult<UserPrefill>> GetUserPrefillAsync(int userId)
        {
            if (!Permissions.CanLinkAccounts) return ServiceResult<UserPrefill>.Forbidden();
            var user = await _db.UserInstitutions.AsNoTracking().Where(m => m.UserId == userId && m.IsActive)
                .Select(m => m.User).FirstOrDefaultAsync();
            if (user == null) return ServiceResult<UserPrefill>.NotFound();
            // The teacher identity of a member of the institution, wherever it was created.
            var identity = await _db.Teachers.IgnoreQueryFilters().AsNoTracking()
                .Where(t => t.UserId == userId)
                .Select(t => new
                {
                    t.LastName, t.FirstName, t.Title, t.Email, t.Phone,
                    Here = t.Institutions.Any(i => i.InstitutionId == InstitutionId),
                    Elsewhere = t.Institutions.Any(i => i.InstitutionId != InstitutionId)
                }).FirstOrDefaultAsync();
            if (identity != null)
                return ServiceResult<UserPrefill>.Ok(new UserPrefill(userId, identity.LastName, identity.FirstName, identity.Title,
                    identity.Email, identity.Phone, true, identity.Elsewhere, identity.Here));
            // Only the user name is known: an e-mail address, or "first.last".
            var name = user.Username;
            string? email = name.Contains('@') ? name : null;
            string? last = null, first = null;
            var local = name.Split('@')[0];
            var parts = local.Split(new[] { '.', '_' }, StringSplitOptions.RemoveEmptyEntries);
            if (parts.Length == 2 && parts.All(x => x.All(char.IsLetter)))
            {
                first = Capitalize(parts[0]);
                last = Capitalize(parts[1]);
            }
            return ServiceResult<UserPrefill>.Ok(new UserPrefill(userId, last, first, null, email, null, false, false, false));
        }

        private static string Capitalize(string value) => char.ToUpperInvariant(value[0]) + value[1..].ToLowerInvariant();

        public async Task<ServiceResult<TeacherSaveOutcome>> CreateAsync(TeacherInput input, int? yearId)
        {
            var p = Permissions;
            if (!p.CanManage) return ServiceResult<TeacherSaveOutcome>.Forbidden();
            if (input.UserId != null && !p.CanLinkAccounts) return ServiceResult<TeacherSaveOutcome>.Forbidden();
            input.Normalize();
            var institutionId = InstitutionId;
            return await InstitutionTx.RunAsync(_db, institutionId, async () =>
            {
                _db.ChangeTracker.Clear(); // start from the database state, not from entities tracked earlier
                var invalid = await CheckAsync(null, input);
                if (invalid != null) return ServiceResult<TeacherSaveOutcome>.From(invalid);
                var year = await GetYearAsync(yearId);
                var yearProblem = CheckYear(year, input.Year);
                if (yearProblem != null) return ServiceResult<TeacherSaveOutcome>.From(yearProblem);

                var now = DateTime.UtcNow;
                Teacher? teacher = null;
                bool reused = false, kept = false;
                if (input.UserId != null)
                {
                    if (!await IsMemberAsync(input.UserId.Value))
                        return ServiceResult<TeacherSaveOutcome>.Fail(ServiceErrorKind.Validation, "Choose a user who is a member of the institution.", "UserId");
                    teacher = await _db.Teachers.IgnoreQueryFilters().FirstOrDefaultAsync(t => t.UserId == input.UserId);
                    if (teacher != null)
                    {
                        var memberships = await _db.TeacherInstitutions.IgnoreQueryFilters()
                            .Where(t => t.TeacherId == teacher.Id).Select(t => t.InstitutionId).ToListAsync();
                        if (memberships.Contains(institutionId))
                            return ServiceResult<TeacherSaveOutcome>.Fail(ServiceErrorKind.Validation,
                                "This account is already associated with a teacher of the institution.", "UserId");
                        reused = true;
                        // Common data used by other institutions is not changed from here.
                        kept = memberships.Count > 0 && !p.CanEditShared;
                        if (!kept) ApplyIdentity(input, teacher, now);
                    }
                }
                if (teacher == null)
                {
                    teacher = new Teacher { UserId = input.UserId, CreatedAt = now, CreatedByUserId = _tenant.UserId };
                    ApplyIdentity(input, teacher, now, isNew: true);
                    _db.Teachers.Add(teacher);
                }

                var ti = new TeacherInstitution
                {
                    Teacher = teacher, InstitutionId = institutionId, IsActive = true, CreatedAt = now, CreatedByUserId = _tenant.UserId
                };
                ApplyMembership(input, ti, kept ? teacher : null);
                _db.TeacherInstitutions.Add(ti);
                await _db.SaveChangesAsync();

                var subjects = await SyncSubjectsAsync(ti.Id, input, now);
                if (subjects != null) return ServiceResult<TeacherSaveOutcome>.From(subjects);
                if (year is { IsClosed: false } && !input.Year.IsEmpty)
                {
                    var setting = new TeacherYearSetting
                    {
                        InstitutionId = institutionId, TeacherInstitutionId = ti.Id, SchoolYearId = year.Id, CreatedAt = now, CreatedByUserId = _tenant.UserId
                    };
                    TeacherYearRules.Apply(input.Year, setting);
                    _db.TeacherYearSettings.Add(setting);
                }
                await _db.SaveChangesAsync();
                return ServiceResult<TeacherSaveOutcome>.Ok(new TeacherSaveOutcome(ti.Id, reused, kept));
            }, InstitutionTx.Conflict<TeacherSaveOutcome>);
        }

        public async Task<ServiceResult> UpdateAsync(int id, TeacherInput input, int? yearId, byte[]? rowVersion)
        {
            var p = Permissions;
            if (!p.CanManage) return ServiceResult.Forbidden();
            input.Normalize();
            var institutionId = InstitutionId;
            return await InstitutionTx.RunAsync(_db, institutionId, async () =>
            {
                _db.ChangeTracker.Clear(); // start from the database state, not from entities tracked earlier
                var ti = await _db.TeacherInstitutions.Include(t => t.Teacher).FirstOrDefaultAsync(t => t.Id == id);
                if (ti == null) return ServiceResult.NotFound();
                if (rowVersion != null && !rowVersion.SequenceEqual(ti.RowVersion)) return InstitutionTx.Conflict();
                var teacher = ti.Teacher!;
                var invalid = await CheckAsync(id, input);
                if (invalid != null) return invalid;
                var year = await GetYearAsync(yearId);
                var yearProblem = CheckYear(year, input.Year);
                if (yearProblem != null) return yearProblem;

                var shared = (await SharedAsync(new[] { teacher.Id })).Count > 0;
                var now = DateTime.UtcNow;
                if (shared && !p.CanEditShared && !SameIdentity(input, teacher))
                    return ServiceResult.Fail(ServiceErrorKind.Validation,
                        "The teacher also works in other institutions: the common data (name, title, contact) cannot be changed here.", "LastName");
                if (!shared || p.CanEditShared) ApplyIdentity(input, teacher, now);

                // Account association: InstitutionAdmin only; other roles keep the current association.
                if (p.CanLinkAccounts && input.UserId != teacher.UserId)
                {
                    if (shared && !p.CanEditShared)
                        return ServiceResult.Fail(ServiceErrorKind.Validation,
                            "The teacher also works in other institutions: the account association cannot be changed here.", "UserId");
                    if (input.UserId != null)
                    {
                        if (!await IsMemberAsync(input.UserId.Value))
                            return ServiceResult.Fail(ServiceErrorKind.Validation, "Choose a user who is a member of the institution.", "UserId");
                        if (await _db.Teachers.IgnoreQueryFilters().AnyAsync(t => t.UserId == input.UserId && t.Id != teacher.Id))
                            return ServiceResult.Fail(ServiceErrorKind.Validation, "The account is already associated with another teacher.", "UserId");
                    }
                    teacher.UserId = input.UserId;
                    teacher.UpdatedAt = now;
                    teacher.UpdatedByUserId = _tenant.UserId;
                }

                ApplyMembership(input, ti, null);
                ti.UpdatedAt = now;
                ti.UpdatedByUserId = _tenant.UserId;
                var subjects = await SyncSubjectsAsync(ti.Id, input, now);
                if (subjects != null) return subjects;

                if (year is { IsClosed: false })
                {
                    var setting = await _db.TeacherYearSettings.FirstOrDefaultAsync(s => s.TeacherInstitutionId == id && s.SchoolYearId == year.Id);
                    if (setting == null && !input.Year.IsEmpty)
                    {
                        setting = new TeacherYearSetting
                        {
                            InstitutionId = institutionId, TeacherInstitutionId = id, SchoolYearId = year.Id, CreatedAt = now, CreatedByUserId = _tenant.UserId
                        };
                        TeacherYearRules.Apply(input.Year, setting);
                        _db.TeacherYearSettings.Add(setting);
                    }
                    else if (setting != null && !TeacherYearRules.SameValues(setting, input.Year))
                    {
                        TeacherYearRules.Apply(input.Year, setting);
                        setting.UpdatedAt = now;
                        setting.UpdatedByUserId = _tenant.UserId;
                    }
                }
                await _db.SaveChangesAsync();
                return ServiceResult.Ok();
            }, InstitutionTx.Conflict);
        }

        private static bool SameIdentity(TeacherInput input, Teacher t) =>
            input.LastName == t.LastName && input.FirstName == t.FirstName && input.Title == t.Title
            && input.Email == t.Email && input.Phone == t.Phone;

        private void ApplyIdentity(TeacherInput input, Teacher t, DateTime now, bool isNew = false)
        {
            if (!isNew && SameIdentity(input, t)) return;
            t.LastName = input.LastName;
            t.FirstName = input.FirstName;
            t.Title = input.Title;
            t.Email = input.Email;
            t.Phone = input.Phone;
            if (isNew) return;
            t.UpdatedAt = now;
            t.UpdatedByUserId = _tenant.UserId;
        }

        /// <param name="identity">When the identity is kept, the default compact name comes from it.</param>
        private static void ApplyMembership(TeacherInput input, TeacherInstitution ti, Teacher? identity)
        {
            ti.ShortCode = input.ShortCode;
            ti.DisplayName = input.DisplayName
                             ?? (identity == null ? ProposeDisplayName(input.LastName, input.FirstName) : ProposeDisplayName(identity.LastName, identity.FirstName));
            ti.Color = input.Color;
            ti.Notes = input.Notes;
        }

        private async Task<ServiceResult?> CheckAsync(int? id, TeacherInput input)
        {
            if (await _db.TeacherInstitutions.AnyAsync(t => t.Id != id && t.ShortCode == input.ShortCode))
                return ServiceResult.Fail(ServiceErrorKind.Validation, "A teacher with this code already exists in the institution.", "ShortCode");
            return null;
        }

        private static ServiceResult? CheckYear(SchoolYearInfo? year, TeacherYearInput values)
        {
            if (year == null || year.IsClosed) return null; // nothing is written for the year
            var problem = TeacherYearRules.Validate(values, year.WorkingDaysMask);
            return problem == null ? null : ServiceResult.Fail(ServiceErrorKind.Validation, problem.MessageKey, "Year." + problem.Field);
        }

        /// <summary>Makes the subjects of the teacher those of the input; new associations only with active subjects.</summary>
        private async Task<ServiceResult?> SyncSubjectsAsync(int tiId, TeacherInput input, DateTime now)
        {
            var current = await _db.TeacherSubjects.Where(s => s.TeacherInstitutionId == tiId).ToListAsync();
            // The query filter keeps only the subjects of the active institution.
            var subjects = await _db.Subjects.AsNoTracking().Where(s => input.SubjectIds.Contains(s.Id))
                .ToDictionaryAsync(s => s.Id, s => s.IsActive);
            if (subjects.Count != input.SubjectIds.Count)
                return ServiceResult.Fail(ServiceErrorKind.Validation, "Choose the subjects from the list.", "SubjectIds");
            if (input.SubjectIds.Any(s => !subjects[s] && current.All(c => c.SubjectId != s)))
                return ServiceResult.Fail(ServiceErrorKind.Validation, "Inactive subjects cannot be associated.", "SubjectIds");

            // The old primary is demoted first: the unique index allows one active primary at a time.
            var demote = current.Where(c => c.IsPrimary && (c.SubjectId != input.PrimarySubjectId || !input.SubjectIds.Contains(c.SubjectId))).ToList();
            foreach (var c in demote)
            {
                c.IsPrimary = false;
                c.UpdatedAt = now;
                c.UpdatedByUserId = _tenant.UserId;
            }
            if (demote.Count > 0) await _db.SaveChangesAsync();

            _db.TeacherSubjects.RemoveRange(current.Where(c => !input.SubjectIds.Contains(c.SubjectId)));
            foreach (var subjectId in input.SubjectIds)
            {
                var link = current.FirstOrDefault(c => c.SubjectId == subjectId);
                var primary = subjectId == input.PrimarySubjectId;
                if (link == null)
                {
                    _db.TeacherSubjects.Add(new TeacherSubject
                    {
                        TeacherInstitutionId = tiId, SubjectId = subjectId, InstitutionId = InstitutionId, IsPrimary = primary,
                        IsActive = true, CreatedAt = now, CreatedByUserId = _tenant.UserId
                    });
                }
                else if (link.IsPrimary != primary || !link.IsActive)
                {
                    link.IsPrimary = primary;
                    link.IsActive = true;
                    link.UpdatedAt = now;
                    link.UpdatedByUserId = _tenant.UserId;
                }
            }
            return null;
        }

        public async Task<ServiceResult> SetActiveAsync(int id, bool isActive)
        {
            if (!Permissions.CanManage) return ServiceResult.Forbidden();
            var now = DateTime.UtcNow;
            var userId = _tenant.UserId;
            // Only the membership in the active institution changes; other institutions are not affected.
            var changed = await _db.TeacherInstitutions.Where(t => t.Id == id).ExecuteUpdateAsync(s => s
                .SetProperty(x => x.IsActive, isActive).SetProperty(x => x.UpdatedAt, now).SetProperty(x => x.UpdatedByUserId, userId));
            return changed == 0 ? ServiceResult.NotFound() : ServiceResult.Ok();
        }

        public async Task<ServiceResult> RemoveAsync(int id)
        {
            if (!Permissions.CanManage) return ServiceResult.Forbidden();
            return await InstitutionTx.RunAsync(_db, InstitutionId, async () =>
            {
                _db.ChangeTracker.Clear(); // start from the database state, not from entities tracked earlier
                var ti = await _db.TeacherInstitutions.FirstOrDefaultAsync(t => t.Id == id);
                if (ti == null) return ServiceResult.NotFound();
                if (await _db.TeacherYearSettings.AnyAsync(s => s.TeacherInstitutionId == id && s.SchoolYear!.Status == SchoolYearStatus.Closed))
                    return ServiceResult.Fail(ServiceErrorKind.Conflict,
                        "The teacher has settings in a closed school year and cannot be removed. Deactivate the teacher instead.");
                await _db.TeacherSubjects.Where(s => s.TeacherInstitutionId == id).ExecuteDeleteAsync();
                await _db.TeacherYearSettings.Where(s => s.TeacherInstitutionId == id).ExecuteDeleteAsync();
                _db.TeacherInstitutions.Remove(ti);
                try
                {
                    await _db.SaveChangesAsync();
                }
                catch (DbUpdateException ex) when (!Institutions.DbErrors.IsConcurrencyConflict(ex))
                {
                    // Later stages (teaching assignments) reference the teachers with restrictive keys.
                    return ServiceResult.Fail(ServiceErrorKind.Conflict, "The teacher is used and cannot be removed. Deactivate the teacher instead.");
                }
                // An identity left without institutions and without an account is deleted; one with an account is kept
                // so that the account can be added again with the same identity.
                var teacherId = ti.TeacherId;
                var orphan = !await _db.TeacherInstitutions.IgnoreQueryFilters().AnyAsync(t => t.TeacherId == teacherId);
                if (orphan)
                    await _db.Teachers.IgnoreQueryFilters().Where(t => t.Id == teacherId && t.UserId == null).ExecuteDeleteAsync();
                return ServiceResult.Ok();
            }, InstitutionTx.Conflict);
        }
    }
}
