using System;
using System.Linq;
using System.Threading.Tasks;
using DocumentPortal.Authorization;
using DocumentPortal.Services;
using DocumentPortal.Services.Structure;
using DocumentPortal.ViewModels.Structure;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace DocumentPortal.Controllers
{
    /// <summary>Dialogs and buttons of the education-structure page (see StructureController).</summary>
    [Authorize]
    [RequireInstitution(InstitutionPolicies.InstitutionMember)]
    [AutoValidateAntiforgeryToken]
    public abstract class StructureEditorController : AppControllerBase
    {
        protected abstract string Tab { get; }
        protected string PageUrl => StructureController.PageUrl(Url, Tab);

        protected IActionResult Changed(string messageKey) => ModalEvent(StructureController.ChangedEvent, messageKey, PageUrl);

        protected IActionResult Live(ServiceResult result, string messageKey) =>
            LiveResult(result, StructureController.ChangedEvent, messageKey, PageUrl);

        protected static string? Version(byte[] rowVersion) => Convert.ToBase64String(rowVersion);
        protected static byte[]? Version(string? rowVersion) => SchoolYearsController.DecodeRowVersion(rowVersion);

        /// <summary>404/403, or the error shown in the form.</summary>
        protected async Task<IActionResult> FormErrorAsync(ServiceResult result, string view, object model, Func<Task>? reload = null)
        {
            var fatal = FatalResult(result);
            if (fatal != null) return fatal;
            AddError(result, "Input");
            if (reload != null) await reload();
            return ModalForm(view, model);
        }
    }

    public class EducationCyclesController : StructureEditorController
    {
        private const string Form = "~/Views/Structure/Forms/_CycleForm.cshtml";
        private readonly IEducationCycleService _cycles;

        public EducationCyclesController(IEducationCycleService cycles) => _cycles = cycles;

        protected override string Tab => StructureTabs.Cycles;

        [HttpGet]
        public IActionResult Create() => _cycles.Permissions.CanManage ? ModalForm(Form, new EducationCycleFormModel()) : Forbid();

        [HttpPost]
        public async Task<IActionResult> Create(EducationCycleFormModel model)
        {
            model.Id = null;
            if (!ModelState.IsValid) return ModalForm(Form, model);
            var result = await _cycles.CreateAsync(model.Input);
            if (!result.Succeeded) return await FormErrorAsync(result, Form, model);
            return Changed("The cycle was added and its levels were generated.");
        }

        [HttpGet]
        public async Task<IActionResult> Edit(int id)
        {
            if (!_cycles.Permissions.CanManage) return Forbid();
            var cycle = await _cycles.GetAsync(id);
            if (!cycle.Succeeded) return FatalResult(cycle) ?? NotFound();
            var c = cycle.Value!;
            return ModalForm(Form, new EducationCycleFormModel
            {
                Id = id,
                RowVersion = Version(c.RowVersion),
                ConfirmedRange = EducationCycleFormModel.Range(c.GradeFrom, c.GradeTo),
                Input = new EducationCycleInput
                {
                    Code = c.Code, Name = c.Name, GradeFrom = c.GradeFrom, GradeTo = c.GradeTo, DisplayOrder = c.DisplayOrder, Color = c.Color
                }
            });
        }

        /// <summary>
        /// A new interval is saved only after its effect on the levels was shown (levels added, reactivated or left
        /// outside); the form comes back with the preview and the user confirms it.
        /// </summary>
        [HttpPost]
        public async Task<IActionResult> Edit(int id, EducationCycleFormModel model)
        {
            model.Id = id;
            if (!ModelState.IsValid) return ModalForm(Form, model);
            var range = EducationCycleFormModel.Range(model.Input.GradeFrom, model.Input.GradeTo);
            if (model.ConfirmedRange != range)
            {
                var preview = await _cycles.PreviewRangeAsync(id, model.Input.GradeFrom!.Value, model.Input.GradeTo!.Value);
                if (!preview.Succeeded) return await FormErrorAsync(preview, Form, model);
                if (preview.Value!.HasChanges)
                {
                    model.Preview = preview.Value;
                    ModelState.Remove(nameof(model.ConfirmedRange));
                    model.ConfirmedRange = range;
                    return ModalForm(Form, model);
                }
            }
            var result = await _cycles.UpdateAsync(id, model.Input, Version(model.RowVersion));
            if (!result.Succeeded) return await FormErrorAsync(result, Form, model);
            return Changed("The cycle was saved.");
        }

        [HttpPost]
        public async Task<IActionResult> Activate(int id) => Live(await _cycles.SetActiveAsync(id, true), "The cycle was activated.");

        [HttpPost]
        public async Task<IActionResult> Deactivate(int id) => Live(await _cycles.SetActiveAsync(id, false), "The cycle was deactivated.");

        [HttpPost]
        public async Task<IActionResult> Delete(int id) => Live(await _cycles.DeleteAsync(id), "The cycle was deleted.");
    }

    public class GradeLevelsController : StructureEditorController
    {
        private const string Form = "~/Views/Structure/Forms/_LevelForm.cshtml";
        private readonly IEducationCycleService _cycles;

        public GradeLevelsController(IEducationCycleService cycles) => _cycles = cycles;

        protected override string Tab => StructureTabs.Cycles;

        [HttpGet]
        public async Task<IActionResult> Edit(int id)
        {
            if (!_cycles.Permissions.CanManage) return Forbid();
            var level = await _cycles.GetLevelAsync(id);
            if (!level.Succeeded) return FatalResult(level) ?? NotFound();
            var l = level.Value!;
            return ModalForm(Form, new GradeLevelFormModel
            {
                Id = id, RowVersion = Version(l.RowVersion), CycleName = l.EducationCycle!.Name, GradeNumber = l.GradeNumber,
                Input = new GradeLevelInput { DisplayName = l.DisplayName, ShortName = l.ShortName, DisplayOrder = l.DisplayOrder }
            });
        }

        [HttpPost]
        public async Task<IActionResult> Edit(int id, GradeLevelFormModel model)
        {
            model.Id = id;
            async Task Reload()
            {
                var level = (await _cycles.GetLevelAsync(id)).Value;
                if (level == null) return;
                model.CycleName = level.EducationCycle!.Name;
                model.GradeNumber = level.GradeNumber;
            }
            if (!ModelState.IsValid)
            {
                await Reload();
                return ModalForm(Form, model);
            }
            var result = await _cycles.UpdateLevelAsync(id, model.Input, Version(model.RowVersion));
            if (!result.Succeeded) return await FormErrorAsync(result, Form, model, Reload);
            return Changed("The level was saved.");
        }

        [HttpPost]
        public async Task<IActionResult> Activate(int id) => Live(await _cycles.SetLevelActiveAsync(id, true), "The level was activated.");

        [HttpPost]
        public async Task<IActionResult> Deactivate(int id) => Live(await _cycles.SetLevelActiveAsync(id, false), "The level was deactivated.");

        [HttpPost]
        public async Task<IActionResult> Delete(int id) => Live(await _cycles.DeleteLevelAsync(id), "The level was deleted.");
    }

    public class EducationTracksController : StructureEditorController
    {
        private const string Form = "~/Views/Structure/Forms/_TrackForm.cshtml";
        private readonly IEducationTrackService _tracks;
        private readonly IEducationCycleService _cycles;

        public EducationTracksController(IEducationTrackService tracks, IEducationCycleService cycles)
        {
            _tracks = tracks;
            _cycles = cycles;
        }

        protected override string Tab => StructureTabs.Tracks;

        private async Task<EducationTrackFormModel> FillAsync(EducationTrackFormModel model)
        {
            model.Cycles = (await _cycles.ListAsync()).Value!;
            return model;
        }

        [HttpGet]
        public async Task<IActionResult> Create() =>
            _tracks.Permissions.CanManage ? ModalForm(Form, await FillAsync(new EducationTrackFormModel())) : Forbid();

        [HttpPost]
        public async Task<IActionResult> Create(EducationTrackFormModel model)
        {
            model.Id = null;
            if (!ModelState.IsValid) return ModalForm(Form, await FillAsync(model));
            var result = await _tracks.CreateAsync(model.Input);
            if (!result.Succeeded) return await FormErrorAsync(result, Form, model, () => FillAsync(model));
            return Changed("The track was added.");
        }

        [HttpGet]
        public async Task<IActionResult> Edit(int id)
        {
            if (!_tracks.Permissions.CanManage) return Forbid();
            var track = await _tracks.GetAsync(id);
            if (!track.Succeeded) return FatalResult(track) ?? NotFound();
            var t = track.Value!;
            return ModalForm(Form, await FillAsync(new EducationTrackFormModel
            {
                Id = id, RowVersion = Version(t.RowVersion),
                Input = new EducationTrackInput
                {
                    Code = t.Code, Name = t.Name, Description = t.Description, DisplayOrder = t.DisplayOrder,
                    CycleIds = t.Cycles.Select(c => c.EducationCycleId).ToList()
                }
            }));
        }

        [HttpPost]
        public async Task<IActionResult> Edit(int id, EducationTrackFormModel model)
        {
            model.Id = id;
            if (!ModelState.IsValid) return ModalForm(Form, await FillAsync(model));
            var result = await _tracks.UpdateAsync(id, model.Input, Version(model.RowVersion));
            if (!result.Succeeded) return await FormErrorAsync(result, Form, model, () => FillAsync(model));
            return Changed("The track was saved.");
        }

        [HttpPost]
        public async Task<IActionResult> Activate(int id) => Live(await _tracks.ActivateAsync(id), "The track was activated.");

        [HttpPost]
        public async Task<IActionResult> Deactivate(int id) => Live(await _tracks.DeactivateAsync(id), "The track was deactivated.");

        [HttpPost]
        public async Task<IActionResult> Delete(int id) => Live(await _tracks.DeleteAsync(id), "The track was deleted.");
    }

    public class ProfilesController : StructureEditorController
    {
        private const string Form = "~/Views/Structure/Forms/_ProfileForm.cshtml";
        private readonly IProfileService _profiles;
        private readonly IEducationTrackService _tracks;

        public ProfilesController(IProfileService profiles, IEducationTrackService tracks)
        {
            _profiles = profiles;
            _tracks = tracks;
        }

        protected override string Tab => StructureTabs.Profiles;

        private async Task<ProfileFormModel> FillAsync(ProfileFormModel model)
        {
            model.Tracks = (await _tracks.ListAsync()).Value!;
            return model;
        }

        /// <summary>The track chosen in the page filter is proposed for the new profile.</summary>
        [HttpGet]
        public async Task<IActionResult> Create(int? trackId) =>
            _profiles.Permissions.CanManage
                ? ModalForm(Form, await FillAsync(new ProfileFormModel { Input = new ProfileInput { EducationTrackId = trackId } }))
                : Forbid();

        [HttpPost]
        public async Task<IActionResult> Create(ProfileFormModel model)
        {
            model.Id = null;
            if (!ModelState.IsValid) return ModalForm(Form, await FillAsync(model));
            var result = await _profiles.CreateAsync(model.Input);
            if (!result.Succeeded) return await FormErrorAsync(result, Form, model, () => FillAsync(model));
            return Changed("The profile was added.");
        }

        [HttpGet]
        public async Task<IActionResult> Edit(int id)
        {
            if (!_profiles.Permissions.CanManage) return Forbid();
            var profile = await _profiles.GetAsync(id);
            if (!profile.Succeeded) return FatalResult(profile) ?? NotFound();
            var p = profile.Value!;
            return ModalForm(Form, await FillAsync(new ProfileFormModel
            {
                Id = id, RowVersion = Version(p.RowVersion),
                Input = new ProfileInput
                {
                    Code = p.Code, Name = p.Name, Description = p.Description, DisplayOrder = p.DisplayOrder, EducationTrackId = p.EducationTrackId
                }
            }));
        }

        [HttpPost]
        public async Task<IActionResult> Edit(int id, ProfileFormModel model)
        {
            model.Id = id;
            if (!ModelState.IsValid) return ModalForm(Form, await FillAsync(model));
            var result = await _profiles.UpdateAsync(id, model.Input, Version(model.RowVersion));
            if (!result.Succeeded) return await FormErrorAsync(result, Form, model, () => FillAsync(model));
            return Changed("The profile was saved.");
        }

        [HttpPost]
        public async Task<IActionResult> Activate(int id) => Live(await _profiles.ActivateAsync(id), "The profile was activated.");

        [HttpPost]
        public async Task<IActionResult> Deactivate(int id) => Live(await _profiles.DeactivateAsync(id), "The profile was deactivated.");

        [HttpPost]
        public async Task<IActionResult> Delete(int id) => Live(await _profiles.DeleteAsync(id), "The profile was deleted.");
    }

    public class SpecializationsController : StructureEditorController
    {
        private const string Form = "~/Views/Structure/Forms/_SpecializationForm.cshtml";
        private readonly ISpecializationService _specializations;
        private readonly IProfileService _profiles;

        public SpecializationsController(ISpecializationService specializations, IProfileService profiles)
        {
            _specializations = specializations;
            _profiles = profiles;
        }

        protected override string Tab => StructureTabs.Specializations;

        private async Task<SpecializationFormModel> FillAsync(SpecializationFormModel model)
        {
            model.Profiles = (await _profiles.ListAsync()).Value!;
            return model;
        }

        /// <summary>The profile chosen in the page filter is proposed for the new specialization.</summary>
        [HttpGet]
        public async Task<IActionResult> Create(int? profileId) =>
            _specializations.Permissions.CanManage
                ? ModalForm(Form, await FillAsync(new SpecializationFormModel { Input = new SpecializationInput { ProfileId = profileId } }))
                : Forbid();

        [HttpPost]
        public async Task<IActionResult> Create(SpecializationFormModel model)
        {
            model.Id = null;
            if (!ModelState.IsValid) return ModalForm(Form, await FillAsync(model));
            var result = await _specializations.CreateAsync(model.Input);
            if (!result.Succeeded) return await FormErrorAsync(result, Form, model, () => FillAsync(model));
            return Changed("The specialization was added.");
        }

        [HttpGet]
        public async Task<IActionResult> Edit(int id)
        {
            if (!_specializations.Permissions.CanManage) return Forbid();
            var item = await _specializations.GetAsync(id);
            if (!item.Succeeded) return FatalResult(item) ?? NotFound();
            var s = item.Value!;
            return ModalForm(Form, await FillAsync(new SpecializationFormModel
            {
                Id = id, RowVersion = Version(s.RowVersion),
                Input = new SpecializationInput
                {
                    Code = s.Code, Name = s.Name, ShortName = s.ShortName, Description = s.Description,
                    DisplayOrder = s.DisplayOrder, ProfileId = s.ProfileId
                }
            }));
        }

        [HttpPost]
        public async Task<IActionResult> Edit(int id, SpecializationFormModel model)
        {
            model.Id = id;
            if (!ModelState.IsValid) return ModalForm(Form, await FillAsync(model));
            var result = await _specializations.UpdateAsync(id, model.Input, Version(model.RowVersion));
            if (!result.Succeeded) return await FormErrorAsync(result, Form, model, () => FillAsync(model));
            return Changed("The specialization was saved.");
        }

        [HttpPost]
        public async Task<IActionResult> Activate(int id) => Live(await _specializations.ActivateAsync(id), "The specialization was activated.");

        [HttpPost]
        public async Task<IActionResult> Deactivate(int id) => Live(await _specializations.DeactivateAsync(id), "The specialization was deactivated.");

        [HttpPost]
        public async Task<IActionResult> Delete(int id) => Live(await _specializations.DeleteAsync(id), "The specialization was deleted.");
    }

    public class StudyRegimesController : StructureEditorController
    {
        private const string Form = "~/Views/Structure/Forms/_StudyRegimeForm.cshtml";
        private readonly IStudyRegimeService _regimes;

        public StudyRegimesController(IStudyRegimeService regimes) => _regimes = regimes;

        protected override string Tab => StructureTabs.Regimes;

        [HttpGet]
        public IActionResult Create() => _regimes.Permissions.CanManage ? ModalForm(Form, new StudyRegimeFormModel()) : Forbid();

        [HttpPost]
        public async Task<IActionResult> Create(StudyRegimeFormModel model)
        {
            model.Id = null;
            if (!ModelState.IsValid) return ModalForm(Form, model);
            var result = await _regimes.CreateAsync(model.Input);
            if (!result.Succeeded) return await FormErrorAsync(result, Form, model);
            return Changed("The study regime was added.");
        }

        [HttpGet]
        public async Task<IActionResult> Edit(int id)
        {
            if (!_regimes.Permissions.CanManage) return Forbid();
            var item = await _regimes.GetAsync(id);
            if (!item.Succeeded) return FatalResult(item) ?? NotFound();
            var r = item.Value!;
            return ModalForm(Form, new StudyRegimeFormModel
            {
                Id = id, RowVersion = Version(r.RowVersion),
                Input = new StudyRegimeInput { Code = r.Code, Name = r.Name, Description = r.Description, DisplayOrder = r.DisplayOrder }
            });
        }

        [HttpPost]
        public async Task<IActionResult> Edit(int id, StudyRegimeFormModel model)
        {
            model.Id = id;
            if (!ModelState.IsValid) return ModalForm(Form, model);
            var result = await _regimes.UpdateAsync(id, model.Input, Version(model.RowVersion));
            if (!result.Succeeded) return await FormErrorAsync(result, Form, model);
            return Changed("The study regime was saved.");
        }

        [HttpPost]
        public async Task<IActionResult> Activate(int id) => Live(await _regimes.SetActiveAsync(id, true), "The study regime was activated.");

        [HttpPost]
        public async Task<IActionResult> Deactivate(int id) => Live(await _regimes.SetActiveAsync(id, false), "The study regime was deactivated.");

        [HttpPost]
        public async Task<IActionResult> Delete(int id) => Live(await _regimes.DeleteAsync(id), "The study regime was deleted.");
    }

    /// <summary>Quick setup: choose a predefined structure, see what is created and what already exists, then apply.</summary>
    public class StructureQuickSetupController : StructureEditorController
    {
        private const string Form = "~/Views/Structure/Forms/_QuickSetup.cshtml";
        private readonly IStructureQuickSetupService _setup;

        public StructureQuickSetupController(IStructureQuickSetupService setup) => _setup = setup;

        protected override string Tab => StructureTabs.Cycles;

        [HttpGet]
        public IActionResult Index() =>
            _setup.Permissions.CanManage
                ? ModalForm(Form, new QuickSetupModel
                {
                    Input = new QuickSetupInput
                    {
                        Primary = true, LowerSecondary = true, HighSchool = true,
                        TheoreticalTrack = true, TechnologicalTrack = true, VocationalTrack = true, StudyRegimes = true
                    }
                })
                : Forbid();

        /// <summary>mode=preview shows the list; mode=apply creates the missing items.</summary>
        [HttpPost]
        public async Task<IActionResult> Index(QuickSetupModel model, string? mode)
        {
            if (mode != "apply")
            {
                var preview = await _setup.PreviewAsync(model.Input);
                if (!preview.Succeeded) return await FormErrorAsync(preview, Form, model);
                model.Preview = preview.Value;
                return ModalForm(Form, model);
            }
            var result = await _setup.ApplyAsync(model.Input);
            if (!result.Succeeded) return await FormErrorAsync(result, Form, model);
            return result.Value!.ToCreate == 0
                ? Changed("The structure was already configured; nothing was added.")
                : Changed("The predefined structure was added.");
        }
    }
}
