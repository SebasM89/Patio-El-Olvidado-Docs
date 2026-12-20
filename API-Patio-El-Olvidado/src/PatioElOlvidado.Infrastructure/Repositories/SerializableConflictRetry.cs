using PatioElOlvidado.Application.Common;
using PatioElOlvidado.Infrastructure.Persistence;

namespace PatioElOlvidado.Infrastructure.Repositories;

/// <summary>
/// Reintenta una transacción Serializable ante deadlock o fallo de serialización.
/// Tras agotar intentos responde 409, sin asumir el dominio (reservas o inventario).
/// </summary>
public static class SerializableConflictRetry
{
    public const int MaxAttempts = 3;

    public const string ConflictMessage =
        "No se pudo completar la operación por un conflicto concurrente. Reintentá en unos segundos.";

    public static async Task<T> ExecuteAsync<T>(
        Func<CancellationToken, Task<T>> attemptAsync,
        Action resetState,
        CancellationToken cancellationToken,
        Func<Exception, bool>? isConflict = null,
        Func<int, CancellationToken, Task>? delayAsync = null)
    {
        isConflict ??= SqlServerConcurrencyConflict.IsMatch;
        delayAsync ??= DefaultDelayAsync;

        for (var attempt = 1; attempt <= MaxAttempts; attempt++)
        {
            try
            {
                return await attemptAsync(cancellationToken);
            }
            catch (Exception ex) when (isConflict(ex) && attempt < MaxAttempts)
            {
                resetState();
                await delayAsync(attempt, cancellationToken);
            }
            catch (Exception ex) when (isConflict(ex))
            {
                resetState();
                throw new AppException(ConflictMessage, 409);
            }
        }

        throw new AppException(ConflictMessage, 409);
    }

    private static Task DefaultDelayAsync(int attempt, CancellationToken cancellationToken)
        => Task.Delay(TimeSpan.FromMilliseconds(50 * attempt), cancellationToken);
}
