using FluentValidation;
using OrderApi.Dtos;

namespace OrderApi.Validators;

public class CreateOrderItemDtoValidator : AbstractValidator<CreateOrderItemDto>
{
    public CreateOrderItemDtoValidator()
    {
        RuleFor(x => x.MaterialNo).NotEmpty().MaximumLength(100);
        RuleFor(x => x.MaterialDes).NotEmpty().MaximumLength(500);
        RuleFor(x => x.Unit).NotEmpty().MaximumLength(20);
        RuleFor(x => x.QtyRequest).GreaterThan(0);
        RuleFor(x => x.IdDropoffStation).GreaterThan(0).When(x => x.IdDropoffStation.HasValue);
        RuleFor(x => x.DropoffStation).NotEmpty().MaximumLength(100);
        RuleFor(x => x.Allocations)
            .NotEmpty()
            .WithMessage("Allocations is required.");
        RuleForEach(x => x.Allocations)
            .ChildRules(allocation =>
            {
                allocation.RuleFor(x => x.LocationType).NotEmpty().MaximumLength(50);
                allocation.RuleFor(x => x.QtyRequest).GreaterThan(0);
            });
    }
}
