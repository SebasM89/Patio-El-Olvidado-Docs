using FluentValidation;
using PatioElOlvidado.Application.DTOs.Promociones;
using PatioElOlvidado.Domain.Enums;

namespace PatioElOlvidado.Application.Validators;

public class CreatePromocionRequestValidator : AbstractValidator<CreatePromocionRequest>
{
    public CreatePromocionRequestValidator()
    {
        RuleFor(x => x.Nombre)
            .NotEmpty().WithMessage("El nombre es obligatorio.")
            .MaximumLength(100).WithMessage("El nombre admite hasta 100 caracteres.");

        RuleFor(x => x.Descripcion)
            .NotEmpty().WithMessage("La descripción es obligatoria.")
            .MaximumLength(500).WithMessage("La descripción admite hasta 500 caracteres.");

        RuleFor(x => x.Tipo)
            .Must(PromocionTipo.IsValid)
            .WithMessage("El tipo debe ser Comida, Bebida, Picada o Comida y bebida.");

        RuleFor(x => x.Alcance)
            .Must(PromocionAlcance.IsValid)
            .WithMessage("El alcance debe ser Cliente o General.");

        RuleFor(x => x.ComprasCada)
            .GreaterThanOrEqualTo(1)
            .WithMessage("Las compras para activar deben ser un entero mayor o igual a 1.");

        RuleFor(x => x.ProductoIds)
            .NotEmpty()
            .WithMessage("Elegí al menos una comida activa del menú.");

        RuleForEach(x => x.ProductoIds)
            .GreaterThan(0)
            .WithMessage("Elegí al menos una comida activa del menú.");

        RuleFor(x => x.VigenteHasta)
            .GreaterThanOrEqualTo(x => x.VigenteDesde)
            .WithMessage("La vigencia hasta no puede ser anterior a la vigencia desde.");
    }
}

public class UpdatePromocionRequestValidator : AbstractValidator<UpdatePromocionRequest>
{
    public UpdatePromocionRequestValidator()
    {
        RuleFor(x => x.Nombre)
            .NotEmpty().WithMessage("El nombre es obligatorio.")
            .MaximumLength(100).WithMessage("El nombre admite hasta 100 caracteres.");

        RuleFor(x => x.Descripcion)
            .NotEmpty().WithMessage("La descripción es obligatoria.")
            .MaximumLength(500).WithMessage("La descripción admite hasta 500 caracteres.");

        RuleFor(x => x.Tipo)
            .Must(PromocionTipo.IsValid)
            .WithMessage("El tipo debe ser Comida, Bebida, Picada o Comida y bebida.");

        RuleFor(x => x.Alcance)
            .Must(PromocionAlcance.IsValid)
            .WithMessage("El alcance debe ser Cliente o General.");

        RuleFor(x => x.ComprasCada)
            .GreaterThanOrEqualTo(1)
            .WithMessage("Las compras para activar deben ser un entero mayor o igual a 1.");

        RuleFor(x => x.ProductoIds)
            .NotEmpty()
            .WithMessage("Elegí al menos una comida activa del menú.");

        RuleForEach(x => x.ProductoIds)
            .GreaterThan(0)
            .WithMessage("Elegí al menos una comida activa del menú.");

        RuleFor(x => x.VigenteHasta)
            .GreaterThanOrEqualTo(x => x.VigenteDesde)
            .WithMessage("La vigencia hasta no puede ser anterior a la vigencia desde.");
    }
}
