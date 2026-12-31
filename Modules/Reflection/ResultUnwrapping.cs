using System.Diagnostics.CodeAnalysis;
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

    // Weak, so types can be unloaded along with their AssemblyLoadContext
    private static readonly ConditionalWeakTable<Type, Func<object?, ValueTask<object?>>> UndeclaredTypes = [];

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
        for (var type = returnType; type != null; type = type.BaseType)
        {
            if (type == typeof(Task))
            {
                return AwaitTask;
            }

            if (type == typeof(ValueTask))
            {
                return AwaitValueTask;
            }

            if (!type.IsGenericType)
            {
                continue;
            }

            var definition = type.GetGenericTypeDefinition();

            if (definition == typeof(Task<>))
            {
                return type.IsGenericallyVoid() ? AwaitTask : ForTaskOf(type);
            }

            if (definition == typeof(ValueTask<>))
            {
                return ForValueTaskOf(type);
            }
        }

        return MayHoldTask(returnType) ? AwaitUndeclared : Return;
    }

    [DynamicDependency(nameof(Task<>.Result), typeof(Task<>))]
    [UnconditionalSuppressMessage("Trimming", "IL2070", Justification = "Preserved by the dynamic dependency")]
    [UnconditionalSuppressMessage("Trimming", "IL2060", Justification = "The type argument has no requirements")]
    private static Func<object?, ValueTask<object?>> ForTaskOf(Type type)
    {
        if (RuntimeFeature.IsDynamicCodeSupported)
        {
            return AwaitTaskMethod.MakeGenericMethod(type.GenericTypeArguments).CreateDelegate<Func<object?, ValueTask<object?>>>();
        }

        var property = type.GetProperty(nameof(Task<>.Result))!;

        return async result =>
        {
            if (result == null)
            {
                return null;
            }

            await (Task)result;

            return property.GetValue(result);
        };
    }

    [DynamicDependency(nameof(ValueTask<>.AsTask), typeof(ValueTask<>))]
    [UnconditionalSuppressMessage("Trimming", "IL2070", Justification = "Preserved by the dynamic dependency")]
    [UnconditionalSuppressMessage("Trimming", "IL2060", Justification = "The type argument has no requirements")]
    private static Func<object?, ValueTask<object?>> ForValueTaskOf(Type type)
    {
        if (RuntimeFeature.IsDynamicCodeSupported)
        {
            return AwaitValueTaskMethod.MakeGenericMethod(type.GenericTypeArguments).CreateDelegate<Func<object?, ValueTask<object?>>>();
        }

        var method = type.GetMethod(nameof(ValueTask<>.AsTask))!;

        var unwrap = ForTaskOf(method.ReturnType);

        return result => unwrap((result != null) ? method.Invoke(result, null) : null);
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

    private static bool MayHoldTask(Type type) => type.IsInterface || type == typeof(object) || type == typeof(ValueType);

    private static ValueTask<object?> Return(object? result) => new(result);

    private static ValueTask<object?> AwaitUndeclared(object? result)
    {
        if (result is Task or ValueTask || IsValueTaskOf(result))
        {
            return UndeclaredTypes.GetValue(result.GetType(), For)(result);
        }

        return new(result);
    }

    private static bool IsValueTaskOf([NotNullWhen(true)] object? result)
    {
        var type = result?.GetType();

        return type != null && type.IsValueType && type.IsGenericType && type.GetGenericTypeDefinition() == typeof(ValueTask<>);
    }

}
