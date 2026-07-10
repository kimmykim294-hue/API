using FluentValidation;
using OrderApi.Dtos;

namespace OrderApi.Validators;

public class ConfirmPreparingDtoValidator : AbstractValidator<ConfirmPreparingDto>
{
    public ConfirmPreparingDtoValidator()
    {
        RuleFor(x => x.ConfirmAt)
            .NotNull()
            .WithMessage("ConfirmAt is required.");
    }
}
