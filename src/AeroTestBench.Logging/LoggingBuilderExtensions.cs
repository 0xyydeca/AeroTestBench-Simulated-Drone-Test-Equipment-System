using Microsoft.Extensions.Logging;
using Serilog;

namespace AeroTestBench.Logging;

/// <summary>Hooks ASP.NET Core / generic host logging to the shared Serilog pipeline.</summary>
public static class LoggingBuilderExtensions
{
    /// <summary>Forwards Microsoft.Extensions.Logging to the current <see cref="Log.Logger"/>.</summary>
    public static ILoggingBuilder AddBenchSerilog(this ILoggingBuilder builder, bool disposeSerilogWhenFactoryDisposed = false)
    {
        builder.AddSerilog(Log.Logger, dispose: disposeSerilogWhenFactoryDisposed);
        return builder;
    }
}
