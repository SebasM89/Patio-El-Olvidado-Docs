using Microsoft.Data.SqlClient;

namespace PatioElOlvidado.Infrastructure.Persistence;

/// <summary>
/// Detecta deadlock 1205 y fallo de serialización 3960, directo o envuelto
/// (p. ej. <see cref="Microsoft.EntityFrameworkCore.DbUpdateException"/>).
/// </summary>
public static class SqlServerConcurrencyConflict
{
    public const int DeadlockVictim = 1205;
    public const int SerializationFailure = 3960;

    public static bool IsMatch(Exception? exception)
    {
        while (exception is not null)
        {
            if (exception is AggregateException aggregate)
            {
                foreach (var inner in aggregate.InnerExceptions)
                {
                    if (IsMatch(inner))
                        return true;
                }
            }

            if (exception is SqlException sql && HasConflictNumber(sql))
                return true;

            exception = exception.InnerException;
        }

        return false;
    }

    private static bool HasConflictNumber(SqlException sql)
    {
        if (IsConflictNumber(sql.Number))
            return true;

        foreach (SqlError error in sql.Errors)
        {
            if (IsConflictNumber(error.Number))
                return true;
        }

        return false;
    }

    private static bool IsConflictNumber(int number)
        => number is DeadlockVictim or SerializationFailure;
}
