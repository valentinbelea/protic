using DocumentPortal.Models.Institutions;
using DocumentPortal.Services.Structure;
using DocumentPortal.Services.Subjects;
using DocumentPortal.Services.Tenancy;

namespace DocumentPortal.Services.Curriculum
{
    /// <summary>
    /// Rights on the curriculum templates (roles accumulate).
    ///
    /// | Who                                    | Catalog, own templates | Manage own templates, take over, mappings | Publish own |
    /// |----------------------------------------|------------------------|-------------------------------------------|-------------|
    /// | InstitutionAdmin, TimetableManager     | view                   | yes                                       | yes         |
    /// | Director                               | view                   | no                                        | yes         |
    /// | Secretariat, Teacher, Viewer           | view                   | no                                        | no          |
    /// | Platform administrator (global Admin)  | global catalog: create, edit drafts, publish, version, archive, mark official |
    ///
    /// Institutions see only the published global templates and never change them. Creating missing nomenclature
    /// elements during a takeover also requires the rights of that nomenclature (structure, subjects).
    /// </summary>
    public sealed record CurriculumPermissions(bool CanView, bool CanManage, bool CanPublish, bool CanManageGlobal,
        bool CanCreateStructure, bool CanCreateSubjects)
    {
        public static CurriculumPermissions For(ITenantContext tenant)
        {
            var member = tenant.InstitutionId != null && tenant.Roles.Count > 0;
            var manage = member && (tenant.HasRole(InstitutionRoleCodes.InstitutionAdmin) || tenant.HasRole(InstitutionRoleCodes.TimetableManager));
            var publish = manage || member && tenant.HasRole(InstitutionRoleCodes.Director);
            return new CurriculumPermissions(member, manage, publish, tenant.IsPlatformAdmin,
                StructurePermissions.For(tenant).CanManage, SubjectPermissions.For(tenant).CanManageSubjects);
        }

        /// <summary>Rights on a template of the given scope (null = global).</summary>
        public bool CanEdit(int? institutionId) => institutionId == null ? CanManageGlobal : CanManage;
        public bool CanPublishScope(int? institutionId) => institutionId == null ? CanManageGlobal : CanPublish;
    }
}
