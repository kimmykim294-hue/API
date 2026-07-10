using FluentValidation;
using OrderApi.Dtos;

namespace OrderApi.Validators;

public class ConfirmOrderItemShipmentPodDtoValidator : AbstractValidator<ConfirmOrderItemShipmentPodDto>
{
    public ConfirmOrderItemShipmentPodDtoValidator()
    {
        RuleFor(x => x.PodAt)
            .NotNull()
            .WithMessage("PodAt is required.");
    }
}
