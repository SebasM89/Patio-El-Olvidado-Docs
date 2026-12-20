namespace PatioElOlvidado.Domain.Enums;

/// <summary>
/// Se persiste como NVARCHAR(10) con el nombre del valor.
/// No almacenar como entero.
/// </summary>
public enum UnidadStock
{
    Unidad,
    Kg,
    g,
    L,
    ml,
    Botella,
    Lata,
    Caja,
    Docena,
    Barril
}
