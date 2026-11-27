using AVE.ElectricityBot.Services;
using Telegram.Bot.Exceptions;
using Telegram.Bot.Types;
using Telegram.Bot.Types.Enums;

namespace AVE.ElectricityBot.Tests;

/// <summary>
/// Користувач заблокував чи розблокував бота: за помилкою надсилання і за оновленням my_chat_member
/// </summary>
public class UserBlockStateTests
{
    [Theory]
    [InlineData(403, "Forbidden: bot was blocked by the user", true)]
    [InlineData(403, "Forbidden: user is deactivated", true)]
    [InlineData(403, "Forbidden: bot can't initiate conversation with a user", true)]
    [InlineData(400, "Bad Request: chat not found", true)]
    [InlineData(400, "Bad Request: message is too long", false)]   // помилка в самому повідомленні
    [InlineData(429, "Too Many Requests: retry after 5", false)]    // тимчасово, користувач ні до чого
    [InlineData(500, "Internal Server Error", false)]
    public void UnreachableOnlyForBlockedDeletedOrMissingChat(int errorCode, string message, bool expected) =>
        Assert.Equal(expected, TelegramDeliveryErrors.IsUserUnreachable(new ApiRequestException(message, errorCode)));

    [Fact]
    public void NetworkErrorsAreNotUnreachable() =>
        Assert.False(TelegramDeliveryErrors.IsUserUnreachable(new HttpRequestException("timeout")));

    private static ChatMemberUpdated Update(ChatType chatType, ChatMember newMember) => new()
    {
        Chat = new Chat { Id = 8749897449, Type = chatType },
        From = new User { Id = 8749897449, FirstName = "Test" },
        Date = DateTime.UtcNow,
        OldChatMember = new ChatMemberMember { User = new User { Id = 1, FirstName = "Bot" } },
        NewChatMember = newMember,
    };

    private static readonly User Bot = new() { Id = 1, FirstName = "Bot", IsBot = true };

    [Fact]
    public void BlockingInPrivateChatMarksInactive() =>
        Assert.False(TelegramMessageService.BlockStateFromChatMember(
            Update(ChatType.Private, new ChatMemberBanned { User = Bot })));

    [Fact]
    public void UnblockingInPrivateChatMarksActive() =>
        Assert.True(TelegramMessageService.BlockStateFromChatMember(
            Update(ChatType.Private, new ChatMemberMember { User = Bot })));

    [Fact]
    public void GroupChatsAreIgnored() =>
        Assert.Null(TelegramMessageService.BlockStateFromChatMember(
            Update(ChatType.Supergroup, new ChatMemberBanned { User = Bot })));

    [Fact]
    public void OtherTransitionsAreIgnored() =>
        Assert.Null(TelegramMessageService.BlockStateFromChatMember(
            Update(ChatType.Private, new ChatMemberLeft { User = Bot })));
}
