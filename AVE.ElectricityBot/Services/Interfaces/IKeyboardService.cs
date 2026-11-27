using Telegram.Bot.Types.ReplyMarkups;

namespace AVE.ElectricityBot.Services.Interfaces;

/// <summary>
/// Сервіс для створення клавіатур Telegram
/// </summary>
public interface IKeyboardService
{
    /// <summary>
    /// Отримати головне меню бота
    /// </summary>
    InlineKeyboardMarkup GetMainMenu();

    /// <summary>
    /// Отримати меню повернення до головного
    /// </summary>
    InlineKeyboardMarkup GetBackToMainMenu();

    /// <summary>
    /// Отримати меню з опціями для розкладу
    /// </summary>
    InlineKeyboardMarkup GetScheduleMenu();
    InlineKeyboardMarkup GetDsoSelectionMenu();
    InlineKeyboardMarkup GetDsoSelectionMenuForOther();

    /// <summary>
    /// Вибір своєї групи. <paramref name="groupKeys"/> — групи з актуального розкладу Yasno («10.1»);
    /// null або порожньо — відома схема провайдера (ДТЕК 1.1–18.1, ЦЕК 1.1–6.2)
    /// </summary>
    InlineKeyboardMarkup GetGroupSelectionMenuForDso(int dsoId, IEnumerable<string>? groupKeys = null);

    /// <summary>
    /// Перегляд іншої групи; групи — як у <see cref="GetGroupSelectionMenuForDso"/>
    /// </summary>
    InlineKeyboardMarkup GetGroupSelectionMenuForOther(int dsoId, IEnumerable<string>? groupKeys = null);
    InlineKeyboardMarkup GetMyGroupMenuWithChange();
    InlineKeyboardMarkup GetSettingsKeyboard(bool channelScrapingEnabled);
}
