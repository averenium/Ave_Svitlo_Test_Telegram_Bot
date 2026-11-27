using AVE.ElectricityBot.Data.Entities;
using AVE.ElectricityBot.Services.Interfaces;
using Telegram.Bot.Types.ReplyMarkups;

namespace AVE.ElectricityBot.Services.Implementations;

/// <summary>
/// Сервіс для створення клавіатур Telegram
/// </summary>
public class KeyboardService : IKeyboardService
{
    public InlineKeyboardMarkup GetMainMenu()
    {
        return new InlineKeyboardMarkup(new[]
        {
            new[]
            {
                InlineKeyboardButton.WithCallbackData("⚡ Поточний стан", "cmd_status"),
                InlineKeyboardButton.WithCallbackData("📋 Розклад", "cmd_schedule")
            },
            new[]
            {
                InlineKeyboardButton.WithCallbackData("📅 Сьогодні", "cmd_today"),
                InlineKeyboardButton.WithCallbackData("📅 Завтра", "cmd_tomorrow")
            },
            new[]
            {
                InlineKeyboardButton.WithCallbackData("📍 Моя група", "mygroup"),
                InlineKeyboardButton.WithCallbackData("🔍 Інша група", "cmd_other")
            },
            new[]
            {
                InlineKeyboardButton.WithCallbackData("⚙️ Налаштування", "cmd_settings"),
                InlineKeyboardButton.WithCallbackData("❓ Допомога", "cmd_help")
            }
        });
    }

    public InlineKeyboardMarkup GetBackToMainMenu()
    {
        return new InlineKeyboardMarkup(new[]
        {
            InlineKeyboardButton.WithCallbackData("◀️ Головне меню", "cmd_main")
        });
    }

    public InlineKeyboardMarkup GetDsoSelectionMenu()
    {
        return new InlineKeyboardMarkup(new[]
        {
            new[]
            {
                InlineKeyboardButton.WithCallbackData("⚡ ДТЕК", "selectdso_301")
            },
            new[]
            {
                InlineKeyboardButton.WithCallbackData("⚡ ЦЕК", "selectdso_303")
            },
            new[]
            {
                InlineKeyboardButton.WithCallbackData("◀️ Головне меню", "cmd_main")
            }
        });
    }

    public InlineKeyboardMarkup GetDsoSelectionMenuForOther()
    {
        return new InlineKeyboardMarkup(new[]
        {
            new[]
            {
                InlineKeyboardButton.WithCallbackData("⚡ ДТЕК", "selectdso_other_301")
            },
            new[]
            {
                InlineKeyboardButton.WithCallbackData("⚡ ЦЕК", "selectdso_other_303")
            },
            new[]
            {
                InlineKeyboardButton.WithCallbackData("◀️ Головне меню", "cmd_main")
            }
        });
    }

    private const int SingleGroupButtonsPerRow = 3;

    /// <summary>
    /// Групи провайдера для меню: з актуального розкладу Yasno, а якщо його немає — за відомою схемою
    /// (ДТЕК з листопада 2026 — 1.1–18.1 без підгруп .2, ЦЕК — 1.1–6.2). Відсортовані за номером групи.
    /// </summary>
    internal static List<(int Group, int Subgroup)> GroupsFor(int dsoId, IEnumerable<string>? groupKeys)
    {
        var live = (groupKeys ?? [])
            .Select(key => key.Split('.'))
            .Where(p => p.Length == 2 && int.TryParse(p[0], out var g) && g > 0 && int.TryParse(p[1], out var s) && s > 0)
            .Select(p => (Group: int.Parse(p[0]), Subgroup: int.Parse(p[1])))
            .Distinct()
            .OrderBy(g => g.Group).ThenBy(g => g.Subgroup)
            .ToList();
        if (live.Count > 0)
            return live;

        return dsoId == OutageGroup.DtekDsoId
            ? Enumerable.Range(1, OutageGroup.MaxDtekGroup).Select(g => (g, 1)).ToList()
            : Enumerable.Range(1, OutageGroup.MaxCekGroup).SelectMany(g => new[] { (g, 1), (g, 2) }).ToList();
    }

