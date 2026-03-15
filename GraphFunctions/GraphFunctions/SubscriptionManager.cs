using Azure.Identity;
using Microsoft.Azure.Functions.Worker;
using Microsoft.Azure.Functions.Worker.Http;
using Microsoft.Extensions.Logging;
using Microsoft.Graph;
using Microsoft.Graph.Models;
using System.Net;

namespace WebhookProject
{
    public class SubscriptionManager
    {
        private readonly ILogger _logger;

        // Replace with your App Registration details
        string TENANT_ID = Environment.GetEnvironmentVariable("GraphTenantId");
        string CLIENT_ID = Environment.GetEnvironmentVariable("GraphClientId");
        string CLIENT_SECRET = Environment.GetEnvironmentVariable("GraphClientSecret");
        string MAILBOX = "MatthewSegujja@MySchoolProjectFunctions.onmicrosoft.com";
        string GRAPH_WEBHOOK = Environment.GetEnvironmentVariable("GraphWebHookURL");


        public SubscriptionManager(ILoggerFactory loggerFactory)
        {
            _logger = loggerFactory.CreateLogger<SubscriptionManager>();
        }

        [Function("CreateSubscription")]
        public async Task<HttpResponseData> Create(
            [HttpTrigger(AuthorizationLevel.Anonymous, "get")] HttpRequestData req)
        {
            var credential = new ClientSecretCredential(TENANT_ID, CLIENT_ID, CLIENT_SECRET);
            var graphClient = new GraphServiceClient(credential, new[] { "https://graph.microsoft.com/.default" });

            var subscription = new Subscription
            {
                ChangeType = "created",
                NotificationUrl = GRAPH_WEBHOOK,
                Resource = $"users/{MAILBOX}/mailFolders('Inbox')/messages",
                ExpirationDateTime = DateTimeOffset.UtcNow.AddDays(2),
                ClientState = "SecretValidationState"
            };

            try
            {
                var result = await graphClient.Subscriptions.PostAsync(subscription);

                var response = req.CreateResponse(HttpStatusCode.OK);

                // THE FIX: Use await and WriteStringAsync!
                await response.WriteStringAsync($"Success! Subscription created with ID: {result.Id}");

                return response;
            }
            catch (Exception ex)
            {
                _logger.LogError($"Error creating subscription: {ex.Message}");
                return req.CreateResponse(HttpStatusCode.InternalServerError);
            }
        }

        [Function("RenewGraphSubscriptions")]
        public async Task Renew([TimerTrigger("0 0 * * * *")] TimerInfo timerInfo)
        {
            _logger.LogInformation($"Renewal timer triggered at: {DateTime.Now}");

            var credential = new ClientSecretCredential(TENANT_ID, CLIENT_ID, CLIENT_SECRET);
            var graphClient = new GraphServiceClient(credential, new[] { "https://graph.microsoft.com/.default" });

            try
            {
                var subscriptions = await graphClient.Subscriptions.GetAsync();

                if (subscriptions?.Value != null)
                {
                    foreach (var sub in subscriptions.Value)
                    {
                        if (sub.ExpirationDateTime < DateTimeOffset.UtcNow.AddHours(12))
                        {
                            var update = new Subscription { ExpirationDateTime = DateTimeOffset.UtcNow.AddDays(2) };
                            await graphClient.Subscriptions[sub.Id].PatchAsync(update);
                            _logger.LogInformation($"Successfully renewed subscription {sub.Id}");
                        }
                    }
                }
            }
            catch (Exception ex)
            {
                _logger.LogError($"Error renewing subscriptions: {ex.Message}");
            }
        }
    }
}