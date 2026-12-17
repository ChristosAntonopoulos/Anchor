using FluentValidation;
using POS.Application.DTOs.Notes;
using POS.Application.Validators;

namespace POS.Application.Validators.Notes;

public class CreateNoteValidator : BaseValidator<CreateNoteRequest>
{
    public CreateNoteValidator()
    {
        RuleFor(x => x.LocalDate)
            .NotEmpty()
            .Matches(@"^\d{4}-\d{2}-\d{2}$")
            .Must(d => DateTime.TryParseExact(d, "yyyy-MM-dd", null,
                System.Globalization.DateTimeStyles.None, out _))
            .WithMessage("LocalDate must be a valid YYYY-MM-DD date");

        RuleFor(x => x.Text)
            .NotEmpty()
            .MaximumLength(4000);

        RuleFor(x => x.Source)
            .MaximumLength(64);
    }
}
