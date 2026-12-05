using System.Net;
using System.Text.Json;
using Microsoft.Azure.Functions.Worker;
using Microsoft.Azure.Functions.Worker.Http;
using Microsoft.Extensions.Logging;
using Microsoft.Graph;
using Microsoft.Graph.Models.ODataErrors;
using Microsoft.Graph.Users.Item.Messages.Item.Reply;

namespace WebhookProject
{
    /// <summary>
    /// Replies to a message in the monitored mailbox on behalf of the MailReader client.
    /// Expects a JSON body of the form <c>{ "messageId": "..." }</c>.
    /// </summary>
    public class SendReplyFunction
    {
        private const string ReplyComment = "System Alert: Your payload was processed securely and Shrek is dancing!";

        private readonly GraphServiceClient _graphClient;
        private readonly ILogger<SendReplyFunction> _logger;

        public SendReplyFunction(GraphServiceClient graphClient, ILogger<SendReplyFunction> logger)
        {
            _graphClient = graphClient;
            _logger = logger;
        }

        [Function("SendReply")]
        public async Task<HttpResponseData> Run(
            [HttpTrigger(AuthorizationLevel.Anonymous, "post")] HttpRequestData req)
        {
            string? messageId;
            try
            {
                using var body = await JsonDocument.ParseAsync(req.Body);
                messageId = body.RootElement.ValueKind == JsonValueKind.Object
                            && body.RootElement.TryGetProperty("messageId", out var idElement)
                            && idElement.ValueKind == JsonValueKind.String
                    ? idElement.GetString()
                    : null;
            }
            catch (JsonException)
            {
                messageId = null;
            }

            if (string.IsNullOrWhiteSpace(messageId))
            {
                return await CreateErrorAsync(req, HttpStatusCode.BadRequest, "Request body must be JSON with a non-empty 'messageId'.");
            }

            string? mailbox = Environment.GetEnvironmentVariable("Mailbox");
            if (string.IsNullOrWhiteSpace(mailbox))
            {
                _logger.LogError("The 'Mailbox' app setting is not configured.");
                return await CreateErrorAsync(req, HttpStatusCode.InternalServerError, "Server is not configured.");
            }

            try
            {
                await _graphClient.Users[mailbox].Messages[messageId]
                    .Reply
                    .PostAsync(new ReplyPostRequestBody { Comment = ReplyComment });
            }
            catch (ODataError ex) when (ex.ResponseStatusCode == (int)HttpStatusCode.NotFound)
            {
                _logger.LogWarning("Reply requested for unknown message {MessageId}", messageId);
                return await CreateErrorAsync(req, HttpStatusCode.NotFound, "Message not found.");
            }
            catch (ODataError ex)
            {
                _logger.LogError(ex, "Graph rejected the reply to message {MessageId}: {Error}", messageId, ex.Error?.Message);
                return await CreateErrorAsync(req, HttpStatusCode.BadGateway, "Microsoft Graph rejected the reply.");
            }

            _logger.LogInformation("Replied to message {MessageId}", messageId);
            return req.CreateResponse(HttpStatusCode.OK);
        }

        private static async Task<HttpResponseData> CreateErrorAsync(HttpRequestData req, HttpStatusCode status, string message)
        {
            var response = req.CreateResponse(status);
            response.Headers.Add("Content-Type", "application/json; charset=utf-8");
            await response.WriteStringAsync(JsonSerializer.Serialize(new { error = message }));
            return response;
        }
    }
}
