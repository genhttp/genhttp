using Demo.Shared;

public sealed class WeatherService : IWeatherApi
{
    private static readonly string[] Summaries = ["Freezing", "Chilly", "Mild", "Balmy", "Scorching"];

    public Task<WeatherForecast[]> GetForecastAsync(CancellationToken cancellationToken)
        => Task.FromResult(Enumerable.Range(1, 5).Select(i => new WeatherForecast
        {
            Date = DateTime.UtcNow.Date.AddDays(i),
            TemperatureC = Random.Shared.Next(-20, 55),
            Summary = Summaries[Random.Shared.Next(Summaries.Length)]
        }).ToArray());

}
