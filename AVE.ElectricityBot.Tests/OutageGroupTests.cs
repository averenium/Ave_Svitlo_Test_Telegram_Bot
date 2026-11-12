using AVE.ElectricityBot.Data.Entities;

namespace AVE.ElectricityBot.Tests;

/// <summary>
/// Детерміновані id довідника груп: dso_id*100 + група*10 + підгрупа
/// </summary>
public class OutageGroupTests
{
    [Theory]
    [InlineData(301, "5.1", (short)30151)]
    [InlineData(303, "5.2", (short)30352)]
    [InlineData(301, "1.1", (short)30111)]
    [InlineData(303, "6.2", (short)30362)]
    [InlineData(301, "5.1 (ДТЕК)", (short)30151)] // формат schedule_history
    public void ComputesIdFromName(int dsoId, string name, short expected)
    {
        Assert.Equal(expected, OutageGroup.ComputeId(dsoId, name));
    }

    [Theory]
    [InlineData(null, "5.1")]   // невідомий DSO
    [InlineData(301, null)]
    [InlineData(301, "-")]
    [InlineData(301, "7.1")]    // поза довідником — FK не пропустив би запис
    [InlineData(301, "5.3")]
    [InlineData(301, "45.1")]   // київські групи
    [InlineData(999, "5.1")]
    public void ReturnsNullOutsideDictionary(int? dsoId, string? name)
    {
        Assert.Null(OutageGroup.ComputeId(dsoId, name));
    }

    [Fact]
    public void SeedHas24UniqueGroupsMatchingComputedIds()
    {
        var seed = OutageGroup.Seed().ToList();

        Assert.Equal(24, seed.Count);
        Assert.Equal(24, seed.Select(g => g.Id).Distinct().Count());
        Assert.All(seed, g => Assert.Equal(g.Id, OutageGroup.ComputeId(g.DsoId, g.Name)));
    }
}
