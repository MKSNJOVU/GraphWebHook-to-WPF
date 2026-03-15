using Microsoft.AspNetCore.Http;
using Microsoft.Azure.Functions.Worker;
using Microsoft.Azure.Functions.Worker.Http;
using Microsoft.Extensions.Logging;
using System.Net;
using System.Text.Json;

namespace WebhookProject
{
    public class GraphWebhookAPI
    {
        #region Private Readonly Fields and Strings
        private readonly ILogger _logger;
        private readonly string GraphTenantId;
        private readonly string GraphClientId;
        private readonly string GraphClientSecret;
        #endregion

        #region Environment Variable
        string MAILBOX = "MatthewSegujja@MySchoolProjectFunctions.onmicrosoft.com";
        #endregion

        #region Methods
        public GraphWebhookAPI(ILoggerFactory loggerFactory)
        {
            _logger = loggerFactory.CreateLogger<GraphWebhookAPI>();
        }

        // 2. THE NEGOTIATE ENDPOINT (For WPF to connect)
        [Function("negotiate")]
        public async Task<HttpResponseData> Negotiate(
              [HttpTrigger(AuthorizationLevel.Anonymous, "get", "post")] HttpRequestData req,
              [SignalRConnectionInfoInput(HubName = "notifications", ConnectionStringSetting = "AzureSignalRConnectionString")] string connectionInfo)
        {
            var response = req.CreateResponse(HttpStatusCode.OK);
            response.Headers.Add("Content-Type", "application/json");

            // THE FIX: Use await and WriteStringAsync!
            await response.WriteStringAsync(connectionInfo);

            return response;
        }


        // 1. We put the SignalR attribute directly on the method and return an array!
        [Function("GraphWebhook")]
        [SignalROutput(HubName = "notifications")]
        public async Task<SignalRMessageAction[]> RunWebhook(
            [HttpTrigger(AuthorizationLevel.Anonymous, "post", "get")] HttpRequest req) // <--- Changed to HttpRequest
        {
            // A. Handle Microsoft Graph validation token natively
            if (req.Query.TryGetValue("validationToken", out var validationTokenValues))
            {
                string validationToken = validationTokenValues.ToString();
                _logger.LogInformation($"Validation token received: {validationToken}");

                // Write directly to the live HTTP connection!
                req.HttpContext.Response.StatusCode = 200;
                req.HttpContext.Response.ContentType = "text/plain";
                await req.HttpContext.Response.WriteAsync(validationToken);

                // Return an empty array so SignalR has nothing to do
                return new SignalRMessageAction[0];
            }

            // B. Read the notification payload from Graph
            string body = await new StreamReader(req.Body).ReadToEndAsync();
            _logger.LogInformation($"Received webhook notification.");

            // C. Fetch the actual email and attachments!
            string extractedJsonContent = await FetchEmailAttachmentAsync(body);

            // D. Acknowledge the webhook with a 202 Accepted natively
            req.HttpContext.Response.StatusCode = 202;

            // E. Push the JSON to SignalR directly!
            return new[]
            {
            new SignalRMessageAction("newAlert") { Arguments = new[] { extractedJsonContent } }
        };
        }

        // Helper method for Step 7: Downloading the file via Graph SDK v5
        private async Task<string> FetchEmailAttachmentAsync(string webhookPayload)
        {
            try
            {
                // 1. Extract the Email ID from the webhook payload
                using JsonDocument doc = JsonDocument.Parse(webhookPayload);
                var messageId = doc.RootElement.GetProperty("value")[0].GetProperty("resourceData").GetProperty("id").GetString();

                // 2. FETCH THE SECRETS FROM THE ENVIRONMENT!
                // Note: Make sure the strings in the quotes match EXACTLY what you named them in the Azure Portal App Settings
                string tenantId = Environment.GetEnvironmentVariable(nameof(GraphTenantId));
                string clientId = Environment.GetEnvironmentVariable(nameof(GraphClientId));
                string clientSecret = Environment.GetEnvironmentVariable(nameof(GraphClientSecret));

                // 3. Authenticate to Graph using the fresh variables
                var credential = new Azure.Identity.ClientSecretCredential(tenantId, clientId, clientSecret);
                var graphClient = new Microsoft.Graph.GraphServiceClient(credential, new[] { "https://graph.microsoft.com/.default" });

                // 4. Fetch attachments for this specific email
                var attachments = await graphClient.Users[MAILBOX].Messages[messageId].Attachments.GetAsync();

                if (attachments?.Value is not null)
                {
                    foreach (var attachment in attachments.Value)
                    {
                        // Check if it's a file attachment
                        if (attachment is Microsoft.Graph.Models.FileAttachment fileAttachment && fileAttachment.ContentBytes != null)
                        {
                            // The modern Graph SDK v5 already decoded the Base64 for us!
                            return System.Text.Encoding.UTF8.GetString(fileAttachment.ContentBytes);
                        }
                    }
                }
                return "No JSON attachment found in email.";
            }
            catch (System.Exception ex)
            {
                // If it crashes, send the ACTUAL error message to the WPF app so we can see what broke!
                _logger.LogError($"Failed to fetch attachment: {ex.Message}");
                return $"Error fetching attachment: {ex.Message}";
            }
        }
        #endregion
    }
}