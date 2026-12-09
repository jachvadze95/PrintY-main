using BuildingBlocks.Domain.Results;

namespace Fleet.Domain;

/// <summary>The Fleet module's expected failures; the code is the ProblemDetails <c>code</c>.</summary>
public static class FleetErrors
{
    public static readonly Error OrganizationNameInvalid = Error.Validation(
        "Fleet.Organization.NameInvalid", $"An organization name is required and at most {Names.MaxLength} characters long.");

    public static readonly Error OrganizationNotFound = Error.NotFound(
        "Fleet.Organization.NotFound", "The organization does not exist.");

    public static readonly Error SiteNameInvalid = Error.Validation(
        "Fleet.Site.NameInvalid", $"A site name is required and at most {Names.MaxLength} characters long.");

    public static readonly Error SiteNameTaken = Error.Conflict(
        "Fleet.Site.NameTaken", "The organization already has a site with this name.");

    public static readonly Error SiteNotFound = Error.NotFound(
        "Fleet.Site.NotFound", "The site does not exist.");
}
