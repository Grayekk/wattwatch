using static WattWatch.Tests.Frames;

namespace WattWatch.Tests;

public class CorsairTests
{
    // Void / HS70: 64 00 <poziom | 0x80 mikrofon> B1 <stan>: 0 brak słuchawek, 1/2 bateria, 4/5 ładowanie

    [Theory]
    [InlineData("64 00 50 B1 02", 80, false)]
    [InlineData("64 00 D0 B1 04", 80, true)] // bit 7 = podniesiony mikrofon, nie poziom
    [InlineData("64 00 50 B1 05", 80, true)]
    public void Void(string hex, int level, bool charging) =>
        Assert.Equal((level, charging), CorsairSource.ParseVoid(Hex(hex)));

    [Theory]
    [InlineData("64 00 50 B1 00")] // brak słuchawek
    [InlineData("64 00 65 B1 01")] // 101 %
    [InlineData("65 00 50 B1 01")] // obcy nagłówek
    public void Void_Rejects(string hex) => Assert.Null(CorsairSource.ParseVoid(Hex(hex)));

    // bragi: <trasa-8> 02 00 <wartość LE>, Virtuoso z raportem 01 na początku

    [Fact]
    public void Bragi_DeviceBehindReceiver() =>
        Assert.Equal(1000, CorsairSource.ParseBragi(Hex("01 02 00 E8 03"), child: 1));

    [Fact]
    public void Bragi_Receiver() =>
        Assert.Equal(500, CorsairSource.ParseBragi(Hex("00 02 00 F4 01"), child: 0));

    [Fact]
    public void Bragi_VirtuosoWithReportId() =>
        Assert.Equal(850, CorsairSource.ParseBragi(Hex("01 01 02 00 52 03"), child: 1));

    [Theory]
    [InlineData("00 02 00 E8 03")] // odpowiedź dla innej trasy
    [InlineData("01 02 01 E8 03")] // błąd
    [InlineData("01 03 00 E8 03")] // inna komenda
    public void Bragi_Rejects(string hex) => Assert.Null(CorsairSource.ParseBragi(Hex(hex), child: 1));
}

public class PlayStationTests
{
    [Theory]
    [InlineData(0x00, 5, false)]
    [InlineData(0x05, 55, false)]
    [InlineData(0x0A, 100, false)]
    [InlineData(0x15, 55, true)]  // bit 4 = kabel
    [InlineData(0x1B, 100, true)] // 11 z kablem = naładowany
    public void DualShock4(byte b, int level, bool charging) =>
        Assert.Equal((level, charging), PlayStationSource.ParseDualShock4(b));

    [Theory]
    [InlineData(0x0B)] // 11 bez kabla
    [InlineData(0x0E)]
    public void DualShock4_Errors(byte b) => Assert.Null(PlayStationSource.ParseDualShock4(b));

    [Theory]
    [InlineData(0x05, 55, false)]
    [InlineData(0x0A, 100, false)]
    [InlineData(0x15, 55, true)]
    [InlineData(0x20, 100, true)] // stan 2 = naładowany
    public void DualSense(byte b, int level, bool charging) =>
        Assert.Equal((level, charging), PlayStationSource.ParseDualSense(b));

    [Theory]
    [InlineData(0x0B)]
    [InlineData(0xA0)]
    [InlineData(0xF0)]
    public void DualSense_Errors(byte b) => Assert.Null(PlayStationSource.ParseDualSense(b));
}

public class SwitchTests
{
    // bajt 2 raportu 0x21 / 0x30: starsze 4 bity = poziom 0..8 (co 2) + bit 0 ładowanie

    [Theory]
    [InlineData(0x80, 100, false)]
    [InlineData(0x91, 100, true)]
    [InlineData(0x61, 75, false)] // młodsze bity to stan połączenia, nie bateria
    [InlineData(0x40, 50, false)]
    [InlineData(0x20, 25, false)]
    [InlineData(0x30, 25, true)]
    public void Level(byte b, int level, bool charging)
    {
        var r = SwitchSource.Reading(b, "Pro Controller (Switch)");
        Assert.Equal(level, r.Percent);
        Assert.Equal(charging, r.Charging);
        Assert.True(r.Approximate);
    }
}

public class EightBitDoTests
{
    [Theory]
    [InlineData(0x4B, 75, false)]
    [InlineData(0xCB, 75, true)]
    [InlineData(0x64, 100, false)]
    public void Extended(byte b, int level, bool charging) =>
        Assert.Equal((level, charging), EightBitDoSource.ParseExtended(b));

    [Theory]
    [InlineData(0x00)] // dopełnienie zwykłego raportu, nie 0 %
    [InlineData(0x80)]
    [InlineData(0x65)]
    public void Extended_Rejects(byte b) => Assert.Null(EightBitDoSource.ParseExtended(b));

    private static byte[] Dongle(byte level) =>
        Sized(32, (0, 0x02), (1, 0x04), (2, 0x04), (3, 0x00), (4, 0x21), (5, 0x01), (18, level));

    [Fact]
    public void Dongle_Level() => Assert.Equal(64, EightBitDoSource.ParseDongle(Dongle(0x40)));

    [Fact]
    public void Dongle_ImplausibleLevel() => Assert.Null(EightBitDoSource.ParseDongle(Dongle(0xFF)));

    [Fact]
    public void Dongle_OtherReport()
    {
        var r = Dongle(0x40);
        r[4] = 0x22;
        Assert.False(EightBitDoSource.IsDongleReply(r));
        Assert.Null(EightBitDoSource.ParseDongle(r));
    }
}

