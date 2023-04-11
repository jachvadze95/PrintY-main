using FluentValidation;

namespace PrintY.PrinterManager.CQRS.Filaments.Commands
{
    public class AddFilamentCommandValidator : AbstractValidator<AddFilamentCommand>
    {
        public AddFilamentCommandValidator()
        {
            RuleFor(x => x.Name).NotEmpty();
            RuleFor(x => x.Color).NotEmpty();
            RuleFor(x => x.Material).NotEmpty();
            RuleFor(x => x.Diameter).NotEmpty();
            RuleFor(x => x.Weight).NotEmpty();
            RuleFor(x => x.Temperature).NotEmpty();
            RuleFor(x => x.BedTemperature).NotEmpty();
            RuleFor(x => x.Cost).NotEmpty();
        }
    }
}
