using System.ComponentModel;

namespace PrTray;

public sealed class SettingsForm : Form
{
    private const string NewTokenUrl = "https://github.com/settings/tokens/new?scopes=repo&description=PR%20Tray";
    private const int MaxThreshold = 10_000;

    // Layout sizes, in pixels
    private const int ContentColumnWidth = 450;
    private const int TextBoxWidth = 440;
    private const int NumberBoxWidth = 70;
    private const int PreviewIconSize = 24;

    private readonly Settings _original;
    private readonly bool _hasSavedToken;
    private readonly Icon _windowIcon;

    private readonly TextBox _view = new();
    private readonly Label _queryHint = new() { AutoSize = true, ForeColor = SystemColors.GrayText, MaximumSize = new Size(TextBoxWidth, 0) };
    private readonly TextBox _token = new() { UseSystemPasswordChar = true };
    private readonly NumericUpDown _pollMinutes = new() { Minimum = 1, Maximum = 120, Width = NumberBoxWidth };
    private readonly NumericUpDown _lowThreshold = new() { Minimum = 0, Maximum = MaxThreshold - 1, Width = NumberBoxWidth };
    private readonly NumericUpDown _highThreshold = new() { Minimum = 1, Maximum = MaxThreshold, Width = NumberBoxWidth };
    private readonly ColorSwatch _lowColor = new("Low");
    private readonly ColorSwatch _middleColor = new("Middle");
    private readonly ColorSwatch _highColor = new("High");
    private readonly CheckBox _showCount = new() { Text = "Show the PR count on the icon", AutoSize = true };
    private readonly CheckBox _startWithWindows = new() { Text = "Start with Windows", AutoSize = true };
    private readonly FlowLayoutPanel _preview = new() { AutoSize = true, WrapContents = false, Margin = new Padding(0, 4, 0, 0) };

    public Settings? Result { get; private set; }

