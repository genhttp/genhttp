using GenHTTP.Api.Infrastructure;

namespace GenHTTP.Testing.NativeAot;

/// <summary>
/// Runs the registered use cases on the requested engines and reports the ones that fail.
/// </summary>
internal sealed class Suite
{
    private readonly List<(string Name, Func<ServerEngine, Task> Case)> _cases = [];

    internal void Add(string name, Func<ServerEngine, Task> useCase) => _cases.Add((name, useCase));

    internal async Task<bool> RunAsync(IReadOnlyCollection<ServerEngine> engines)
    {
        var failed = 0;

        foreach (var engine in engines)
        {
            foreach (var (name, useCase) in _cases)
            {
                try
                {
                    await useCase(engine).WaitAsync(TimeSpan.FromSeconds(30));

                    Console.WriteLine($"[ OK ] {engine}: {name}");
                }
                catch (Exception e)
                {
                    failed++;

                    Console.WriteLine($"[FAIL] {engine}: {name}{Environment.NewLine}{e}");
                }
            }
        }

        Console.WriteLine($"{(_cases.Count * engines.Count) - failed} passed, {failed} failed");

        return failed == 0;
    }

}
