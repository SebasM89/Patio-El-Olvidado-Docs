namespace PatioElOlvidado.Domain.Constants;

public static class PedidoRules
{
    /// <summary>RN-21: un pedido EnPreparacion o Listo se cancela solo a las 2 horas de FechaCreacion UTC.</summary>
    public const int HorasHastaCancelacionAutomatica = 2;
}
