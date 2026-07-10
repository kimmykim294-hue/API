using FluentValidation;
using OrderApi.Dtos;

namespace OrderApi.Validators;

public class CompleteOrderItemShipmentDtoValidator : AbstractValidator<CompleteOrderItemShipmentDto>
{
    public CompleteOrderItemShipmentDtoValidator()
    {
        RuleFor(x => x.ReceivedAt)
            .NotNull()
            .WithMessage("ReceivedAt is required.");

        RuleFor(x => x.ReceiverName)
            .NotEmpty()
            .MaximumLength(200);

        RuleFor(x => x.Items).NotEmpty();

        RuleForEach(x => x.Items).ChildRules(item =>
        {
            item.RuleFor(i => i.ShipmentId).GreaterThan(0);
            item.RuleFor(i => i.ReceivedQty).GreaterThan(0);
        });
    }
}
