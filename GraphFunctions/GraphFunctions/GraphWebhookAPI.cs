using Microsoft.Azure.Functions.Worker;
using Microsoft.Azure.Functions.Worker.Http;
using Microsoft.Extensions.Logging;
using Microsoft.Graph;
using Microsoft.Graph.Models;
using System.ComponentModel.DataAnnotations;
using System.Net;
using System.Text;
using System.Text.Json;
using System.Text.Json.Nodes;
using System.Text.Json.Serialization;

namespace WebhookProject
{
    #region WebhookOutput Class
    public class WebhookOutput
    {
        public HttpResponseData HttpResponse { get; set; }

        [SignalROutput(HubName = "serverless", ConnectionStringSetting = "AzureSignalRConnectionString")]
        public SignalRMessageAction[] SignalRMessages { get; set; }
    }
    #endregion

    #region SecurePayLoad Class
    public class SecureWpfPayload
    {
        [Required]
        [StringLength(20, MinimumLength = 2, ErrorMessage = "Command must be between 2 and 20 characters.")]
        [JsonPropertyName("command")]
        public string Command { get; set; }

        [Required]
        [Range(1, 5, ErrorMessage = "Severity level must be 1 through 5.")]
        [JsonPropertyName("severity")]
        public int Severity { get; set; }

        [StringLength(100, ErrorMessage = "Details field exceeds maximum safe length.")]
        [JsonPropertyName("details")]
        public string Details { get; set; }

        public string TargetMailbox { get; set; }

        public object AttachedData { get; set; }
    }
    #endregion

    #region GraphWebhookAPI Class
    public class GraphWebhookAPI
    {
        private readonly ILogger _logger;
        private readonly GraphServiceClient _graphClient;
        private readonly string MAILBOX = Environment.GetEnvironmentVariable("Mailbox");

        public GraphWebhookAPI(GraphServiceClient graphClient, ILoggerFactory loggerFactory)
        {
            _graphClient = graphClient;
            _logger = loggerFactory.CreateLogger<GraphWebhookAPI>();
        }

        [Function("negotiate")]
        public async Task<HttpResponseData> Negotiate(
              [HttpTrigger(AuthorizationLevel.Anonymous, "post", Route = "negotiate")] HttpRequestData req,
              [SignalRConnectionInfoInput(HubName = "serverless", ConnectionStringSetting = "AzureSignalRConnectionString")] string connectionInfo)
        {
            var response = req.CreateResponse(HttpStatusCode.OK);
            response.Headers.Add("Content-Type", "application/json");
            await response.WriteStringAsync(connectionInfo);
            return response;
        }

