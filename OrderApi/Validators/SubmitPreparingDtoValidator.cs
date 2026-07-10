using FluentValidation;
using OrderApi.Dtos;

namespace OrderApi.Validators;

public class SubmitPreparingDtoValidator : AbstractValidator<SubmitPreparingDto>
{
    public SubmitPreparingDtoValidator()
    {
        RuleFor(x => x.Items).NotEmpty();
        RuleForEach(x => x.Items).ChildRules(item =>
        {
            item.RuleFor(i => i.OrderItemId).GreaterThan(0);
            item.RuleFor(i => i.QtyPrepare).GreaterThanOrEqualTo(0);
            item.RuleFor(i => i.BoxQty)
                .GreaterThanOrEqualTo(0)
                .WithMessage("BoxQty must be a number greater than or equal to 0.");
            item.RuleFor(i => i.Lots)
                .Must((requestItem, lots) => requestItem.QtyPrepare <= 0 || lots.Count > 0)
                .WithMessage("Lots is required when QtyPrepare is greater than 0.");
            item.RuleForEach(i => i.Lots)
                .ChildRules(lot =>
                {
                    lot.RuleFor(x => x.LotNo).NotEmpty().MaximumLength(100);
                    lot.RuleFor(x => x.Qty).GreaterThan(0);
                    lot.RuleFor(x => x.TotalWeight).GreaterThanOrEqualTo(0);
                    lot.RuleFor(x => x.Location).MaximumLength(255);
                    lot.RuleFor(x => x.PickupLocation).MaximumLength(255);
                })
                .When(i => i.QtyPrepare > 0);
            item.RuleFor(i => i.Reason).MaximumLength(255);
        });
    }
}
