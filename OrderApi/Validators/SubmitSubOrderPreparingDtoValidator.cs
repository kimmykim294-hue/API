using FluentValidation;
using OrderApi.Domain;
using OrderApi.Dtos;

namespace OrderApi.Validators;

public class SubmitSubOrderPreparingDtoValidator : AbstractValidator<SubmitSubOrderPreparingDto>
{
    public SubmitSubOrderPreparingDtoValidator()
    {
        RuleFor(x => x.TransportMode)
            .Must(IsValidTransportMode)
            .When(x => !string.IsNullOrWhiteSpace(x.TransportMode))
            .WithMessage("TransportMode must be AMR, MANUAL or FLEET.");
        RuleFor(x => x.PickupLocation).MaximumLength(255);
        RuleFor(x => x.Items).NotEmpty();
        RuleFor(x => x).Custom((dto, context) =>
        {
            var normalizedTransportMode = TransportMode.Normalize(dto.TransportMode);
            if (normalizedTransportMode != TransportMode.Amr)
            {
                return;
            }

            foreach (var (item, index) in dto.Items.Select((item, index) => (item, index)))
            {
                if (item.QtyPrepare <= 0)
                {
                    continue;
                }

                var hasPickupLocation =
                    !string.IsNullOrWhiteSpace(dto.PickupLocation) ||
                    !string.IsNullOrWhiteSpace(item.PickupLocation) ||
                    item.Lots.Any(lot => !string.IsNullOrWhiteSpace(lot.PickupLocation));
                if (!hasPickupLocation)
                {
                    context.AddFailure(
                        $"Items[{index}]",
                        "PickupLocation is required on the header, item, or at least one lot when TransportMode is AMR.");
                }
            }
        });
        RuleForEach(x => x.Items).ChildRules(item =>
        {
            item.RuleFor(i => i.OrderSubItemId).GreaterThan(0);
            item.RuleFor(i => i.QtyPrepare).GreaterThanOrEqualTo(0);
            item.RuleFor(i => i.BoxQty)
                .GreaterThanOrEqualTo(0)
                .WithMessage("BoxQty must be a number greater than or equal to 0.");
            item.RuleFor(i => i.PickupLocation).MaximumLength(255);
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

    private static bool IsValidTransportMode(string? value)
    {
        var normalized = TransportMode.Normalize(value);
        return normalized is TransportMode.Amr or TransportMode.Manual or TransportMode.Fleet;
    }
}
