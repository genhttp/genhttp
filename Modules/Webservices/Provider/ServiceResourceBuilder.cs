using System.Diagnostics.CodeAnalysis;
using GenHTTP.Api.Content;
using GenHTTP.Api.Infrastructure;
using GenHTTP.Api.Protocol;

using GenHTTP.Modules.Conversion;
using GenHTTP.Modules.Conversion.Formatters;
using GenHTTP.Modules.Conversion.Serializers;

using GenHTTP.Modules.Reflection;
using GenHTTP.Modules.Reflection.Injectors;

namespace GenHTTP.Modules.Webservices.Provider;

public sealed class ServiceResourceBuilder : IReflectionFrameworkBuilder<ServiceResourceBuilder>
{
    private readonly List<IConcernBuilder> _concerns = [];

    [DynamicallyAccessedMembers(DynamicallyAccessedMemberTypes.PublicMethods | DynamicallyAccessedMemberTypes.NonPublicMethods)]
    private Type? _type;

    private Func<IRequest, ValueTask<object>>? _instanceProvider;

    private IBuilder<FormatterRegistry>? _formatters;

    private IBuilder<InjectionRegistry>? _injectors;

    private IBuilder<SerializationRegistry>? _serializers;

    private ExecutionMode? _executionMode;

    #region Functionality

    public ServiceResourceBuilder Type<[DynamicallyAccessedMembers(DynamicallyAccessedMemberTypes.All)] T>() where T : new() => Type(typeof(T), new T());

    public ServiceResourceBuilder Type([DynamicallyAccessedMembers(DynamicallyAccessedMemberTypes.All)] Type type)
    {
        _type = type;
        return this;
    }

    [RequiresUnreferencedCode("The methods of the service might be removed by trimming. Pass its type instead (e.g. via AddService<T>()) or preserve its members.")]
    public ServiceResourceBuilder Instance(object instance)
        => Type(instance.GetType(), instance);

    private ServiceResourceBuilder Type([DynamicallyAccessedMembers(DynamicallyAccessedMemberTypes.PublicMethods | DynamicallyAccessedMemberTypes.NonPublicMethods)] Type type, object instance)
    {
        _type = type;
        _instanceProvider = (_) => ValueTask.FromResult(instance);

        return this;
    }

    public ServiceResourceBuilder InstanceProvider(Func<IRequest, ValueTask<object>> provider)
    {
        _instanceProvider = provider;
        return this;
    }

    public ServiceResourceBuilder Serializers(IBuilder<SerializationRegistry> registry)
    {
        _serializers = registry;
        return this;
    }

    public ServiceResourceBuilder Injectors(IBuilder<InjectionRegistry> registry)
    {
        _injectors = registry;
        return this;
    }

    public ServiceResourceBuilder Formatters(IBuilder<FormatterRegistry> registry)
    {
        _formatters = registry;
        return this;
    }

    /// <summary>
    /// Sets the execution mode to be used to run functions.
    /// </summary>
    /// <param name="mode">The mode to be used for execution</param>
    public ServiceResourceBuilder ExecutionMode(ExecutionMode mode)
    {
        _executionMode = mode;
        return this;
    }

    public ServiceResourceBuilder Add(IConcernBuilder concern)
    {
        _concerns.Add(concern);
        return this;
    }

    public IHandler Build()
    {
        var serializers = (_serializers ?? Serialization.Default()).Build();

        var injectors = (_injectors ?? Injection.Default()).Build();

        var formatters = (_formatters ?? Formatting.Default()).Build();

        var instanceProvider = _instanceProvider ?? throw new BuilderMissingPropertyException("Instance provider has not been set");

        var type = _type ?? throw new BuilderMissingPropertyException("Type has not been set");

        var extensions = new MethodRegistry(serializers, injectors, formatters);

        var executionSettings = new ExecutionSettings(_executionMode);

        return Concerns.Chain(_concerns, new ServiceResourceRouter(type, instanceProvider, executionSettings, extensions));
    }

    #endregion

}
