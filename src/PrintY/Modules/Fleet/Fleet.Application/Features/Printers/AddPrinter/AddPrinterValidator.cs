using Fleet.Domain;
using Fleet.Domain.Printers;
using FluentValidation;

namespace Fleet.Application.Features.Printers.AddPrinter;

public sealed class AddPrinterValidator : AbstractValidator<AddPrinterCommand>
{
    public AddPrinterValidator()
    {
        RuleFor(c => c.SiteId.Value).NotEmpty().OverridePropertyName(nameof(AddPrinterCommand.SiteId));
        RuleFor(c => c.Name)
            .Must(name => Names.Normalize(name) is not null)
            .WithMessage($"Name is required and at most {Names.MaxLength} characters long after trimming.");
        RuleFor(c => c.Manufacturer).Must(IsValidText).WithMessage(TextMessage(nameof(AddPrinterCommand.Manufacturer)));
        RuleFor(c => c.Model).Must(IsValidText).WithMessage(TextMessage(nameof(AddPrinterCommand.Model)));
        RuleFor(c => c.SerialNumber).Must(IsValidText).WithMessage(TextMessage(nameof(AddPrinterCommand.SerialNumber)));
        RuleFor(c => c.NozzleSize)
            .Must(Printer.IsValidNozzleSize)
            .WithMessage($"NozzleSize is greater than 0 and at most {Printer.MaxNozzleSize} mm, with at most {Printer.NozzleSizeDecimals} decimals.");
    }

    private static bool IsValidText(string text) => Names.Normalize(text, Printer.TextMaxLength) is not null;

    private static string TextMessage(string field) => $"{field} is required and at most {Printer.TextMaxLength} characters long after trimming.";
}
