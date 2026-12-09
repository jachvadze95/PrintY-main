using System.Collections.Frozen;
using System.Text.RegularExpressions;
using BuildingBlocks.Application.Storage;
using FluentValidation;

namespace PrintY.SlicerWorker.Slicing;

/// <summary>
/// Both keys must be valid storage keys with an allowed extension, and the profile name a plain token with no path
/// separator, dot or <c>..</c>. Whether the profile exists is checked against <see cref="ProfileCatalog"/>.
/// </summary>
public sealed partial class SliceRequestValidator : AbstractValidator<SliceRequest>
{
    public const string OutputExtension = ".gcode";

    public static readonly FrozenSet<string> InputExtensions = FrozenSet.Create(StringComparer.Ordinal, ".stl", ".3mf", ".obj");

    public SliceRequestValidator()
    {
        RuleFor(r => r.InputKey)
            .Cascade(CascadeMode.Stop)
            .Must(BeAValidKey).WithMessage("The input key is not a valid storage key.")
            .Must(key => InputExtensions.Contains(Path.GetExtension(key)))
            .WithMessage("The input must be a .stl, .3mf or .obj file.");

        RuleFor(r => r.OutputKey)
            .Cascade(CascadeMode.Stop)
            .Must(BeAValidKey).WithMessage("The output key is not a valid storage key.")
            .Must(key => string.Equals(Path.GetExtension(key), OutputExtension, StringComparison.Ordinal))
            .WithMessage("The output must be a .gcode file.");

        RuleFor(r => r.ProfileName)
            .Cascade(CascadeMode.Stop)
            .NotEmpty()
            .Must(name => ProfileName().IsMatch(name))
            .WithMessage("The profile name may only contain letters, digits, '-' and '_' (at most 64).");
    }

    /// <summary>Also used by <see cref="ProfileCatalog"/>, so a file with any other name never becomes a profile.</summary>
    public static bool IsValidProfileName(string? name) => name is not null && ProfileName().IsMatch(name);

    private static bool BeAValidKey(string? key) => FileStorageKey.Validate(key).IsSuccess;

    // \z, not $: $ also matches before a trailing newline.
    [GeneratedRegex(@"^[A-Za-z0-9][A-Za-z0-9_-]{0,63}\z", RegexOptions.CultureInvariant)]
    private static partial Regex ProfileName();
}
