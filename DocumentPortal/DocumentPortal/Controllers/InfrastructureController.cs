using System.Threading.Tasks;
using DocumentPortal.Authorization;
using DocumentPortal.Services.Infrastructure;
using DocumentPortal.ViewModels.Infrastructure;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace DocumentPortal.Controllers
{
    /// <summary>
    /// Timetable › Configuration › Rooms and infrastructure: tabs Rooms (default), Room types, Buildings.
    /// The tab content is also served alone (Content) so the page refreshes it without a full reload,
    /// keeping the tab and the filters.
    /// </summary>
    [Authorize]
    [RequireInstitution(InstitutionPolicies.InstitutionMember)]
    [AutoValidateAntiforgeryToken]
    public class InfrastructureController : AppControllerBase
    {
        public const string ChangedEvent = "pt:live-changed";

        private readonly IRoomService _rooms;
        private readonly IRoomTypeService _types;
        private readonly IBuildingService _buildings;

        public InfrastructureController(IRoomService rooms, IRoomTypeService types, IBuildingService buildings)
        {
            _rooms = rooms;
            _types = types;
            _buildings = buildings;
        }

        public async Task<IActionResult> Index(string? tab, RoomFilter filter)
        {
            var model = await BuildAsync(tab, filter);
            return model == null ? Forbid() : View(model);
        }

        [HttpGet]
        public async Task<IActionResult> Content(string? tab, RoomFilter filter)
        {
            var model = await BuildAsync(tab, filter);
            return model == null ? Forbid() : PartialView("_TabContent", model);
        }

        private async Task<InfrastructurePageModel?> BuildAsync(string? tab, RoomFilter filter)
        {
            if (!_rooms.Permissions.CanView) return null;
            var model = new InfrastructurePageModel { Tab = InfrastructureTabs.Normalize(tab), Permissions = _rooms.Permissions };
            switch (model.Tab)
            {
                case InfrastructureTabs.Types:
                    model.Types = (await _types.ListAsync()).Value;
                    break;
                case InfrastructureTabs.Buildings:
                    model.Buildings = (await _buildings.ListAsync()).Value;
                    break;
                default:
                    model.Rooms = new RoomsTabModel
                    {
                        Filter = filter,
                        Result = (await _rooms.ListAsync(filter)).Value!,
                        Types = (await _types.ListAsync()).Value!,
                        Buildings = (await _buildings.ListAsync()).Value!
                    };
                    break;
            }
            return model;
        }
    }
}
