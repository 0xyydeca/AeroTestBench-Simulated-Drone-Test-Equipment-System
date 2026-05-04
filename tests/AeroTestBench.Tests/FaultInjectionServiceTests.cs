using AeroTestBench.Core.Enums;
using AeroTestBench.DeviceSimulator;

namespace AeroTestBench.Tests;

public sealed class FaultInjectionServiceTests
{
    private static (FaultInjector Injector, FaultInjectionService Service) Create()
    {
        var random = new Random(1);
        var injector = new FaultInjector(random, 0);
        var service = new FaultInjectionService(injector, random);
        return (injector, service);
    }

    [Fact]
    public void Injecting_low_battery_changes_device_fault_state()
    {
        var (injector, service) = Create();
        Assert.Equal(FaultType.None, injector.ActiveFault);

        Assert.Equal("OK FAULT_INJECTED", service.ApplyInjectFaultCommand("LOW_BATTERY"));
        Assert.Equal(FaultType.LowBattery, injector.ActiveFault);
    }

    [Fact]
    public void Clearing_faults_resets_fault_state()
    {
        var (injector, service) = Create();
        service.ApplyInjectFaultCommand("LOW_BATTERY");
        Assert.NotEqual(FaultType.None, injector.ActiveFault);

        service.ClearAllFaultsAndSimulations();
        Assert.Equal(FaultType.None, injector.ActiveFault);
    }

    [Fact]
    public void Clear_resets_transport_flags()
    {
        var (_, service) = Create();
        service.ApplyInjectFaultCommand("UDP_LOSS 0.9");
        service.ApplyInjectFaultCommand("TCP_TIMEOUT 5000");
        Assert.Equal(0.9, service.UdpLossProbability);
        Assert.Equal(5000, service.TcpCommandDelayMs);

        service.ClearAllFaultsAndSimulations();
        Assert.Equal(0, service.UdpLossProbability);
        Assert.Equal(0, service.TcpCommandDelayMs);
    }
}
