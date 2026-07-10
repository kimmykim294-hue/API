using FluentValidation;
using OrderApi.Dtos;

namespace OrderApi.Validators;

public class CancelOrderDtoValidator : AbstractValidator<CancelOrderDto>
{
    public CancelOrderDtoValidator()
    {
        RuleFor(x => x.Reason)
            .NotEmpty()
            .MaximumLength(500);

        RuleFor(x => x.CancelAt)
            .NotNull()
            .WithMessage("CancelAt is required.");
    }
}
