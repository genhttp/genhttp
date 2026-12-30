using System.Reflection;

namespace GenHTTP.Modules.Reflection;

/// <summary>
/// Awaits the result of a service method, if needed.
/// </summary>
internal static class ResultUnwrapping
{
    private static readonly MethodInfo AwaitTaskMethod = new Func<object?, ValueTask<object?>>(AwaitTaskOf<object>).Method.GetGenericMethodDefinition();

    private static readonly MethodInfo AwaitValueTaskMethod = new Func<object?, ValueTask<object?>>(AwaitValueTaskOf<object>).Method.GetGenericMethodDefinition();

    internal static Func<object?, ValueTask<object?>> For(Type returnType)
    {
        if (returnType == typeof(Task))
        {
            return AwaitTask;
        }

        if (returnType == typeof(ValueTask))
        {
            return AwaitValueTask;
        }

        for (var type = returnType; type != null; type = type.BaseType)
        {
            if (!type.IsGenericType)
            {
                continue;
            }

            var definition = type.GetGenericTypeDefinition();

            if (definition == typeof(Task<>))
            {
                return AwaitTaskMethod.MakeGenericMethod(type.GenericTypeArguments).CreateDelegate<Func<object?, ValueTask<object?>>>();
            }

            if (definition == typeof(ValueTask<>))
            {
                return AwaitValueTaskMethod.MakeGenericMethod(type.GenericTypeArguments).CreateDelegate<Func<object?, ValueTask<object?>>>();
            }
        }

        return Identity;
    }

    private static ValueTask<object?> Identity(object? result) => new(result);

    private static async ValueTask<object?> AwaitTask(object? result)
    {
        await (Task)result!;
        return null;
    }

    private static async ValueTask<object?> AwaitValueTask(object? result)
    {
        await (ValueTask)result!;
        return null;
    }

    private static async ValueTask<object?> AwaitTaskOf<T>(object? result) => await (Task<T>)result!;

    private static async ValueTask<object?> AwaitValueTaskOf<T>(object? result) => await (ValueTask<T>)result!;

}
