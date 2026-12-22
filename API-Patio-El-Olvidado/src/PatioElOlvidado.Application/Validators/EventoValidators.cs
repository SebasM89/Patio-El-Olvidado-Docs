using FluentValidation;
using PatioElOlvidado.Application.DTOs.Eventos;
using PatioElOlvidado.Domain.Enums;

namespace PatioElOlvidado.Application.Validators;

public class CreateEventoRequestValidator : AbstractValidator<CreateEventoRequest>
{
    public CreateEventoRequestValidator()
    {
        RuleFor(x => x.ClienteId).GreaterThan(0);
        RuleFor(x => x.AmbienteId).GreaterThan(0);
        RuleFor(x => x.Personas).GreaterThan(0).LessThanOrEqualTo(100);
        RuleFor(x => x.Fecha)
            .Must(f => f != default)
            .WithMessage("La fecha es obligatoria.");
        RuleFor(x => x.HoraFin)
            .Must((req, fin) => fin > req.HoraInicio)
            .WithMessage("La hora de fin debe ser posterior a la hora de inicio.");
    }
}

public class UpdateEventoRequestValidator : AbstractValidator<UpdateEventoRequest>
{
    public UpdateEventoRequestValidator()
    {
        RuleFor(x => x.ClienteId).GreaterThan(0);
        RuleFor(x => x.AmbienteId).GreaterThan(0);
        RuleFor(x => x.Personas).GreaterThan(0).LessThanOrEqualTo(100);
        RuleFor(x => x.Fecha)
            .Must(f => f != default)
            .WithMessage("La fecha es obligatoria.");
        RuleFor(x => x.HoraFin)
            .Must((req, fin) => fin > req.HoraInicio)
            .WithMessage("La hora de fin debe ser posterior a la hora de inicio.");
    }
}

public class CambiarEstadoEventoRequestValidator : AbstractValidator<CambiarEstadoEventoRequest>
{
    public CambiarEstadoEventoRequestValidator()
    {
        RuleFor(x => x.Estado)
            .NotEmpty()
            .Must(e => e is nameof(EstadoReserva.Cancelada) or nameof(EstadoReserva.Finalizada))
            .WithMessage("El estado debe ser Cancelada o Finalizada.");
    }
}
