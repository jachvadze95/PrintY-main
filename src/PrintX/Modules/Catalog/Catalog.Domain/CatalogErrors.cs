using BuildingBlocks.Domain.Results;
using Catalog.Domain.Models;

namespace Catalog.Domain;

/// <summary>The Catalog module's expected failures; the code is the ProblemDetails <c>code</c>.</summary>
public static class CatalogErrors
{
    public static readonly Error ModelNameInvalid = Error.Validation(
        "Catalog.Model.NameInvalid", $"A name is required and at most {Model.NameMaxLength} characters long after trimming.");

    public static readonly Error ModelDescriptionInvalid = Error.Validation(
        "Catalog.Model.DescriptionInvalid", $"A description is at most {Model.DescriptionMaxLength} characters long after trimming.");

    public static readonly Error ModelOwnerInvalid = Error.Validation(
        "Catalog.Model.OwnerInvalid", "A model needs an owner.");

    /// <summary>Also the answer for another user's model, so its existence does not leak.</summary>
    public static readonly Error ModelNotFound = Error.NotFound(
        "Catalog.Model.NotFound", "The model does not exist.");

    /// <summary>The authorization middleware stops anonymous callers first; handlers still do not rely on it for the owner.</summary>
    public static readonly Error Unauthenticated = Error.Unauthorized(
        "Catalog.Unauthenticated", "Authentication is required.");

    public static readonly Error ModelFileInvalid = Error.Validation(
        "Catalog.ModelFile.Invalid", "The model file record is invalid.");

    public static readonly Error ModelFileAlreadyExists = Error.Conflict(
        "Catalog.ModelFile.AlreadyExists", "The model already has a file. Replacing a file is not supported yet.");

    public static readonly Error ModelFileFormatUnsupported = Error.Failure(
        "Catalog.ModelFile.FormatUnsupported", "Only .stl, .3mf and .obj files are accepted.");

    public static readonly Error ModelFileEmpty = Error.Failure(
        "Catalog.ModelFile.Empty", "The file is empty.");

    /// <summary>The endpoint answers 413 for this code.</summary>
    public static readonly Error ModelFileTooLarge = Error.Failure(
        "Catalog.ModelFile.TooLarge", "The file is larger than the upload limit.");

    /// <summary>The request has no multipart file part. Raised by the endpoint's reader, after the ownership check.</summary>
    public static readonly Error ModelFileMissing = Error.Validation(
        "Catalog.ModelFile.Missing", "The request must be multipart/form-data with one file part.");

    /// <summary>The request is not multipart/form-data. The endpoint answers 415 for this code.</summary>
    public static readonly Error ModelFileNotMultipart = Error.Failure(
        "Catalog.ModelFile.NotMultipart", "The request content type must be multipart/form-data.");

    public static Error ModelFileContentMismatch(ModelFileFormat format) => Error.Failure(
        "Catalog.ModelFile.ContentMismatch", $"The file content is not a valid .{format.Extension()} file.");
}
