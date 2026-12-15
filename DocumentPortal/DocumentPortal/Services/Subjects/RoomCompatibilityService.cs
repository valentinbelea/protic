using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using DocumentPortal.Data;
using DocumentPortal.Services.Tenancy;
using DocumentPortal.ViewModels.Subjects;
using Microsoft.EntityFrameworkCore;

namespace DocumentPortal.Services.Subjects
{
    public sealed record RoomCheckItem(
        int RoomId, string Code, string Name, string? Building, string RoomType, string RoomTypeColor,
        short Capacity, short? EquippedSeats, bool IsActive, RoomEvaluation Evaluation);

    public sealed record RoomCheckResult(
        string Subject, string? Activity, int StudentCount, EffectiveRoomRules Rules,
        IReadOnlyList<RoomCheckItem> Preferred, IReadOnlyList<RoomCheckItem> Eligible, IReadOnlyList<RoomCheckItem> NotEligible);

    public interface IRoomCompatibilityService
    {
        /// <summary>The rules that apply to an activity of a subject (specific, general or default).</summary>
        Task<EffectiveRoomRules?> GetRulesAsync(int subjectId, int? activityTypeId);

        /// <summary>Static check of all the rooms of the institution (no timetable occupancy).</summary>
        Task<ServiceResult<RoomCheckResult>> CheckAsync(RoomCheckInput input);
    }

    public class RoomCompatibilityService : IRoomCompatibilityService
    {
        private readonly ApplicationDbContext _db;
        private readonly ITenantContext _tenant;

        public RoomCompatibilityService(ApplicationDbContext db, ITenantContext tenant)
        {
            _db = db;
            _tenant = tenant;
        }

        public async Task<EffectiveRoomRules?> GetRulesAsync(int subjectId, int? activityTypeId)
        {
            if (!await _db.Subjects.AnyAsync(s => s.Id == subjectId)) return null;
            var requirements = await _db.SubjectRoomRequirements.AsNoTracking().Where(r => r.SubjectId == subjectId).ToListAsync();
            return RoomCompatibility.Resolve(requirements, activityTypeId);
        }

        public async Task<ServiceResult<RoomCheckResult>> CheckAsync(RoomCheckInput input)
        {
            if (!SubjectPermissions.For(_tenant).CanView) return ServiceResult<RoomCheckResult>.Forbidden();
            var subject = await _db.Subjects.AsNoTracking()
                .Include(s => s.ActivityTypes).ThenInclude(a => a.ActivityType)
                .FirstOrDefaultAsync(s => s.Id == input.SubjectId);
            if (subject == null) return ServiceResult<RoomCheckResult>.Fail(ServiceErrorKind.Validation, "Choose a subject from the list.", "SubjectId");
            var activity = subject.ActivityTypes.FirstOrDefault(a => a.ActivityTypeId == input.ActivityTypeId)?.ActivityType;
            if (input.ActivityTypeId != null && activity == null)
                return ServiceResult<RoomCheckResult>.Fail(ServiceErrorKind.Validation, "The activity type is not associated with the subject.", "ActivityTypeId");

            var rules = (await GetRulesAsync(subject.Id, input.ActivityTypeId))!;
            var students = input.StudentCount!.Value;
            var rooms = await _db.Rooms.AsNoTracking()
                .OrderBy(r => r.Building != null ? r.Building.Name : null).ThenBy(r => r.Code)
                .Select(r => new
                {
                    r.Id, r.Code, r.Name, Building = r.Building != null ? r.Building.Name : null,
                    r.RoomTypeId, TypeName = r.RoomType!.Name, TypeColor = r.RoomType.Color, r.Capacity, r.EquippedSeats, r.IsActive
                })
                .ToListAsync();
            var items = rooms.Select(r => new RoomCheckItem(r.Id, r.Code, r.Name, r.Building, r.TypeName, r.TypeColor, r.Capacity,
                    r.EquippedSeats, r.IsActive,
                    RoomCompatibility.Evaluate(rules, new RoomCandidate(r.Id, r.RoomTypeId, r.Capacity, r.EquippedSeats, r.IsActive), students)))
                .ToList();

            // Best fit first: the smallest room that is large enough.
            List<RoomCheckItem> Group(RoomEligibility e) => items.Where(i => i.Evaluation.Eligibility == e)
                .OrderBy(i => i.Evaluation.EffectiveCapacity ?? int.MaxValue).ThenBy(i => i.Code).ToList();
            return ServiceResult<RoomCheckResult>.Ok(new RoomCheckResult(subject.Name, activity?.Name, students, rules,
                Group(RoomEligibility.Preferred), Group(RoomEligibility.Eligible),
                items.Where(i => i.Evaluation.Eligibility == RoomEligibility.NotEligible).ToList()));
        }
    }
}
