using System.Net.Http;
using System.Net.Http.Json;
using MailReader.Configuration;

namespace MailReader.Services;

/// <inheritdoc cref="IMailFunctionClient" />
public sealed class MailFunctionClient : IMailFunctionClient, IDisposable
{
    private readonly HttpClient _httpClient;

    public MailFunctionClient(AppSettings settings)
    {
        _httpClient = new HttpClient
        {
            BaseAddress = settings.FunctionBaseUrl,
            Timeout = TimeSpan.FromSeconds(30),
        };
    }

    public Uri HubUrl => _httpClient.BaseAddress!;

    public async Task SendReplyAsync(string messageId, CancellationToken cancellationToken = default)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(messageId);

        using var response = await _httpClient
            .PostAsJsonAsync("SendReply", new { messageId }, cancellationToken)
            .ConfigureAwait(false);

        response.EnsureSuccessStatusCode();
    }

    public void Dispose() => _httpClient.Dispose();
}
