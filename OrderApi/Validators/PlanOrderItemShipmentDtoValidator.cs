using FluentValidation;
using OrderApi.Dtos;

namespace OrderApi.Validators;

public class PlanOrderItemShipmentDtoValidator : AbstractValidator<PlanOrderItemShipmentDto>
{
    public PlanOrderItemShipmentDtoValidator()
    {
        RuleFor(x => x.PlannedAt)
            .NotNull()
            .WithMessage("PlannedAt is required.");

        RuleFor(x => x.DeliveryBy).NotEmpty().MaximumLength(200);
        RuleFor(x => x.DeliverySystem).NotEmpty().MaximumLength(100);
    }
}
