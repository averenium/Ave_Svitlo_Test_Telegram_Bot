using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;
using Microsoft.EntityFrameworkCore;

namespace AVE.ElectricityBot.Data.Entities;

/// <summary>
/// Довідник груп відключень. Id обчислюється детерміновано: dso_id*100 + група*10 + підгрупа
/// (ДТЕК 5.1 = 30151, ДТЕК 18.1 = 30281, ЦЕК 5.2 = 30352), тож код отримує id без запиту до БД,
/// а FK гарантує, що в даних немає неіснуючих груп.
/// Діапазони провайдерів не перетинаються, поки ДТЕК має до 19 груп (максимум 30292 &lt; 30311).
/// </summary>
[Index(nameof(DsoId), nameof(Name), IsUnique = true, Name = "ix_outage_groups_dso_name")]
public class OutageGroup
{
    public const int DtekDsoId = 301;
    public const int CekDsoId = 303;

    /// <summary>
    /// DSO, для яких ведемо довідник
    /// </summary>
    public static readonly int[] DsoIds = [DtekDsoId, CekDsoId];

    /// <summary>
    /// ДТЕК з листопада 2026 має 18 груп (1.1–18.1); старі 1.2–6.2 лишаються в довіднику для історичних даних
    /// </summary>
    public const int MaxDtekGroup = 18;

    /// <summary>
    /// ЦЕК — 6 груп по дві підгрупи (1.1–6.2)
    /// </summary>
    public const int MaxCekGroup = 6;

    public const int MaxSubgroup = 2;

    public static int MaxGroupFor(int dsoId) => dsoId == DtekDsoId ? MaxDtekGroup : MaxCekGroup;

    [Key]
    [DatabaseGenerated(DatabaseGeneratedOption.None)]
    public short Id { get; set; }

    public int DsoId { get; set; }

    public short GroupNo { get; set; }

    public short Subgroup { get; set; }

    /// <summary>
    /// Назва у форматі "5.1"
    /// </summary>
    [Required]
    [MaxLength(10)]
    public string Name { get; set; } = string.Empty;

    /// <summary>
    /// Обчислити id групи. null — якщо такої групи немає в довіднику (інакше FK не пропустить запис).
    /// </summary>
    public static short? ComputeId(int dsoId, int group, int subgroup)
    {
        if (Array.IndexOf(DsoIds, dsoId) < 0 || group < 1 || group > MaxGroupFor(dsoId) || subgroup is < 1 or > MaxSubgroup)
            return null;
        return (short)(dsoId * 100 + group * 10 + subgroup);
    }

    /// <summary>
    /// Id групи з DSO і назви "5.1" (допускається суфікс на кшталт "5.1 (ДТЕК)")
    /// </summary>
    public static short? ComputeId(int? dsoId, string? name)
    {
        if (dsoId is null || string.IsNullOrWhiteSpace(name))
            return null;

        var core = name.Trim();
        var space = core.IndexOf(' ');
        if (space > 0)
            core = core[..space];

        var parts = core.Split('.');
        if (parts.Length != 2 || !int.TryParse(parts[0], out var group) || !int.TryParse(parts[1], out var subgroup))
            return null;

        return ComputeId(dsoId.Value, group, subgroup);
    }

    /// <summary>
    /// Розібрати id назад на DSO і назву групи ("5.1")
    /// </summary>
    /// <remarks>
    /// Не id / 100: для груп від 10 «група·10» переходить через сотню (ДТЕК 10.1 = 30201, а не DSO 302)
    /// </remarks>
    public static (int DsoId, string Name) Decode(short id)
    {
        var dsoId = id >= CekDsoId * 100 ? CekDsoId : DtekDsoId;
        var rest = id - dsoId * 100;
        return (dsoId, $"{rest / 10}.{rest % 10}");
    }

    /// <summary>
    /// Вміст довідника: ДТЕК 1.1–18.2, ЦЕК 1.1–6.2
    /// </summary>
    public static IEnumerable<OutageGroup> Seed()
    {
        foreach (var dso in DsoIds)
            for (short g = 1; g <= MaxGroupFor(dso); g++)
                for (short s = 1; s <= MaxSubgroup; s++)
                    yield return new OutageGroup
                    {
                        Id = ComputeId(dso, g, s)!.Value,
                        DsoId = dso,
                        GroupNo = g,
                        Subgroup = s,
                        Name = $"{g}.{s}",
                    };
    }
}
