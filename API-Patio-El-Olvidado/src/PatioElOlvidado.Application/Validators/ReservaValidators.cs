using FluentValidation;
using PatioElOlvidado.Application.DTOs.Reservas;
using PatioElOlvidado.Domain.Constants;
using PatioElOlvidado.Domain.Enums;

namespace PatioElOlvidado.Application.Validators;

public class CreateReservaRequestValidator : AbstractValidator<CreateReservaRequest>
{
    public CreateReservaRequestValidator()
    {
        RuleFor(x => x.AmbienteId).GreaterThan(0);
        RuleFor(x => x.Fecha)
            .Must(f => f != default)
            .WithMessage("La fecha es obligatoria.");
        RuleFor(x => x.Personas).GreaterThan(0).LessThanOrEqualTo(100);
        RuleFor(x => x.HoraInicio)
            .Must(inicio => ReservaRules.TryCalcularHoraFin(inicio, out _))
            .WithMessage("El horario de llegada es demasiado tarde para la duración de la reserva.");
        RuleFor(x => x.ClienteId)
            .GreaterThan(0)
            .When(x => x.ClienteId.HasValue);
    }
}

public class UpdateReservaRequestValidator : AbstractValidator<UpdateReservaRequest>
{
    public UpdateReservaRequestValidator()
    {
        RuleFor(x => x.AmbienteId).GreaterThan(0);
        RuleFor(x => x.Fecha)
            .Must(f => f != default)
            .WithMessage("La fecha es obligatoria.");
        RuleFor(x => x.Personas).GreaterThan(0).LessThanOrEqualTo(100);
        RuleFor(x => x.HoraInicio)
            .Must(inicio => ReservaRules.TryCalcularHoraFin(inicio, out _))
            .WithMessage("El horario de llegada es demasiado tarde para la duración de la reserva.");
        RuleFor(x => x.ClienteId)
            .GreaterThan(0)
            .When(x => x.ClienteId.HasValue);
    }
}

public class CambiarEstadoReservaRequestValidator : AbstractValidator<CambiarEstadoReservaRequest>
{
    public CambiarEstadoReservaRequestValidator()
    {
        RuleFor(x => x.Estado)
            .NotEmpty()
            .Must(e => e is nameof(EstadoReserva.Cancelada) or nameof(EstadoReserva.Finalizada))
            .WithMessage("El estado debe ser Cancelada o Finalizada.");
    }
}
