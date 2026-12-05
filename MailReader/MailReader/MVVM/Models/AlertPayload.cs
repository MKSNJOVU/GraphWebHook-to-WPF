using System.Text.Json;

namespace MailReader.MVVM.Models;

/// <summary>
/// Payload broadcast by the GraphWebhook function on the <c>newAlert</c> SignalR channel.
/// </summary>
public sealed record AlertPayload(
    string? MessageId,
    string? ConversationId,
    string? TargetMailbox,
    JsonElement AttachedData);
