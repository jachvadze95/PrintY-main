using Accounts.Domain.Profiles;
using BuildingBlocks.Domain.Text;
using FluentValidation;

namespace Accounts.Application.Features.Profile.UpdateProfile;

public sealed class UpdateProfileValidator : AbstractValidator<UpdateProfileCommand>
{
    /// <summary>The rules for clients, in the endpoint's OpenAPI description.</summary>
    public static readonly string Rules =
        $"displayName is required, at most {UserProfile.DisplayNameMaxLength} characters after trimming.";

    public UpdateProfileValidator() =>
        RuleFor(c => c.DisplayName)
            .Must(name => TextNormalizer.Normalize(name, UserProfile.DisplayNameMaxLength) is not null)
            .WithMessage($"Display name is required and at most {UserProfile.DisplayNameMaxLength} characters long after trimming.");
}
