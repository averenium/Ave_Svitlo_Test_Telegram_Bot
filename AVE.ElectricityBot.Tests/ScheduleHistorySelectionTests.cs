using AVE.ElectricityBot.Services.Implementations;
using AVE.ElectricityBot.YasnoApi.Models;

namespace AVE.ElectricityBot.Tests;

/// <summary>
/// Погодинна історія розкладу: зберігаються всі групи DSO, а перевірка «вже збережено» — окремо для кожної групи
/// </summary>
public class ScheduleHistorySelectionTests
{
    private static PlannedOutagesResponse Response(params string[] keys)
    {
        var response = new PlannedOutagesResponse();
        foreach (var key in keys)
            response.Groups[key] = new GroupOutageSchedule();
        return response;
    }

    [Fact]
    public void AllGroupsAreSelectedWhenNothingSavedThisHour()
    {
        var selected = NotificationService.SelectGroupsForHistory(
            Response("1.1", "1.2", "5.1"), 301, new HashSet<string>());

        Assert.Equal(["1.1", "1.2", "5.1"], selected.Select(s => $"{s.Group}.{s.Subgroup}"));
    }

    [Fact]
    public void OneSavedGroupDoesNotBlockOthers()
    {
        // Раніше запис будь-якої групи за годину блокував усі інші
        var selected = NotificationService.SelectGroupsForHistory(
            Response("3.1", "3.2", "5.1"), 301, new HashSet<string> { "3.1 (ДТЕК)" });

        Assert.Equal(["3.2", "5.1"], selected.Select(s => $"{s.Group}.{s.Subgroup}"));
    }

    [Fact]
    public void SavedGroupOfOtherDsoDoesNotBlock()
    {
        var selected = NotificationService.SelectGroupsForHistory(
            Response("5.2"), 303, new HashSet<string> { "5.2 (ДТЕК)" });

        Assert.Single(selected);
    }

    [Fact]
    public void InvalidGroupKeysAreSkipped()
    {
        var selected = NotificationService.SelectGroupsForHistory(
            Response("5.1", "abc", "6"), 301, new HashSet<string>());

        Assert.Equal(["5.1"], selected.Select(s => $"{s.Group}.{s.Subgroup}"));
    }

    [Theory]
    [InlineData(5, 1, 301, "5.1 (ДТЕК)")]
    [InlineData(5, 2, 303, "5.2 (ЦЕК)")]
    public void HistoryGroupNameMatchesStoredFormat(int group, int subgroup, int dsoId, string expected)
    {
        Assert.Equal(expected, NotificationService.HistoryGroupName(group, subgroup, dsoId));
    }
}
