using FluentValidation;
using OrderApi.Dtos;

namespace OrderApi.Validators;

public class CreateReturnOrderDtoValidator : AbstractValidator<CreateReturnOrderDto>
{
    public CreateReturnOrderDtoValidator()
    {
        RuleFor(x => x.LotNos)
            .NotEmpty()
            .WithMessage("At least one LotNo is required.");

        RuleForEach(x => x.LotNos)
            .NotEmpty()
            .MaximumLength(100);

        RuleFor(x => x.PickupReturn)
            .NotEmpty()
            .MaximumLength(100);

        RuleFor(x => x.DropoffReturnId)
            .GreaterThan(0);

        RuleFor(x => x.DropoffReturn)
            .NotEmpty()
            .MaximumLength(100);

        RuleFor(x => x.ReasonReturn)
            .NotEmpty()
            .MaximumLength(500);

        RuleFor(x => x.ReasonReturn)
            .Must(x => string.IsNullOrWhiteSpace(x) || OrderApi.Domain.ReturnLotChangeStatusReason.IsSupported(x))
            .WithMessage("ReasonReturn must be one of QAHold, Scrap, or Rejected.");
    }
}
