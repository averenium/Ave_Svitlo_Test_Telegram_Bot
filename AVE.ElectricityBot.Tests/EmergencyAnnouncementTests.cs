using AVE.ElectricityBot.Data.Entities;
using AVE.ElectricityBot.Services.Implementations;
using AVE.ElectricityBot.YasnoApi.Models;

namespace AVE.ElectricityBot.Tests;

/// <summary>
/// Загальноміські пости про екстрені: початок чи кінець; стан Yasno по групах; ручні правки точок
/// </summary>
public class EmergencyAnnouncementTests
{
    [Theory]
    [InlineData("У м. Дніпро введені екстрені відключення електроенергії. Графіки не діють")]
    [InlineData("Дніпро: діють екстрені відключення електроенергії. Довідка: 0800 300 545")]
    [InlineData("Нагадуємо зараз діють Екстренні відключення електроенергії")]
    [InlineData("‼️Нагадуємо, під час екстрених графіки не діють! В кого є світло, ліфтами не користуємось")]
    [InlineData("Екстрені введені тільки в М.Дніпро\nВ області діють графіки стабілізаційних відключень")]
    [InlineData("Дніпропетровська область екстрені відключення\n\nЧерез ситуацію в енергосистемі за командою Укренерго застосовані екстрені відключення.")]
    [InlineData("Дніпро: екстрені відключення, припинено подачу електроенергії")]
    [InlineData("Графіки скасовано, в Дніпрі введено екстрені відключення")]
    public void StartedPosts(string text)
    {
        Assert.Equal(EmergencyAnnouncement.Started, ChannelMessageClassifier.GetEmergencyAnnouncement(text));
    }

    [Theory]
    [InlineData("Екстрені відключення світла СКАСОВАНО")]
    [InlineData("Екстрені відключення електроенергії на Дніпропетровщині скасовані.")]
    [InlineData("Екстрені відключення в Дніпрі, введені зранку, скасовано")]
    [InlineData("Дніпро: екстрені відключення завершено, повертаємось до графіків")]
    public void EndedPosts(string text)
    {
        Assert.Equal(EmergencyAnnouncement.Ended, ChannelMessageClassifier.GetEmergencyAnnouncement(text));
    }

    [Theory]
    [InlineData("Почалися аварійні відключення: у Коломиї на Франківщині запроваджено екстрені обмеження")]
    [InlineData("Екстрені відключення до 01:00 по групі 1.2 ДТЕК\nвул. Руданського\nвул. Зелінського")]
    [InlineData("❗️На вулиці Старочумацькій сталася ДТП за участю легкового автомобіля та мотоцикла\n\nНа місці аварії працюють екстрені служби")]
    [InlineData("Графік відключень на завтра для групи 5.1 ДТЕК")]
    [InlineData("")]
    public void NotCityEmergencyPosts(string text)
    {
        Assert.Null(ChannelMessageClassifier.GetEmergencyAnnouncement(text));
    }

    [Fact]
    public void CityPostWithoutExplicitProviderAppliesToBothDso()
    {
        var info = ChannelMessageClassifier.Parse("Екстрені відключення світла СКАСОВАНО");

        Assert.Equal([301, 303], ChannelMessageClassifier.GetEmergencyDsoIds(info).OrderBy(d => d));
    }

    [Fact]
    public void ExcerptIsFirstNonEmptyLine()
    {
        Assert.Equal("Екстрені скасовано", OutageEventService.Excerpt("\n  Екстрені скасовано \nдеталі"));
    }

    [Fact]
    public void YasnoEmergencyMapsGroupsToIds()
    {
        var response = new PlannedOutagesResponse();
        response.Groups["5.1"] = new GroupOutageSchedule { Today = new DailyOutageSchedule { Status = OutageScheduleStatus.EmergencyShutdowns } };
        response.Groups["5.2"] = new GroupOutageSchedule { Today = new DailyOutageSchedule { Status = OutageScheduleStatus.ScheduleApplies } };
        response.Groups["9.9"] = new GroupOutageSchedule();

        var result = NotificationService.GetEmergencyByGroup(response, 301);

        Assert.Equal(2, result.Count);
        Assert.True(result[30151]);
        Assert.False(result[30152]);
    }

    private static SvitlobotPoint Point(string channel, string? group = null, int? dso = null) =>
        new(channel, LightStatus.On, null, "Дніпро -> X", "Дніпро", "X", 48.4, 35.0, 1, group, dso, null);

    [Fact]
    public void OverridesHideAndRegroupPoints()
    {
        var overrides = new Dictionary<string, LightPointOverride>(StringComparer.OrdinalIgnoreCase)
        {
            ["svitlobot_hidden"] = new() { ChannelId = "svitlobot_hidden", Hidden = true },
            ["SVITLOBOT_NOGROUP"] = new() { ChannelId = "SVITLOBOT_NOGROUP", GroupId = 30352 },
        };

        var result = LightPointCollectorService.ApplyOverrides(
            [Point("svitlobot_hidden", "5.1", 301), Point("svitlobot_nogroup"), Point("svitlobot_plain", "3.1", 301)], overrides);

        Assert.Equal(["svitlobot_nogroup", "svitlobot_plain"], result.Select(p => p.ChannelId));
        Assert.Equal(("5.2", 303), (result[0].GroupName, result[0].DsoId!.Value));
        Assert.Equal("3.1", result[1].GroupName);
    }
}
