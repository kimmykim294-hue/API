using FluentValidation;
using OrderApi.Dtos;

namespace OrderApi.Validators;

public class CancelOrderItemShipmentDtoValidator : AbstractValidator<CancelOrderItemShipmentDto>
{
    public CancelOrderItemShipmentDtoValidator()
    {
        RuleFor(x => x.CancelAt)
            .NotNull()
            .WithMessage("CancelAt is required.");

        RuleFor(x => x.Reason)
            .NotEmpty()
            .MaximumLength(500);
    }
}
