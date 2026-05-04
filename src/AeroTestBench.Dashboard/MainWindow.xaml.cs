using System.Globalization;
using System.Windows;
using System.Windows.Threading;
using System.Windows.Controls;
using AeroTestBench.Core.Enums;
using AeroTestBench.Core.Models;
using AeroTestBench.Core.Validation;
using AeroTestBench.Dashboard.Models;
using AeroTestBench.Dashboard.Services;

namespace AeroTestBench.Dashboard;

public partial class MainWindow : Window
{
    private ApiBenchClient? _client;
    private readonly DispatcherTimer _refreshTimer;

    public MainWindow()
    {
        InitializeComponent();

        // Timer-driven refresh: periodically re-query the REST API so the UI stays close to real time
        // without blocking the WPF UI thread during HTTP calls (we use async/await each tick).
        _refreshTimer = new DispatcherTimer { Interval = TimeSpan.FromSeconds(2) };
        _refreshTimer.Tick += async (_, _) => await RefreshAllAsync(silent: true);
        Loaded += MainWindow_Loaded;
    }

    private void MainWindow_Loaded(object sender, RoutedEventArgs e)
    {
        RecreateClient();
        _ = RefreshAllAsync(silent: false);
        _refreshTimer.Start();
    }

    private void RecreateClient()
    {
        _client?.Dispose();
        _client = new ApiBenchClient(BaseUrlTextBox.Text.Trim());
    }

    private void ApplyUrlButton_Click(object sender, RoutedEventArgs e)
    {
        RecreateClient();
        _ = RefreshAllAsync(silent: false);
    }

    private async void RefreshButton_Click(object sender, RoutedEventArgs e) => await RefreshAllAsync(silent: false);

    /// <summary>Pulls telemetry, test results, and device RUNNING/STOPPED via the API.</summary>
    private async Task RefreshAllAsync(bool silent)
    {
        if (_client is null)
            return;

        if (silent && AutoRefreshCheckBox.IsChecked != true)
            return;

        try
        {
            var healthy = await _client.CheckHealthAsync();
            if (!healthy)
            {
                SetStatus(silent, "API /health failed — is AeroTestBench.Api running? Check the base URL.");
                return;
            }

            var telem = await _client.GetLatestTelemetryAsync();
            if (telem?.Available == true && telem.Telemetry is { } f)
            {
                BatteryText.Text = f.BatteryPercent.ToString("F1", CultureInfo.CurrentCulture);
                TemperatureText.Text = f.TemperatureCelsius.ToString("F1", CultureInfo.CurrentCulture);
                AltitudeText.Text = f.AltitudeMeters.ToString("F1", CultureInfo.CurrentCulture);
                SpeedText.Text = f.SpeedMetersPerSecond.ToString("F2", CultureInfo.CurrentCulture);
                MotorRpmText.Text = f.MotorRpm.ToString("F0", CultureInfo.CurrentCulture);
                FaultText.Text = f.ActiveFault.ToString();
                MetaText.Text = string.Format(
                    CultureInfo.CurrentCulture,
                    "seq={0}, device={1}, ts={2:O}",
                    f.Sequence,
                    f.DeviceId,
                    f.TimestampUtc);
            }
            else
            {
                BatteryText.Text = "—";
                TemperatureText.Text = "—";
                AltitudeText.Text = "—";
                SpeedText.Text = "—";
                MotorRpmText.Text = "—";
                FaultText.Text = telem?.Message ?? "No telemetry";
                MetaText.Text = telem?.Message ?? "";
            }

            var results = await _client.GetTestResultsAsync();
            if (results?.Items is { Count: > 0 } list)
            {
                var limits = list.LastOrDefault(r => r.TestId == TelemetryValidator.TelemetryLimitsTestId);
                var pick = limits ?? list[^1];
                TestResultText.Text = string.Format(
                    CultureInfo.CurrentCulture,
                    "{0} — {1} ({2})",
                    pick.Outcome,
                    pick.TestId,
                    pick.Detail ?? "");
            }
            else
            {
                TestResultText.Text = results?.Message ?? "No results yet.";
            }

            // Ask the device for RUNNING/STOPPED text via the API proxy (same line an operator would send over TCP).
            var statusCmd = await _client.PostCommandAsync("STATUS");
            if (statusCmd.Ok && statusCmd.Response is not null)
            {
                var reply = statusCmd.Response.DeviceReply;
                var frame = telem?.Telemetry;

                if (frame?.ActiveFault is { } fault && fault != FaultType.None)
                {
                    DeviceStateText.Text = "Faulted";
                    DeviceStateHint.Text = "Telemetry reports ActiveFault=" + fault + ". STATUS reply: " + reply;
                }
                else if (reply.Contains("RUNNING", StringComparison.OrdinalIgnoreCase))
                {
                    DeviceStateText.Text = "Running";
                    DeviceStateHint.Text = "STATUS reply: " + reply;
                }
                else if (reply.Contains("STOPPED", StringComparison.OrdinalIgnoreCase))
                {
                    DeviceStateText.Text = "Stopped";
                    DeviceStateHint.Text = "STATUS reply: " + reply;
                }
                else
                {
                    DeviceStateText.Text = reply;
                    DeviceStateHint.Text = "Unexpected STATUS reply format.";
                }
            }
            else
            {
                DeviceStateText.Text = "Unknown";
                DeviceStateHint.Text = statusCmd.ErrorDetail ?? "Could not run STATUS via API.";
            }

            await RefreshRealDroneUiAsync(silent).ConfigureAwait(true);

            SetStatus(silent, "Updated " + DateTime.Now.ToString("T", CultureInfo.CurrentCulture));
        }
        catch (Exception ex)
        {
            SetStatus(silent, "Refresh error: " + ex.Message);
        }
    }

