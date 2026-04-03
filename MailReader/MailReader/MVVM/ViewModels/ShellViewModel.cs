using Caliburn.Micro;
using DotNetEnv;
using Microsoft.AspNetCore.SignalR.Client;
using System.Net.Http;
using System.Text.Json;
using System.Text.Json.Nodes;
using System.Windows;

namespace MailReader.MVVM.ViewModels
{
    public class ShellViewModel : Screen
    {
        private HubConnection _connection;
        private string _jsonPreviewWindow;
        private Visibility _shrekVisibility = Visibility.Collapsed;
        private Visibility _gandalfVisibility = Visibility.Collapsed;
        private string _conversationId;

        // 1. The IDs
        public string MessageId { get; set; } // Hidden, used only for the Reply backend

        public string ConversationId // Displayed under Shrek!
        {
            get => _conversationId;
            set { _conversationId = value; NotifyOfPropertyChange(() => ConversationId); }
        }

        // 2. The JSON Window
        public string JsonPreviewWindow
        {
            get => _jsonPreviewWindow;
            set { _jsonPreviewWindow = value; NotifyOfPropertyChange(() => JsonPreviewWindow); }
        }

        // 3. Shrek and Gandalf's Visibility
        public Visibility ShrekVisibility
        {
            get => _shrekVisibility;
            set { _shrekVisibility = value; NotifyOfPropertyChange(() => ShrekVisibility); }
        }

        public Visibility GandalfVisibility
        {
            get => _gandalfVisibility;
            set { _gandalfVisibility = value; NotifyOfPropertyChange(() => GandalfVisibility); }

        }

        // 4. The target Mailbox sending the alert
        private string _targetMailboxDisplay;
        public string TargetMailboxDisplay
        {
            get => _targetMailboxDisplay;
            set { _targetMailboxDisplay = value; NotifyOfPropertyChange(() => TargetMailboxDisplay); }
        }
        protected override async Task OnActivateAsync(CancellationToken cancellationToken)
        {
            await SetupSignalRAsync();
            await base.OnActivateAsync(cancellationToken);
        }

        private async Task SetupSignalRAsync()
        {
            Env.Load();
            string FUNCTION_BASE_URL = Environment.GetEnvironmentVariable("FUNCTION_BASE_URL");

            _connection = new HubConnectionBuilder()
                .WithUrl(FUNCTION_BASE_URL)
                .WithAutomaticReconnect()
                .Build();

            // This is the ONE place we handle incoming data!
            _connection.On<string>("newAlert", async (customPayload) =>
            {
                try
                {
                    var data = JsonNode.Parse(customPayload);

                    // 1. Save the Message ID so the Reply button works
                    MessageId = data["MessageId"]?.ToString();

                    // 2. Set the Conversation ID so it appears
                    ConversationId = $"Thread ID: {data["ConversationId"]?.ToString()}";

                    // 3. Set the target mailbox
                    TargetMailboxDisplay = $"🚨 ALERT SOURCE: {data["TargetMailbox"]?.ToString()}";

                    // 4. Extract the attached .json file and format it neatly for the window
                    var attachedData = data["AttachedData"];
                    JsonPreviewWindow = JsonSerializer.Serialize(attachedData, new JsonSerializerOptions
                    {
                        WriteIndented = true
                    });

                    // 5. Trigger the Shrek animation!
                    await TriggerShrekCelebrationAsync();
                }
                catch (Exception ex)
                {
                    JsonPreviewWindow = $"[{DateTime.Now:HH:mm:ss}] Error parsing cloud payload: {ex.Message}";
                    await TriggerGandalfWarningAsync();
                }
            });


            // This handles malicious attacks stopped by the Azure Function!
            _connection.On<string>("securityAlert", async (warningMessage) =>
            {
                // Update the UI textbox with the warning from the cloud
                JsonPreviewWindow = $"[{DateTime.Now:HH:mm:ss}] \nSECURITY INTERCEPT:\n{warningMessage}";

                // Trigger Gandalf!
                await TriggerGandalfWarningAsync();
            });
            try
            {
                await _connection.StartAsync();
                JsonPreviewWindow = "Connected to cloud. Waiting for webhooks...\n";
            }
            catch (Exception ex)
            {
                JsonPreviewWindow = $"Connection failed: {ex.Message}\n";
                await TriggerGandalfWarningAsync();

            }
        }

        private async Task TriggerShrekCelebrationAsync()
        {
            ShrekVisibility = Visibility.Visible;
            await Task.Delay(5000); // Party for 5 seconds
            ShrekVisibility = Visibility.Collapsed;
        }
        private async Task TriggerGandalfWarningAsync()
        {
            GandalfVisibility = Visibility.Visible;
            await Task.Delay(5000); // Party for 5 seconds
            GandalfVisibility = Visibility.Collapsed;
        }

        // This is perfectly tied to your "ReplyToThread" button in XAML!
        public async Task ReplyToThread()
        {
            if (string.IsNullOrEmpty(MessageId))
            {
                MessageBox.Show("No message to reply to yet!");
                return;
            }

            try
            {
                using var client = new HttpClient();
                string functionBaseUrl = Environment.GetEnvironmentVariable("FUNCTION_BASE_URL").TrimEnd('/');
                string replyUrl = $"{functionBaseUrl}/SendReply";

                var content = new StringContent($"{{\"messageId\":\"{MessageId}\"}}", System.Text.Encoding.UTF8, "application/json");

                var response = await client.PostAsync(replyUrl, content);

                if (response.IsSuccessStatusCode)
                {
                    MessageBox.Show("Reply command sent successfully to the cloud!");
                }
                else
                {
                    MessageBox.Show($"Cloud rejected the reply. Status: {response.StatusCode}");
                }
            }
            catch (Exception ex)
            {
                MessageBox.Show($"Failed to reply: {ex.Message}");
            }
        }
    }
}