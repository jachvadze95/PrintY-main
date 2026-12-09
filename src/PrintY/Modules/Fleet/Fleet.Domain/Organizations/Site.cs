using BuildingBlocks.Domain.Identifiers;
using Fleet.Contracts;

namespace Fleet.Domain.Organizations;

/// <summary>A site of an organization, where printers stand. Created only through <see cref="Organization.AddSite"/>.</summary>
public sealed class Site
{
    private Site()
    {
        Name = null!;
        NormalizedName = null!;
    }

    private Site(SiteId id, OrganizationId organizationId, string name, DateTimeOffset createdAt)
    {
        Id = id;
        OrganizationId = organizationId;
        Name = name;
        NormalizedName = Normalize(name);
        CreatedAt = createdAt;
    }

    public SiteId Id { get; private set; }

    public OrganizationId OrganizationId { get; private set; }

    public string Name { get; private set; }

    /// <summary>When the site was added, in UTC.</summary>
    public DateTimeOffset CreatedAt { get; private set; }

    /// <summary>The upper-case name, unique per organization in the database: the backstop of the aggregate's rule.</summary>
    private string NormalizedName { get; set; }

    internal static Site Create(OrganizationId organizationId, string name, TimeProvider clock) =>
        new(StronglyTypedId.New<SiteId>(clock), organizationId, name, clock.GetUtcNow());

    internal static string Normalize(string name) => name.ToUpperInvariant();
}
