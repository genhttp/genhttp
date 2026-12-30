using Demo.Shared;

using GenHTTP.Engine.Internal;

using GenHTTP.Modules.Functional;
using GenHTTP.Modules.Layouting;
using GenHTTP.Modules.NetWasm;
using GenHTTP.Modules.Practices;

string[] summaries = ["Freezing", "Chilly", "Mild", "Balmy", "Scorching"];

var api = Inline.Create()
                .Get("weatherforecast", () => Enumerable.Range(1, 5).Select(i => new WeatherForecast
                {
                    Date = DateTime.UtcNow.Date.AddDays(i),
                    TemperatureC = Random.Shared.Next(-20, 55),
                    Summary = summaries[Random.Shared.Next(summaries.Length)]
                }).ToList());

var app = Layout.Create()
                .Add("api", api)
                .Add(NetWasmClient.Create());

return await Host.Create()
                 .Handler(app)
                 .Defaults()
                 .Development()
                 .RunAsync();
