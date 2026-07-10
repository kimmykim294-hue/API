using FluentValidation;
using OrderApi.Dtos;

namespace OrderApi.Validators;

public class CreateOrderItemShipmentDispatchDtoValidator : AbstractValidator<CreateOrderItemShipmentDispatchDto>
{
    public CreateOrderItemShipmentDispatchDtoValidator()
    {
        RuleFor(x => x.Items).NotEmpty();

        RuleForEach(x => x.Items).ChildRules(item =>
        {
            item.RuleFor(i => i.OrderItemId).GreaterThan(0);
            item.RuleFor(i => i.QtyDispatch).GreaterThan(0);
        });
    }
}
