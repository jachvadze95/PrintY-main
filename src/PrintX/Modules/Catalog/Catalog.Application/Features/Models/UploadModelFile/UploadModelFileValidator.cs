using FluentValidation;

namespace Catalog.Application.Features.Models.UploadModelFile;

public sealed class UploadModelFileValidator : AbstractValidator<UploadModelFileCommand>
{
    public UploadModelFileValidator()
    {
        RuleFor(c => c.ModelId.Value).NotEmpty().OverridePropertyName(nameof(UploadModelFileCommand.ModelId));
        RuleFor(c => c.OpenAsync).NotNull();
    }
}
