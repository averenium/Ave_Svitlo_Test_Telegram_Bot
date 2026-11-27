using Telegram.Bot.Exceptions;

namespace AVE.ElectricityBot.Services;

/// <summary>
/// Помилки доставки, після яких користувачу немає сенсу надсилати повідомлення далі
/// </summary>
public static class TelegramDeliveryErrors
{
    /// <summary>
    /// Користувач недоступний: 403 (заблокував бота, видалив акаунт, бот не може почати діалог)
    /// або 400 «chat not found». Такого користувача позначаємо неактивним, доки він не розблокує бота
    /// чи не напише йому — про це Telegram повідомить через my_chat_member або новим повідомленням.
    /// </summary>
    public static bool IsUserUnreachable(Exception exception) =>
        exception is ApiRequestException api &&
        (api.ErrorCode == 403 ||
         (api.ErrorCode == 400 && api.Message.Contains("chat not found", StringComparison.OrdinalIgnoreCase)));
}