    private async Task RefreshRealDroneUiAsync(bool silent)
    {
        if (_client is null)
            return;

        try
        {
            var latest = await _client.GetRealDroneLatestAsync().ConfigureAwait(true);
            if (latest?.Available == true && latest.Telemetry is { } t)
            {
                RdSourceText.Text = "KY UFO / F2000";
                RdModeText.Text = HumanizeConnectionMode(latest.ConnectionMode);
                RdSessionText.Text = t.SessionId.ToString("D", CultureInfo.InvariantCulture);
                RdFpsText.Text = t.EstimatedFps?.ToString("F2", CultureInfo.CurrentCulture) ?? "—";
                RdResText.Text = t.ResolutionWidth is { } w && t.ResolutionHeight is { } h
                    ? string.Format(CultureInfo.CurrentCulture, "{0} × {1}", w, h)
                    : "—";
                RdDropText.Text = t.DropoutCount.ToString(CultureInfo.CurrentCulture);
                RdLongDropText.Text = t.LongestDropoutMs.ToString("F1", CultureInfo.CurrentCulture);
                RdScoreText.Text = t.StreamQualityScore.ToString(CultureInfo.CurrentCulture);
                RdStatusText.Text = t.ConnectionStatus.ToString();
                RdCsvText.Text = string.IsNullOrWhiteSpace(latest.CsvExportPath) ? "—" : latest.CsvExportPath;
                RdNotesText.Text = string.IsNullOrWhiteSpace(t.Notes) ? "—" : t.Notes;
            }
            else
            {
                RdSourceText.Text = "—";
                RdModeText.Text = "—";
                RdSessionText.Text = "—";
                RdFpsText.Text = "—";
                RdResText.Text = "—";
                RdDropText.Text = "—";
                RdLongDropText.Text = "—";
                RdScoreText.Text = "—";
                RdStatusText.Text = "—";
                RdCsvText.Text = "—";
                RdNotesText.Text = latest?.Message ?? "No real-drone data yet.";
            }

            var sessions = await _client.GetRealDroneSessionsAsync().ConfigureAwait(true);
            RdSessionsListBox.ItemsSource = sessions ?? Array.Empty<RealDroneSessionSummaryDashboardDto>();
        }
        catch (Exception ex)
        {
            if (!silent)
                RdNotesText.Text = "Real-drone API error: " + ex.Message;
        }
    }

    private static string HumanizeConnectionMode(string? mode) =>
        mode switch
        {
            "live_stream" => "Live stream",
            "recorded_video" => "Recorded video",
            _ => mode ?? "—",
        };

    private void SetStatus(bool silent, string message)
    {
        if (!silent)
            StatusBarText.Text = message;
        else if (!message.StartsWith("Updated", StringComparison.Ordinal))
            StatusBarText.Text = message;
    }

    private async Task SendCommandAsync(string command, string? argument = null)
    {
        if (_client is null)
            return;

        try
        {
            var (ok, resp, err) = await _client.PostCommandAsync(command, argument);
            if (ok && resp is not null)
                StatusBarText.Text = "OK: " + resp.DeviceReply;
            else
                StatusBarText.Text = "Failed: " + (err ?? "unknown");
        }
        catch (Exception ex)
        {
            StatusBarText.Text = "Error: " + ex.Message;
        }

        await RefreshAllAsync(silent: false);
    }

    private async void StartButton_Click(object sender, RoutedEventArgs e) => await SendCommandAsync("START");
    private async void StopButton_Click(object sender, RoutedEventArgs e) => await SendCommandAsync("STOP");

    private async void RunDiagnosticButton_Click(object sender, RoutedEventArgs e) =>
        await SendCommandAsync("RUN_DIAGNOSTIC");

    private async void ResetFaultsButton_Click(object sender, RoutedEventArgs e) =>
        await SendCommandAsync("RESET_FAULTS");

    private async void InjectLowBattery_Click(object sender, RoutedEventArgs e) =>
        await SendCommandAsync("INJECT_FAULT", "LOW_BATTERY");

