using PatioElOlvidado.Domain.Entities;

namespace PatioElOlvidado.Application.Interfaces;

/// <summary>
/// Persistencia de Promociones y del vínculo con el cliente. No aplica descuentos ni decide roles.
/// La baja lógica es Activo = false vía Update; no hay DELETE físico.
/// </summary>
public interface IPromocionRepository
{
    Task<Promocion?> GetByIdAsync(int id, CancellationToken cancellationToken = default);

    /// <summary>
    /// Pedidos de la ficha en estado Cobrado, Local o ParaLlevar.
    /// No cuenta EnPreparacion, Listo, Entregado ni Cancelado.
    /// </summary>
    Task<int> CountComprasCompletadasAsync(int clienteId, CancellationToken cancellationToken = default);

    /// <summary>
    /// RN-13: el cliente ya tiene un pedido vigente con esa promoción.
    /// Cuenta EnPreparacion, Listo, Entregado y Cobrado. Cancelado no consume
    /// el reclamo. Usa Pedidos.PromocionId y CreadoPorUsuarioId
    /// (el reclamo lo crea el propio Cliente).
    /// </summary>
    Task<bool> ClienteYaReclamoPromocionAsync(
        int usuarioId,
        int promocionId,
        CancellationToken cancellationToken = default);

    /// <summary>
    /// Ids de promociones que el usuario Cliente ya reclamó
    /// (pedido propio con PromocionId y estado distinto de Cancelado).
    /// </summary>
    Task<IReadOnlyList<int>> ListPromocionIdsReclamadasPorUsuarioAsync(
        int usuarioId,
        CancellationToken cancellationToken = default);

    Task<ClientePromocion?> GetVinculoAsync(
        int clienteId,
        int promocionId,
        CancellationToken cancellationToken = default);

    Task AddVinculoAsync(ClientePromocion vinculo, CancellationToken cancellationToken = default);

    /// <summary>
    /// <paramref name="q"/> null o vacío no filtra (Nombre o Descripcion).
    /// <paramref name="activo"/> null no filtra.
    /// <paramref name="vigente"/> null no filtra. true = Activo y la fecha UTC de hoy
    /// inclusive entre VigenteDesde y VigenteHasta. false = el complemento de esa condición.
    /// Orden por Nombre, luego Id.
    /// </summary>
    Task<IReadOnlyList<Promocion>> ListAsync(
        string? q,
        bool? activo,
        bool? vigente,
        CancellationToken cancellationToken = default);

    Task AddAsync(Promocion promocion, CancellationToken cancellationToken = default);
    Task UpdateAsync(Promocion promocion, CancellationToken cancellationToken = default);

    /// <summary>
    /// Promociones activas que incluyen el producto. Vacío si no hay ninguna.
    /// </summary>
    Task<IReadOnlyList<Promocion>> ListActivasQueIncluyenProductoAsync(
        int productoId,
        CancellationToken cancellationToken = default);

    /// <summary>
    /// Promociones inactivas que incluyen el producto. Vacío si no hay ninguna.
    /// </summary>
    Task<IReadOnlyList<Promocion>> ListInactivasQueIncluyenProductoAsync(
        int productoId,
        CancellationToken cancellationToken = default);

    /// <summary>
    /// Promociones activas sin ninguna comida activa del menú.
    /// Incluye las que no tienen filas en PromocionProductos.
    /// </summary>
    Task<IReadOnlyList<Promocion>> ListActivasSinComidaActivaAsync(
        CancellationToken cancellationToken = default);
}
