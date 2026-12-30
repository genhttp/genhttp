using System.Reflection;
using System.Runtime.CompilerServices;

namespace GenHTTP.Modules.Reflection;

/// <summary>
/// Allows to obtain the actual result of methods that have been invoked
/// via reflection and may be asynchronous.
/// </summary>
public static class ResultUnwrapping
{
    private static readonly MethodInfo AwaitTaskMethod = new Func<object?, ValueTask<object?>>(AwaitTaskOf<object>).Method.GetGenericMethodDefinition();

    private static readonly MethodInfo AwaitValueTaskMethod = new Func<object?, ValueTask<object?>>(AwaitValueTaskOf<object>).Method.GetGenericMethodDefinition();

    /// <summary>
    /// Creates a function that awaits the results of methods with the given return type.
    /// </summary>
    /// <param name="returnType">The return type declared by the method</param>
    /// <returns>
    /// A function that accepts the value returned by the method and provides the actual result,
    /// which is null for methods that do not return a value
    /// </returns>
    /// <remarks>
    /// Create the function once per method and re-use it for every invocation. Values
    /// that are not asynchronous are returned as they are.
    /// </remarks>
    public static Func<object?, ValueTask<object?>> For(Type returnType)
    {
        if (returnType == typeof(Task))
        {
            return AwaitTask;
        }

        if (returnType == typeof(ValueTask))
        {
            return AwaitValueTask;
        }

        if (RuntimeFeature.IsDynamicCodeSupported)
        {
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
        }

        return AwaitDynamic;
    }

    private static async ValueTask<object?> AwaitTask(object? result)
    {
        if (result != null)
        {
            await (Task)result;
        }

        return null;
    }

    private static async ValueTask<object?> AwaitValueTask(object? result)
    {
        if (result != null)
        {
            await (ValueTask)result;
        }

        return null;
    }

    private static async ValueTask<object?> AwaitTaskOf<T>(object? result) => (result != null) ? await (Task<T>)result : null;

    private static async ValueTask<object?> AwaitValueTaskOf<T>(object? result) => (result != null) ? await (ValueTask<T>)result : null;

    [RuntimeAsyncMethodGenerationAttribute(false)]
    private static async ValueTask<object?> AwaitDynamic(object? result)
    {
        if (result == null)
        {
            return null;
        }

        var type = result.GetType();

        if (type == typeof(ValueTask) || type == typeof(Task))
        {
            dynamic task = result;

            await task;

            return null;
        }

        if (type.IsAsyncGeneric())
        {
            dynamic task = result;

            await task;

            return type.IsGenericallyVoid() ? null : task.Result;
        }

        return result;
    }

}
