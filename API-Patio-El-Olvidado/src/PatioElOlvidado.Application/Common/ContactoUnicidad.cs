using PatioElOlvidado.Application.Interfaces;

namespace PatioElOlvidado.Application.Common;

/// <summary>
/// Unicidad de teléfono en la plataforma: fichas Cliente, Proveedores y Empleados.
/// Vacío, solo espacios y el placeholder N/A no ocupan. Si al editar se conserva
/// el mismo teléfono de esa ficha, se permite aunque haya duplicados previos.
/// </summary>
public static class ContactoUnicidad
{
    public static async Task EnsureTelefonoLibreAsync(
        string? telefono,
        string? telefonoActual,
        IClienteRepository clientes,
        IProveedorRepository proveedores,
        IEmpleadoRepository empleados,
        int? excludeClienteId = null,
        int? excludeProveedorId = null,
        int? excludeEmpleadoId = null,
        CancellationToken cancellationToken = default)
    {
        if (TelefonoUnicidad.Clave(telefono).Length == 0)
            return;

        if (!string.IsNullOrWhiteSpace(telefonoActual)
            && TelefonoUnicidad.Equivale(telefono, telefonoActual))
            return;

        if (await clientes.TelefonoExistsAsync(telefono ?? string.Empty, excludeClienteId, cancellationToken)
            || await proveedores.TelefonoExistsAsync(telefono ?? string.Empty, excludeProveedorId, cancellationToken)
            || await empleados.TelefonoExistsAsync(telefono ?? string.Empty, excludeEmpleadoId, cancellationToken))
        {
            throw new AppException("Ese teléfono ya está registrado en la plataforma.", 409);
        }
    }
}