        [Function("GraphWebhook")]
        public async Task<WebhookOutput> Run([HttpTrigger(AuthorizationLevel.Anonymous, "post")] HttpRequestData req)
        {
            _logger.LogInformation("Webhook ping received!");

            // OUTER TRY/CATCH: Protects the whole function from crashing
            try
            {
                // --- 1. HANDLE GRAPH VALIDATION PING ---
                var validationToken = req.Query["validationToken"];
                if (!string.IsNullOrEmpty(validationToken))
                {
                    var response = req.CreateResponse(HttpStatusCode.OK);
                    response.Headers.Add("Content-Type", "text/plain");
                    response.WriteString(validationToken);
                    return new WebhookOutput { HttpResponse = response };
                }

                // --- 2. EXTRACT MESSAGE ID ---
                string requestBody = await new StreamReader(req.Body).ReadToEndAsync();
                var graphNotification = JsonDocument.Parse(requestBody);
                var webhookData = JsonNode.Parse(requestBody);
                string messageId = webhookData["value"]?[0]?["resourceData"]?["id"]?.ToString();

                var resourceString = graphNotification.RootElement
                      .GetProperty("value")[0]
                      .GetProperty("resource")
                      .GetString();

                string extractedId = resourceString.Split('/')[1];

                if (string.IsNullOrEmpty(messageId))
                {
                    _logger.LogWarning("No Message ID found.");
                    return new WebhookOutput { HttpResponse = req.CreateResponse(HttpStatusCode.BadRequest) };
                }

                // --- 3. FETCH EMAIL & ATTACHMENTS ---
                var message = await _graphClient.Users[extractedId].Messages[messageId].GetAsync();
                var attachments = await _graphClient.Users[extractedId].Messages[messageId].Attachments.GetAsync();

                // 2. Query Azure Active Directory for the readable email address
                var userProfile = await _graphClient.Users[extractedId].GetAsync();
                string readableEmail = userProfile.Mail ?? userProfile.UserPrincipalName;

                // --- 4. FIND THE JSON ATTACHMENT ---
                var jsonAttachment = attachments?.Value?.OfType<FileAttachment>()
                    .FirstOrDefault(a => a.Name.EndsWith(".json", StringComparison.OrdinalIgnoreCase));

                // THE EARLY EXIT: If there's no JSON, just acknowledge Graph and stop.
                if (jsonAttachment is null || jsonAttachment.ContentBytes is null)
                {
                    _logger.LogInformation("Normal email received. No JSON attachment found.");
                    return new WebhookOutput { HttpResponse = req.CreateResponse(HttpStatusCode.Accepted) };
                }

                // Decode the attachment
                string extractedJsonContent = Encoding.UTF8.GetString(jsonAttachment.ContentBytes);

                // --- 5. THE OWASP SHIELD (Schema Validation) ---
                var strictOptions = new JsonSerializerOptions
                {
                    PropertyNameCaseInsensitive = true,
                    UnmappedMemberHandling = JsonUnmappedMemberHandling.Disallow
                };

                // INNER TRY/CATCH: Only for testing the security of the JSON payload
                try
                {
                    var validatedPayload = JsonSerializer.Deserialize<SecureWpfPayload>(extractedJsonContent, strictOptions);
                    var validationResults = new List<ValidationResult>();
                    bool isValid = Validator.TryValidateObject(validatedPayload, new ValidationContext(validatedPayload), validationResults, true);

                    if (!isValid)
                    {
                        string errors = string.Join(", ", validationResults.Select(v => v.ErrorMessage));
                        _logger.LogWarning($"MALICIOUS PAYLOAD REJECTED: {errors}");

                        // Destroy the attachment!
                        await StripMaliciousAttachmentAsync(messageId, jsonAttachment.Id);

                        // Return Accepted so Graph stops bothering us, but DO NOT send data to WPF.
                        return new WebhookOutput
                        {
                            HttpResponse = req.CreateResponse(HttpStatusCode.Accepted),
                            SignalRMessages = new[]
                            {
                                new SignalRMessageAction("securityAlert")
                                {
                                    Arguments = new [] {$"Attack blocked! Reason: {errors}"}
                                }
                            }
                        };
                    }
                }
                catch (JsonException ex)
                {
                    _logger.LogWarning($"SCHEMA MISMATCH REJECTED (Injection Attempt): {ex.Message}");

                    // Destroy the attachment!
                    await StripMaliciousAttachmentAsync(messageId, jsonAttachment.Id);

                    return new WebhookOutput
                    {
                        HttpResponse = req.CreateResponse(HttpStatusCode.Accepted),
                        SignalRMessages = new[]
                        {
                            new SignalRMessageAction("securityAlert") // Different channel name!
                            {
                                Arguments = new[] { $"Mass Assignment Blocked! Invalid JSON schema." }
                            }
                        }
                    };
                }

                // --- 6. SAFE TO BROADCAST ---
                // If we reach this line, the JSON is 100% safe!
                var wpfPayload = new
                {
                    MessageId = message.Id,
                    ConversationId = message.ConversationId,
                    Subject = message.Subject,
                    TargetMailbox = readableEmail,
                    AttachedData = JsonDocument.Parse(extractedJsonContent)
                };


                return new WebhookOutput
                {
                    HttpResponse = req.CreateResponse(HttpStatusCode.Accepted),
                    SignalRMessages = new[]
                    {
                        new SignalRMessageAction("newAlert")
                        {
                            Arguments = new[] { JsonSerializer.Serialize(wpfPayload) }
                        }
                    }
                };
            }
            catch (Exception ex)
            {
                _logger.LogError($"CRITICAL CRASH: {ex.Message}");
                _logger.LogError($"STACK TRACE: {ex.StackTrace}");
                return new WebhookOutput { HttpResponse = req.CreateResponse(HttpStatusCode.InternalServerError) };
            }
        }

        [Function("SendReply")]
        public async Task<HttpResponseData> SendReply([HttpTrigger(AuthorizationLevel.Anonymous, "post")] HttpRequestData req)
        {
            try
            {
                string requestBody = await new StreamReader(req.Body).ReadToEndAsync();
                var data = JsonSerializer.Deserialize<JsonElement>(requestBody);
                string messageId = data.GetProperty("messageId").GetString();

                var requestBodyGraph = new Microsoft.Graph.Users.Item.Messages.Item.Reply.ReplyPostRequestBody
                {
                    Comment = "System Alert: Your payload was processed securely and Shrek is dancing!"
                };

                await _graphClient.Users[MAILBOX].Messages[messageId].Reply.PostAsync(requestBodyGraph);
                return req.CreateResponse(HttpStatusCode.OK);
            }
            catch (Exception ex)
            {
                _logger.LogError($"Reply failed: {ex.Message}");
                return req.CreateResponse(HttpStatusCode.InternalServerError);
            }
        }

        // --- THE SHREDDER: Helper method to delete bad files ---
        private async Task StripMaliciousAttachmentAsync(string messageId, string attachmentId)
        {
            try
            {
                await _graphClient.Users[MAILBOX]
                    .Messages[messageId]
                    .Attachments[attachmentId]
                    .DeleteAsync();

                _logger.LogInformation($"Successfully stripped malicious attachment {attachmentId} from the server.");
            }
            catch (Exception ex)
            {
                _logger.LogError($"Failed to strip attachment. Manual intervention required: {ex.Message}");
            }
        }
    }
    #endregion
}
