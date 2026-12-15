using System;
using System.Collections.Generic;
using System.Linq;
using DocumentPortal.Models.Infrastructure;
using DocumentPortal.Models.Subjects;

namespace DocumentPortal.Services.Subjects
{
    /// <summary>Where the rules of an activity come from.</summary>
    public enum RuleSource
    {
        /// <summary>Rules of the activity type (they replace the general rules entirely).</summary>
        Specific,
        /// <summary>General rules of the subject (no rule of the activity).</summary>
        General,
        /// <summary>No rule at all: the default room of the class or a general classroom.</summary>
        Default
    }

    public sealed record RoomRule(int RoomTypeId, RoomRequirementLevel Level, bool RequiresEquippedSeat);

    public sealed record EffectiveRoomRules(RuleSource Source, IReadOnlyList<RoomRule> Rules)
    {
        public bool HasMandatory => Rules.Any(r => r.Level == RoomRequirementLevel.Mandatory);
    }

    public enum RoomEligibility { Preferred, Eligible, NotEligible }

    [Flags]
    public enum RoomIneligibility
    {
        None = 0,
        IncompatibleType = 1,
        InsufficientCapacity = 2,
        InsufficientEquippedSeats = 4,
        Inactive = 8
    }

    /// <summary>The data of a room the evaluation needs.</summary>
    public sealed record RoomCandidate(int Id, int RoomTypeId, short Capacity, short? EquippedSeats, bool IsActive);

    public sealed record RoomEvaluation(
        RoomEligibility Eligibility, RoomIneligibility Reasons, RoomRule? Rule, bool UsesEquippedSeats, int? EffectiveCapacity);

    /// <summary>
    /// Static (time independent) compatibility of a room with a subject activity. The single place where the rules
    /// are interpreted; used by the room check and, later, by the timetable validator and generator.
    ///
    /// 1. The rules of the activity type replace the general rules of the subject; without them the general rules
    ///    apply; without any rule a general classroom is used (later also the default room of the class).
    /// 2. If the set has mandatory room types, only those are eligible (as alternatives); otherwise the preferred
    ///    and the allowed types are eligible, the preferred ones first.
    /// 3. A rule that requires equipped seats measures the room by its equipped seats (unknown = not eligible);
    ///    otherwise by its physical capacity.
    /// </summary>
    public static class RoomCompatibility
    {
        /// <summary>Room type used when the subject has no rule ("Sală de clasă").</summary>
        public static readonly int GeneralRoomTypeId = RoomType.SystemTypes.Single(t => t.Code == "GENERAL").Id;

        public static EffectiveRoomRules Resolve(IEnumerable<SubjectRoomRequirement> requirements, int? activityTypeId)
        {
            var all = requirements.ToList();
            if (activityTypeId != null)
            {
                var specific = all.Where(r => r.ActivityTypeId == activityTypeId).Select(ToRule).ToList();
                if (specific.Count > 0) return new EffectiveRoomRules(RuleSource.Specific, specific);
            }
            var general = all.Where(r => r.ActivityTypeId == null).Select(ToRule).ToList();
            return general.Count > 0
                ? new EffectiveRoomRules(RuleSource.General, general)
                : new EffectiveRoomRules(RuleSource.Default, Array.Empty<RoomRule>());
        }

        public static RoomEvaluation Evaluate(EffectiveRoomRules rules, RoomCandidate room, int studentCount)
        {
            RoomRule? rule;
            if (rules.Source == RuleSource.Default)
                rule = room.RoomTypeId == GeneralRoomTypeId ? new RoomRule(GeneralRoomTypeId, RoomRequirementLevel.Allowed, false) : null;
            else if (rules.HasMandatory)
                rule = rules.Rules.FirstOrDefault(r => r.RoomTypeId == room.RoomTypeId && r.Level == RoomRequirementLevel.Mandatory);
            else
                rule = rules.Rules.FirstOrDefault(r => r.RoomTypeId == room.RoomTypeId);

            var reasons = RoomIneligibility.None;
            if (rule == null) reasons |= RoomIneligibility.IncompatibleType;
            var equipped = rule?.RequiresEquippedSeat == true;
            int? effective = equipped ? room.EquippedSeats : room.Capacity;
            if (equipped)
            {
                if (room.EquippedSeats == null || room.EquippedSeats < studentCount) reasons |= RoomIneligibility.InsufficientEquippedSeats;
            }
            else if (room.Capacity < studentCount)
            {
                reasons |= RoomIneligibility.InsufficientCapacity;
            }
            if (!room.IsActive) reasons |= RoomIneligibility.Inactive;

            var eligibility = reasons != RoomIneligibility.None ? RoomEligibility.NotEligible
                : rule!.Level is RoomRequirementLevel.Mandatory or RoomRequirementLevel.Preferred ? RoomEligibility.Preferred
                : RoomEligibility.Eligible;
            return new RoomEvaluation(eligibility, reasons, rule, equipped, effective);
        }

        /// <summary>
        /// A rule set has at most one rule per room type and never mixes mandatory types with preferred or allowed
        /// ones. Returns the message key of the problem, or null.
        /// </summary>
        public static string? ValidateSet(IEnumerable<RoomRule> rules)
        {
            var list = rules.ToList();
            if (list.Any(r => !Enum.IsDefined(r.Level))) return "Choose a valid compatibility level.";
            if (list.Select(r => r.RoomTypeId).Distinct().Count() != list.Count) return "A room type appears twice in the same rule set.";
            if (list.Any(r => r.Level == RoomRequirementLevel.Mandatory) && list.Any(r => r.Level != RoomRequirementLevel.Mandatory))
                return "A rule set cannot mix mandatory room types with preferred or allowed ones.";
            return null;
        }

        private static RoomRule ToRule(SubjectRoomRequirement r) => new(r.RoomTypeId, r.Level, r.RequiresEquippedSeat);
    }
}
