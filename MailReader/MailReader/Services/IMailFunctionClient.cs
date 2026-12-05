namespace MailReader.Services;

/// <summary>
/// Calls the HTTP endpoints exposed by the GraphFunctions app.
/// </summary>
public interface IMailFunctionClient
{
    /// <summary>The SignalR hub URL (the function app's base URL; the client appends <c>/negotiate</c>).</summary>
    Uri HubUrl { get; }

    /// <summary>Asks the backend to reply to the given message thread.</summary>
    Task SendReplyAsync(string messageId, CancellationToken cancellationToken = default);
}
