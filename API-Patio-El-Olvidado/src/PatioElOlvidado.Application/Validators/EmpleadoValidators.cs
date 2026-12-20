using FluentValidation;
using PatioElOlvidado.Application.DTOs.Empleados;

namespace PatioElOlvidado.Application.Validators;

public class UpdateEmpleadoRequestValidator : AbstractValidator<UpdateEmpleadoRequest>
{
    public UpdateEmpleadoRequestValidator()
    {
        RuleFor(x => x.Nombre)
            .NotEmpty().WithMessage("El nombre es obligatorio.")
            .MaximumLength(100);

        RuleFor(x => x.PuestoId)
            .GreaterThan(0).WithMessage("El puesto no es válido.")
            .When(x => x.PuestoId.HasValue);

        RuleFor(x => x.Telefono)
            .MaximumLength(30)
            .When(x => !string.IsNullOrWhiteSpace(x.Telefono));

        RuleFor(x => x.TarifaHora)
            .GreaterThan(0).WithMessage("La tarifa por hora debe ser mayor a 0.");

        RuleFor(x => x.UsuarioId)
            .GreaterThan(0)
            .When(x => x.UsuarioId.HasValue);
    }
}

public class CreateLiquidacionRequestValidator : AbstractValidator<CreateLiquidacionRequest>
{
    public CreateLiquidacionRequestValidator()
    {
        RuleFor(x => x.PeriodoHasta)
            .GreaterThanOrEqualTo(x => x.PeriodoDesde)
            .WithMessage("PeriodoHasta debe ser mayor o igual a PeriodoDesde.");
    }
}

public class CargarHorasManualRequestValidator : AbstractValidator<CargarHorasManualRequest>
{
    public CargarHorasManualRequestValidator()
    {
        RuleFor(x => x.Fecha)
            .Must(f => f != default)
            .WithMessage("La fecha es obligatoria.")
            .Must(f => f <= DateOnly.FromDateTime(DateTime.UtcNow))
            .WithMessage("La fecha no puede ser futura.");

        RuleFor(x => x.Horas)
            .GreaterThan(0).WithMessage("Las horas deben ser mayores a 0.")
            .LessThanOrEqualTo(24).WithMessage("Las horas no pueden superar 24.")
            .PrecisionScale(10, 4, ignoreTrailingZeros: true)
            .WithMessage("Las horas admiten hasta 4 decimales.");
    }
}