    private async void InjectOverheat_Click(object sender, RoutedEventArgs e) =>
        await SendCommandAsync("INJECT_FAULT", "OVERHEAT");

    private async void InjectMotorFailure_Click(object sender, RoutedEventArgs e) =>
        await SendCommandAsync("INJECT_FAULT", "MOTOR_FAILURE");

    private async void RdAnalyzeVideoButton_OnClick(object sender, RoutedEventArgs e)
    {
        if (_client is null)
            return;

        var path = RdVideoPathTextBox.Text.Trim();
        if (string.IsNullOrWhiteSpace(path))
        {
            StatusBarText.Text = "Enter a video file path.";
            return;
        }

        StatusBarText.Text = "Analyzing video via API (may take a while)…";
        var (ok, body, err) = await _client.PostRealDroneAnalyzeVideoAsync(path).ConfigureAwait(true);
        StatusBarText.Text = ok && body is not null
            ? "Analyze-video OK. Session " + body.SessionId + " CSV: " + (body.CsvExportPath ?? "")
            : "Analyze-video failed: " + (err ?? "unknown");
        await RefreshAllAsync(silent: false);
    }

    private async void RdProbeButton_OnClick(object sender, RoutedEventArgs e)
    {
        if (_client is null)
            return;

        var cfg = RdProbeConfigTextBox.Text.Trim();
        StatusBarText.Text = "Probing live stream candidates…";
        var (ok, json, err) = await _client
            .PostRealDroneProbeLiveStreamAsync(
                string.IsNullOrWhiteSpace(cfg) ? null : cfg,
                RdProbeTryAllCheckBox.IsChecked == true)
            .ConfigureAwait(true);
        RdProbeResultText.Text = ok ? (json ?? "") : (err ?? "");
        StatusBarText.Text = ok ? "Probe completed." : "Probe failed.";
    }

    private async void RdAnalyzeLiveButton_OnClick(object sender, RoutedEventArgs e)
    {
        if (_client is null)
            return;

        var ep = RdLiveEndpointTextBox.Text.Trim();
        var durParsed = double.TryParse(
            RdLiveDurationTextBox.Text.Trim(),
            NumberStyles.Float,
            CultureInfo.InvariantCulture,
            out var d)
            ? d
            : 30.0;
        var fpsParsed = double.TryParse(
            RdLiveFpsTextBox.Text.Trim(),
            NumberStyles.Float,
            CultureInfo.InvariantCulture,
            out var f)
            ? f
            : 30.0;

        StatusBarText.Text = "Analyzing live stream via API…";
        var (ok, json, err) = await _client
            .PostRealDroneAnalyzeLiveStreamAsync(
                string.IsNullOrWhiteSpace(ep) ? null : ep,
                durationSeconds: durParsed,
                expectedFps: fpsParsed)
            .ConfigureAwait(true);
        StatusBarText.Text = ok ? "Analyze-live-stream completed." : ("Analyze-live failed: " + (err ?? ""));
        if (ok)
            RdProbeResultText.Text = json ?? "";
        await RefreshAllAsync(silent: false);
    }

    private async void RdSessionsListBox_OnSelectionChanged(object sender, SelectionChangedEventArgs e)
    {
        if (_client is null)
            return;
        if (RdSessionsListBox.SelectedItem is not RealDroneSessionSummaryDashboardDto row)
            return;

        try
        {
            var detail = await _client.GetRealDroneAnalysisAsync(row.SessionId).ConfigureAwait(true);
            if (detail?.Telemetry is not { } t)
                return;

            RdSourceText.Text = "KY UFO / F2000";
            RdModeText.Text = HumanizeConnectionMode(detail.ConnectionMode);
            RdSessionText.Text = t.SessionId.ToString("D", CultureInfo.InvariantCulture);
            RdFpsText.Text = t.EstimatedFps?.ToString("F2", CultureInfo.CurrentCulture) ?? "—";
            RdResText.Text = t.ResolutionWidth is { } w && t.ResolutionHeight is { } h
                ? string.Format(CultureInfo.CurrentCulture, "{0} × {1}", w, h)
                : "—";
            RdDropText.Text = t.DropoutCount.ToString(CultureInfo.CurrentCulture);
            RdLongDropText.Text = t.LongestDropoutMs.ToString("F1", CultureInfo.CurrentCulture);
            RdScoreText.Text = t.StreamQualityScore.ToString(CultureInfo.CurrentCulture);
            RdStatusText.Text = t.ConnectionStatus.ToString();
            RdCsvText.Text = string.IsNullOrWhiteSpace(detail.CsvExportPath) ? "—" : detail.CsvExportPath;
            RdNotesText.Text = string.IsNullOrWhiteSpace(t.Notes) ? "—" : t.Notes;
            StatusBarText.Text = "Loaded analysis " + row.SessionId;
        }
        catch (Exception ex)
        {
            StatusBarText.Text = "Failed to load analysis: " + ex.Message;
        }
    }
}
