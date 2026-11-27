using AVE.ElectricityBot.Services.Dashboard;
using Microsoft.AspNetCore.Cors;
using Microsoft.AspNetCore.Mvc;

namespace AVE.ElectricityBot.Controllers;

/// <summary>
/// Read-only API для сайту-дашборда «план проти факту». Без авторизації: дані публічні.
/// </summary>
[ApiController]
[Route("api/dashboard")]
[EnableCors(DashboardCors.PolicyName)]
public class DashboardController : ControllerBase
{
    private readonly DashboardQueryService _queries;
    private readonly TimeProvider _time;

    public DashboardController(DashboardQueryService queries, TimeProvider time)
    {
        _queries = queries;
        _time = time;
    }

    /// <summary>
    /// Довідник груп (id = dso_id*100 + група*10 + підгрупа)
    /// </summary>
    [HttpGet("groups")]
    public async Task<IActionResult> GetGroups(CancellationToken ct) =>
        Ok((await _queries.GetGroupsAsync(ct)).Select(g => new { g.Id, g.DsoId, g.Name }));

    /// <summary>
    /// Поточний стан: картки груп, ключові цифри, активні екстрені відключення
    /// </summary>
    [HttpGet("now")]
    public async Task<ActionResult<NowResponse>> GetNow([FromQuery] int dsoId = 301, CancellationToken ct = default)
    {
        if (!Data.Entities.OutageGroup.DsoIds.Contains(dsoId))
            return BadRequest("dsoId має бути 301 (ДТЕК) або 303 (ЦЕК)");

        return Ok(await _queries.GetNowAsync(dsoId, ct));
    }

    /// <summary>
    /// Таймлапс групи за добу: план по слотах, інтервали стану кожної точки, зміни графіка, екстрені події
    /// </summary>
    [HttpGet("groups/{groupId}/days/{date}")]
    public async Task<ActionResult<DayResponse>> GetDay(short groupId, DateOnly date, CancellationToken ct)
    {
        var group = (await _queries.GetGroupsAsync(ct)).FirstOrDefault(g => g.Id == groupId);
        if (group is null)
            return NotFound($"Групи {groupId} немає в довіднику");

        var today = KyivTime.DateOf(_time.GetUtcNow().UtcDateTime);
        if (date > today.AddDays(1))
            return BadRequest("Дата не може бути пізніше за завтра");

        return Ok(await _queries.GetDayAsync(group, date, ct));
    }

    /// <summary>
    /// Порівняння груп (будь-яка кількість із довідника) за період (до 92 днів): план і факт по 6-годинних інтервалах, зміни графіка, підсумки
    /// </summary>
    [HttpGet("compare")]
    public async Task<ActionResult<CompareResponse>> Compare(
        [FromQuery] string groupIds, [FromQuery] DateOnly from, [FromQuery] DateOnly to, CancellationToken ct)
    {
        var ids = (groupIds ?? string.Empty).Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries)
            .Select(s => short.TryParse(s, out var id) ? id : (short)0).Distinct().ToList();
        if (ids.Count is 0 or > DashboardQueryService.MaxCompareGroups || ids.Contains(0))
            return BadRequest($"groupIds: від 1 до {DashboardQueryService.MaxCompareGroups} id груп через кому");

        if (from > to)
            return BadRequest("from має бути не пізніше to");
        if (to.DayNumber - from.DayNumber + 1 > DashboardQueryService.MaxCompareDays)
            return BadRequest($"Не більше {DashboardQueryService.MaxCompareDays} днів");

        var all = await _queries.GetGroupsAsync(ct);
        var groups = ids.Select(id => all.FirstOrDefault(g => g.Id == id)).ToList();
        if (groups.Any(g => g is null))
            return NotFound("Деяких груп немає в довіднику");

        return Ok(await _queries.GetCompareAsync(groups!, from, to, ct));
    }
}

/// <summary>
/// CORS для сайту-дашборда: дозволені origin'и з конфігурації Dashboard:AllowedOrigins (порожньо — лише той самий origin)
/// </summary>
public static class DashboardCors
{
    public const string PolicyName = "dashboard";
}
