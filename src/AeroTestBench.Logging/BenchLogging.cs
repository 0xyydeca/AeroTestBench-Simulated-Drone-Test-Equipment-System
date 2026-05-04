using System.IO;
using System.Threading.Tasks;
using Microsoft.Extensions.Logging;
using Serilog;
using Serilog.Events;

namespace AeroTestBench.Logging;

/// <summary>
/// Configures <see cref="Microsoft.Extensions.Logging"/> with Serilog sinks: human-readable console and rolling files under <c>logs/</c>.
/// </summary>
public static class BenchLogging
{
    /// <summary>Default log directory (created on configure). Uses the process current working directory.</summary>
    public static string LogDirectory { get; } = Path.Combine(Directory.GetCurrentDirectory(), "logs");

    /// <summary>
    /// Builds the global <see cref="Serilog.Log.Logger"/> used by <see cref="CreateLoggerFactory"/> and ASP.NET Core <c>AddSerilog</c>.
    /// </summary>
    public static Serilog.ILogger CreateSerilogLogger(string applicationKey)
    {
        Directory.CreateDirectory(LogDirectory);
        var filePath = Path.Combine(LogDirectory, $"{applicationKey}-.log");

        return new LoggerConfiguration()
            .MinimumLevel.Information()
            .MinimumLevel.Override("Microsoft", LogEventLevel.Warning)
            .MinimumLevel.Override("Microsoft.Hosting.Lifetime", LogEventLevel.Information)
            .Enrich.FromLogContext()
            .Enrich.WithProperty("Application", applicationKey)
            .WriteTo.Console(
                outputTemplate: "[{Timestamp:HH:mm:ss} {Level:u3}] [{SourceContext}] {Message:lj}{NewLine}{Exception}")
            .WriteTo.File(
                filePath,
                rollingInterval: RollingInterval.Day,
                retainedFileCountLimit: 14,
                shared: true,
                outputTemplate: "{Timestamp:O} [{Level}] [{SourceContext}] {Message}{NewLine}{Exception}")
            .CreateLogger();
    }

    /// <summary>Assigns <see cref="Log.Logger"/> (call once per process before creating factories).</summary>
    public static void ConfigureGlobalLogger(string applicationKey)
    {
        Log.Logger = CreateSerilogLogger(applicationKey);
    }

    /// <summary>Factory whose providers forward to the current <see cref="Log.Logger"/>.</summary>
    public static ILoggerFactory CreateLoggerFactory(bool disposeSerilogWhenFactoryDisposed = false) =>
        LoggerFactory.Create(builder => builder.AddSerilog(dispose: disposeSerilogWhenFactoryDisposed));

    /// <summary>Flushes async sinks; call on graceful shutdown.</summary>
    public static Task CloseAndFlushAsync() => Log.CloseAndFlushAsync().AsTask();

    /// <summary>Synchronous flush (use when <c>await</c> is not available, for example in some top-level hosts).</summary>
    public static void CloseAndFlush() => Log.CloseAndFlush();
}
