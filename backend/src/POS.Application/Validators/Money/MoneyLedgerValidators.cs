using FluentValidation;
using POS.Application.DTOs.Money;
using POS.Application.Services.Money;

namespace POS.Application.Validators.Money;

public class CreateMoneyCategoryValidator : BaseValidator<CreateMoneyCategoryRequest>
{
    public CreateMoneyCategoryValidator()
    {
        RuleFor(x => x.Name).NotEmpty().MaximumLength(80);
        RuleFor(x => x.Group)
            .Must(g => g is "need" or "want" or "savings")
            .WithMessage("Group must be need, want, or savings");
        RuleFor(x => x.Icon).MaximumLength(60).When(x => x.Icon != null);
        RuleFor(x => x.Color).MaximumLength(16).When(x => x.Color != null);
    }
}

public class UpdateMoneyCategoryValidator : BaseValidator<UpdateMoneyCategoryRequest>
{
    public UpdateMoneyCategoryValidator()
    {
        RuleFor(x => x.Name).MaximumLength(80).When(x => x.Name != null);
        RuleFor(x => x.Group)
            .Must(g => g is "need" or "want" or "savings")
            .When(x => x.Group != null)
            .WithMessage("Group must be need, want, or savings");
        RuleFor(x => x.Icon).MaximumLength(60).When(x => x.Icon != null);
        RuleFor(x => x.Color).MaximumLength(16).When(x => x.Color != null);
    }
}

public class CreateMerchantRuleValidator : BaseValidator<CreateMerchantRuleRequest>
{
    public CreateMerchantRuleValidator()
    {
        RuleFor(x => x.Pattern).NotEmpty().MaximumLength(200);
        RuleFor(x => x.CategoryId).NotEmpty();
    }
}

public class UpdateMerchantRuleValidator : BaseValidator<UpdateMerchantRuleRequest>
{
    public UpdateMerchantRuleValidator()
    {
        RuleFor(x => x.Pattern).MaximumLength(200).When(x => x.Pattern != null);
        RuleFor(x => x.CategoryId).NotEmpty().When(x => x.CategoryId != null);
    }
}

public class CreateManualExpenseValidator : BaseValidator<CreateManualExpenseRequest>
{
    public CreateManualExpenseValidator()
    {
        RuleFor(x => x.Merchant).NotEmpty().MaximumLength(200);
        RuleFor(x => x.Amount).GreaterThan(0);
        RuleFor(x => x.Currency).Length(3).When(x => !string.IsNullOrWhiteSpace(x.Currency));
        RuleFor(x => x.Date)
            .Must(d => d == null || MoneyDates.IsDay(d))
            .WithMessage("Date must be YYYY-MM-DD");
        RuleFor(x => x.Note).MaximumLength(400).When(x => x.Note != null);
    }
}

public class UpdateSpendValidator : BaseValidator<UpdateSpendRequest>
{
    public UpdateSpendValidator()
    {
        RuleFor(x => x.Merchant).MaximumLength(200).When(x => x.Merchant != null);
        RuleFor(x => x.Amount).GreaterThan(0).When(x => x.Amount.HasValue);
        RuleFor(x => x.Currency).Length(3).When(x => x.Currency != null);
        RuleFor(x => x.Date)
            .Must(d => d == null || MoneyDates.IsDay(d))
            .WithMessage("Date must be YYYY-MM-DD");
        RuleFor(x => x.Note).MaximumLength(400).When(x => x.Note != null);
    }
}

public class CategoriseSpendValidator : BaseValidator<CategoriseSpendRequest>
{
    public CategoriseSpendValidator()
    {
        RuleFor(x => x.CategoryId).NotEmpty();
    }
}

public class AssignEnvelopeValidator : BaseValidator<AssignEnvelopeRequest>
{
    public AssignEnvelopeValidator()
    {
        RuleFor(x => x.Month).Must(MoneyDates.IsMonth).WithMessage("Month must be YYYY-MM");
        RuleFor(x => x.CategoryId).NotEmpty();
    }
}

public class MoveEnvelopeValidator : BaseValidator<MoveEnvelopeRequest>
{
    public MoveEnvelopeValidator()
    {
        RuleFor(x => x.Month).Must(MoneyDates.IsMonth).WithMessage("Month must be YYYY-MM");
        RuleFor(x => x.FromCategoryId).NotEmpty();
        RuleFor(x => x.ToCategoryId).NotEmpty();
        RuleFor(x => x.Amount).GreaterThan(0);
        RuleFor(x => x).Must(x => x.FromCategoryId != x.ToCategoryId)
            .WithMessage("Pick two different envelopes");
    }
}
