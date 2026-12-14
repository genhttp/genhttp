using System.Runtime.CompilerServices;
using System.Runtime.InteropServices;

namespace GenHTTP.Testing.Acceptance.Engine.Boring;

/// <summary>
/// A test that only runs where the Boring engine can: on Linux, which is the only platform its epoll backend exists
/// for. On Windows and macOS the test is reported inconclusive rather than starting a server that cannot run there.
/// </summary>
[AttributeUsage(AttributeTargets.Method)]
public sealed class BoringTestMethodAttribute([CallerFilePath] string callerFilePath = "", [CallerLineNumber] int callerLineNumber = -1)
    : TestMethodAttribute(callerFilePath, callerLineNumber)
{

    private static readonly bool Supported = RuntimeInformation.IsOSPlatform(OSPlatform.Linux);

    public override Task<TestResult[]> ExecuteAsync(ITestMethod testMethod)
    {
        var engine = Environment.GetEnvironmentVariable("TEST_ENGINE");

        var engineAllowsBoring = (engine is null) || string.Compare(engine, "boring", StringComparison.OrdinalIgnoreCase) == 0;

        if (!Supported || !engineAllowsBoring)
        {
            return Task.FromResult<TestResult[]>(
            [
                new TestResult
                {
                    Outcome = UnitTestOutcome.Inconclusive,
                    TestFailureException = new AssertInconclusiveException("The Boring engine is Linux-only (epoll); skipped on this platform."),
                },
            ]);
        }

        return base.ExecuteAsync(testMethod);
    }

}
