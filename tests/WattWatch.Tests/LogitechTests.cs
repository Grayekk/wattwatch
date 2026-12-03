using static WattWatch.Tests.Frames;

namespace WattWatch.Tests;

/// <summary>Parametry odpowiedzi HID++ 2.0 (16 bajtów po nagłówku 11 &lt;slot&gt; &lt;indeks&gt; &lt;fn/sw&gt;).</summary>
public class LogitechTests
{
    private const string Name = "Logitech G Pro X Superlight 2";

    private static byte[] P(string hex)
    {
        var p = new byte[16];
        Hex(hex).CopyTo(p, 0);
        return p;
    }

    // ── 0x1004 Unified Battery: [0] %, [1] poziom (bity), [2] ładowanie ──

    [Fact]
    public void Unified_Percent()
    {
        var r = LogitechSource.Decode(LogitechSource.FUnified, P("55 08 00 00"), Name)!;
        Assert.Equal(DeviceState.Online, r.State);
        Assert.Equal(85, r.Percent);
        Assert.False(r.Charging);
        Assert.False(r.Approximate);
        Assert.Equal(Name, r.Name);
    }

    [Theory]
    [InlineData(1)]
    [InlineData(2)]
    [InlineData(3)]
    [InlineData(4)]
    public void Unified_ChargingStates(byte state) =>
        Assert.True(LogitechSource.Decode(LogitechSource.FUnified, P($"40 04 {state:X2} 01"), Name)!.Charging);

    [Theory]
    [InlineData("00 08", 90)]
    [InlineData("00 04", 50)]
    [InlineData("00 02", 20)]
    [InlineData("00 01", 5)]
    public void Unified_LevelBitsOnly_IsApproximate(string hex, int expected)
    {
        var r = LogitechSource.Decode(LogitechSource.FUnified, P(hex), Name)!;
        Assert.Equal(expected, r.Percent);
        Assert.True(r.Approximate);
    }

    [Fact]
    public void Unified_NoPercentNoLevel_IsNull() =>
        Assert.Null(LogitechSource.Decode(LogitechSource.FUnified, P("00 00 00 00"), Name));

    // ── 0x1000 Battery Status: [0] %, [2] stan ──

    [Fact]
    public void Status_Percent() =>
        Assert.Equal(64, LogitechSource.Decode(LogitechSource.FStatus, P("40 00 00"), Name)!.Percent);

    [Theory]
    [InlineData("00 00 00")]
    [InlineData("65 00 00")] // 101 %
    public void Status_OutOfRange_IsNull(string hex) =>
        Assert.Null(LogitechSource.Decode(LogitechSource.FStatus, P(hex), Name));

    // ── 0x1001 Battery Voltage: [0..1] mV big-endian, [2] bit 7 = ładowanie ──

    [Fact]
    public void Voltage_InterpolatesCurve()
    {
        // 0x0F3C = 3900 mV: między 3859 (60%) a 3922 (70%) → 60 + 10·41/63 = 66
        var r = LogitechSource.Decode(LogitechSource.FVoltage, P("0F 3C 00"), Name)!;
        Assert.Equal(66, r.Percent);
        Assert.False(r.Charging);
    }

    [Fact]
    public void Voltage_ChargingBit() =>
        Assert.True(LogitechSource.Decode(LogitechSource.FVoltage, P("10 68 80"), Name)!.Charging);

    [Theory]
    [InlineData("01 00 00")] // 256 mV
    [InlineData("FF FF 00")] // 65535 mV
    public void Voltage_Implausible_IsNull(string hex) =>
        Assert.Null(LogitechSource.Decode(LogitechSource.FVoltage, P(hex), Name));

    // ── 0x1F20 ADC (słuchawki G): [2] bit 0 = włączone, bit 1 = ładowanie ──

    [Fact]
    public void Adc_HeadsetOff_IsNull() =>
        Assert.Null(LogitechSource.Decode(LogitechSource.FAdc, P("0F 3C 00"), Name));

    [Fact]
    public void Adc_OnAndCharging()
    {
        var r = LogitechSource.Decode(LogitechSource.FAdc, P("0F 3C 03"), Name)!;
        Assert.Equal(66, r.Percent);
        Assert.True(r.Charging);
    }

    [Theory]
    [InlineData(4300, 100)]
    [InlineData(4186, 100)]
    [InlineData(3811, 50)]
    [InlineData(3500, 0)]
    [InlineData(3000, 0)]
    public void VoltageCurve(int mv, int expected) =>
        Assert.Equal(expected, LogitechSource.VoltageToPercent(mv));
}
