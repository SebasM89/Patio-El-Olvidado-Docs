namespace PatioElOlvidado.Domain.Enums;

/// <summary>
/// Catálogo cerrado de la promoción. No es Producto.Categoria:
/// esa columna es texto libre (Entradas, Platos, Bebidas) y no cubre Picada, Comida y bebida ni una categoría Comida.
/// </summary>
public static class PromocionTipo
{
    public const string Comida = "Comida";
    public const string Bebida = "Bebida";
    public const string Picada = "Picada";
    public const string ComidaYBebida = "Comida y bebida";

    public static readonly IReadOnlySet<string> Todos = new HashSet<string>(StringComparer.Ordinal)
    {
        Comida,
        Bebida,
        Picada,
        ComidaYBebida
    };

    public static bool IsValid(string? value)
        => !string.IsNullOrWhiteSpace(value) && Todos.Contains(value);
}
