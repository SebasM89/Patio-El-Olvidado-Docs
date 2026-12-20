using FluentValidation;
using PatioElOlvidado.Application.DTOs.Usuarios;
using PatioElOlvidado.Domain.Enums;

namespace PatioElOlvidado.Application.Validators;

public class CreateUsuarioRequestValidator : AbstractValidator<CreateUsuarioRequest>
{
    public CreateUsuarioRequestValidator()
    {
        RuleFor(x => x.Nombre)
            .NotEmpty().WithMessage("El nombre es obligatorio.")
            .MaximumLength(100)
            .Must(UsuarioNombreRules.SinNumeros).WithMessage("El nombre no puede incluir números.")
            .Must(UsuarioNombreRules.TieneMinimoLetras).WithMessage("El nombre debe tener al menos 4 letras.")
            .Must(UsuarioNombreRules.SoloLetrasYEspacios).WithMessage("El nombre solo puede tener letras.");

        RuleFor(x => x.Email)
            .NotEmpty().WithMessage("El email es obligatorio.")
            .EmailAddress().WithMessage("El email no es válido.")
            .MaximumLength(150);

        RuleFor(x => x.Password)
            .NotEmpty().WithMessage("La contraseña es obligatoria.")
            .MinimumLength(8).WithMessage("La contraseña debe tener al menos 8 caracteres.");

        RuleFor(x => x.RolId)
            .GreaterThan(0).WithMessage("El rol es obligatorio.");

        RuleFor(x => x.PuestoId)
            .GreaterThan(0).WithMessage("El puesto no es válido.")
            .When(x => x.PuestoId.HasValue);

        RuleFor(x => x.TarifaHora)
            .GreaterThan(0).WithMessage("La tarifa por hora debe ser mayor a 0.")
            .When(x => x.TarifaHora.HasValue);

        RuleFor(x => x.Telefono)
            .MaximumLength(30)
            .When(x => !string.IsNullOrWhiteSpace(x.Telefono));

        RuleFor(x => x.EmpleadoId)
            .GreaterThan(0).WithMessage("La ficha de empleado no es válida.")
            .When(x => x.EmpleadoId.HasValue);
    }
}

public class UpdateUsuarioRequestValidator : AbstractValidator<UpdateUsuarioRequest>
{
    public UpdateUsuarioRequestValidator()
    {
        RuleFor(x => x.Nombre)
            .NotEmpty().WithMessage("El nombre es obligatorio.")
            .MaximumLength(100)
            .Must(UsuarioNombreRules.SinNumeros).WithMessage("El nombre no puede incluir números.")
            .Must(UsuarioNombreRules.TieneMinimoLetras).WithMessage("El nombre debe tener al menos 4 letras.")
            .Must(UsuarioNombreRules.SoloLetrasYEspacios).WithMessage("El nombre solo puede tener letras.");

        RuleFor(x => x.Email)
            .NotEmpty().WithMessage("El email es obligatorio.")
            .EmailAddress().WithMessage("El email no es válido.")
            .MaximumLength(150);

        RuleFor(x => x.Password)
            .MinimumLength(8).WithMessage("La contraseña debe tener al menos 8 caracteres.")
            .When(x => !string.IsNullOrWhiteSpace(x.Password));

        RuleFor(x => x.RolId)
            .GreaterThan(0).WithMessage("El rol es obligatorio.");

        RuleFor(x => x.PuestoId)
            .GreaterThan(0).WithMessage("El puesto no es válido.")
            .When(x => x.PuestoId.HasValue);

        RuleFor(x => x.TarifaHora)
            .GreaterThan(0).WithMessage("La tarifa por hora debe ser mayor a 0.")
            .When(x => x.TarifaHora.HasValue);

        RuleFor(x => x.Telefono)
            .MaximumLength(30)
            .When(x => !string.IsNullOrWhiteSpace(x.Telefono));

        RuleFor(x => x.EmpleadoId)
            .GreaterThan(0).WithMessage("La ficha de empleado no es válida.")
            .When(x => x.EmpleadoId.HasValue);
    }
}

public class CambiarEstadoUsuarioRequestValidator : AbstractValidator<CambiarEstadoUsuarioRequest>
{
    public CambiarEstadoUsuarioRequestValidator()
    {
        RuleFor(x => x.Estado)
            .NotEmpty()
            .Must(EsEstadoAdministrable)
            .WithMessage("El estado debe ser Activo o Inactivo.");
    }

    private static bool EsEstadoAdministrable(string? estado)
        => string.Equals(estado?.Trim(), UsuarioEstado.Activo, StringComparison.OrdinalIgnoreCase)
           || string.Equals(estado?.Trim(), UsuarioEstado.Inactivo, StringComparison.OrdinalIgnoreCase);
}

internal static class UsuarioNombreRules
{
    public static bool SinNumeros(string? nombre)
        => string.IsNullOrWhiteSpace(nombre) || !nombre.Any(char.IsDigit);

    public static bool TieneMinimoLetras(string? nombre)
        => !string.IsNullOrWhiteSpace(nombre) && nombre.Count(char.IsLetter) >= 4;

    public static bool SoloLetrasYEspacios(string? nombre)
    {
        if (string.IsNullOrWhiteSpace(nombre)) return false;
        return nombre.Trim().All(c => char.IsLetter(c) || char.IsWhiteSpace(c));
    }
}
