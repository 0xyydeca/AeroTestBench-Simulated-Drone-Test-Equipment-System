using AeroTestBench.Api.Endpoints;
using AeroTestBench.Api.Options;
using AeroTestBench.Api.Services;
using AeroTestBench.Logging;
using System.Text.Json.Serialization;

BenchLogging.ConfigureGlobalLogger("AeroTestBench.Api");

var builder = WebApplication.CreateBuilder(args);

builder.Logging.ClearProviders();
builder.Logging.AddBenchSerilog();

builder.Services.ConfigureHttpJsonOptions(o =>
{
    o.SerializerOptions.Converters.Add(new JsonStringEnumConverter());
});

builder.Services.Configure<BenchOptions>(builder.Configuration.GetSection(BenchOptions.SectionName));
builder.Services.Configure<DeviceSimulatorOptions>(builder.Configuration.GetSection(DeviceSimulatorOptions.SectionName));

builder.Services.AddSingleton<IBenchStateService, BenchStateService>();
builder.Services.AddSingleton<IDeviceTcpCommandService, DeviceTcpCommandService>();
builder.Services.AddSingleton<RealDroneApiStore>();

var app = builder.Build();

app.MapGet("/health", () => Results.Ok(new { status = "healthy", service = "AeroTestBench.Api" }));
app.MapBenchEndpoints();
app.MapRealDroneEndpoints();

try
{
    app.Run();
}
finally
{
    BenchLogging.CloseAndFlush();
}
