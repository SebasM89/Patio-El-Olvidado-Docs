using Microsoft.EntityFrameworkCore;
using PatioElOlvidado.Application.Common;
using PatioElOlvidado.Infrastructure.Persistence;
using PatioElOlvidado.Infrastructure.Repositories;

namespace PatioElOlvidado.Application.Tests;

public class SerializableConflictRetryTests
{
    private sealed class FakeConflictException : Exception;

    [Fact]
    public async Task Reintento_SegundoIntentoOk_LimpiaEstado()
    {
        var attempts = 0;
        var resets = 0;

        var result = await SerializableConflictRetry.ExecuteAsync(
            _ =>
            {
                attempts++;
                if (attempts == 1)
                    throw new FakeConflictException();
                return Task.FromResult(42);
            },
            () => resets++,
            CancellationToken.None,
            isConflict: ex => ex is FakeConflictException,
            delayAsync: (_, _) => Task.CompletedTask);

        Assert.Equal(42, result);
        Assert.Equal(2, attempts);
        Assert.Equal(1, resets);
    }

    [Fact]
    public async Task ReintentosAgotados_AppException409()
    {
        var attempts = 0;
        var resets = 0;

        var ex = await Assert.ThrowsAsync<AppException>(() =>
            SerializableConflictRetry.ExecuteAsync<int>(
                _ =>
                {
                    attempts++;
                    throw new FakeConflictException();
                },
                () => resets++,
                CancellationToken.None,
                isConflict: inner => inner is FakeConflictException,
                delayAsync: (_, _) => Task.CompletedTask));

        Assert.Equal(409, ex.StatusCode);
        Assert.Equal(SerializableConflictRetry.ConflictMessage, ex.Message);
        Assert.Equal(SerializableConflictRetry.MaxAttempts, attempts);
        Assert.Equal(SerializableConflictRetry.MaxAttempts, resets);
    }

    [Fact]
    public async Task AppExceptionDeNegocio_NoSeReintenta()
    {
        var attempts = 0;

        var ex = await Assert.ThrowsAsync<AppException>(() =>
            SerializableConflictRetry.ExecuteAsync<int>(
                _ =>
                {
                    attempts++;
                    throw new AppException(
                        "La mesa 4 ya tiene una reserva confirmada que se superpone en ese horario.",
                        409);
                },
                () => { },
                CancellationToken.None,
                isConflict: _ => false,
                delayAsync: (_, _) => Task.CompletedTask));

        Assert.Equal(1, attempts);
        Assert.Equal(409, ex.StatusCode);
        Assert.Contains("superpone", ex.Message, StringComparison.Ordinal);
    }

    [Fact]
    public void Detector_ExcepcionGenerica_NoEsConflicto()
    {
        Assert.False(SqlServerConcurrencyConflict.IsMatch(new InvalidOperationException("x")));
        Assert.False(SqlServerConcurrencyConflict.IsMatch(
            new DbUpdateException("save", new InvalidOperationException("inner"))));
        Assert.False(SqlServerConcurrencyConflict.IsMatch(
            new AppException("La mesa 4 ya tiene una reserva confirmada que se superpone en ese horario.", 409)));
    }

    [Fact]
    public void Detector_Deadlock1205_DirectoYEnvuelto()
    {
        var deadlock = SqlExceptionFactory.Create(SqlServerConcurrencyConflict.DeadlockVictim);
        Assert.True(SqlServerConcurrencyConflict.IsMatch(deadlock));
        Assert.True(SqlServerConcurrencyConflict.IsMatch(new DbUpdateException("save", deadlock)));
        Assert.True(SqlServerConcurrencyConflict.IsMatch(
            new InvalidOperationException("wrap", new DbUpdateException("save", deadlock))));
    }

    [Fact]
    public void Detector_Serializacion3960_EsConflicto()
    {
        var serialization = SqlExceptionFactory.Create(SqlServerConcurrencyConflict.SerializationFailure);
        Assert.True(SqlServerConcurrencyConflict.IsMatch(serialization));
        Assert.True(SqlServerConcurrencyConflict.IsMatch(new DbUpdateException("save", serialization)));
    }

    [Fact]
    public void Detector_OtroNumeroSql_NoEsConflicto()
    {
        var other = SqlExceptionFactory.Create(547);
        Assert.False(SqlServerConcurrencyConflict.IsMatch(other));
        Assert.False(SqlServerConcurrencyConflict.IsMatch(new DbUpdateException("fk", other)));
    }
}
