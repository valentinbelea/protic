using System.Linq;
using System.Threading.Tasks;
using DocumentPortal.Services.Institutions;
using DocumentPortal.Services.Tenancy;
using DocumentPortal.ViewModels.Institutions;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace DocumentPortal.Controllers
{
    /// <summary>
    /// "Members and roles". Institution administrators manage the active institution; the platform
    /// administrator may pass ?institutionId= to manage any institution. Every operation is
    /// authorized again by IInstitutionMembershipService, so a posted institution id is never trusted.
    /// </summary>
    [Authorize]
    [AutoValidateAntiforgeryToken]
    public class InstitutionMembersController : AppControllerBase
    {
        private readonly IInstitutionMembershipService _members;
        private readonly IInstitutionService _institutions;
        private readonly ITenantContext _tenant;

        public InstitutionMembersController(IInstitutionMembershipService members, IInstitutionService institutions, ITenantContext tenant)
        {
            _members = members;
            _institutions = institutions;
            _tenant = tenant;
        }

        /// <summary>Platform administrators may target any institution; everyone else only the active one.</summary>
        private int? Target(int? institutionId) =>
            institutionId != null && _tenant.IsPlatformAdmin ? institutionId : _tenant.InstitutionId;

        private IActionResult NoInstitution() =>
            _tenant.RequiresSelection
                ? RedirectToAction("Select", "MyInstitutions", new { returnUrl = Request.Path + Request.QueryString })
                : RedirectToAction("Index", "MyInstitutions");

        private string IndexUrl(int? institutionId) =>
            Url.Action(nameof(Index), new { institutionId = _tenant.IsPlatformAdmin ? institutionId : null })!;

        public async Task<IActionResult> Index(int? institutionId)
        {
            var target = Target(institutionId);
            if (target == null) return NoInstitution();

            var members = await _members.GetMembersAsync(target.Value);
            if (!members.Succeeded) return FatalResult(members) ?? Forbid();
            var institution = await _institutions.GetAsync(target.Value);
            if (!institution.Succeeded) return FatalResult(institution) ?? NotFound();

            return View(new InstitutionMembersModel
            {
                Institution = institution.Value!,
                RouteInstitutionId = _tenant.IsPlatformAdmin ? institutionId : null,
                Members = members.Value!,
                Roles = await _members.GetRolesAsync()
            });
        }

        [HttpGet]
        public async Task<IActionResult> Add(int? institutionId)
        {
            var target = Target(institutionId);
            if (target == null) return NoInstitution();
            var check = await _members.GetMembersAsync(target.Value);
            if (!check.Succeeded) return FatalResult(check) ?? Forbid();

            return ModalForm("_AddMemberForm", new AddMemberModel
            {
                InstitutionId = _tenant.IsPlatformAdmin ? institutionId : null,
                AvailableRoles = await _members.GetRolesAsync()
            });
        }

        [HttpPost]
        public async Task<IActionResult> Add(AddMemberModel model)
        {
            var target = Target(model.InstitutionId);
            if (target == null) return NoInstitution();
            model.AvailableRoles = await _members.GetRolesAsync();
            if (!ModelState.IsValid) return ModalForm("_AddMemberForm", model);

            var result = await _members.AddMemberAsync(target.Value, model.Username, model.Roles);
            if (!result.Succeeded)
            {
                var fatal = FatalResult(result);
                if (fatal != null) return fatal;
                AddError(result);
                return ModalForm("_AddMemberForm", model);
            }
            return ModalSuccess(IndexUrl(model.InstitutionId), "The member was added.");
        }

        [HttpGet]
        public async Task<IActionResult> Roles(int id, int? institutionId)
        {
            var target = Target(institutionId);
            if (target == null) return NoInstitution();
            var member = await _members.GetMemberAsync(target.Value, id);
            if (!member.Succeeded) return FatalResult(member) ?? NotFound();

            return ModalForm("_MemberRolesForm", new MemberRolesModel
            {
                InstitutionId = _tenant.IsPlatformAdmin ? institutionId : null,
                MembershipId = id,
                Username = member.Value!.Username,
                Roles = member.Value.Roles.ToList(),
                AvailableRoles = await _members.GetRolesAsync()
            });
        }

        [HttpPost]
        public async Task<IActionResult> Roles(MemberRolesModel model)
        {
            var target = Target(model.InstitutionId);
            if (target == null) return NoInstitution();
            model.AvailableRoles = await _members.GetRolesAsync();

            var result = await _members.UpdateRolesAsync(target.Value, model.MembershipId, model.Roles);
            if (!result.Succeeded)
            {
                var fatal = FatalResult(result);
                if (fatal != null) return fatal;
                AddError(result);
                var member = await _members.GetMemberAsync(target.Value, model.MembershipId);
                model.Username = member.Value?.Username ?? model.Username;
                return ModalForm("_MemberRolesForm", model);
            }
            return ModalSuccess(IndexUrl(model.InstitutionId), "The roles were saved.");
        }

        [HttpPost]
        public async Task<IActionResult> SetActive(int id, bool isActive, int? institutionId)
        {
            var target = Target(institutionId);
            if (target == null) return NoInstitution();
            var back = IndexUrl(institutionId);
            var result = await _members.SetActiveAsync(target.Value, id, isActive);
            if (!result.Succeeded) return ActionFailure(result, back);
            return Success(back, isActive ? "The membership was activated." : "The membership was deactivated.");
        }

        [HttpPost]
        public async Task<IActionResult> Remove(int id, int? institutionId)
        {
            var target = Target(institutionId);
            if (target == null) return NoInstitution();
            var back = IndexUrl(institutionId);
            var result = await _members.RemoveAsync(target.Value, id);
            if (!result.Succeeded) return ActionFailure(result, back);
            return Success(back, "The member was removed from the institution.");
        }
    }
}
