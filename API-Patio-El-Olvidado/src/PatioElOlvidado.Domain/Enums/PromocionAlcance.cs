namespace PatioElOlvidado.Domain.Enums;

/// <summary>
/// Cliente: se activa cada X pedidos cobrados de esa ficha.
/// General: aplica a cualquier pedido, con o sin cliente.
/// </summary>
public static class PromocionAlcance
{
    public const string Cliente = "Cliente";
    public const string General = "General";

    public static readonly IReadOnlySet<string> Todos = new HashSet<string>(StringComparer.Ordinal)
    {
        Cliente,
        General
    };

    public static bool IsValid(string? value)
        => !string.IsNullOrWhiteSpace(value) && Todos.Contains(value);
}
