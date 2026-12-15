using System.Linq;
using System.Threading.Tasks;
using DocumentPortal.Authorization;
using DocumentPortal.Services.Structure;
using DocumentPortal.ViewModels.Structure;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace DocumentPortal.Controllers
{
    /// <summary>
    /// Timetable › Configuration › Education structure: tabs Cycles and levels (default), Tracks, Profiles,
    /// Specializations, Study regimes. Like the infrastructure page, the tab content is also served alone
    /// (Content) and refreshed after every change, keeping the tab and the filters.
    /// </summary>
    [Authorize]
    [RequireInstitution(InstitutionPolicies.InstitutionMember)]
    [AutoValidateAntiforgeryToken]
    public class StructureController : AppControllerBase
    {
        public const string ChangedEvent = InfrastructureController.ChangedEvent;

        private readonly IEducationCycleService _cycles;
        private readonly IEducationTrackService _tracks;
        private readonly IProfileService _profiles;
        private readonly ISpecializationService _specializations;
        private readonly IStudyRegimeService _regimes;

        public StructureController(IEducationCycleService cycles, IEducationTrackService tracks, IProfileService profiles,
            ISpecializationService specializations, IStudyRegimeService regimes)
        {
            _cycles = cycles;
            _tracks = tracks;
            _profiles = profiles;
            _specializations = specializations;
            _regimes = regimes;
        }

        public async Task<IActionResult> Index(string? tab, StructureFilter filter)
        {
            var model = await BuildAsync(tab, filter);
            return model == null ? Forbid() : View(model);
        }

        [HttpGet]
        public async Task<IActionResult> Content(string? tab, StructureFilter filter)
        {
            var model = await BuildAsync(tab, filter);
            return model == null ? Forbid() : PartialView("_TabContent", model);
        }

        internal static string PageUrl(IUrlHelper url, string tab) => url.Action("Index", "Structure", new { tab })!;

        private async Task<StructurePageModel?> BuildAsync(string? tab, StructureFilter filter)
        {
            if (!_cycles.Permissions.CanView) return null;
            var model = new StructurePageModel { Tab = StructureTabs.Normalize(tab), Permissions = _cycles.Permissions, Filter = filter };
            switch (model.Tab)
            {
                case StructureTabs.Tracks:
                    model.Tracks = (await _tracks.ListAsync()).Value;
                    break;
                case StructureTabs.Profiles:
                    model.Tracks = (await _tracks.ListAsync()).Value;
                    model.Profiles = (await _profiles.ListAsync(filter.TrackId)).Value;
                    break;
                case StructureTabs.Specializations:
                    model.Tracks = (await _tracks.ListAsync()).Value;
                    model.FilterProfiles = (await _profiles.ListAsync(filter.TrackId)).Value!;
                    // A profile of another track than the chosen one is ignored.
                    if (filter.ProfileId != null && model.FilterProfiles.All(p => p.Id != filter.ProfileId)) filter.ProfileId = null;
                    model.Specializations = (await _specializations.ListAsync(filter.TrackId, filter.ProfileId)).Value;
                    break;
                case StructureTabs.Regimes:
                    model.Regimes = (await _regimes.ListAsync()).Value;
                    break;
                default:
                    model.Cycles = (await _cycles.ListAsync()).Value;
                    break;
            }
            return model;
        }
    }
}
