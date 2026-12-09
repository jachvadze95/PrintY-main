using BuildingBlocks.Domain.Identifiers;
using BuildingBlocks.Domain.Results;
using Fleet.Contracts;

namespace Fleet.Domain.Organizations;

/// <summary>An owner of sites and printers (ADR 0007). Names are not unique.</summary>
public sealed class Organization
{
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

    /// <summary>A new organization; its name is trimmed, required and at most <see cref="Names.MaxLength"/> characters.</summary>
    public static Result<Organization> Create(string name, TimeProvider clock)
    {
        ArgumentNullException.ThrowIfNull(clock);

        return Names.Normalize(name) is { } valid
            ? new Organization(StronglyTypedId.New<OrganizationId>(clock), valid, clock.GetUtcNow())
            : FleetErrors.OrganizationNameInvalid;
    }
}
