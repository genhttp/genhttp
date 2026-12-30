using Demo.Shared;

using GenHTTP.Engine.Internal;

using GenHTTP.Modules.NetWasm;
using GenHTTP.Modules.Practices;

using NetWasm.UI.ServerFunctions;

var chat = new ChatService();

var functions = new ServerFunctionHost().Add<IWeatherApi, WeatherService>(o => o.AllowAnonymous())
                                        .Add<IChatApi, ChatService>(() => chat, o => o.AllowAnonymous());

var app = NetWasmApp.Create()
                    .Functions(functions);

return await Host.Create()
                 .Handler(app)
                 .Defaults()
                 .Development()
                 .RunAsync();
