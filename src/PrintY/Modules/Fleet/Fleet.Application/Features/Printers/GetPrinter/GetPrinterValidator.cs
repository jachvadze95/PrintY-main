using FluentValidation;

namespace Fleet.Application.Features.Printers.GetPrinter;

public sealed class GetPrinterValidator : AbstractValidator<GetPrinterQuery>
{
    public GetPrinterValidator() =>
        RuleFor(q => q.PrinterId.Value).NotEmpty().OverridePropertyName(nameof(GetPrinterQuery.PrinterId));
}
