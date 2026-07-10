using FluentValidation;
using OrderApi.Dtos;

namespace OrderApi.Validators;

public class CompleteOrderItemShipmentPointDtoValidator : AbstractValidator<CompleteOrderItemShipmentPointDto>
{
    public CompleteOrderItemShipmentPointDtoValidator()
    {
        RuleFor(x => x.ReceivedAt)
            .NotNull()
            .WithMessage("ReceivedAt is required.");

        RuleFor(x => x.ReceiverName)
            .NotEmpty()
            .MaximumLength(200);

        RuleFor(x => x.ReceivedQty)
            .GreaterThan(0);
    }
}
