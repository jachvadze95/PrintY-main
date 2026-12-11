using BuildingBlocks.Application.Messaging;
using BuildingBlocks.Domain.Results;
using Catalog.Contracts;

namespace Catalog.Application.Features.Models.UploadModelFile;

/// <summary>
/// Attaches one file to the caller's model. The request body is not read by the endpoint: <paramref name="OpenAsync"/>
/// opens the file part only after the handler has checked ownership, so a caller cannot learn whether a model exists
/// from how the body is judged, and nothing is read for a model that is not theirs.
/// </summary>
[RequiresAuthorization]
public sealed record UploadModelFileCommand(ModelId ModelId, Func<CancellationToken, Task<Result<ModelFileUpload>>> OpenAsync);

/// <summary>The file part of an upload: the client's file name (untrusted) and the content, a forward-only stream.</summary>
public sealed record ModelFileUpload(string? FileName, Stream Content);
