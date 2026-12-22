using FluentValidation;
using PatioElOlvidado.Application.DTOs.Mesas;

namespace PatioElOlvidado.Application.Validators;

public class CreateMesaRequestValidator : AbstractValidator<CreateMesaRequest>
{
    public CreateMesaRequestValidator()
    {
        RuleFor(x => x.Numero).GreaterThan(0);
        RuleFor(x => x.Capacidad).GreaterThan(0);
        RuleFor(x => x.Ubicacion).MaximumLength(100);
        RuleFor(x => x.AmbienteId).GreaterThan(0);
    }
}

public class UpdateMesaRequestValidator : AbstractValidator<UpdateMesaRequest>
{
    public UpdateMesaRequestValidator()
    {
        RuleFor(x => x.Numero).GreaterThan(0);
        RuleFor(x => x.Capacidad).GreaterThan(0);
        RuleFor(x => x.Ubicacion).MaximumLength(100);
        RuleFor(x => x.AmbienteId).GreaterThan(0);
    }
}
