namespace PatioElOlvidado.Application.Common;

/// <summary>
/// Comparación de teléfonos de ficha Cliente. La persistencia sigue siendo literal con Trim (CLI-02).
/// La clave de unicidad usa solo dígitos e ignora el prefijo +54 / 549.
/// El placeholder Google "N/A" no ocupa un número real.
/// </summary>
public static class TelefonoUnicidad
{
    public const string PlaceholderGoogle = "N/A";

    public static string Clave(string? telefono)
    {
        if (string.IsNullOrWhiteSpace(telefono) || EsPlaceholder(telefono))
            return string.Empty;

        var digits = string.Concat(telefono.Where(char.IsDigit));
        if (digits.StartsWith("549", StringComparison.Ordinal) && digits.Length >= 12)
            return digits[3..];
        if (digits.StartsWith("54", StringComparison.Ordinal) && digits.Length >= 11)
            return digits[2..];
        return digits;
    }

    public static bool EsPlaceholder(string? telefono)
        => string.Equals(telefono?.Trim(), PlaceholderGoogle, StringComparison.OrdinalIgnoreCase);

    public static bool Equivale(string? a, string? b)
    {
        var claveA = Clave(a);
        var claveB = Clave(b);
        if (claveA.Length == 0 || claveB.Length == 0)
            return false;
        return string.Equals(claveA, claveB, StringComparison.Ordinal);
    }
}
