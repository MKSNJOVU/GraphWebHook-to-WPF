using System.Net.Http;
﻿using System.Text.Json;
using Caliburn.Micro;
using MailReader.MVVM.Models;
using MailReader.Services;
using Microsoft.AspNetCore.SignalR.Client;

namespace MailReader.MVVM.ViewModels;

public sealed class ShellViewModel : Screen
{
    private const string NewAlertChannel = "newAlert";
    private const string SecurityAlertChannel = "securityAlert";
    private static readonly TimeSpan AnimationDuration = TimeSpan.FromSeconds(5);

    private static readonly JsonSerializerOptions PayloadOptions = new() { PropertyNameCaseInsensitive = true };
    private static readonly JsonSerializerOptions PreviewOptions = new() { WriteIndented = true };

    private readonly IMailFunctionClient _functionClient;

    private HubConnection? _connection;
    private CancellationTokenSource? _animationCts;

    private string? _messageId;
    private string _conversationId = string.Empty;
    private string _targetMailboxDisplay = string.Empty;
    private string _jsonPreviewWindow = string.Empty;
    private string _statusMessage = "Disconnected";
    private bool _isShrekVisible;
    private bool _isGandalfVisible;
    private bool _isReplying;

    public ShellViewModel(IMailFunctionClient functionClient)
    {
        _functionClient = functionClient;
        DisplayName = "Security Group Monitor";
    }

    /// <summary>Graph message id of the latest alert; used by <see cref="ReplyToThread"/>.</summary>
    public string? MessageId
    {
        get => _messageId;
        private set
        {
            if (Set(ref _messageId, value))
            {
                NotifyOfPropertyChange(nameof(CanReplyToThread));
            }
        }
    }

    public string ConversationId
    {
        get => _conversationId;
        private set => Set(ref _conversationId, value);
    }

    public string TargetMailboxDisplay
    {
        get => _targetMailboxDisplay;
        private set => Set(ref _targetMailboxDisplay, value);
    }

    public string JsonPreviewWindow
    {
        get => _jsonPreviewWindow;
        private set => Set(ref _jsonPreviewWindow, value);
    }

    public string StatusMessage
    {
        get => _statusMessage;
        private set => Set(ref _statusMessage, value);
    }

    public bool IsShrekVisible
    {
        get => _isShrekVisible;
        private set => Set(ref _isShrekVisible, value);
    }

    public bool IsGandalfVisible
    {
        get => _isGandalfVisible;
        private set => Set(ref _isGandalfVisible, value);
    }

    public bool CanReplyToThread => !string.IsNullOrEmpty(MessageId) && !_isReplying;

    protected override async Task OnInitializedAsync(CancellationToken cancellationToken)
    {
        await base.OnInitializedAsync(cancellationToken);
        await ConnectAsync(cancellationToken);
    }

    protected override async Task OnDeactivateAsync(bool close, CancellationToken cancellationToken)
    {
        if (close)
        {
            _animationCts?.Cancel();
            _animationCts?.Dispose();

            if (_connection is not null)
            {
                await _connection.DisposeAsync();
                _connection = null;
            }
        }

        await base.OnDeactivateAsync(close, cancellationToken);
    }

    /// <summary>Bound by Caliburn.Micro convention to the button named <c>ReplyToThread</c>.</summary>
    public async Task ReplyToThread()
    {
        if (string.IsNullOrEmpty(MessageId))
        {
            return;
        }

        SetReplying(true);
        try
        {
            await _functionClient.SendReplyAsync(MessageId);
            StatusMessage = $"[{DateTime.Now:HH:mm:ss}] Reply sent.";
        }
        catch (Exception ex) when (ex is HttpRequestException or TaskCanceledException)
        {
            StatusMessage = $"[{DateTime.Now:HH:mm:ss}] Reply failed: {ex.Message}";
            await PlayAnimationAsync(showShrek: false);
        }
        finally
        {
            SetReplying(false);
        }
    }

    private async Task ConnectAsync(CancellationToken cancellationToken)
    {
        _connection = new HubConnectionBuilder()
            .WithUrl(_functionClient.HubUrl)
            .WithAutomaticReconnect()
            .Build();

        _connection.On<string>(NewAlertChannel, OnNewAlertAsync);
        _connection.On<string>(SecurityAlertChannel, OnSecurityAlertAsync);

        _connection.Reconnecting += _ =>
        {
            StatusMessage = "Connection lost. Reconnecting…";
            return Task.CompletedTask;
        };
        _connection.Reconnected += _ =>
        {
            StatusMessage = "Reconnected. Waiting for webhooks…";
            return Task.CompletedTask;
        };
        _connection.Closed += ex =>
        {
            StatusMessage = ex is null ? "Disconnected" : $"Disconnected: {ex.Message}";
            return Task.CompletedTask;
        };

        try
        {
            StatusMessage = "Connecting…";
            await _connection.StartAsync(cancellationToken);
            StatusMessage = "Connected. Waiting for webhooks…";
        }
        catch (Exception ex) when (ex is HttpRequestException or InvalidOperationException or TaskCanceledException)
        {
            StatusMessage = $"Connection failed: {ex.Message}";
            await PlayAnimationAsync(showShrek: false);
        }
    }

    private async Task OnNewAlertAsync(string rawPayload)
    {
        AlertPayload? payload;
        try
        {
            payload = JsonSerializer.Deserialize<AlertPayload>(rawPayload, PayloadOptions);
        }
        catch (JsonException ex)
        {
            JsonPreviewWindow = $"[{DateTime.Now:HH:mm:ss}] Error parsing cloud payload: {ex.Message}";
            await PlayAnimationAsync(showShrek: false);
            return;
        }

        if (payload is null)
        {
            JsonPreviewWindow = $"[{DateTime.Now:HH:mm:ss}] Received an empty payload.";
            await PlayAnimationAsync(showShrek: false);
            return;
        }

        MessageId = payload.MessageId;
        ConversationId = $"Thread ID: {payload.ConversationId}";
        TargetMailboxDisplay = $"🚨 ALERT SOURCE: {payload.TargetMailbox}";
        JsonPreviewWindow = JsonSerializer.Serialize(payload.AttachedData, PreviewOptions);
        StatusMessage = $"[{DateTime.Now:HH:mm:ss}] Alert received.";

        await PlayAnimationAsync(showShrek: true);
    }

    private async Task OnSecurityAlertAsync(string warningMessage)
    {
        JsonPreviewWindow = $"[{DateTime.Now:HH:mm:ss}]{Environment.NewLine}SECURITY INTERCEPT:{Environment.NewLine}{warningMessage}";
        await PlayAnimationAsync(showShrek: false);
    }

    /// <summary>
    /// Shows Shrek (success) or Gandalf (failure) for a few seconds.
    /// A new animation cancels any one already running so they never overlap or hide each other early.
    /// </summary>
    private async Task PlayAnimationAsync(bool showShrek)
    {
        _animationCts?.Cancel();
        _animationCts?.Dispose();
        var cts = _animationCts = new CancellationTokenSource();

        IsShrekVisible = showShrek;
        IsGandalfVisible = !showShrek;

        try
        {
            await Task.Delay(AnimationDuration, cts.Token);
        }
        catch (OperationCanceledException)
        {
            return;
        }

        IsShrekVisible = false;
        IsGandalfVisible = false;
    }

    private void SetReplying(bool value)
    {
        _isReplying = value;
        NotifyOfPropertyChange(nameof(CanReplyToThread));
    }
}
