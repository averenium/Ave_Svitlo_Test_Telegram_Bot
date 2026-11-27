using System.ComponentModel.DataAnnotations;
using System.Reflection;
using AVE.ElectricityBot.Data.Entities;
using AVE.ElectricityBot.Services.Implementations;

namespace AVE.ElectricityBot.Tests;

/// <summary>
/// ДТЕК з листопада 2026 перейшов з груп 1.1–6.2 на 1.1–18.1 (ЦЕК лишився 1.1–6.2)
/// </summary>
public class DtekEighteenGroupsTests
{
    private static readonly DateTime BeforeCutoff = new(2026, 11, 27, 12, 0, 0, DateTimeKind.Utc);
    private static readonly DateTime AfterCutoff = new(2026, 12, 28, 12, 0, 0, DateTimeKind.Utc);

    private static bool Matches(string text, int userDsoId, string userGroup, DateTime? publishedUtc = null) =>
        ChannelMessageClassifier.MatchesUser(ChannelMessageClassifier.Parse(text, publishedUtc), userDsoId, userGroup);

    /// <summary>«10.1 (ДТЕК)» — 11 символів; колонка була varchar(10) і запис історії падав</summary>
    [Theory]
    [InlineData(10, 1, 301)]
    [InlineData(18, 1, 301)]
    [InlineData(6, 2, 303)]
    public void HistoryGroupNameFitsColumn(int group, int subgroup, int dsoId)
    {
        var maxLength = typeof(ScheduleHistory).GetProperty(nameof(ScheduleHistory.GroupName))!
            .GetCustomAttribute<MaxLengthAttribute>()!.Length;

        Assert.True(NotificationService.HistoryGroupName(group, subgroup, dsoId).Length <= maxLength);
    }

    [Theory]
    [InlineData("ДТЕК група 12.1 відключення до 18:00", 301, "12.1", true)]
    [InlineData("ДТЕК група 12.1 відключення до 18:00", 301, "1.1", false)]
    [InlineData("Групи ДТЕК 10.1, 11.1 та 18.1 — відключення з 14:00 до 18:00", 301, "18.1", true)]
    [InlineData("Групи ДТЕК з 1.1 по 18.1 — відключення з 14:00 до 18:00", 301, "15.1", true)]
    public void GroupsUpTo18AreRecognized(string text, int dso, string group, bool expected) =>
        Assert.Equal(expected, Matches(text, dso, group));

    /// <summary>
    /// Дати, час і числа поза 1–18 — не групи. Такий пост без груп іде як загальне повідомлення ДТЕК,
    /// тому перевіряємо саме розпізнані групи, а не доставку
    /// </summary>
    [Theory]
    [InlineData("ДТЕК: графік на 10.11 оновлено, відключення з 14:00")]
    [InlineData("ДТЕК: графік на 12.12.2026, відключення з 14:00")]
    [InlineData("ДТЕК: світло повернуть о 11.20")]
    [InlineData("ДТЕК група 19.1 відключення до 18:00")]
    [InlineData("ДТЕК група 21.1 відключення до 18:00")]
    public void DatesTimesAndOutOfRangeNumbersAreNotGroups(string text) =>
        Assert.Empty(ChannelMessageClassifier.Parse(text, BeforeCutoff).Groups);

    [Theory]
    [InlineData("ДТЕК 5.1 по старому — відключення до 18:00")]
    [InlineData("ДТЕК 1.2 (по-старому) світло з 14:00")]
    [InlineData("Стара нумерація: група ДТЕК 5.1 відключення до 18:00")]
    [InlineData("ДТЕК 5.1 (стара) — відключення з 14:00 до 18:00")]
    [InlineData("ДТЕК група 5.1 стара — відключення до 18:00")]
    public void OldNotationGroupPostsAreSkippedUntilCutoff(string text)
    {
        Assert.False(Matches(text, 301, "5.1", BeforeCutoff));
        Assert.False(Matches(text, 301, "1.2", BeforeCutoff));
    }

    [Fact]
    public void OldNotationRuleExpiresAfterCutoff() =>
        Assert.True(Matches("ДТЕК 5.1 по старому — відключення до 18:00", 301, "5.1", AfterCutoff));

    [Theory]
    [InlineData("ДТЕК 5.1 відключення до 18:00", 301, "5.1", true)]                          // без позначки — як звичайно
    [InlineData("По старому графіку екстрені відключення скасовано", 301, "5.1", true)]       // без групи — правило не діє
    [InlineData("ДТЕК 5.1 стартує відключення о 14:00", 301, "5.1", true)]                  // «стартує» — не «стара»
    public void PostsWithoutOldNotationMarkerOnGroupAreNotSkipped(string text, int dso, string group, bool expected) =>
        Assert.Equal(expected, Matches(text, dso, group, BeforeCutoff));

    [Fact]
    public void DtekMenuFallsBackTo18GroupsThreePerRow()
    {
        var groups = KeyboardService.GroupsFor(OutageGroup.DtekDsoId, null);

        Assert.Equal(18, groups.Count);
        Assert.All(groups, g => Assert.Equal(1, g.Subgroup));

        var rows = new KeyboardService().GetGroupSelectionMenuForDso(OutageGroup.DtekDsoId).InlineKeyboard.ToList();
        Assert.Equal(7, rows.Count); // 6 рядків по 3 групи + «Змінити провайдера»
        Assert.Equal("setgroup_301_18.1", rows[5].Last().CallbackData);
    }

    [Fact]
    public void CekMenuKeepsSubgroupPairsWithBothButton()
    {
        var rows = new KeyboardService().GetGroupSelectionMenuForOther(OutageGroup.CekDsoId).InlineKeyboard.ToList();

        Assert.Equal(7, rows.Count); // 6 груп + «Змінити провайдера»
        Assert.Equal(
            ["other_303_1_1", "other_303_1_2", "other_303_1_both"],
            rows[0].Select(b => b.CallbackData));
    }

    [Fact]
    public void LiveGroupsAreSortedNumerically()
    {
        var groups = KeyboardService.GroupsFor(OutageGroup.DtekDsoId, ["10.1", "9.1", "1.1", "18.1", "2.1", "bad"]);

        Assert.Equal([(1, 1), (2, 1), (9, 1), (10, 1), (18, 1)], groups);
    }
}
