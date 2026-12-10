using BuildingBlocks.Domain.Identifiers;
using BuildingBlocks.Domain.Results;
using Fleet.Contracts;

namespace Fleet.Domain.Organizations;

/// <summary>An owner of sites and printers (ADR 0007); the aggregate root of its sites. Names are not unique.</summary>
public sealed class Organization
{
    private readonly List<Site> _sites = [];

    private Organization(OrganizationId id, string name, DateTimeOffset createdAt)
    {
        Id = id;
        Name = name;
        CreatedAt = createdAt;
    }

    public OrganizationId Id { get; private set; }

    public string Name { get; private set; }

    /// <summary>When the organization was created, in UTC.</summary>
    public DateTimeOffset CreatedAt { get; private set; }

    public IReadOnlyList<Site> Sites => _sites.AsReadOnly();

    /// <summary>A new organization; its name is trimmed, required and at most <see cref="Names.MaxLength"/> characters.</summary>
    public static Result<Organization> Create(string name, TimeProvider clock)
    {
        ArgumentNullException.ThrowIfNull(clock);

        return Names.Normalize(name) is { } valid
            ? new Organization(StronglyTypedId.New<OrganizationId>(clock), valid, clock.GetUtcNow())
            : FleetErrors.OrganizationNameInvalid;
    }

    /// <summary>
    /// Adds a site; its name is trimmed, required, at most <see cref="Names.MaxLength"/> characters, and unique within
    /// the organization, ignoring case.
    /// </summary>
    public Result<Site> AddSite(string name, TimeProvider clock)
    {
        ArgumentNullException.ThrowIfNull(clock);

        if (Names.Normalize(name) is not { } valid)
        {
            return FleetErrors.SiteNameInvalid;
        }

        if (_sites.Exists(site => string.Equals(site.Name, valid, StringComparison.OrdinalIgnoreCase)))
        {
            return FleetErrors.SiteNameTaken;
        }

        var site = Site.Create(Id, valid, clock);
        _sites.Add(site);
        return site;
    }
}
