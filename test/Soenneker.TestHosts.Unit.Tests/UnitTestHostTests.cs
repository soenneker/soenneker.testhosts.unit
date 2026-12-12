using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using Serilog;
using System.Threading.Tasks;
using System.Threading;

namespace Soenneker.TestHosts.Unit.Tests;

[NotInParallel]
public sealed class UnitTestHostTests
{
    [Test]
    public async Task Failure_disposing_services_does_not_leave_the_host_logger_installed()
    {
        var host = new UnitTestHost();
        host.Services.AddSingleton(_ => new ThrowingService());
        await host.InitializeAsync();
        var logger = Log.Logger;
        _ = host.ServicesProvider.GetRequiredService<ThrowingService>();
        await Assert.That(async () => await host.DisposeAsync()).Throws<System.AggregateException>();
        await Assert.That(ReferenceEquals(logger, Log.Logger)).IsFalse();
        await host.DisposeAsync();
    }

    [Test]
    public async Task Disposing_an_older_host_preserves_the_current_logger()
    {
        var first = new UnitTestHost();
        await first.InitializeAsync();
        await using var second = new UnitTestHost();
        await second.InitializeAsync();
        var logger = Log.Logger;
        await first.DisposeAsync();
        await Assert.That(ReferenceEquals(Log.Logger, logger)).IsTrue();
    }

    [Test]
    public void Default()
    {
    }

    [Test]
    public async ValueTask Initialize_registers_fallback_logging_services(CancellationToken cancellationToken)
    {
        await using var host = new UnitTestHost();

        await host.InitializeAsync();

        ILogger<UnitTestHostTests> logger = host.ServicesProvider.GetRequiredService<ILogger<UnitTestHostTests>>();

        await Assert.That(logger).IsNotNull();
    }

    [Test]
    public async ValueTask Initialize_supports_consumer_added_logging_pipeline(CancellationToken cancellationToken)
    {
        await using var host = new UnitTestHost();

        host.Services.AddLogging(builder => builder.AddSerilog(dispose: false));

        await host.InitializeAsync();

        ILogger<UnitTestHostTests> logger = host.ServicesProvider.GetRequiredService<ILogger<UnitTestHostTests>>();

        logger.LogInformation("Host logging is configured");

        await Assert.That(logger).IsNotNull();
    }

    [Test]
    public async ValueTask Initialize_is_safe_to_call_multiple_times(CancellationToken cancellationToken)
    {
        await using var host = new UnitTestHost();

        await host.InitializeAsync();

        await host.InitializeAsync();

        ILogger<UnitTestHostTests> logger = host.ServicesProvider.GetRequiredService<ILogger<UnitTestHostTests>>();

        await Assert.That(logger).IsNotNull();
    }
}