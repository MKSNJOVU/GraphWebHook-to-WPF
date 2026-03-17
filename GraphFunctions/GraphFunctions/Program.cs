using Azure.Identity;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Graph;

var host = new HostBuilder()
    // This is the magic line! It tells Azure to use the standard Worker pipeline
    .ConfigureFunctionsWorkerDefaults()
    .ConfigureServices(services =>
    {
        string tenantId = Environment.GetEnvironmentVariable("GraphTenantId");
        string clientId = Environment.GetEnvironmentVariable("GraphClientId");
        string clientSecret = Environment.GetEnvironmentVariable("GraphClientSecret");

        if (string.IsNullOrEmpty(tenantId) || string.IsNullOrEmpty(clientId) || string.IsNullOrEmpty(clientSecret))
        {
            throw new InvalidOperationException("Missing Microsoft Graph configuration variables.");
        }

        var clientSecretCredential = new ClientSecretCredential(tenantId, clientId, clientSecret);

        // Inject the Graph client
        services.AddSingleton(new GraphServiceClient(clientSecretCredential, new[] { "https://graph.microsoft.com/.default" }));
    })
    .Build();

host.Run();