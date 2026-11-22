namespace TradeJobbook.Domain.Technicians;

/// <summary>
/// A service category a technician is qualified for. Managed through <see cref="Technician.SetSkills"/>.
/// </summary>
public sealed class TechnicianSkill
{
    public Guid TechnicianId { get; private set; }
    public Guid ServiceCategoryId { get; private set; }

    // Required by Entity Framework Core when loading from the database.
    private TechnicianSkill()
    {
    }

    internal TechnicianSkill(Guid technicianId, Guid serviceCategoryId)
    {
        TechnicianId = technicianId;
        ServiceCategoryId = serviceCategoryId;
    }
}
