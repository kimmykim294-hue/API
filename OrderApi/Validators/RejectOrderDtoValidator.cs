using FluentValidation;
using OrderApi.Dtos;

namespace OrderApi.Validators;

public class RejectOrderDtoValidator : AbstractValidator<RejectOrderDto>
{
    public RejectOrderDtoValidator()
    {
        RuleFor(x => x.Reason)
            .NotEmpty()
            .MaximumLength(500);

        RuleFor(x => x.RejectAt)
            .NotNull()
            .WithMessage("RejectAt is required.");
    }
}
