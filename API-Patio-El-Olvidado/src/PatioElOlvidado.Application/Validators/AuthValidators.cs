using FluentValidation;
using PatioElOlvidado.Application.DTOs.Auth;

namespace PatioElOlvidado.Application.Validators;

public class LoginRequestValidator : AbstractValidator<LoginRequest>
{
    public LoginRequestValidator()
    {
        RuleFor(x => x.Email).NotEmpty().EmailAddress();
        RuleFor(x => x.Password).NotEmpty().MinimumLength(6);
    }
}

public class GoogleLoginRequestValidator : AbstractValidator<GoogleLoginRequest>
{
    public GoogleLoginRequestValidator()
    {
        RuleFor(x => x.IdToken).NotEmpty();
    }
}

public class RefreshRequestValidator : AbstractValidator<RefreshRequest>
{
    public RefreshRequestValidator()
    {
        RuleFor(x => x.RefreshToken).NotEmpty();
    }
}

public class LogoutRequestValidator : AbstractValidator<LogoutRequest>
{
    public LogoutRequestValidator()
    {
        RuleFor(x => x.RefreshToken).NotEmpty();
    }
}

public class ForgotPasswordRequestValidator : AbstractValidator<ForgotPasswordRequest>
{
    public ForgotPasswordRequestValidator()
    {
        RuleFor(x => x.Email).NotEmpty().EmailAddress();
    }
}

public class ResetPasswordRequestValidator : AbstractValidator<ResetPasswordRequest>
{
    public ResetPasswordRequestValidator()
    {
        RuleFor(x => x.Token).NotEmpty();
        RuleFor(x => x.NewPassword).NotEmpty().MinimumLength(8);
    }
}

public class UpdatePerfilClienteRequestValidator : AbstractValidator<UpdatePerfilClienteRequest>
{
    public UpdatePerfilClienteRequestValidator()
    {
        RuleFor(x => x.Nombre)
            .NotEmpty().WithMessage("El nombre es obligatorio.")
            .MaximumLength(100)
            .Must(n => string.IsNullOrWhiteSpace(n) || !n.Any(char.IsDigit))
            .WithMessage("El nombre no puede incluir números.")
            .Must(n => !string.IsNullOrWhiteSpace(n) && n.Count(char.IsLetter) >= 4)
            .WithMessage("El nombre debe tener al menos 4 letras.")
            .Must(n => !string.IsNullOrWhiteSpace(n) && n.Trim().All(c => char.IsLetter(c) || char.IsWhiteSpace(c)))
            .WithMessage("El nombre solo puede tener letras.");

        RuleFor(x => x.Email)
            .NotEmpty().WithMessage("El email es obligatorio.")
            .EmailAddress().WithMessage("El email no es válido.")
            .MaximumLength(150);

        RuleFor(x => x.Telefono)
            .Must(t => string.IsNullOrWhiteSpace(t) || t.Trim().All(char.IsDigit))
            .WithMessage("El teléfono solo puede contener números.")
            .MaximumLength(10).WithMessage("El teléfono no puede superar 10 dígitos.")
            .When(x => !string.IsNullOrWhiteSpace(x.Telefono));

        RuleFor(x => x.PasswordNueva)
            .MinimumLength(8).WithMessage("La contraseña debe tener al menos 8 caracteres.")
            .When(x => !string.IsNullOrWhiteSpace(x.PasswordNueva));
    }
}
