namespace AeroTestBench.Api.Options;

/// <summary>TCP endpoint for sending text commands to the running device simulator process.</summary>
public sealed class DeviceSimulatorOptions
{
    public const string SectionName = "DeviceSimulator";

    public string Host { get; set; } = "127.0.0.1";

    public int TcpPort { get; set; } = 6000;

    /// <summary>When true (default), commands to the device are sent as HMAC-signed JSON lines.</summary>
    public bool UseSecureTcpCommands { get; set; } = true;

    /// <summary>Optional UTF-8 PSK (≥16 bytes). Falls back to <c>AEROTESTBENCH_COMMAND_HMAC_KEY</c>, then telemetry env, then demo key.</summary>
    public string? CommandHmacKey { get; set; }
}