    public SettingsForm(Settings current)
    {
        _original = current;
        _hasSavedToken = !string.IsNullOrEmpty(current.Token);
        _windowIcon = CreateWindowIcon(current);

        ConfigureWindow();

        var grid = new TableLayoutPanel { ColumnCount = 2, AutoSize = true, Dock = DockStyle.Fill };
        grid.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize));
        grid.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, ContentColumnWidth));

        AddViewRow(grid);
        AddTokenRow(grid);
        AddPollRow(grid);
        AddThresholdRows(grid);
        AddColorRow(grid);
        AddRow(grid, "Preview:", _preview);
        AddOptionsRow(grid);
        AddSaveCancelButtons(grid);

        Controls.Add(grid);
        UpdateQueryHint();
        UpdatePreview();
    }

    private void ConfigureWindow()
    {
        Text = "PR Tray Settings";
        Icon = _windowIcon;
        FormBorderStyle = FormBorderStyle.FixedDialog;
        MaximizeBox = MinimizeBox = false;
        StartPosition = FormStartPosition.CenterScreen;
        AutoSize = true;
        AutoSizeMode = AutoSizeMode.GrowAndShrink;
        Padding = new Padding(12);
        Font = SystemFonts.MessageBoxFont ?? Font;
        ShowInTaskbar = true;
    }

    private static Icon CreateWindowIcon(Settings settings)
    {
        var rendered = IconRenderer.CreateIcon(ColorScale.ParseHex(settings.LowColor, Color.Green), label: null, size: 32);
        try
        {
            return (Icon)rendered.Clone();
        }
        finally
        {
            IconRenderer.Destroy(rendered);
        }
    }

    private void AddViewRow(TableLayoutPanel grid)
    {
        _view.Text = _original.View;
        _view.TextChanged += (_, _) => UpdateQueryHint();

        var openLink = new LinkLabel { Text = "Open in browser", AutoSize = true };
        openLink.LinkClicked += (_, _) => Browser.Open(QueryParser.Parse(_view.Text).BrowserUrl);

        AddRow(grid, "View URL or query:", Stack(_view, _queryHint, openLink));
    }

    private void AddTokenRow(TableLayoutPanel grid)
    {
        // The saved token is never shown
        _token.PlaceholderText = _hasSavedToken ? "(saved; leave blank to keep)" : "ghp_… or github_pat_…";

        var createLink = new LinkLabel { Text = "Create a token (classic, 'repo' scope for private repos)", AutoSize = true };
        createLink.LinkClicked += (_, _) => Browser.Open(NewTokenUrl);

        AddRow(grid, "GitHub token:", Stack(_token, createLink));
    }

    private void AddPollRow(TableLayoutPanel grid)
    {
        SetClamped(_pollMinutes, _original.PollMinutes);
        AddRow(grid, "Check every:", Inline(_pollMinutes, InlineLabel("minutes")));
    }

    private void AddThresholdRows(TableLayoutPanel grid)
    {
        SetClamped(_lowThreshold, _original.LowThreshold);
        SetClamped(_highThreshold, _original.HighThreshold);

        _lowThreshold.ValueChanged += (_, _) =>
        {
            if (_highThreshold.Value <= _lowThreshold.Value)
                _highThreshold.Value = _lowThreshold.Value + 1;
            UpdatePreview();
        };
        _highThreshold.ValueChanged += (_, _) =>
        {
            if (_highThreshold.Value <= _lowThreshold.Value)
                _lowThreshold.Value = _highThreshold.Value - 1;
            UpdatePreview();
        };

        AddRow(grid, "Lowest threshold:", Inline(_lowThreshold, InlineLabel("PRs")));
        AddRow(grid, "Highest threshold:", Inline(_highThreshold, InlineLabel("PRs (middle colour is halfway between)")));
    }

    private void AddColorRow(TableLayoutPanel grid)
    {
        SetSwatches(_original);
        foreach (var swatch in new[] { _lowColor, _middleColor, _highColor })
            swatch.ColorChanged += (_, _) => UpdatePreview();

        var reset = new LinkLabel { Text = "Reset", AutoSize = true, Anchor = AnchorStyles.Left };
        reset.LinkClicked += (_, _) =>
        {
            SetSwatches(new Settings());
            UpdatePreview();
        };

        AddRow(grid, "Colours:", Inline(Captioned(_lowColor, "Low"), Captioned(_middleColor, "Middle"), Captioned(_highColor, "High"), reset));
    }

    private void AddOptionsRow(TableLayoutPanel grid)
    {
        _showCount.Checked = _original.ShowCount;
        _showCount.CheckedChanged += (_, _) => UpdatePreview();
        _startWithWindows.Checked = StartupRegistration.IsEnabled;

        AddRow(grid, "", Stack(_showCount, _startWithWindows));
    }

    private void AddSaveCancelButtons(TableLayoutPanel grid)
    {
        var save = new Button { Text = "Save", AutoSize = true };
        var cancel = new Button { Text = "Cancel", AutoSize = true };
        save.Click += (_, _) => { Save(); Close(); };
        cancel.Click += (_, _) => Close();
        AcceptButton = save;   // Enter
        CancelButton = cancel; // Esc

        var buttons = new FlowLayoutPanel { FlowDirection = FlowDirection.RightToLeft, Dock = DockStyle.Fill, AutoSize = true, Margin = new Padding(0, 10, 0, 0) };
        buttons.Controls.Add(cancel);
        buttons.Controls.Add(save);
        grid.Controls.Add(buttons, 0, grid.RowCount);
        grid.SetColumnSpan(buttons, 2);
    }

    private Settings ReadSettingsFromControls()
    {
        var settings = _original.Clone();
        settings.View = string.IsNullOrWhiteSpace(_view.Text) ? Settings.DefaultQuery : _view.Text.Trim();
        settings.PollMinutes = (int)_pollMinutes.Value;
        settings.LowThreshold = (int)_lowThreshold.Value;
        settings.HighThreshold = (int)_highThreshold.Value;
        settings.LowColor = _lowColor.Hex;
        settings.MiddleColor = _middleColor.Hex;
        settings.HighColor = _highColor.Hex;
        settings.ShowCount = _showCount.Checked;
        return settings;
    }

    private void Save()
    {
        var settings = ReadSettingsFromControls();
        if (!string.IsNullOrWhiteSpace(_token.Text))
            settings.Token = _token.Text;

        StartupRegistration.TrySetEnabled(_startWithWindows.Checked);
        // A failure on start up registration isn't worth blocking a save
        Result = settings;
    }

    private void SetSwatches(Settings colors)
    {
        _lowColor.Hex = colors.LowColor;
        _middleColor.Hex = colors.MiddleColor;
        _highColor.Hex = colors.HighColor;
    }

    private void UpdateQueryHint() => _queryHint.Text = "Searching: " + QueryParser.Parse(_view.Text).Query;

    private void UpdatePreview()
    {
        ClearPreview();

        var settings = ReadSettingsFromControls();
        foreach (int count in PreviewSampleCounts(settings.LowThreshold, settings.HighThreshold))
        {
            var icon = new PictureBox
            {
                Image = IconRenderer.DrawBitmap(ColorScale.ForCount(count, settings), settings.ShowCount ? count.ToString() : null, PreviewIconSize),
                Size = new Size(PreviewIconSize, PreviewIconSize),
                Anchor = AnchorStyles.None,
            };
            var caption = new Label { Text = count.ToString(), AutoSize = true, Anchor = AnchorStyles.None };

            var sample = new FlowLayoutPanel { FlowDirection = FlowDirection.TopDown, AutoSize = true, Margin = new Padding(0, 0, 10, 0) };
            sample.Controls.Add(icon);
            sample.Controls.Add(caption);
            _preview.Controls.Add(sample);
        }
    }

    private static IEnumerable<int> PreviewSampleCounts(int low, int high)
    {
        int range = high - low;
        return new[] { low, low + range / 4, low + range / 2, low + 3 * range / 4, high }.Distinct();
    }

    private void ClearPreview()
    {
        foreach (var picture in _preview.Controls.OfType<FlowLayoutPanel>().SelectMany(p => p.Controls.OfType<PictureBox>()))
            picture.Image?.Dispose();
        _preview.Controls.Clear();
    }

    protected override void Dispose(bool disposing)
    {
        if (disposing)
            ClearPreview();
        base.Dispose(disposing);
        if (disposing)
            _windowIcon.Dispose();
    }

    private static void AddRow(TableLayoutPanel grid, string label, Control content)
    {
        int row = grid.RowCount++;
        grid.RowStyles.Add(new RowStyle(SizeType.AutoSize));
        grid.Controls.Add(new Label { Text = label, AutoSize = true, Anchor = AnchorStyles.Left | AnchorStyles.Top, Margin = new Padding(0, 6, 10, 6) }, 0, row);
        content.Margin = new Padding(0, 3, 0, 6);
        grid.Controls.Add(content, 1, row);
    }

    private static Control Stack(params Control[] controls)
    {
        var panel = new FlowLayoutPanel { FlowDirection = FlowDirection.TopDown, AutoSize = true, Dock = DockStyle.Fill, WrapContents = false };
        foreach (var control in controls)
        {
            if (control is TextBox)
                control.Width = TextBoxWidth;
            control.Margin = new Padding(0, 0, 0, 2);
            panel.Controls.Add(control);
        }
        return panel;
    }

    private static Control Inline(params Control[] controls)
    {
        var panel = new FlowLayoutPanel { FlowDirection = FlowDirection.LeftToRight, AutoSize = true, WrapContents = false };
        panel.Controls.AddRange(controls);
        return panel;
    }

    private static Label InlineLabel(string text) => new() { Text = text, AutoSize = true, Anchor = AnchorStyles.Left };

    private static Control Captioned(Control control, string caption)
    {
        const int columnWidth = 52;
        var panel = new FlowLayoutPanel { FlowDirection = FlowDirection.TopDown, AutoSize = true, WrapContents = false, Margin = Padding.Empty };
        control.Margin = Padding.Empty;
        control.Anchor = AnchorStyles.None;
        panel.Controls.Add(control);
        panel.Controls.Add(new Label
        {
            Text = caption,
            AutoSize = false,
            Width = columnWidth,
            Height = 18,
            TextAlign = ContentAlignment.TopCenter,
            ForeColor = SystemColors.GrayText,
            Margin = Padding.Empty,
        });
        return panel;
    }

    private static void SetClamped(NumericUpDown box, int value) =>
        box.Value = Math.Clamp(value, (int)box.Minimum, (int)box.Maximum);

    // Button which fills with the default/selected colour, and opens a colour picker when clicked
    private sealed class ColorSwatch : Button
    {
        private string _hex = "";

        public event EventHandler? ColorChanged;

        public ColorSwatch(string name)
        {
            Size = new Size(36, 24);
            FlatStyle = FlatStyle.Flat;
            Cursor = Cursors.Hand;
            AccessibleName = name + " colour";
            Click += (_, _) => PickColor();
        }

        [DesignerSerializationVisibility(DesignerSerializationVisibility.Hidden)]
        public string Hex
        {
            get => _hex;
            set
            {
                _hex = value;
                BackColor = ColorScale.ParseHex(value, Color.Gray);
            }
        }

        private void PickColor()
        {
            using var dialog = new ColorDialog { Color = BackColor, FullOpen = true };
            if (dialog.ShowDialog(FindForm()) != DialogResult.OK)
                return;
            Hex = ColorScale.ToHex(dialog.Color);
            ColorChanged?.Invoke(this, EventArgs.Empty);
        }
    }
}
