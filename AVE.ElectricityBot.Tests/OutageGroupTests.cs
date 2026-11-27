using AVE.ElectricityBot.Data.Entities;

namespace AVE.ElectricityBot.Tests;

/// <summary>
/// Детерміновані id довідника груп: dso_id*100 + група*10 + підгрупа.
/// ДТЕК з листопада 2026 має 18 груп, ЦЕК — 6 по дві підгрупи
/// </summary>
public class OutageGroupTests
{
    [Theory]
    [InlineData(301, "5.1", (short)30151)]
    [InlineData(303, "5.2", (short)30352)]
    [InlineData(301, "1.1", (short)30111)]
    [InlineData(303, "6.2", (short)30362)]
    [InlineData(301, "5.1 (ДТЕК)", (short)30151)] // формат schedule_history
    [InlineData(301, "7.1", (short)30171)]
    [InlineData(301, "10.1", (short)30201)]
    [InlineData(301, "18.1", (short)30281)]
    [InlineData(301, "10.1 (ДТЕК)", (short)30201)]
    public void ComputesIdFromName(int dsoId, string name, short expected)
    {
        Assert.Equal(expected, OutageGroup.ComputeId(dsoId, name));
    }

    [Theory]
    [InlineData(null, "5.1")]   // невідомий DSO
    [InlineData(301, null)]
    [InlineData(301, "-")]
    [InlineData(301, "19.1")]   // поза довідником ДТЕК — FK не пропустив би запис
    [InlineData(303, "7.1")]    // у ЦЕК лише 6 груп
    [InlineData(301, "5.3")]
    [InlineData(301, "45.1")]   // київські групи
    [InlineData(999, "5.1")]
    public void ReturnsNullOutsideDictionary(int? dsoId, string? name)
    {
        Assert.Null(OutageGroup.ComputeId(dsoId, name));
    }

    /// <summary>
    /// id / 100 давав би «DSO 302» для ДТЕК 10.1 (30201)
    /// </summary>
    [Theory]
    [InlineData((short)30151, 301, "5.1")]
    [InlineData((short)30201, 301, "10.1")]
    [InlineData((short)30281, 301, "18.1")]
    [InlineData((short)30311, 303, "1.1")]
    [InlineData((short)30362, 303, "6.2")]
    public void DecodesIdBackToDsoAndName(short id, int expectedDso, string expectedName)
    {
        Assert.Equal((expectedDso, expectedName), OutageGroup.Decode(id));
    }

    [Fact]
    public void SeedHasDtek36AndCek12UniqueGroupsMatchingComputedIds()
    {
        var seed = OutageGroup.Seed().ToList();

        Assert.Equal(36, seed.Count(g => g.DsoId == OutageGroup.DtekDsoId));
        Assert.Equal(12, seed.Count(g => g.DsoId == OutageGroup.CekDsoId));
        Assert.Equal(seed.Count, seed.Select(g => g.Id).Distinct().Count());
        Assert.All(seed, g => Assert.Equal(g.Id, OutageGroup.ComputeId(g.DsoId, g.Name)));
        Assert.All(seed, g => Assert.Equal((g.DsoId, g.Name), OutageGroup.Decode(g.Id)));
    }
}
