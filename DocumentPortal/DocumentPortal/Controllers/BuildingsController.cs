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
    [Authorize]
    [RequireInstitution(InstitutionPolicies.InstitutionMember)]
    [AutoValidateAntiforgeryToken]
    public class BuildingsController : AppControllerBase
    {
        private readonly IBuildingService _buildings;

        public BuildingsController(IBuildingService buildings) => _buildings = buildings;

        private string PageUrl => Url.Action("Index", "Infrastructure", new { tab = InfrastructureTabs.Buildings })!;

        [HttpGet]
        public IActionResult Create() =>
            _buildings.Permissions.CanManageRooms ? ModalForm("_BuildingForm", new BuildingFormModel()) : Forbid();

        [HttpPost]
        public async Task<IActionResult> Create(BuildingFormModel model)
        {
            if (!ModelState.IsValid) return ModalForm("_BuildingForm", model);
            var result = await _buildings.CreateAsync(model.Input);
            if (!result.Succeeded) return FormError(result, model);
            return ModalEvent(InfrastructureController.ChangedEvent, "The building was added.", PageUrl);
        }

        [HttpGet]
        public async Task<IActionResult> Edit(int id)
        {
            if (!_buildings.Permissions.CanManageRooms) return Forbid();
            var building = await _buildings.GetAsync(id);
            if (!building.Succeeded) return FatalResult(building) ?? NotFound();
            var b = building.Value!;
            return ModalForm("_BuildingForm", new BuildingFormModel
            {
                Id = b.Id,
                RowVersion = Convert.ToBase64String(b.RowVersion),
                Input = new BuildingInput { Code = b.Code, Name = b.Name, Address = b.Address, Notes = b.Notes }
            });
        }

        [HttpPost]
        public async Task<IActionResult> Edit(int id, BuildingFormModel model)
        {
            model.Id = id;
            if (!ModelState.IsValid) return ModalForm("_BuildingForm", model);
            var result = await _buildings.UpdateAsync(id, model.Input, SchoolYearsController.DecodeRowVersion(model.RowVersion));
            if (!result.Succeeded) return FormError(result, model);
            return ModalEvent(InfrastructureController.ChangedEvent, "The building was saved.", PageUrl);
        }

        [HttpPost]
        public async Task<IActionResult> Activate(int id) =>
            LiveResult(await _buildings.ActivateAsync(id), InfrastructureController.ChangedEvent, "The building was activated.", PageUrl);

        [HttpPost]
        public async Task<IActionResult> Delete(int id) =>
            LiveResult(await _buildings.DeleteAsync(id), InfrastructureController.ChangedEvent, "The building was deleted.", PageUrl);

        /// <summary>Deactivation dialog: when active rooms are in the building, the user chooses what happens to them.</summary>
        [HttpGet]
        public async Task<IActionResult> Deactivate(int id)
        {
            var model = await DeactivateModelAsync(id);
            return model == null ? NotFound() : ModalForm("_DeactivateForm", model);
        }

        [HttpPost]
        public async Task<IActionResult> Deactivate(DeactivateModel model)
        {
            var result = await _buildings.DeactivateAsync(model.Id, model.Action, model.TargetId);
            if (result.Succeeded) return ModalEvent(InfrastructureController.ChangedEvent, "The building was deactivated.", PageUrl);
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
            if (!_buildings.Permissions.CanManageRooms) return null;
            var list = (await _buildings.ListAsync()).Value!;
            var building = list.FirstOrDefault(b => b.Id == id);
            if (building == null) return null;
            var targets = list.Where(b => b.IsActive && b.Id != id).Select(b => new KeyValuePair<int, string>(b.Id, b.Name)).ToList();
            return new DeactivateModel
            {
                Id = id,
                Controller = "Buildings",
                TargetId = targets.Count > 0 ? targets[0].Key : null,
                Name = building.Name,
                ActiveRooms = building.ActiveRooms,
                AllowNoTarget = true,
                Action = building.ActiveRooms > 0 ? DependentRoomsAction.MoveRooms : DependentRoomsAction.None,
                Targets = targets
            };
        }

        [HttpGet]
        public async Task<IActionResult> TravelTimes()
        {
            var matrix = await _buildings.GetTravelTimesAsync();
            if (!matrix.Succeeded) return FatalResult(matrix) ?? Forbid();
            return ModalForm("_TravelTimes", new TravelTimesModel { Matrix = matrix.Value!, CanEdit = _buildings.Permissions.CanManageRooms });
        }

        [HttpPost]
        public async Task<IActionResult> TravelTimes(TravelTimesModel model)
        {
            var values = new Dictionary<(int A, int B), short?>();
            foreach (var (key, raw) in model.Minutes ?? new Dictionary<string, string?>())
            {
                var parts = key.Split('-');
                if (parts.Length != 2 || !int.TryParse(parts[0], out var a) || !int.TryParse(parts[1], out var b)) return BadRequest();
                short? value = null;
                if (!string.IsNullOrWhiteSpace(raw))
                {
                    if (!short.TryParse(raw.Trim(), out var parsed) || parsed < 0 || parsed > 240)
                    {
                        ModelState.AddModelError($"Minutes[{key}]", L["Travel times must be between 0 and 240 minutes."]);
                        continue;
                    }
                    value = parsed;
                }
                values[InfrastructureKeys.Pair(a, b)] = value;
            }

            if (ModelState.IsValid)
            {
                var result = await _buildings.SaveTravelTimesAsync(values);
                if (result.Succeeded) return ModalEvent(InfrastructureController.ChangedEvent, "The travel times were saved.", PageUrl);
                var fatal = FatalResult(result);
                if (fatal != null) return fatal;
                AddError(result);
            }

            var matrix = await _buildings.GetTravelTimesAsync();
            if (!matrix.Succeeded) return FatalResult(matrix) ?? Forbid();
            model.Matrix = matrix.Value!;
            model.CanEdit = _buildings.Permissions.CanManageRooms;
            return ModalForm("_TravelTimes", model);
        }

        private IActionResult FormError(ServiceResult result, BuildingFormModel model)
        {
            var fatal = FatalResult(result);
            if (fatal != null) return fatal;
            AddError(result, nameof(BuildingFormModel.Input));
            return ModalForm("_BuildingForm", model);
        }
    }
}
