using System.Threading;
using System.Threading.Tasks;

using NetWasm.UI.ServerFunctions;

namespace Demo.Shared;

public interface IWeatherApi : IServerContract
{

    [Query]
    Task<WeatherForecast[]> GetForecastAsync(CancellationToken cancellationToken);

}
