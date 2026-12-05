using Microsoft.Azure.Functions.Worker;
using Microsoft.Azure.Functions.Worker.Http;
using Microsoft.Graph;
using Microsoft.Graph.Users.Item.Messages.Item.Reply;
using System.Text.Json;

public class SendReplyFunction
{
    private readonly GraphServiceClient _graphClient;

    // Inject your authenticated Graph Client
    public SendReplyFunction(GraphServiceClient graphClient)
    {
        _graphClient = graphClient;
    }

    [Function("SendReply")]
    public async Task<HttpResponseData> Run(
        [HttpTrigger(AuthorizationLevel.Anonymous, "post")] HttpRequestData req)
    {
        // 1. Read the Message ID sent by the WPF app
        string requestBody = await new StreamReader(req.Body).ReadToEndAsync();
        var data = JsonSerializer.Deserialize<JsonElement>(requestBody);
        string messageId = data.GetProperty("messageId").GetString();

        // 2. Build the reply payload
        var requestBodyGraph = new ReplyPostRequestBody
        {
            Comment = "System Alert: Your payload was processed by the Azure Function"
        };

        // 3. Send the reply using App-Only permissions!
        // The monitored mailbox comes from the "Mailbox" app setting (local.settings.json / Azure config)
        string userEmail = Environment.GetEnvironmentVariable("Mailbox")
            ?? throw new InvalidOperationException("The 'Mailbox' app setting is not configured.");

        await _graphClient.Users[userEmail].Messages[messageId]
            .Reply
            .PostAsync(requestBodyGraph);

        // 4. Return success to the WPF app
        var response = req.CreateResponse(System.Net.HttpStatusCode.OK);
        return response;
    }
}