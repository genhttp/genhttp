using System.Text.Json;

using GenHTTP.Api.Content;
using GenHTTP.Api.Infrastructure;
using GenHTTP.Api.Protocol;

using GenHTTP.Modules.Conversion.Formatters;
using GenHTTP.Modules.Conversion.Serializers.Json;

using Conv = GenHTTP.Modules.Conversion;

namespace GenHTTP.Modules.ServerSentEvents.Handler;

public sealed class EventSourceHandlerBuilder : IHandlerBuilder<EventSourceHandlerBuilder>
{
    private readonly List<IConcernBuilder> _concerns = [];

    private FormatterBuilder _formatters = Conv.Formatting.Default();

    private Func<IRequest, string?, ValueTask<bool>>? _inspector;

    private Func<IEventConnection, ValueTask>? _generator;

    private JsonSerializerOptions? _serialization;

    private bool _keepAlive = true;

    #region Functionality

    public EventSourceHandlerBuilder Inspector(Func<IRequest, string?, ValueTask<bool>> inspector)
    {
        _inspector = inspector;
        return this;
    }

    public EventSourceHandlerBuilder Generator(Func<IEventConnection, ValueTask> generator)
    {
        _generator = generator;
        return this;
    }

    public EventSourceHandlerBuilder Formatting(FormatterBuilder formatters)
    {
        _formatters = formatters;
        return this;
    }

    /// <summary>
    /// Sets the options used to serialize the data of events to JSON.
    /// </summary>
    /// <remarks>
    /// Applications compiled with Native AOT need to pass options with a source generated
    /// resolver to send their own types. Events consist of a single line, so the
    /// data is never indented. The given options replace the default ones, which use camel case
    /// and omit null values, so derive them from <see cref="JsonFormat.GetDefaultOptions" /> to keep this.
    /// </remarks>
    /// <param name="options">The serializer options to be used</param>
    /// <example>
    /// <code>
    /// var options = JsonFormat.GetDefaultOptions();
    /// options.TypeInfoResolver = AppJsonContext.Default;
    ///
    /// EventSource.Create().Serialization(options).Generator(...);
    /// </code>
    /// </example>
    public EventSourceHandlerBuilder Serialization(JsonSerializerOptions options)
    {
        _serialization = new(options) { WriteIndented = false };
        return this;
    }

    /// <summary>
    /// By default, the server sends an empty comment on idle connections about every 45 seconds, so they
    /// are not dropped by reverse proxies and clients that are gone are noticed. Use this option if you
    /// would like to manage this yourself.
    /// </summary>
    /// <remarks>
    /// Without a keep-alive, idle connections will be closed by reverse proxies and NAT gateways (typically
    /// after 60 seconds) as well as by engines with a read timeout (such as Ioxide using HTTP/2, after 120 seconds).
    /// <see cref="IEventConnection.Aborted" /> will not be cancelled before sending an event fails.
    /// </remarks>
    public EventSourceHandlerBuilder DisableKeepAlive()
    {
        _keepAlive = false;
        return this;
    }

    public EventSourceHandlerBuilder Add(IConcernBuilder concern)
    {
        _concerns.Add(concern);
        return this;
    }

    public IHandler Build()
    {
        var generator = _generator ?? throw new BuilderMissingPropertyException("Generator");

        return Concerns.Chain(_concerns, new EventSourceHandler(_inspector, generator, _formatters.Build()) { KeepAlive = _keepAlive, Serialization = _serialization });
    }

    #endregion

}
