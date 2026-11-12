using AVE.ElectricityBot.Data.Entities;
using AVE.ElectricityBot.Services.Implementations;

namespace AVE.ElectricityBot.Tests;

/// <summary>
/// Оновлення поточного стану точок і запис історії змін
/// </summary>
public class LightPointMergeTests
{
    private static readonly DateTime Observed = new(2026, 11, 12, 17, 0, 0, DateTimeKind.Utc);
    private static readonly DateTime Now = Observed.AddSeconds(20);
    private static readonly DateTime Since = new(2026, 11, 12, 16, 39, 34, DateTimeKind.Utc);

    private static SvitlobotPoint Src(LightStatus status, DateTime? since, string? group = "5.1", string channel = "svitlobot_nauky24") =>
        new(channel, status, since, "Дніпро -> Науки 24", "Дніпро", "Науки 24", 48.447904, 35.056838, 57,
            group, group is null ? null : 301, group is null ? null : $"Дніпро (ДТЕК) — група {group}");

    private static LightPoint Existing(LightStatus status, DateTime since) => new()
    {
        ChannelId = "svitlobot_nauky24",
        Address = "old",
        Status = status,
        StatusSince = since,
        FirstSeenAt = Since.AddDays(-1),
        LastSeenAt = Since.AddDays(-1),
    };

    [Fact]
    public void NewPointIsAddedWithInitialHistoryRecord()
    {
        var result = LightPointCollectorService.Merge([], [Src(LightStatus.On, Since)], Observed, Now);

        var point = Assert.Single(result.NewPoints);
        Assert.Equal(LightStatus.On, point.Status);
        Assert.Equal(Since, point.StatusSince);
        Assert.Equal(Observed, point.ObservedAt);
        Assert.Equal(Now, point.FirstSeenAt);
        Assert.Equal((short)30151, point.GroupId);
        Assert.Equal(301, point.DsoId);

        var change = Assert.Single(result.Changes);
        Assert.Equal(LightStatus.On, change.Status);
        Assert.Equal(Since, change.StatusSince);
        Assert.Equal((short)30151, change.GroupId);
    }

    [Fact]
    public void UnchangedStatusUpdatesPointWithoutHistory()
    {
        var existing = Existing(LightStatus.On, Since);

        var result = LightPointCollectorService.Merge([existing], [Src(LightStatus.On, Since)], Observed, Now);

        Assert.Empty(result.NewPoints);
        Assert.Empty(result.Changes);
        Assert.Equal("Дніпро -> Науки 24", existing.Address);
        Assert.Equal(Observed, existing.ObservedAt);
        Assert.Equal(Now, existing.LastSeenAt);
        Assert.Equal(Since.AddDays(-1), existing.FirstSeenAt);
    }

    [Fact]
    public void StatusChangeIsRecorded()
    {
        var existing = Existing(LightStatus.Off, Since.AddHours(-4));

        var result = LightPointCollectorService.Merge([existing], [Src(LightStatus.On, Since)], Observed, Now);

        var change = Assert.Single(result.Changes);
        Assert.Equal(LightStatus.On, change.Status);
        Assert.Equal(Since, change.StatusSince);
        Assert.Equal(LightStatus.On, existing.Status);
        Assert.Equal(Since, existing.StatusSince);
    }

    [Fact]
    public void FlickerBetweenCollectionsIsRecordedAsNewSince()
    {
        // Світло зникло й повернулося між двома зборами: статус той самий, але інший «з якого часу»
        var existing = Existing(LightStatus.On, Since.AddHours(-4));

        var result = LightPointCollectorService.Merge([existing], [Src(LightStatus.On, Since)], Observed, Now);

        Assert.Single(result.Changes);
    }

    [Fact]
    public void MissingSinceKeepsPreviousTimeWhenStatusSame()
    {
        var existing = Existing(LightStatus.On, Since);

        var result = LightPointCollectorService.Merge([existing], [Src(LightStatus.On, null)], Observed, Now);

        Assert.Empty(result.Changes);
        Assert.Equal(Since, existing.StatusSince);
    }

    [Fact]
    public void MissingSinceUsesObservedTimeWhenStatusChanged()
    {
        var existing = Existing(LightStatus.On, Since);

        var result = LightPointCollectorService.Merge([existing], [Src(LightStatus.Off, null)], Observed, Now);

        Assert.Single(result.Changes);
        Assert.Equal(Observed, existing.StatusSince);
    }

    [Fact]
    public void StaleSnapshotDoesNotRollBackState()
    {
        // CDN віддав старішу копію фіду: стан не відкочується, історія не пишеться
        var existing = Existing(LightStatus.On, Since);

        var result = LightPointCollectorService.Merge([existing], [Src(LightStatus.Off, Since.AddHours(-3))], Observed, Now);

        Assert.Empty(result.Changes);
        Assert.Equal(LightStatus.On, existing.Status);
        Assert.Equal(Since, existing.StatusSince);
        Assert.Equal(Now, existing.LastSeenAt);
    }

    [Fact]
    public void DuplicateChannelsInFeedAreIgnored()
    {
        var result = LightPointCollectorService.Merge(
            [],
            [Src(LightStatus.On, Since), Src(LightStatus.Off, Since, channel: "SVITLOBOT_NAUKY24")],
            Observed, Now);

        Assert.Single(result.NewPoints);
        Assert.Single(result.Changes);
    }
}
