using BuildingBlocks.Domain.Results;

namespace Fleet.Domain;

/// <summary>The Fleet module's expected failures; the code is the ProblemDetails <c>code</c>.</summary>
public static class FleetErrors
{
    public static readonly Error OrganizationNameInvalid = Error.Validation(
        "Fleet.Organization.NameInvalid", $"An organization name is required and at most {Names.MaxLength} characters long.");
}
