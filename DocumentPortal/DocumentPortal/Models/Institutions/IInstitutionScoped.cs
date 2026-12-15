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
