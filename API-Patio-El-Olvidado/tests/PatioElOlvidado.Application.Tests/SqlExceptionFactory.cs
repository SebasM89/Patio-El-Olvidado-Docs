using System.Reflection;
using Microsoft.Data.SqlClient;

namespace PatioElOlvidado.Application.Tests;

internal static class SqlExceptionFactory
{
    public static SqlException Create(int number)
    {
        var collection = (SqlErrorCollection)Activator.CreateInstance(
            typeof(SqlErrorCollection),
            nonPublic: true)!;

        var error = CreateError(number);
        typeof(SqlErrorCollection)
            .GetMethod("Add", BindingFlags.NonPublic | BindingFlags.Instance)!
            .Invoke(collection, [error]);

        var ctor = typeof(SqlException)
            .GetConstructors(BindingFlags.NonPublic | BindingFlags.Instance)
            .OrderByDescending(c => c.GetParameters().Length)
            .First();

        var args = ctor.GetParameters()
            .Select(p => DefaultArg(p.ParameterType, collection, number))
            .ToArray();

        return (SqlException)ctor.Invoke(args);
    }

    private static SqlError CreateError(int number)
    {
        var ctors = typeof(SqlError)
            .GetConstructors(BindingFlags.NonPublic | BindingFlags.Instance)
            .OrderByDescending(c => c.GetParameters().Length);

        foreach (var ctor in ctors)
        {
            try
            {
                var args = ctor.GetParameters()
                    .Select(p => DefaultErrorArg(p, number))
                    .ToArray();
                return (SqlError)ctor.Invoke(args);
            }
            catch
            {
                // Probar la siguiente firma interna de SqlClient.
            }
        }

        throw new InvalidOperationException("No se pudo construir SqlError para el test.");
    }

    private static object? DefaultArg(Type type, SqlErrorCollection collection, int number)
    {
        if (type == typeof(SqlErrorCollection))
            return collection;
        if (type == typeof(string))
            return "test";
        if (type == typeof(Guid))
            return Guid.Empty;
        if (type == typeof(Exception))
            return null;
        if (type == typeof(int))
            return number;
        return type.IsValueType ? Activator.CreateInstance(type) : null;
    }

    private static object? DefaultErrorArg(ParameterInfo parameter, int number)
    {
        if (parameter.Name is "infoNumber" or "number" || parameter.Position == 0)
        {
            if (parameter.ParameterType == typeof(int))
                return number;
        }

        var type = parameter.ParameterType;
        if (type == typeof(int))
            return 0;
        if (type == typeof(byte))
            return (byte)0;
        if (type == typeof(uint))
            return 0u;
        if (type == typeof(string))
            return "test";
        if (type == typeof(Exception))
            return null;
        return type.IsValueType ? Activator.CreateInstance(type) : null;
    }
}
