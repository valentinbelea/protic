using System;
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
    [Authorize]
    [RequireInstitution(InstitutionPolicies.InstitutionMember)]
    [AutoValidateAntiforgeryToken]
    public class RoomsController : AppControllerBase
    {
        private readonly IRoomService _rooms;
        private readonly IRoomTypeService _types;
        private readonly IBuildingService _buildings;

        public RoomsController(IRoomService rooms, IRoomTypeService types, IBuildingService buildings)
        {
            _rooms = rooms;
            _types = types;
            _buildings = buildings;
        }

        private string PageUrl => Url.Action("Index", "Infrastructure", new { tab = InfrastructureTabs.Rooms })!;

        private async Task<T> WithListsAsync<T>(T model) where T : RoomFormLists
        {
            model.Types = await _types.ListSelectableAsync();
            model.Buildings = (await _buildings.ListAsync()).Value!
                .Where(b => b.IsActive)
                .Select(b => new Models.Infrastructure.Building { Id = b.Id, Code = b.Code, Name = b.Name })
                .ToList();
            return model;
        }

        /// <summary>New room, or a copy of an existing one (all data except the unique code).</summary>
        [HttpGet]
        public async Task<IActionResult> Create(int? duplicateFrom)
        {
            if (!_rooms.Permissions.CanManageRooms) return Forbid();
            var model = new RoomFormModel();
            if (duplicateFrom != null)
            {
                var source = await _rooms.GetAsync(duplicateFrom.Value);
                if (!source.Succeeded) return FatalResult(source) ?? NotFound();
                var r = source.Value!;
                model.DuplicateOf = r.Code;
                model.Input = new RoomInput
                {
                    Code = string.Empty, Name = r.Name, RoomTypeId = r.RoomTypeId, Capacity = r.Capacity,
                    EquippedSeats = r.EquippedSeats, BuildingId = r.BuildingId, Floor = r.Floor,
                    MaxConcurrentActivities = r.MaxConcurrentActivities, Notes = r.Notes
                };
            }
            return ModalForm("_RoomForm", await WithListsAsync(model));
        }

        [HttpPost]
        public async Task<IActionResult> Create(RoomFormModel model)
        {
            if (!ModelState.IsValid) return ModalForm("_RoomForm", await WithListsAsync(model));
            var result = await _rooms.CreateAsync(model.Input);
            if (!result.Succeeded) return await FormErrorAsync(result, model);
            return ModalEvent(InfrastructureController.ChangedEvent, "The room was added.", PageUrl);
        }

        [HttpGet]
        public async Task<IActionResult> Edit(int id)
        {
            if (!_rooms.Permissions.CanManageRooms) return Forbid();
            var room = await _rooms.GetAsync(id);
            if (!room.Succeeded) return FatalResult(room) ?? NotFound();
            var r = room.Value!;
            return ModalForm("_RoomForm", await WithListsAsync(new RoomFormModel
            {
                Id = r.Id,
                RowVersion = Convert.ToBase64String(r.RowVersion),
                Input = new RoomInput
                {
                    Code = r.Code, Name = r.Name, RoomTypeId = r.RoomTypeId, Capacity = r.Capacity,
                    EquippedSeats = r.EquippedSeats, BuildingId = r.BuildingId, Floor = r.Floor,
                    MaxConcurrentActivities = r.MaxConcurrentActivities, Notes = r.Notes
                }
            }));
        }

        [HttpPost]
        public async Task<IActionResult> Edit(int id, RoomFormModel model)
        {
            model.Id = id;
            if (!ModelState.IsValid) return ModalForm("_RoomForm", await WithListsAsync(model));
            var result = await _rooms.UpdateAsync(id, model.Input, SchoolYearsController.DecodeRowVersion(model.RowVersion));
            if (!result.Succeeded) return await FormErrorAsync(result, model);
            return ModalEvent(InfrastructureController.ChangedEvent, "The room was saved.", PageUrl);
        }

        [HttpPost]
        public async Task<IActionResult> SetActive(int id, bool isActive) =>
            LiveResult(await _rooms.SetActiveAsync(id, isActive), InfrastructureController.ChangedEvent,
                isActive ? "The room was activated." : "The room was deactivated.", PageUrl);

        [HttpPost]
        public async Task<IActionResult> Delete(int id) =>
            LiveResult(await _rooms.DeleteAsync(id), InfrastructureController.ChangedEvent, "The room was deleted.", PageUrl);

        [HttpGet]
        public async Task<IActionResult> Generate()
        {
            if (!_rooms.Permissions.CanManageRooms) return Forbid();
            var model = await WithListsAsync(new RoomGenerationModel());
            model.Input.RoomTypeId = model.Types.FirstOrDefault(t => t.Code == "GENERAL")?.Id;
            return ModalForm("_GenerateForm", model);
        }

        /// <summary>mode=preview shows the rooms to be created; mode=save creates the checked ones.</summary>
        [HttpPost]
        public async Task<IActionResult> Generate(RoomGenerationModel model, string? mode)
        {
            await WithListsAsync(model);
            if (!ModelState.IsValid) return ModalForm("_GenerateForm", model);

            if (mode != "save")
            {
                var preview = await _rooms.PreviewAsync(model.Input);
                if (!preview.Succeeded) return GenerationError(preview, model);
                model.Preview = preview.Value;
                // Existing codes are excluded by default; the others are checked.
                model.Input.Selected = preview.Value!.Where(p => !p.Exists).Select(p => p.Code).ToList();
                ModelState.Clear();
                return ModalForm("_GenerateForm", model);
            }

            var result = await _rooms.GenerateAsync(model.Input);
            if (!result.Succeeded)
            {
                model.Preview = (await _rooms.PreviewAsync(model.Input)).Value;
                return GenerationError(result, model);
            }
            var message = string.Format(L["{0} rooms were created, {1} skipped (existing codes)."].Value, result.Value!.Created, result.Value.Skipped);
            if (IsAjax) return Json(new { @event = InfrastructureController.ChangedEvent, message });
            TempData[SuccessKey] = message;
            return Redirect(PageUrl);
        }

        private IActionResult GenerationError(ServiceResult result, RoomGenerationModel model)
        {
            var fatal = FatalResult(result);
            if (fatal != null) return fatal;
            AddError(result, nameof(RoomGenerationModel.Input));
            return ModalForm("_GenerateForm", model);
        }

        private async Task<IActionResult> FormErrorAsync(ServiceResult result, RoomFormModel model)
        {
            var fatal = FatalResult(result);
            if (fatal != null) return fatal;
            AddError(result, nameof(RoomFormModel.Input));
            return ModalForm("_RoomForm", await WithListsAsync(model));
        }
    }
}
