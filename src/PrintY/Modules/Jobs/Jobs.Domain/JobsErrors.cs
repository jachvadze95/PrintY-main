using BuildingBlocks.Domain.Results;
using Jobs.Domain.PrintJobs;

namespace Jobs.Domain;

/// <summary>The Jobs module's expected failures; the code is the ProblemDetails <c>code</c>.</summary>
public static class JobsErrors
{
    public static readonly Error PrintJobModelKeyInvalid = Error.Validation(
        "Jobs.PrintJob.ModelKeyInvalid", $"A model key is required and at most {PrintJob.ModelKeyMaxLength} characters long.");

    public static readonly Error PrintJobCommentInvalid = Error.Validation(
        "Jobs.PrintJob.CommentInvalid", $"A comment is at most {PrintJob.CommentMaxLength} characters long after trimming.");

    public static readonly Error PrintJobNotFound = Error.NotFound(
        "Jobs.PrintJob.NotFound", "The print job does not exist.");

    public static readonly Error PrinterNotFound = Error.NotFound(
        "Jobs.Printer.NotFound", "The printer does not exist.");

    /// <summary>A domain rule (422), not a malformed request: the key is well formed, but no model file is stored under it.</summary>
    public static readonly Error PrintJobModelFileNotFound = Error.Failure(
        "Jobs.PrintJob.ModelFileNotFound", "No model file is stored under the model key.");
}
