using static WattWatch.Tests.Frames;

namespace WattWatch.Tests;

/// <summary>Odpowiedzi SteelSeries bez wiodącego zera (tak, jak je widzą parsery po HidDevice.Unprefixed).</summary>
public class SteelSeriesTests
{
    // ── Nova 7: B0 <łącze 03> <poziom> <stan: 00 wył., 01/02 ładuje, 03 bateria> ──

    [Fact]
    public void Nova7_OnBattery() =>
        Assert.Equal((85, false, false), SteelSeriesSource.Nova7(Hex("B0 03 55 03")));

    [Theory]
    [InlineData("B0 03 55 01")]
    [InlineData("B0 03 55 02")]
    public void Nova7_Charging(string hex) =>
        Assert.Equal((85, true, false), SteelSeriesSource.Nova7(Hex(hex)));

    [Theory]
    [InlineData("B0 00 55 03")] // łącze nie „połączone” – odbiornik powtarza stary poziom
    [InlineData("B0 03 55 00")] // słuchawki wyłączone
    [InlineData("B0 03 65 03")] // 101 %
    [InlineData("A0 03 55 03")] // obcy nagłówek
    [InlineData("B0 03 55")]    // za krótka
    public void Nova7_Rejects(string hex) => Assert.Null(SteelSeriesSource.Nova7(Hex(hex)));

    [Fact]
    public void Nova7Steps_ScalesTo25PercentSteps() =>
        Assert.Equal((75, false, true), SteelSeriesSource.Nova7Steps(Hex("B0 03 03 03")));

    [Fact]
    public void Nova7Steps_RejectsLevelAbove4() => Assert.Null(SteelSeriesSource.Nova7Steps(Hex("B0 03 05 03")));

    // ── Nova 5 / 3: B0 <stan 02 = wył.> ? <poziom> <01 = ładuje> ──

    [Fact]
    public void Nova5_Charging() => Assert.Equal((64, true, false), SteelSeriesSource.Nova5(Hex("B0 01 00 40 01")));

    [Fact]
    public void Nova5_Off() => Assert.Null(SteelSeriesSource.Nova5(Hex("B0 02 00 40 01")));

    // ── Arctis 7+: B0 <stan 01 = wył.> <poziom 0..4> <01 = ładuje> ──

    [Fact]
    public void Arctis7Plus_Level() => Assert.Equal((50, false, true), SteelSeriesSource.Arctis7Plus(Hex("B0 00 02 00")));

    [Fact]
    public void Arctis7Plus_Off() => Assert.Null(SteelSeriesSource.Arctis7Plus(Hex("B0 01 02 00")));

    // ── GameBuds: B0 ? ? <stan L> <stan P> <% L> <% P>, 03 = poza etui ──

    [Fact]
    public void GameBuds_BothOut_TakesLower() =>
        Assert.Equal((64, false, false), SteelSeriesSource.GameBuds(Hex("B0 00 00 03 03 60 40")));

    [Fact]
    public void GameBuds_OneInCase_IgnoresIt() =>
        Assert.Equal((80, false, false), SteelSeriesSource.GameBuds(Hex("B0 00 00 03 01 50 00")));

    [Fact]
    public void GameBuds_BothInCase_IsNull() => Assert.Null(SteelSeriesSource.GameBuds(Hex("B0 00 00 01 01 00 00")));

    // ── myszy ──

    [Theory]
    [InlineData("AA 50 00 01")] // z echem
    [InlineData("50 00 01")]    // bez echa (rivalcfg)
    public void Rival_BothFormats(string hex) => Assert.Equal((80, true, false), SteelSeriesSource.ParseRival(Hex(hex)));

    [Fact]
    public void Rival_RejectsImplausibleLevel() => Assert.Null(SteelSeriesSource.ParseRival(Hex("AA C8 00 00")));

    [Theory]
    [InlineData("D2 0B", 50, false)]  // 11 → (11-1)·5
    [InlineData("D2 15", 100, false)] // 21 → 100
    [InlineData("D2 C0", 64, true)]   // bit 7 + 64 → procent wprost
    public void Aerox(string hex, int level, bool charging) =>
        Assert.Equal((level, charging, false), SteelSeriesSource.ParseAerox(Hex(hex)));

    [Theory]
    [InlineData("D2 00")] // uśpiona
    [InlineData("AA 0B")] // obcy nagłówek
    public void Aerox_Rejects(string hex) => Assert.Null(SteelSeriesSource.ParseAerox(Hex(hex)));

    // ── starsze Arctis: wymiana żądanie → odpowiedź (odpowiedzi muszą przejść filtr accept) ──

    private static Func<byte[], Func<byte[], bool>, byte[]?> Device(params (string Request, string Reply)[] script)
    {
        var map = script.ToDictionary(s => Convert.ToHexString(Hex(s.Request)), s => Hex(s.Reply));
        return (req, accept) =>
        {
            // żądanie może mieć dopełnienie zerami (Pro Wireless) – kluczem są dwa pierwsze bajty
            string key = Convert.ToHexString(req, 0, 2);
            return map.TryGetValue(key, out var r) && accept(r) ? r : null;
        };
    }

    [Fact]
    public void Arctis1_Level() =>
        Assert.Equal((80, false, false), SteelSeriesSource.Arctis1(Device(("06 12", "06 12 00 50"))));

    [Fact]
    public void Arctis1_Off() => Assert.Null(SteelSeriesSource.Arctis1(Device(("06 12", "06 12 01 50"))));

    [Fact]
    public void Arctis7_2018_NeedsLink()
    {
        Assert.Equal((90, false, false),
            SteelSeriesSource.Arctis7_2018(Device(("06 14", "06 14 03 00"), ("06 18", "06 18 5A 00"))));
        Assert.Null(SteelSeriesSource.Arctis7_2018(Device(("06 14", "06 14 01 00"), ("06 18", "06 18 5A 00"))));
    }

    [Fact]
    public void Arctis7_ZeroMeansNoReading()
    {
        Assert.Equal((50, false, false), SteelSeriesSource.Arctis7(Device(("06 18", "06 18 32 00"))));
        Assert.Null(SteelSeriesSource.Arctis7(Device(("06 18", "06 18 00 00"))));
    }

    [Fact]
    public void Arctis9_RawScale()
    {
        // surowy 0x7F w zakresie 0x64..0x9A → (127-100)·100/54 = 50
        Assert.Equal((50, true, false), SteelSeriesSource.Arctis9(Device(("00 20", "AA 01 00 7F 01"))));
        Assert.Null(SteelSeriesSource.Arctis9(Device(("00 20", "55 01 00 7F 01"))));
    }

    [Fact]
    public void ProWireless_StateThenLevel()
    {
        Assert.Equal((75, false, true), SteelSeriesSource.ProWireless(Device(("41 AA", "04"), ("40 AA", "03"))));
        Assert.Null(SteelSeriesSource.ProWireless(Device(("41 AA", "02"), ("40 AA", "03"))));
    }

    [Fact]
    public void NovaPro_LevelOf8()
    {
        // 06 B0 → [6] poziom 0..8, [15] stan: 01 wył., 02 ładuje, 08 bateria
        var charging = ToHex(Sized(16, (6, 4), (15, 0x02)));
        Assert.Equal((50, true, true), SteelSeriesSource.NovaPro(Device(("06 B0", charging))));
        var off = ToHex(Sized(16, (6, 4), (15, 0x01)));
        Assert.Null(SteelSeriesSource.NovaPro(Device(("06 B0", off))));
    }
}
