using Bogus;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using Serilog;
using Serilog.Core;
using Serilog.Extensions.Logging;
using Soenneker.Asyncs.Initializers;
using Soenneker.Atomics.ValueBools;
using Soenneker.Serilog.Sinks.TUnit;
using Soenneker.TestHosts.Unit.Abstract;
using Soenneker.Utils.AutoBogus;
using Soenneker.Utils.AutoBogus.Config;
using System;
using System.Linq;
using System.Collections.Generic;
using System.Threading.Tasks;
using Soenneker.Extensions.ValueTask;

namespace Soenneker.TestHosts.Unit;

/// <inheritdoc cref="IUnitTestHost"/>
public class UnitTestHost : IUnitTestHost
{
    private ServiceProvider? _serviceProvider;
    private ILoggerFactory? _loggerFactory;
    private SerilogLoggerProvider? _serilogProvider;
    private Logger? _serilogLogger;
    private TUnitTestContextSink? _tUnitSink;

    private ValueAtomicBool _disposed;
    private readonly AsyncInitializer _initializer;

    private readonly Lazy<AutoFaker> _autoFaker;
    private readonly Lazy<Faker> _faker;

    /// <summary>
    /// Gets services.
    /// </summary>
    public IServiceCollection Services { get; } = new ServiceCollection();

    /// <summary>
    /// Gets or sets services provider.
    /// </summary>
    public IServiceProvider ServicesProvider =>
        _serviceProvider ?? throw new InvalidOperationException("Host has not been initialized. Call Initialize() first.");

    /// <summary>
    /// Gets or sets faker.
    /// </summary>
    public Faker Faker => _faker.Value;

    /// <summary>
    /// Gets or sets auto faker.
    /// </summary>
    public AutoFaker AutoFaker => _autoFaker.Value;

    [System.Diagnostics.CodeAnalysis.RequiresUnreferencedCode("The test log sink requires runtime type metadata.")]
    public UnitTestHost()
    {
        _faker = new Lazy<Faker>(() => new Faker(), true);
        _autoFaker = new Lazy<AutoFaker>(() =>
        {
            var config = new AutoFakerConfig();
            return new AutoFaker(config);
        }, true);

        _initializer = new AsyncInitializer(BuildServices);
    }

    /// <summary>
    /// Initializes async.
    /// </summary>
    /// <returns>A task that represents the asynchronous operation.</returns>
    public virtual async Task InitializeAsync()
    {
        await _initializer.Init().NoSync();
    }

    [System.Diagnostics.CodeAnalysis.RequiresUnreferencedCode("The test log sink uses runtime type metadata.")]
    private ValueTask BuildServices()
    {
        EnsureLoggingConfigured();
        _serviceProvider = Services.BuildServiceProvider(validateScopes: true);
        return ValueTask.CompletedTask;
    }

    [System.Diagnostics.CodeAnalysis.RequiresUnreferencedCode("The TUnit log sink uses reflection to format structured properties.")]
    private void EnsureLoggingConfigured()
    {
        if (_serilogLogger is null)
        {
            _tUnitSink = new TUnitTestContextSink();

            _serilogLogger = new LoggerConfiguration().MinimumLevel.Verbose().Enrich.FromLogContext().WriteTo.Sink(_tUnitSink).CreateLogger();

            _serilogProvider = new SerilogLoggerProvider(_serilogLogger, dispose: false);
            _loggerFactory = LoggerFactory.Create(builder => builder.AddProvider(_serilogProvider));
        }

        Log.Logger = _serilogLogger;

        if (Services.All(descriptor => descriptor.ServiceType != typeof(ILoggerFactory)))
            Services.AddSingleton(_loggerFactory!);

        if (Services.All(descriptor => descriptor.ServiceType != typeof(ILogger<>)))
            Services.AddSingleton(typeof(ILogger<>), typeof(Logger<>));
    }

    /// <summary>
    /// Asynchronously releases resources used by the current instance.
    /// </summary>
    /// <returns>A task that represents the asynchronous operation.</returns>
    public virtual async ValueTask DisposeAsync()
    {
        if (!_disposed.TrySetTrue())
            return;

        List<Exception>? failures = null;
        await Release(_serviceProvider).NoSync();
        await Release(_serilogProvider).NoSync();
        await Release(_loggerFactory).NoSync();
        await Release(_serilogLogger).NoSync();
        await Release(_tUnitSink).NoSync();
        await Release(_initializer).NoSync();

        if (ReferenceEquals(Log.Logger, _serilogLogger))
            Log.Logger = Logger.None;

        if (failures is not null)
            throw new AggregateException(failures);

        async ValueTask Release(object? resource)
        {
            try
            {
                if (resource is IAsyncDisposable asyncDisposable)
                    await asyncDisposable.DisposeAsync().NoSync();
                else if (resource is IDisposable disposable)
                    disposable.Dispose();
            }
            catch (Exception ex)
            {
                (failures ??= []).Add(ex);
            }
        }
    }
}
