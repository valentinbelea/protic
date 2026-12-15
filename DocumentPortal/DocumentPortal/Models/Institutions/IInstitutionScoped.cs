namespace DocumentPortal.Models.Institutions
{
    /// <summary>
    /// Marks an entity whose rows belong to one institution (tenant).
    /// ApplicationDbContext applies a global query filter and a write guard to every such entity.
    /// </summary>
    public interface IInstitutionScoped
    {
        int InstitutionId { get; }
    }
}

namespace DocumentPortal.Models.Institutions
{
    /// <summary>
    /// Nomenclature with shared system rows (InstitutionId null, managed by the platform administrator) and own rows
    /// of each institution (room types, activity types). Visible: system rows plus the rows of the active institution;
    /// system rows are written only in a platform scope.
    /// </summary>
    public interface ISharedNomenclature
    {
        int? InstitutionId { get; }
    }
}
