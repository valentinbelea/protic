using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using DocumentPortal.Data;
using DocumentPortal.Models.SchoolYears;
using DocumentPortal.Services.Tenancy;
using Microsoft.AspNetCore.Http;
using Microsoft.EntityFrameworkCore;

namespace DocumentPortal.Services.SchoolYears
{
    /// <summary>
    /// School year chosen by the user in the timetable area. The choice is a per-browser preference
    /// (cookie "institution:year"), validated on every request against the years of the active
    /// institution; it never changes the institution's current year. After switching institution the
    /// stored choice no longer matches and the selection falls back to the current year.
    /// </summary>
    public interface ISchoolYearSelection
    {
        /// <summary>Requested year if valid (and remembered), else the remembered one, else the current one, else the latest.</summary>
        Task<SchoolYearSelectionModel> ResolveAsync(int? requestedYearId = null);
    }

    public sealed record SchoolYearOption(int Id, string Name, bool IsCurrent, SchoolYearStatus Status);

    public sealed record SchoolYearSelectionModel(IReadOnlyList<SchoolYearOption> Years, SchoolYearOption? Selected)
    {
        public bool IsCurrentSelected => Selected?.IsCurrent == true;
    }

    public class SchoolYearSelection : ISchoolYearSelection
    {
        public const string CookieName = "protic.schoolyear";

        private readonly ApplicationDbContext _db;
        private readonly ITenantContext _tenant;
        private readonly IHttpContextAccessor _http;

        public SchoolYearSelection(ApplicationDbContext db, ITenantContext tenant, IHttpContextAccessor http)
        {
            _db = db;
            _tenant = tenant;
            _http = http;
        }

        public async Task<SchoolYearSelectionModel> ResolveAsync(int? requestedYearId = null)
        {
            var institutionId = _tenant.InstitutionId;
            if (institutionId == null) return new SchoolYearSelectionModel(Array.Empty<SchoolYearOption>(), null);

            // Institution filter: only the years of the active institution.
            var years = await _db.SchoolYears.AsNoTracking()
                .OrderByDescending(y => y.StartDate)
                .Select(y => new SchoolYearOption(y.Id, y.Name, y.IsCurrent, y.Status))
                .ToListAsync();

            var requested = requestedYearId == null ? null : years.FirstOrDefault(y => y.Id == requestedYearId);
            if (requested != null)
            {
                Remember(institutionId.Value, requested.Id);
                return new SchoolYearSelectionModel(years, requested);
            }

            var remembered = ReadRemembered(institutionId.Value);
            var selected = years.FirstOrDefault(y => y.Id == remembered)
                           ?? years.FirstOrDefault(y => y.IsCurrent)
                           ?? years.FirstOrDefault();
            return new SchoolYearSelectionModel(years, selected);
        }

        private int? ReadRemembered(int institutionId)
        {
            var value = _http.HttpContext?.Request.Cookies[CookieName];
            var parts = value?.Split(':');
            if (parts is { Length: 2 }
                && int.TryParse(parts[0], out var inst) && inst == institutionId
                && int.TryParse(parts[1], out var year))
            {
                return year;
            }
            return null;
        }

        private void Remember(int institutionId, int yearId)
        {
            var context = _http.HttpContext;
            if (context == null || context.Response.HasStarted) return;
            context.Response.Cookies.Append(CookieName, $"{institutionId}:{yearId}", new CookieOptions
            {
                HttpOnly = true,
                IsEssential = true,
                SameSite = SameSiteMode.Lax,
                Secure = context.Request.IsHttps,
                MaxAge = TimeSpan.FromDays(180)
            });
        }
    }
}
