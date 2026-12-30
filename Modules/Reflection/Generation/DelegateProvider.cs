using System.Diagnostics.CodeAnalysis;
using System.Reflection;
using System.Reflection.Metadata;
using System.Runtime.CompilerServices;
using System.Runtime.Loader;

using GenHTTP.Api.Content;
using GenHTTP.Api.Protocol;

using GenHTTP.Modules.IO;
using GenHTTP.Modules.Reflection.Operations;
using GenHTTP.Modules.Reflection.Routing;

using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;

namespace GenHTTP.Modules.Reflection.Generation;

[RequiresDynamicCode("Compiles code at runtime")]
[RequiresUnreferencedCode("The compiled code may reference any type or member")]
internal static class DelegateProvider
{
    private const string InvokerPrefix = "GenHTTP.Invoker.";

    private static readonly ConditionalWeakTable<Assembly, MetadataReference?> References = [];

    private static readonly CSharpCompilationOptions CompilationOptions = new(
        OutputKind.DynamicallyLinkedLibrary,
        optimizationLevel: OptimizationLevel.Release,
        concurrentBuild: false,
        deterministic: false
    );

    private static readonly CSharpParseOptions? ParseOptions =
#if NET11_0_OR_GREATER
        new CSharpParseOptions(LanguageVersion.Preview)
            .WithFeatures([new KeyValuePair<string, string>("runtime-async", "on")]);
#else
        null;
#endif

    /// <summary>
    /// Compiles the given source code into an invocable delegate.
    /// </summary>
    /// <param name="code">The source code to be compiled</param>
    /// <param name="operation">The operation the code has been generated for</param>
    /// <typeparam name="T">Either object for a webservice instance or a delegate for functional invocations</typeparam>
    /// <returns>The compiled delegate</returns>
    /// <exception cref="InvalidOperationException">Thrown if the compilation failed for some reason</exception>
    internal static Func<T, Operation, IRequest, IHandler, MethodRegistry, RoutingMatch, RequestInterception, ValueTask<IResponse?>> Compile<T>(string code, Operation operation)
    {
        var syntaxTree = CSharpSyntaxTree.ParseText(code, ParseOptions);

        var assemblyName = InvokerPrefix + Path.GetRandomFileName();

        var contexts = GetLoadContexts(operation);

        var compilation = CSharpCompilation.Create(assemblyName, [syntaxTree], GetReferences(contexts), CompilationOptions);

        using var ms = new MemoryStream();

        var result = compilation.Emit(ms);

        // the referenced metadata is only valid as long as the assemblies are loaded
        GC.KeepAlive(operation);

        if (!result.Success)
        {
            var errors = string.Join(Environment.NewLine, result.Diagnostics.Where(d => d.Severity == DiagnosticSeverity.Error));

            throw new InvalidOperationException("Failed to compile handler:" + Environment.NewLine + Environment.NewLine + errors);
        }

        ms.Seek(0, SeekOrigin.Begin);

        var assembly = contexts[0].LoadFromStream(ms);

        var type = assembly.GetType("Invoker");

        var method = type!.GetMethod("Invoke")!;

        // warm up the JIT
        RuntimeHelpers.PrepareMethod(method.MethodHandle);

        return (Func<T, Operation, IRequest, IHandler, MethodRegistry, RoutingMatch, RequestInterception, ValueTask<IResponse?>>)Delegate.CreateDelegate(
            typeof(Func<T, Operation, IRequest, IHandler, MethodRegistry, RoutingMatch, RequestInterception, ValueTask<IResponse?>>), method
        );
    }

    /// <summary>
    /// Determines the contexts providing the types used by the given operation.
    /// </summary>
    /// <param name="operation">The operation to be analyzed</param>
    /// <returns>The contexts ordered by precedence, starting with the one to load the compiled code into</returns>
    private static List<AssemblyLoadContext> GetLoadContexts(Operation operation)
    {
        var contexts = new List<AssemblyLoadContext>();
        var visited = new HashSet<Type>();

        AddLoadContexts(operation.Method.DeclaringType, contexts, visited);

        foreach (var argument in operation.Arguments.Values)
        {
            AddLoadContexts(argument.Type, contexts, visited);
        }

        AddLoadContexts(operation.Method.ReturnType, contexts, visited);
        AddLoadContexts(typeof(Content), contexts, visited);

        // assemblies that cannot be unloaded must not reference those that can
        return [.. contexts.OrderByDescending(c => c.IsCollectible), AssemblyLoadContext.Default];
    }

    private static void AddLoadContexts(Type? type, List<AssemblyLoadContext> contexts, HashSet<Type> visited)
    {
        if (type == null || !visited.Add(type))
        {
            return;
        }

        var context = AssemblyLoadContext.GetLoadContext(type.Assembly);

        if (context != null && context != AssemblyLoadContext.Default)
        {
            if (!contexts.Contains(context))
            {
                contexts.Add(context);
            }

            AddLoadContexts(type.BaseType, contexts, visited);

            foreach (var contract in type.GetInterfaces())
            {
                AddLoadContexts(contract, contexts, visited);
            }
        }

        foreach (var argument in type.GetGenericArguments())
        {
            AddLoadContexts(argument, contexts, visited);
        }
    }

    private static IEnumerable<MetadataReference> GetReferences(List<AssemblyLoadContext> contexts)
        => contexts.SelectMany(c => c.Assemblies)
                   .Where(a => !a.IsDynamic)
                   .DistinctBy(a => a.GetName().Name, StringComparer.OrdinalIgnoreCase)
                   .Where(a => !a.GetName().Name!.StartsWith(InvokerPrefix, StringComparison.Ordinal))
                   .Select(a => References.GetValue(a, CreateReference))
                   .OfType<MetadataReference>();

    private static unsafe MetadataReference? CreateReference(Assembly assembly)
    {
        if (!assembly.TryGetRawMetadata(out var metadata, out var length))
        {
            return null;
        }

        return AssemblyMetadata.Create(ModuleMetadata.CreateFromMetadata((nint)metadata, length)).GetReference();
    }

}
