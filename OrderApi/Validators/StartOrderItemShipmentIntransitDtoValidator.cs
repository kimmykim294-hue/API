using FluentValidation;
using OrderApi.Dtos;

namespace OrderApi.Validators;

public class StartOrderItemShipmentIntransitDtoValidator : AbstractValidator<StartOrderItemShipmentIntransitDto>
{
    public StartOrderItemShipmentIntransitDtoValidator()
    {
        RuleFor(x => x.StartAt)
            .NotNull()
            .WithMessage("StartAt is required.");

        RuleFor(x => x.TrackingNo)
            .NotEmpty()
            .MaximumLength(100);
    }
}