    /// <summary>
    /// Рядки кнопок: група з підгрупами — окремим рядком (плюс <paramref name="bothButton"/>, якщо задано),
    /// групи з однією підгрупою — по три в ряд, щоб 18 груп ДТЕК не розтягували меню
    /// </summary>
    private static List<InlineKeyboardButton[]> GroupRows(
        List<(int Group, int Subgroup)> groups,
        Func<int, int, InlineKeyboardButton> button,
        Func<int, InlineKeyboardButton>? bothButton)
    {
        var rows = new List<InlineKeyboardButton[]>();
        var singles = new List<InlineKeyboardButton>();

        void FlushSingles()
        {
            if (singles.Count == 0) return;
            rows.Add(singles.ToArray());
            singles.Clear();
        }

        foreach (var byGroup in groups.GroupBy(g => g.Group))
        {
            var subgroups = byGroup.ToList();
            if (subgroups.Count == 1)
            {
                singles.Add(button(byGroup.Key, subgroups[0].Subgroup));
                if (singles.Count == SingleGroupButtonsPerRow)
                    FlushSingles();
                continue;
            }

            FlushSingles();
            var row = subgroups.Select(s => button(byGroup.Key, s.Subgroup)).ToList();
            if (bothButton != null)
                row.Add(bothButton(byGroup.Key));
            rows.Add(row.ToArray());
        }

        FlushSingles();
        return rows;
    }

    public InlineKeyboardMarkup GetGroupSelectionMenuForDso(int dsoId, IEnumerable<string>? groupKeys = null)
    {
        var buttons = GroupRows(
            GroupsFor(dsoId, groupKeys),
            (g, s) => InlineKeyboardButton.WithCallbackData($"{g}.{s}", $"setgroup_{dsoId}_{g}.{s}"),
            bothButton: null);

        buttons.Add(new[]
        {
            InlineKeyboardButton.WithCallbackData("◀️ Змінити провайдера", "mygroup")
        });

        return new InlineKeyboardMarkup(buttons);
    }

    public InlineKeyboardMarkup GetGroupSelectionMenuForOther(int dsoId, IEnumerable<string>? groupKeys = null)
    {
        var buttons = GroupRows(
            GroupsFor(dsoId, groupKeys),
            (g, s) => InlineKeyboardButton.WithCallbackData($"Група {g}.{s}", $"other_{dsoId}_{g}_{s}"),
            g => InlineKeyboardButton.WithCallbackData($"Обидві {g}", $"other_{dsoId}_{g}_both"));

        buttons.Add(new[]
        {
            InlineKeyboardButton.WithCallbackData("◀️ Змінити провайдера", "cmd_other")
        });

        return new InlineKeyboardMarkup(buttons);
    }

    public InlineKeyboardMarkup GetScheduleMenu()
    {
        return new InlineKeyboardMarkup(new[]
        {
            new[]
            {
                InlineKeyboardButton.WithCallbackData("📅 Сьогодні", "cmd_today"),
                InlineKeyboardButton.WithCallbackData("📅 Завтра", "cmd_tomorrow")
            },
            new[]
            {
                InlineKeyboardButton.WithCallbackData("🔍 Інша група", "cmd_other")
            },
            new[]
            {
                InlineKeyboardButton.WithCallbackData("« Головне меню", "cmd_main")
            }
        });
    }

    public InlineKeyboardMarkup GetMyGroupMenuWithChange()
    {
        return new InlineKeyboardMarkup(new[]
        {
            new[]
            {
                InlineKeyboardButton.WithCallbackData("🔄 Змінити групу", "changegroup")
            },
            new[]
            {
                InlineKeyboardButton.WithCallbackData("◀️ Головне меню", "cmd_main")
            }
        });
    }

    public InlineKeyboardMarkup GetSettingsKeyboard(bool channelScrapingEnabled)
    {
        var toggleText = channelScrapingEnabled ? "❌ Вимкнути сповіщення" : "✅ Увімкнути сповіщення";
        var toggleCallback = channelScrapingEnabled ? "settings_disable_scraping" : "settings_enable_scraping";

        return new InlineKeyboardMarkup(new[]
        {
            new[]
            {
                InlineKeyboardButton.WithCallbackData(toggleText, toggleCallback)
            },
            new[]
            {
                InlineKeyboardButton.WithCallbackData("◀️ Головне меню", "cmd_main")
            }
        });
    }
}
