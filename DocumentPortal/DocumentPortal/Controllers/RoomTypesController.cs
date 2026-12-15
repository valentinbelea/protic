using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using DocumentPortal.Authorization;
using DocumentPortal.Services;
using DocumentPortal.Services.Infrastructure;
using DocumentPortal.ViewModels.Infrastructure;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace DocumentPortal.Controllers
{
    /// <summary>Own room types of the active institution (system types are read only here).</summary>
    [Authorize]
    [RequireInstitution(InstitutionPolicies.InstitutionMember)]
    [AutoValidateAntiforgeryToken]
    public class RoomTypesController : AppControllerBase
    {
        private readonly IRoomTypeService _types;

        public RoomTypesController(IRoomTypeService types) => _types = types;

        private string PageUrl => Url.Action("Index", "Infrastructure", new { tab = InfrastructureTabs.Types })!;

        [HttpGet]
        public IActionResult Create() =>
            _types.Permissions.CanManageRoomTypes ? ModalForm("_RoomTypeForm", new RoomTypeFormModel()) : Forbid();

        [HttpPost]
        public async Task<IActionResult> Create(RoomTypeFormModel model)
        {
            model.System = false;
            if (!ModelState.IsValid) return ModalForm("_RoomTypeForm", model);
            var result = await _types.CreateAsync(model.Input);
            if (!result.Succeeded) return FormError(result, model);
            return ModalEvent(InfrastructureController.ChangedEvent, "The room type was added.", PageUrl);
        }

        [HttpGet]
        public async Task<IActionResult> Edit(int id)
        {
            if (!_types.Permissions.CanManageRoomTypes) return Forbid();
            var type = await _types.GetAsync(id);
            if (!type.Succeeded) return FatalResult(type) ?? NotFound();
            if (type.Value!.IsSystem) return Forbid();
            return ModalForm("_RoomTypeForm", ToForm(type.Value));
        }

        [HttpPost]
        public async Task<IActionResult> Edit(int id, RoomTypeFormModel model)
        {
            model.Id = id;
            model.System = false;
            if (!ModelState.IsValid) return ModalForm("_RoomTypeForm", model);
            var result = await _types.UpdateAsync(id, model.Input, SchoolYearsController.DecodeRowVersion(model.RowVersion));
            if (!result.Succeeded) return FormError(result, model);
            return ModalEvent(InfrastructureController.ChangedEvent, "The room type was saved.", PageUrl);
        }

        [HttpPost]
        public async Task<IActionResult> Activate(int id) =>
            LiveResult(await _types.ActivateAsync(id), InfrastructureController.ChangedEvent, "The room type was activated.", PageUrl);

        [HttpPost]
        public async Task<IActionResult> Delete(int id) =>
            LiveResult(await _types.DeleteAsync(id), InfrastructureController.ChangedEvent, "The room type was deleted.", PageUrl);

        [HttpGet]
        public async Task<IActionResult> Deactivate(int id)
        {
            var model = await DeactivateModelAsync(id);
            return model == null ? NotFound() : ModalForm("_DeactivateForm", model);
        }

        [HttpPost]
        public async Task<IActionResult> Deactivate(DeactivateModel model)
        {
            var result = await _types.DeactivateAsync(model.Id, model.Action, model.TargetId);
            if (result.Succeeded) return ModalEvent(InfrastructureController.ChangedEvent, "The room type was deactivated.", PageUrl);
            var fatal = FatalResult(result);
            if (fatal != null) return fatal;
            var fresh = await DeactivateModelAsync(model.Id);
            if (fresh == null) return NotFound();
            fresh.Action = model.Action;
            fresh.TargetId = model.TargetId;
            AddError(result);
            return ModalForm("_DeactivateForm", fresh);
        }

        private async Task<DeactivateModel?> DeactivateModelAsync(int id)
        {
            if (!_types.Permissions.CanManageRoomTypes) return null;
            var list = (await _types.ListAsync()).Value!;
            var type = list.FirstOrDefault(t => t.Id == id && !t.IsSystem);
            if (type == null) return null;
            return new DeactivateModel
            {
                Id = id,
                Controller = "RoomTypes",
                Name = type.Name,
                ActiveRooms = type.ActiveRooms,
                Action = type.ActiveRooms > 0 ? DependentRoomsAction.MoveRooms : DependentRoomsAction.None,
                Targets = list.Where(t => t.IsActive && t.Id != id).Select(t => new KeyValuePair<int, string>(t.Id, t.Name)).ToList()
            };
        }

        internal static RoomTypeFormModel ToForm(Models.Infrastructure.RoomType t) => new()
        {
            Id = t.Id,
            System = t.IsSystem,
            RowVersion = Convert.ToBase64String(t.RowVersion),
            Input = new RoomTypeInput { Code = t.Code, Name = t.Name, Description = t.Description, Color = t.Color }
        };

        private IActionResult FormError(ServiceResult result, RoomTypeFormModel model)
        {
            var fatal = FatalResult(result);
            if (fatal != null) return fatal;
            AddError(result, nameof(RoomTypeFormModel.Input));
            return ModalForm("_RoomTypeForm", model);
        }
    }

    /// <summary>System room types, shared by every institution (platform administrator).</summary>
    [Authorize(Policy = InstitutionPolicies.PlatformAdmin)]
    [AutoValidateAntiforgeryToken]
    public class SystemRoomTypesController : AppControllerBase
    {
        private readonly IRoomTypeService _types;

        public SystemRoomTypesController(IRoomTypeService types) => _types = types;

        private string IndexUrl => Url.Action(nameof(Index))!;

        public async Task<IActionResult> Index()
        {
            var list = await _types.ListSystemAsync();
            return list.Succeeded ? View(list.Value) : FatalResult(list) ?? Forbid();
        }

        [HttpGet]
        public IActionResult Create() => ModalForm("~/Views/RoomTypes/_RoomTypeForm.cshtml", new RoomTypeFormModel { System = true });

        [HttpPost]
        public async Task<IActionResult> Create(RoomTypeFormModel model)
        {
            model.System = true;
            if (!ModelState.IsValid) return ModalForm("~/Views/RoomTypes/_RoomTypeForm.cshtml", model);
            var result = await _types.CreateSystemAsync(model.Input);
            if (!result.Succeeded) return FormError(result, model);
            return ModalSuccess(IndexUrl, "The room type was added.");
        }

        [HttpGet]
        public async Task<IActionResult> Edit(int id)
        {
            var list = await _types.ListSystemAsync();
            var item = list.Value?.FirstOrDefault(t => t.Id == id);
            if (item == null) return NotFound();
            return ModalForm("~/Views/RoomTypes/_RoomTypeForm.cshtml", new RoomTypeFormModel
            {
                Id = id, System = true,
                Input = new RoomTypeInput { Code = item.Code, Name = item.Name, Description = item.Description, Color = item.Color }
            });
        }

        [HttpPost]
        public async Task<IActionResult> Edit(int id, RoomTypeFormModel model)
        {
            model.Id = id;
            model.System = true;
            if (!ModelState.IsValid) return ModalForm("~/Views/RoomTypes/_RoomTypeForm.cshtml", model);
            var result = await _types.UpdateSystemAsync(id, model.Input, null);
            if (!result.Succeeded) return FormError(result, model);
            return ModalSuccess(IndexUrl, "The room type was saved.");
        }

        [HttpPost]
        public async Task<IActionResult> SetActive(int id, bool isActive)
        {
            var result = await _types.SetSystemActiveAsync(id, isActive);
            return result.Succeeded
                ? Success(IndexUrl, isActive ? "The room type was activated." : "The room type was deactivated.")
                : ActionFailure(result, IndexUrl);
        }

        private IActionResult FormError(ServiceResult result, RoomTypeFormModel model)
        {
            var fatal = FatalResult(result);
            if (fatal != null) return fatal;
            AddError(result, nameof(RoomTypeFormModel.Input));
            return ModalForm("~/Views/RoomTypes/_RoomTypeForm.cshtml", model);
        }
    }
}
