using FluentValidation;
using OrderApi.Dtos;
using OrderApi.Domain;

namespace OrderApi.Validators;

public class CreateOrderDtoValidator : AbstractValidator<CreateOrderDto>
{
    public CreateOrderDtoValidator()
    {
        RuleFor(x => x.WoNo).NotEmpty().MaximumLength(100);
        RuleFor(x => x.Model).NotEmpty().MaximumLength(200);
        RuleFor(x => x.OrderType)
            .Must(OrderType.IsSupported)
            .WithMessage("OrderType must be NORMAL or PLAN.");
        RuleFor(x => x.Line).NotEmpty().MaximumLength(100);
        RuleFor(x => x.IdDropoffStation).GreaterThan(0);
        RuleFor(x => x.DropoffStation).NotEmpty().MaximumLength(100);
        RuleFor(x => x.Station).MaximumLength(100);
        RuleFor(x => x.Station)
            .NotEmpty()
            .When(x => !OrderType.IsPlan(x.OrderType))
            .WithMessage("Station is required when OrderType is NORMAL.");
        RuleFor(x => x.Items).NotEmpty();
        RuleForEach(x => x.Items).SetValidator(new CreateOrderItemDtoValidator());
    }
}
