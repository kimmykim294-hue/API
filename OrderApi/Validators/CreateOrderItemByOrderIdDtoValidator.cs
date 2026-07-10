using FluentValidation;
using OrderApi.Dtos;

namespace OrderApi.Validators;

public class CreateOrderItemByOrderIdDtoValidator : AbstractValidator<CreateOrderItemByOrderIdDto>
{
    public CreateOrderItemByOrderIdDtoValidator()
    {
        RuleFor(x => x.OrderId).GreaterThan(0);
        RuleFor(x => x.MaterialNo).NotEmpty().MaximumLength(100);
        RuleFor(x => x.MaterialDes).NotEmpty().MaximumLength(500);
        RuleFor(x => x.Unit).NotEmpty().MaximumLength(20);
        RuleFor(x => x.QtyRequest).GreaterThan(0);
        RuleFor(x => x.LocationType).NotEmpty().MaximumLength(50);
    }
}
