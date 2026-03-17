using Microsoft.Azure.Functions.Worker;
using Microsoft.Azure.Functions.Worker.Http;
using Microsoft.Extensions.Logging;
using Microsoft.Graph;
using Microsoft.Graph.Models;
using System.Net;
using System.Text;
using System.Text.Json;
using System.Text.Json.Nodes;

namespace WebhookProject
{
    public class WebhookOutput
    {
        // 1. The response back to Microsoft Graph
        public HttpResponseData HttpResponse { get; set; }

        // 2. The WebSocket broadcast to your WPF app
        [SignalROutput(HubName = "serverless", ConnectionStringSetting = "AzureSignalRConnectionString")]
        public SignalRMessageAction[] SignalRMessages { get; set; }
    }

    public class GraphWebhookAPI
    {
        private readonly ILogger _logger;
        private readonly GraphServiceClient _graphClient;

        // Hardcoded target inbox
        private readonly string MAILBOX = "MatthewSegujja@MySchoolProjectFunctions.onmicrosoft.com";

        // FIX #1: A single constructor handling ALL Dependency Injection!
        public GraphWebhookAPI(GraphServiceClient graphClient, ILoggerFactory loggerFactory)
        {
            _graphClient = graphClient;
            _logger = loggerFactory.CreateLogger<GraphWebhookAPI>();
        }

        // 2. THE NEGOTIATE ENDPOINT (For WPF to connect)
        [Function("negotiate")]
        public async Task<HttpResponseData> Negotiate(
              [HttpTrigger(AuthorizationLevel.Anonymous, "get", "post")] HttpRequestData req,
              // FIX #2: HubName is now "serverless" to match the output binding!
              [SignalRConnectionInfoInput(HubName = "serverless", ConnectionStringSetting = "AzureSignalRConnectionString")] string connectionInfo)
        {
            var response = req.CreateResponse(HttpStatusCode.OK);
            response.Headers.Add("Content-Type", "application/json");

            await response.WriteStringAsync(connectionInfo);

            return response;
        }

        [Function("GraphWebhook")]
        public async Task<WebhookOutput> Run(
          [HttpTrigger(AuthorizationLevel.Anonymous, "post")] HttpRequestData req)
        {
            _logger.LogInformation("Webhook ping received!");
            try
            {
                // --- 1. HANDLE GRAPH VALIDATION (The one-time setup ping) ---
                var validationToken = req.Query["validationToken"];
                if (!string.IsNullOrEmpty(validationToken))
                {
                    var response = req.CreateResponse(System.Net.HttpStatusCode.OK);
                    response.Headers.Add("Content-Type", "text/plain");
                    response.WriteString(validationToken);
                    return new WebhookOutput { HttpResponse = response };
                }

                // --- 2. EXTRACT THE MESSAGE ID FROM THE WEBHOOK ---
                string requestBody = await new StreamReader(req.Body).ReadToEndAsync();
                var webhookData = JsonNode.Parse(requestBody);
                string messageId = webhookData["value"]?[0]?["resourceData"]?["id"]?.ToString();

                if (string.IsNullOrEmpty(messageId))
                {
                    _logger.LogWarning("No Message ID found in webhook payload.");
                    return new WebhookOutput { HttpResponse = req.CreateResponse(System.Net.HttpStatusCode.BadRequest) };
                }

                // --- 3. THE FETCH: GET THE EMAIL & ATTACHMENTS FROM GRAPH ---
                // Fetch the email to get the ConversationId
                var message = await _graphClient.Users[MAILBOX].Messages[messageId].GetAsync();

                // Fetch the attachments
                var attachments = await _graphClient.Users[MAILBOX].Messages[messageId].Attachments.GetAsync();

                // --- 4. FIND AND DECODE THE .JSON ATTACHMENT ---
                string extractedJsonContent = "{}"; // Default empty json

                // Look for the first file attachment that ends in .json
                var jsonAttachment = attachments?.Value?.OfType<FileAttachment>()
                    .FirstOrDefault(a => a.Name.EndsWith(".json", StringComparison.OrdinalIgnoreCase));

                if (jsonAttachment != null && jsonAttachment.ContentBytes != null)
                {
                    // Graph sends files as Base64 encoded bytes. We have to decode it!
                    extractedJsonContent = Encoding.UTF8.GetString(jsonAttachment.ContentBytes);
                }

                // --- 5. BUILD THE MASTER PAYLOAD FOR WPF ---
                var wpfPayload = new
                {
                    MessageId = message.Id,
                    ConversationId = message.ConversationId,
                    Subject = message.Subject,
                    AttachedData = JsonDocument.Parse(extractedJsonContent)
                };

                // --- 6. BROADCAST TO SIGNALR & ACKNOWLEDGE TO GRAPH ---
                var successResponse = req.CreateResponse(System.Net.HttpStatusCode.Accepted);

                return new WebhookOutput
                {
                    HttpResponse = successResponse,
                    SignalRMessages = new[]
                    {
                    new SignalRMessageAction("newAlert") // Changed this to "newAlert" to match your WPF code!
                    {
                        Arguments = new[] { JsonSerializer.Serialize(wpfPayload) }
                    }
                }
                };
            }
            catch (Exception ex)
            {
                // THIS IS THE LIFESAVER! It will print the exact reason it crashed to your Azure Logs.
                _logger.LogError($"CRITICAL CRASH: {ex.Message}");
                _logger.LogError($"STACK TRACE: {ex.StackTrace}");

                return new WebhookOutput { HttpResponse = req.CreateResponse(System.Net.HttpStatusCode.InternalServerError) };
            }
        }
        [Function("SendReply")]
        public async Task<HttpResponseData> SendReply(
    [HttpTrigger(AuthorizationLevel.Anonymous, "post")] HttpRequestData req)
        {
            try
            {
                // 1. Read the Message ID sent by the WPF app
                string requestBody = await new StreamReader(req.Body).ReadToEndAsync();
                var data = JsonSerializer.Deserialize<JsonElement>(requestBody);
                string messageId = data.GetProperty("messageId").GetString();

                // 2. Build the reply
                var requestBodyGraph = new Microsoft.Graph.Users.Item.Messages.Item.Reply.ReplyPostRequestBody
                {
                    Comment = "System Alert: Your payload was processed and Shrek is dancing!"
                };

                // 3. Send the reply using the authenticated _graphClient
                await _graphClient.Users[MAILBOX].Messages[messageId]
                    .Reply
                    .PostAsync(requestBodyGraph);

                return req.CreateResponse(HttpStatusCode.OK);
            }
            catch (Exception ex)
            {
                _logger.LogError($"Reply failed: {ex.Message}");
                return req.CreateResponse(HttpStatusCode.InternalServerError);
            }
        }
    }
}