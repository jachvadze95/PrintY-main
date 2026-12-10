using FluentValidation;

namespace Jobs.Application.Features.PrintJobs.GetPrintJob;

public sealed class GetPrintJobValidator : AbstractValidator<GetPrintJobQuery>
{
    public GetPrintJobValidator() =>
        RuleFor(q => q.PrintJobId.Value).NotEmpty().OverridePropertyName(nameof(GetPrintJobQuery.PrintJobId));
}
