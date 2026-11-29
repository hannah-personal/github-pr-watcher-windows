namespace PrTray;

public sealed class TrayContext : ApplicationContext
{
    private const int MaxTooltipLength = 63;

    private static readonly TimeSpan MinPollInterval = TimeSpan.FromSeconds(30);

    private const string NoTokenTooltip = "PR Tray: no GitHub token set. Right-click → Settings";

    private readonly NotifyIcon _tray;
    private readonly System.Windows.Forms.Timer _pollTimer = new();
    private readonly GitHubClient _github = new();

    private Settings _settings;
    private Icon? _currentIcon;
    private SettingsForm? _openSettingsForm;

    // True when a request is in flight - then we don't get duplicates/spam
    private bool _refreshing;

    private DateTimeOffset _rateLimitedUntil = DateTimeOffset.MinValue;

    public TrayContext()
    {
        _settings = Settings.Load();

        _tray = new NotifyIcon { ContextMenuStrip = BuildMenu(), Visible = true, Text = "PR Tray: starting…" };
        _tray.MouseClick += (_, e) => { if (e.Button == MouseButtons.Left) OpenViewInBrowser(); };
        SetIcon(ColorScale.ErrorColor, label: null);

        _pollTimer.Tick += async (_, _) => await RefreshAsync();
        RestartPollTimer();

        if (string.IsNullOrEmpty(_settings.Token))
        {
            // First run so we load straight to Settings
            SetTooltip(NoTokenTooltip);
            RunAfterStartup(ShowSettings);
        }
        else
        {
            _ = RefreshAsync(force: true);
        }
    }

    private ContextMenuStrip BuildMenu()
    {
        var menu = new ContextMenuStrip();
        var open = menu.Items.Add("Open in browser", null, (_, _) => OpenViewInBrowser());
        open.Font = new Font(menu.Font, FontStyle.Bold);
        menu.Items.Add("Refresh now", null, async (_, _) => await RefreshAsync(force: true));
        menu.Items.Add(new ToolStripSeparator());
        menu.Items.Add("Settings…", null, (_, _) => ShowSettings());
        menu.Items.Add("Exit", null, (_, _) => ExitThread());
        return menu;
    }

    private static void RunAfterStartup(Action action)
    {
        var once = new System.Windows.Forms.Timer { Interval = 300 };
        once.Tick += (_, _) =>
        {
            once.Dispose();
            action();
        };
        once.Start();
    }

    private void RestartPollTimer()
    {
        var interval = TimeSpan.FromMinutes(_settings.PollMinutes);
        if (interval < MinPollInterval)
            interval = MinPollInterval;

        _pollTimer.Stop();
        _pollTimer.Interval = (int)interval.TotalMilliseconds;
        _pollTimer.Start();
    }

    private void OpenViewInBrowser() => Browser.Open(QueryParser.Parse(_settings.View).BrowserUrl);

    private async Task RefreshAsync(bool force = false)
    {
        if (_refreshing)
            return;
        if (!force && DateTimeOffset.Now < _rateLimitedUntil)
            return;

        var token = _settings.Token;
        if (string.IsNullOrEmpty(token))
        {
            SetIcon(ColorScale.ErrorColor, label: null);
            SetTooltip(NoTokenTooltip);
            return;
        }

        _refreshing = true;
        try
        {
            var query = QueryParser.Parse(_settings.View).Query;
            int count = await _github.CountSearchResultsAsync(query, token);
            _rateLimitedUntil = DateTimeOffset.MinValue;
            ShowCount(count);
        }
        catch (Exception ex)
        {
            if (ex is GitHubException { RetryAfter: { } retryAfter })
                _rateLimitedUntil = retryAfter;
            ShowError(DescribeError(ex));
        }
        finally
        {
            _refreshing = false;
        }
    }

    private void ShowCount(int count)
    {
        string? label = _settings.ShowCount ? FormatCountLabel(count) : null;
        SetIcon(ColorScale.ForCount(count, _settings), label);

        string plural = count == 1 ? "" : "s";
        SetTooltip($"PR Tray: {count} open PR{plural} (updated {DateTime.Now:HH:mm})");
    }

    private void ShowError(string message)
    {
        SetIcon(ColorScale.ErrorColor, _settings.ShowCount ? "!" : null);
        SetTooltip($"PR Tray: {message} ({DateTime.Now:HH:mm})");
    }

    // More than 3 characters makes the label un-readable
    private static string FormatCountLabel(int count) => count > 99 ? "99+" : count.ToString();

    private static string DescribeError(Exception ex) => ex switch
    {
        GitHubException github => github.Message,
        TaskCanceledException => "Request timed out",
        HttpRequestException => "Network error",
        _ => ex.Message,
    };

    private void SetIcon(Color color, string? label)
    {
        var previous = _currentIcon;
        _currentIcon = IconRenderer.CreateIcon(color, label);
        _tray.Icon = _currentIcon;
        IconRenderer.Destroy(previous);
    }

    private void SetTooltip(string text) =>
        _tray.Text = text.Length > MaxTooltipLength ? text[..(MaxTooltipLength - 1)] + "…" : text;

    private void ShowSettings()
    {
        if (_openSettingsForm is { IsDisposed: false })
        {
            _openSettingsForm.Activate();
            return;
        }

        var form = new SettingsForm(_settings);
        form.FormClosed += async (_, _) =>
        {
            _openSettingsForm = null;
            if (form.Result != null) // Null means the user cancelled.
                await ApplySettingsAsync(form.Result);
        };
        _openSettingsForm = form;
        form.Show();
        form.Activate();
    }

    private async Task ApplySettingsAsync(Settings newSettings)
    {
        _settings = newSettings;
        _settings.Save();
        RestartPollTimer();
        await RefreshAsync(force: true);
    }

    protected override void Dispose(bool disposing)
    {
        if (disposing)
        {
            _pollTimer.Dispose();
            _tray.Visible = false;
            _tray.Dispose();
            IconRenderer.Destroy(_currentIcon);
            _github.Dispose();
        }
        base.Dispose(disposing);
    }
}
