using BuildingBlocks.Application.Storage;
using BuildingBlocks.Domain.Text;
using FluentValidation;
using Jobs.Domain.PrintJobs;

namespace Jobs.Application.Features.PrintJobs.AddPrintJob;

public sealed class AddPrintJobValidator : AbstractValidator<AddPrintJobCommand>
{
    /// <summary>Where print job model files live; an admin may not point a job at another area of PrintY's storage.</summary>
    public const string ModelKeyPrefix = "jobs/models/";

    /// <summary>STL only for now: these files reach the slicer worker, which accepts nothing else (#227). 3MF and OBJ return with #230.</summary>
    public static readonly IReadOnlyList<string> ModelExtensions = [".stl"];

    /// <summary>The rules for clients, in the endpoint's OpenAPI description.</summary>
    public static readonly string Rules =
        $"modelKey is the storage key of an uploaded model: it starts with {ModelKeyPrefix}, ends with {string.Join(", ", ModelExtensions)} "
        + $"and uses only lower-case letters, digits, '.', '-', '_' and '/'. comment is optional, at most {PrintJob.CommentMaxLength} characters after trimming.";

    public AddPrintJobValidator()
    {
        RuleFor(c => c.PrinterId.Value).NotEmpty().OverridePropertyName(nameof(AddPrintJobCommand.PrinterId));
        RuleFor(c => c.ModelKey)
            .Must(IsValidModelKey)
            .WithMessage($"ModelKey must start with {ModelKeyPrefix}, be a valid storage key and end with {string.Join(", ", ModelExtensions)}.");
        RuleFor(c => c.Comment)
            .Must(IsValidComment)
            .WithMessage($"Comment is at most {PrintJob.CommentMaxLength} characters long after trimming.");
    }

    public static bool IsValidModelKey(string? key) =>
        FileStorageKey.Validate(key).IsSuccess
        && key!.StartsWith(ModelKeyPrefix, StringComparison.Ordinal)
        && key.Length > ModelKeyPrefix.Length
        && ModelExtensions.Any(extension => key.EndsWith(extension, StringComparison.Ordinal));

    /// <summary>Missing or blank is fine; otherwise the trimmed text fits.</summary>
    public static bool IsValidComment(string? comment) =>
        string.IsNullOrWhiteSpace(comment) || TextNormalizer.Normalize(comment, PrintJob.CommentMaxLength) is not null;
}
