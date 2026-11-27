using System.ComponentModel.DataAnnotations;
using Microsoft.EntityFrameworkCore;

namespace AVE.ElectricityBot.Data.Entities;

/// <summary>
/// Історія розкладу відключень (зберігається раз на годину)
/// </summary>
[Index(nameof(RecordedAt), Name = "ix_schedule_history_recorded_at")]
[Index(nameof(ScheduleDate), nameof(GroupName), Name = "ix_schedule_history_date_group")]
[Index(nameof(GroupName), Name = "ix_schedule_history_group_name")]
[Index(nameof(GroupId), nameof(ScheduleDate), nameof(RecordedAt), Name = "ix_schedule_history_group_date_recorded")]
public class ScheduleHistory
{
    /// <summary>
    /// Унікальний ID документа (для Cosmos DB)
    /// </summary>
    [Key]
    public string Id { get; set; } = Guid.NewGuid().ToString();

    /// <summary>
    /// Дата та час запису (округлено до години)
    /// </summary>
    [Required]
    public DateTime RecordedAt { get; set; }

    /// <summary>
    /// Дата, для якої зберігається розклад
    /// </summary>
    [Required]
    public DateTime ScheduleDate { get; set; }

    /// <summary>
    /// Загальна тривалість відключень (в хвилинах)
    /// </summary>
    [Required]
    public int TotalOutageMinutes { get; set; }

    /// <summary>
    /// Кількість періодів відключення
    /// </summary>
    [Required]
    public int OutagePeriods { get; set; }

    /// <summary>
    /// Статус розкладу
    /// </summary>
    [Required]
    [MaxLength(50)]
    public string Status { get; set; } = string.Empty;

    /// <summary>
    /// Деталі слотів відключень (JSON)
    /// Формат: [{"start": 420, "end": 660, "type": "Definite"}, ...]
    /// </summary>
    [MaxLength(2000)]
    public string SlotsJson { get; set; } = string.Empty;

    /// <summary>
    /// Група відключень з DSO у назві (наприклад: "5.1 (ДТЕК)").
    /// 20 символів: з 18 групами ДТЕК «10.1 (ДТЕК)» вже не вміщується в 10
    /// </summary>
    [MaxLength(20)]
    public string GroupName { get; set; } = string.Empty;

    /// <summary>
    /// ID оператора DSO (301 - ДТЕК, 303 - ЦЕК). null для старих записів, які не вдалося розібрати
    /// </summary>
    public int? DsoId { get; set; }

    /// <summary>
    /// Група (<see cref="OutageGroup"/>), для join'ів з фактичними даними
    /// </summary>
    public short? GroupId { get; set; }

    /// <summary>
    /// Partition key для Cosmos DB (за датою для ефективних запитів)
    /// </summary>
    [Required]
    [MaxLength(20)]
    public string PartitionKey { get; set; } = string.Empty;
}
