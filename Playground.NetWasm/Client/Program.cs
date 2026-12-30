using System.Runtime.InteropServices.JavaScript;

using Demo.Shared;

using NetWasm.UI.Browser;
using NetWasm.UI.ServerFunctions;

namespace Demo.Client;

public static partial class Program
{

    [JSExport("start")]
    public static void Start()
    {
        var builder = NetWasmApp.CreateBuilder();

        builder.Services.AddServerClient<IWeatherApi>();
        builder.Services.AddServerClient<IChatApi>();

        builder.AddRouting();

        builder.Build().Mount<AppRoot>("#app");
    }

}
