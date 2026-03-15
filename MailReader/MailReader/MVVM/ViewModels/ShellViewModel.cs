using Caliburn.Micro;
using DotNetEnv;
using Microsoft.AspNetCore.SignalR.Client;
using System.Windows;

namespace MailReader.MVVM.ViewModels
{
    // Inheriting from Screen gives us lifecycle events like OnActivateAsync
    public class ShellViewModel : Screen
    {
        private HubConnection _connection;
        private string _jsonPreview;
        private Visibility _shrekVisibility = Visibility.Collapsed;

        // 1. Caliburn.Micro will automatically bind a TextBox named "JsonPreview" to this property
        public string JsonPreview
        {
            get => _jsonPreview;
            set
            {
                _jsonPreview = value;
                NotifyOfPropertyChange(() => JsonPreview);
            }
        }

        // 2. We use this to hide/show the GIF
        public Visibility ShrekVisibility
        {
            get => _shrekVisibility;
            set
            {
                _shrekVisibility = value;
                NotifyOfPropertyChange(() => ShrekVisibility);
            }
        }

        // 3. This runs automatically when the UI loads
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

            _connection.On<string>("newAlert", async (jsonContent) =>
            {
                // When a webhook arrives, update the UI!
                JsonPreview = $"[{DateTime.Now:HH:mm:ss}] New Webhook:\n{jsonContent}\n\n" + JsonPreview;

                // Trigger the Shrek animation!
                await TriggerShrekCelebrationAsync();
            });

            try
            {
                await _connection.StartAsync();
                JsonPreview = "Connected to cloud. Waiting for webhooks...\n";
            }
            catch (Exception ex)
            {
                JsonPreview = $"Connection failed: {ex.Message}";
            }
        }

        private async Task TriggerShrekCelebrationAsync()
        {
            // Show Shrek
            ShrekVisibility = Visibility.Visible;

            // Let him party for 5 seconds
            await Task.Delay(5000);

            // Hide him again until the next email arrives
            ShrekVisibility = Visibility.Collapsed;
        }
    }
}