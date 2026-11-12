using AVE.ElectricityBot.Data.Entities;
using AVE.ElectricityBot.Services.Implementations;

namespace AVE.ElectricityBot.Tests;

/// <summary>
/// Розбір фіду svitlobot getChannelsForMap (джерело карти ggswatch) і відбір точок Дніпра
/// </summary>
public class SvitlobotMapParserTests
{
    // Реальний фрагмент фіду від 12.11.2026 (публічні адреси й канали з карти svitlobot)
    private const string Feed =
        "-1;&&&;1;&&&;2026-11-12T16:39:34+00:00;&&&;Дніпро -> Науки 24;&&&;svitlobot_nauky24;&&&;57;&&&;48.447904;&&&;35.056838;&&&;1;&&&;Дніпро (ДТЕК) — група 5.1;&&&;1;&&&;\n" +
        "-1;&&&;2;&&&;2026-11-12T10:36:11+00:00;&&&;Дніпро -> Надії Алексєєнко 100;&&&;svitlobot_alekseenko_100;&&&;258;&&&;48.452293;&&&;35.005419;&&&;0;&&&;Дніпро (ЦЕК) — група 3.2;&&&;1;&&&;\n" +
        "-1;&&&;1;&&&;2026-11-12T14:21:41+00:00;&&&;Дніпро -> вул. Джеймса Мейса 89;&&&;svitlobot_Meysa89;&&&;8;&&&;48.533483;&&&;35.058909;&&&;0;&&&;-;&&&;1;&&&;\n" +
        "-1;&&&;3;&&&;2026-11-09T18:11:12+00:00;&&&;Дніпро -> Панікахи 75;&&&;svitlobot_panikahy75;&&&;8;&&&;48.393757;&&&;35.029801;&&&;0;&&&;Дніпро (ДТЕК) — група 5.1;&&&;1;&&&;\n" +
        "-1;&&&;2;&&&;2026-11-12T10:40:42+00:00;&&&;Днiпро -> Сiчових Стрiльцiв 19;&&&;svitlobot_Sichovih19;&&&;2;&&&;48.458476;&&&;35.044674;&&&;0;&&&;Дніпро (ДТЕК) — група 3.1;&&&;1;&&&;\n" +
        "-1;&&&;1;&&&;2026-11-12T14:36:31+00:00;&&&;Дніпро, жм Покровський, 3п.;&&&;svitlobot_Pokrovskyi3P;&&&;29;&&&;48.482708;&&&;34.915635;&&&;0;&&&;Дніпро (ДТЕК) — група 1.1;&&&;1;&&&;\n" +
        "-1;&&&;2;&&&;2026-11-12T11:03:11+00:00;&&&;Дніпро -> пр Слобожанський 19;&&&;svitlobot_slobozhanskiy19;&&&;106;&&&;48.493778;&&&;35.065355;&&&;0;&&&;Дніпро (ДТЕК) — група 3.2;&&&;1;&&&;└пр. Слобожанський 17;&;48.49305;&;35.065244;&&;\n" +
        "-1;&&&;1;&&&;2026-11-12T14:15:01+00:00;&&&;Кривий Ріг -> Ньютона 34;&&&;svitlobot_karachuny;&&&;4;&&&;47.899144;&&&;33.296747;&&&;0;&&&;Дніпро (ДТЕК) — група 4.2;&&&;1;&&&;\n" +
        "-1;&&&;2;&&&;2026-11-12T16:16:45+00:00;&&&;Київ -> Дніпровська набережна 19Б;&&&;svitlobot_dn19b;&&&;99;&&&;50.407391;&&&;30.612348;&&&;0;&&&;Група 46.1;&&&;1;&&&;\n";

    private static readonly List<SvitlobotPoint> Points = SvitlobotMapParser.Parse(Feed);

    private static SvitlobotPoint Point(string channel) => Points.Single(p => p.ChannelId == channel);

    [Fact]
    public void ParsesAllLines()
    {
        Assert.Equal(9, Points.Count);
    }