public class MchoseTests
{
    /// <summary>Raport 0x11 komendy 0x06: każdy bajt danych odwrócony (^0xFF).</summary>
    private static byte[] Status(ushort vid, ushort model, byte level, byte charging)
    {
        byte[] plain = new byte[11];
        plain[0] = (byte)vid; plain[1] = (byte)(vid >> 8);
        plain[2] = (byte)model; plain[3] = (byte)(model >> 8);
        plain[9] = level; plain[10] = charging;
        return [0x11, 0x06 ^ 0xFF, .. plain.Select(b => (byte)(b ^ 0xFF))];
    }

    [Fact]
    public void Status_Realtek() =>
        Assert.Equal((77, true, (ushort)0x0031), MchoseSource.ParseStatus(Status(0x5253, 0x0031, 77, 1)));

    [Fact]
    public void Status_NewVid() =>
        Assert.Equal((40, false, (ushort)0x4018), MchoseSource.ParseStatus(Status(0x3837, 0x4018, 40, 0)));

    [Fact]
    public void Status_SleepingMouseAnswersZeros()
    {
        byte[] zeros = [0x11, 0x06 ^ 0xFF, .. new byte[11]];
        Assert.Null(MchoseSource.ParseStatus(zeros));
    }

    [Fact]
    public void Status_EchoOfRequest()
    {
        byte[] echo = [0x11, 0x06 ^ 0xFF, .. Enumerable.Repeat((byte)0xFF, 11)];
        Assert.Null(MchoseSource.ParseStatus(echo));
    }

    [Fact]
    public void Status_ImplausibleLevel() => Assert.Null(MchoseSource.ParseStatus(Status(0x5253, 0x0031, 200, 0)));

    [Theory]
    [InlineData("A1 00 00 00 00 83 01 4B")]    // bez numeru raportu
    [InlineData("00 A1 00 00 00 00 83 01 4B")] // z numerem raportu 0
    public void A5(string hex) => Assert.Equal((75, true), MchoseSource.ParseA5(Hex(hex)));

    [Theory]
    [InlineData("A1 00 00 00 00 84 01 4B")] // inna komenda
    [InlineData("A1 00 00 00 00 83 01 C8")] // 200 %
    public void A5_Rejects(string hex) => Assert.Null(MchoseSource.ParseA5(Hex(hex)));

    [Theory]
    [InlineData("AA 30 00 00 00 00 00 00 5A 00")]
    [InlineData("00 AA 30 00 00 00 00 00 00 5A 00")]
    public void G7(string hex) => Assert.Equal((90, false), MchoseSource.ParseG7(Hex(hex)));

    [Theory]
    [InlineData("AA 30 00 00 00 00 00 00 C8 00")]
    [InlineData("AA 31 00 00 00 00 00 00 5A 00")]
    public void G7_Rejects(string hex) => Assert.Null(MchoseSource.ParseG7(Hex(hex)));
}

public class HyperXTests
{
    [Fact]
    public void Reply_Battery() =>
        Assert.Equal((true, 75), HyperXSource.ParseReply(Hex("0C 02 03 01 00 06 4B"), HyperXSource.CmdBattery));

    [Fact]
    public void Reply_NoValue() =>
        Assert.Equal((true, (int?)null), HyperXSource.ParseReply(Hex("0C 02 03 01 00 06 FF"), HyperXSource.CmdBattery));

    [Fact]
    public void Notification_Battery() =>
        Assert.Equal((true, 60), HyperXSource.ParseReply(Hex("0D 00 00 00 01 3C 00"), HyperXSource.CmdBattery));

    [Fact]
    public void Notification_Charging() =>
        Assert.Equal((true, 1), HyperXSource.ParseReply(Hex("0D 00 00 00 0A 01 00"), HyperXSource.CmdCharging));

    [Theory]
    [InlineData("0C 02 03 01 00 48 01")] // odpowiedź na inną komendę
    [InlineData("0D 00 00 00 0A 01 00")] // powiadomienie o ładowaniu, gdy pytamy o baterię
    [InlineData("0C 02 03")]             // za krótka
    public void Reply_NotOurs(string hex) =>
        Assert.False(HyperXSource.ParseReply(Hex(hex), HyperXSource.CmdBattery).Matched);
}

public class RazerTests
{
    [Fact]
    public void Request_LayoutAndCrc()
    {
        var r = RazerSource.BuildRequest(0x1F, 0x07, 0x80);
        Assert.Equal(91, r.Length);
        Assert.Equal(0x00, r[0]); // Report ID
        Assert.Equal(0x1F, r[2]); // transaction id
        Assert.Equal(0x02, r[6]); // rozmiar danych
        Assert.Equal(0x07, r[7]); // klasa
        Assert.Equal(0x80, r[8]); // komenda
        Assert.Equal(0x02 ^ 0x07 ^ 0x80, r[89]); // CRC = XOR bajtów 2..87 raportu
    }

    [Theory]
    [InlineData(255, 100)]
    [InlineData(128, 50)]
    [InlineData(0, 0)]
    public void Percent(int raw, int expected) => Assert.Equal(expected, RazerSource.ToPercent(raw));

    [Fact]
    public void Headset_Reply()
    {
        var r = Sized(64, (0, 0x02), (12, RazerHeadsetSource.CmdBattery), (13, 0x01), (14, 0x01), (15, 0x55));
        Assert.Equal(85, RazerHeadsetSource.ParseReply(r, RazerHeadsetSource.CmdBattery));
    }

    [Fact]
    public void Headset_NoAck()
    {
        var r = Sized(64, (0, 0x02), (12, RazerHeadsetSource.CmdBattery), (13, 0x00), (15, 0x55));
        Assert.Null(RazerHeadsetSource.ParseReply(r, RazerHeadsetSource.CmdBattery));
    }
}
