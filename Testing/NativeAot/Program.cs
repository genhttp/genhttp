using GenHTTP.Api.Infrastructure;

using GenHTTP.Testing.NativeAot;
using GenHTTP.Testing.NativeAot.Cases;

var engines = (args.Length > 0) ? args.Select(Enum.Parse<ServerEngine>).ToArray() : [ServerEngine.Internal, ServerEngine.Kestrel];

var suite = new Suite();

ServiceCases.Register(suite);
SerializationCases.Register(suite);
AuthenticationCases.Register(suite);
ContentCases.Register(suite);
RoutingCases.Register(suite);
SecurityCases.Register(suite);
RealtimeCases.Register(suite);
DescriptionCases.Register(suite);
DependencyInjectionCases.Register(suite);

return await suite.RunAsync(engines) ? 0 : 1;