    [Fact]
    public void ParsesFullPoint()
    {
        var p = Point("svitlobot_nauky24");

        Assert.Equal(LightStatus.On, p.Status);
        Assert.Equal(new DateTime(2026, 11, 12, 16, 39, 34, DateTimeKind.Utc), p.StatusSince);
        Assert.Equal(DateTimeKind.Utc, p.StatusSince!.Value.Kind);
        Assert.Equal("Дніпро -> Науки 24", p.Address);
        Assert.Equal("Дніпро", p.City);
        Assert.Equal("Науки 24", p.Street);
        Assert.Equal(57, p.Subscribers);
        Assert.Equal(48.447904, p.Latitude);
        Assert.Equal(35.056838, p.Longitude);
        Assert.Equal("5.1", p.GroupName);
        Assert.Equal(SvitlobotMapParser.DtekDsoId, p.DsoId);
    }

    [Fact]
    public void RecognizesCekProviderAndOffStatus()
    {
        var p = Point("svitlobot_alekseenko_100");

        Assert.Equal(LightStatus.Off, p.Status);
        Assert.Equal("3.2", p.GroupName);
        Assert.Equal(SvitlobotMapParser.CekDsoId, p.DsoId);
    }

    [Fact]
    public void PointWithoutGroupHasNullGroupAndProvider()
    {
        var p = Point("svitlobot_Meysa89");

        Assert.Null(p.GroupName);
        Assert.Null(p.DsoId);
        Assert.Null(p.GroupRaw);
    }

    [Fact]
    public void StaleStatusIsUnknown()
    {
        Assert.Equal(LightStatus.Unknown, Point("svitlobot_panikahy75").Status);
    }

    [Fact]
    public void KyivGroupWithoutProviderIsParsed()
    {
        var p = Point("svitlobot_dn19b");

        Assert.Equal("46.1", p.GroupName);
        Assert.Null(p.DsoId);
    }

    [Fact]
    public void SplitsAddressWithoutArrowByComma()
    {
        var p = Point("svitlobot_Pokrovskyi3P");

        Assert.Equal("Дніпро", p.City);
        Assert.Equal("жм Покровський, 3п.", p.Street);
    }

    [Fact]
    public void OnlyDniproCityPointsPassFilter()
    {
        var dnipro = Points.Where(p => SvitlobotMapParser.IsInCity(p, "Дніпро")).Select(p => p.ChannelId).ToList();

        // Латинська "i" у "Днiпро" теж рахується; Кривий Ріг (група «Дніпро (ДТЕК)») і Київ («Дніпровська набережна») — ні
        Assert.Equal(7, dnipro.Count);
        Assert.Contains("svitlobot_Sichovih19", dnipro);
        Assert.DoesNotContain("svitlobot_karachuny", dnipro);
        Assert.DoesNotContain("svitlobot_dn19b", dnipro);
    }

    [Theory]
    [InlineData("")]
    [InlineData("   ")]
    [InlineData("garbage")]
    [InlineData("-1;&&&;1;&&&;2026-11-12T16:39:34+00:00;&&&;Дніпро -> Науки 24;&&&;;&&&;57;&&&;48.4;&&&;35.0")] // без каналу
    [InlineData("-1;&&&;1;&&&;2026-11-12T16:39:34+00:00;&&&;Дніпро -> Науки 24;&&&;svitlobot_x;&&&;57;&&&;0;&&&;0")] // без координат
    public void SkipsInvalidLines(string line)
    {
        Assert.Null(SvitlobotMapParser.ParseLine(line));
    }

    [Fact]
    public void ToleratesMissingOptionalFields()
    {
        // Лише 8 обов'язкових полів: без групи, з порожнім часом і нечисловими підписниками
        var p = SvitlobotMapParser.ParseLine("-1;&&&;2;&&&;;&&&;Дніпро -> Робоча 71;&&&;svitlobot_test;&&&;n/a;&&&;48.44;&&&;35.00");

        Assert.NotNull(p);
        Assert.Equal(LightStatus.Off, p.Status);
        Assert.Null(p.StatusSince);
        Assert.Null(p.Subscribers);
        Assert.Null(p.GroupName);
        Assert.Null(p.DsoId);
    }

    [Fact]
    public void LocalTimestampWithoutOffsetIsKyivTime()
    {
        // 12.11.2026 18:56:16 за Києвом (UTC+2 взимку) = 16:56:16 UTC
        Assert.Equal(
            new DateTime(2026, 11, 12, 16, 56, 16, DateTimeKind.Utc),
            SvitlobotMapParser.ParseTimestamp("12.11.2026 18:56:16"));
    }

    [Fact]
    public void HandlesCrLfLineEndings()
    {
        Assert.Equal(9, SvitlobotMapParser.Parse(Feed.Replace("\n", "\r\n")).Count);
    }
}
