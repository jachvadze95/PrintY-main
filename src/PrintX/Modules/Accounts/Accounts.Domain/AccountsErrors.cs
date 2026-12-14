using Accounts.Domain.Profiles;
using BuildingBlocks.Domain.Results;

namespace Accounts.Domain;

/// <summary>The Accounts module's expected failures; the code is the ProblemDetails <c>code</c>.</summary>
public static class AccountsErrors
{
    public static readonly Error DisplayNameInvalid = Error.Validation(
        "Accounts.Profile.DisplayNameInvalid", $"A display name is required and at most {UserProfile.DisplayNameMaxLength} characters long after trimming.");

    public static readonly Error UserInvalid = Error.Validation(
        "Accounts.Profile.UserInvalid", "A profile needs a user.");

    /// <summary>The authorization middleware stops anonymous callers first; handlers still do not rely on it for the user.</summary>
    public static readonly Error Unauthenticated = Error.Unauthorized(
        "Accounts.Unauthenticated", "Authentication is required.");

    /// <summary>The token is valid but the identity provider has no such user any more (deleted after sign-in).</summary>
    public static readonly Error UserNotFound = Error.NotFound(
        "Accounts.User.NotFound", "The user does not exist.");
}
