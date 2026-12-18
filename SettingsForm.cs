using FileInfoViewer.Services;

namespace FileInfoViewer;

public partial class SettingsForm : Form
{
    public SettingsForm()
    {
        InitializeComponent();
        // The Designer sets ClientSize before FixedDialog/ControlBox, which leaves the client area too short
        ClientSize = new Size(ClientSize.Width, grpUpdates.Bottom + LogicalToDeviceUnits(12));
        // On a small screen the window is cut to the screen's height and scrolls (the extra width is for the scroll bar)
        AutoScroll = true;
        var maxHeight = Screen.FromControl(this).WorkingArea.Height - (Height - ClientSize.Height) - LogicalToDeviceUnits(20);
        if (ClientSize.Height > maxHeight)
            ClientSize = new Size(ClientSize.Width + SystemInformation.VerticalScrollBarWidth, maxHeight);
        SettingsService.FixButtonStyles(this);

        components ??= new System.ComponentModel.Container(); // disposes the tooltip with the form
        var tip = new ToolTip(components) { AutoPopDelay = 15000 };
        const string hashTip =
            "Calculates the MD5, SHA-1, and SHA-256 hashes of the file.\r\n" +
            "No: never. Yes: for every file.\r\n" +
            "Only on executables: only for programs and code that can run or install, such as " +
            ".exe, .dll, .sys, .msi, .bat, .cmd, .ps1, .vbs, .js, and .jar. " +
            "Pictures, documents, and media files get no hashes.";
        tip.SetToolTip(cboFileHashes, hashTip);
        tip.SetToolTip(lblFileHashes, hashTip);

        LoadSettings();
    }

    private void LoadSettings()
    {
        var settings = SettingsService.Current;
        chkShowSeconds.Checked = settings.ShowSeconds;

        var tzIndex = cboTimeZone.Items.IndexOf(settings.TimeZoneDisplay);
        cboTimeZone.SelectedIndex = tzIndex >= 0 ? tzIndex : 0;

        var copyIndex = cboShowCopyButton.Items.IndexOf(settings.CopyButtonDisplay);
        cboShowCopyButton.SelectedIndex = copyIndex >= 0 ? copyIndex : 0;

        chkOwner.Checked          = settings.ShowOwner;
        chkFileAttributes.Checked = settings.ShowFileAttributes;
        chkMarkOfTheWeb.Checked   = settings.ShowMarkOfTheWeb;
        // Number first: setting the checkbox can fire a save that would otherwise store the designer default
        numHashMaxSizeMb.Value    = Math.Clamp(settings.HashMaxSizeMb, (int)numHashMaxSizeMb.Minimum, (int)numHashMaxSizeMb.Maximum);
        var hashIndex = cboFileHashes.Items.IndexOf(settings.FileHashes);
        cboFileHashes.SelectedIndex = hashIndex >= 0 ? hashIndex : 2; // default: "Only on executables"
        UpdateHashLimitEnabled();

        var tdIndex = cboTextualData.Items.IndexOf(settings.TextualDataDisplay);
        cboTextualData.SelectedIndex = tdIndex >= 0 ? tdIndex : 1; // default: "Formatted"

        chkWebLinksClickable.Checked = settings.WebLinksClickable;
        chkWarnWrongExtension.Checked = settings.WarnWrongExtension;

        var cwIndex = cboContentWidth.Items.IndexOf(settings.ContentMaxWidth);
        cboContentWidth.SelectedIndex = cwIndex >= 0 ? cwIndex : 1; // default: "Normal (1100px)"

        txtCustomContentWidth.Text = settings.CustomContentWidth;
        optCustContWidthPx.Checked   = settings.CustomContentWidthUnit != "%";
        optCustContWidthPerc.Checked = settings.CustomContentWidthUnit == "%";
        UpdateCustomWidthVisibility();

        var reportIndex = cboReportStyle.Items.IndexOf(settings.ReportStyle);
        cboReportStyle.SelectedIndex = reportIndex >= 0 ? reportIndex : 0; // default: "Light"

        var styleIndex = cboStyle.Items.IndexOf(settings.AppStyle);
        cboStyle.SelectedIndex = styleIndex >= 0 ? styleIndex : cboStyle.Items.IndexOf("System");

        // Last: setting a checkbox can fire a save, and by now every other control holds its stored value
        chkCheckForUpdates.Checked = settings.CheckForUpdatesOnStartup;
    }

    private void UpdateCustomWidthVisibility()
    {
        bool custom = cboContentWidth.SelectedItem?.ToString() == "Custom";
        txtCustomContentWidth.Visible = custom;
        optCustContWidthPx.Visible    = custom;
        optCustContWidthPerc.Visible  = custom;
    }

    private void UpdateHashLimitEnabled()
    {
        bool on = cboFileHashes.SelectedItem?.ToString() != "No";
        lblHashSkip.Enabled = numHashMaxSizeMb.Enabled = lblHashMb.Enabled = lblHashHint.Enabled = on;
    }

    private void SaveSettings()
    {
        SettingsService.Save(new Models.AppSettings
        {
            ShowSeconds          = chkShowSeconds.Checked,
            TimeZoneDisplay      = cboTimeZone.SelectedItem?.ToString() ?? "Local",
            CopyButtonDisplay    = cboShowCopyButton.SelectedItem?.ToString() ?? "No",
            ShowOwner            = chkOwner.Checked,
            ShowFileAttributes   = chkFileAttributes.Checked,
            ShowMarkOfTheWeb     = chkMarkOfTheWeb.Checked,
            FileHashes           = cboFileHashes.SelectedItem?.ToString() ?? "Only on executables",
            HashMaxSizeMb        = (int)numHashMaxSizeMb.Value,
            TextualDataDisplay   = cboTextualData.SelectedItem?.ToString() ?? "Formatted",
            WebLinksClickable    = chkWebLinksClickable.Checked,
            WarnWrongExtension   = chkWarnWrongExtension.Checked,
            CheckForUpdatesOnStartup = chkCheckForUpdates.Checked,
            ContentMaxWidth          = cboContentWidth.SelectedItem?.ToString() ?? "Normal (1100px)",
            CustomContentWidth       = txtCustomContentWidth.Text.Trim(),
            CustomContentWidthUnit   = optCustContWidthPerc.Checked ? "%" : "px",
            AppStyle                 = cboStyle.SelectedItem?.ToString() ?? "System",
            ReportStyle              = cboReportStyle.SelectedItem?.ToString() ?? "Light",
        });
    }

    private void chkShowSeconds_CheckedChanged(object sender, EventArgs e) => SaveSettings();

    private void cboTimeZone_SelectedIndexChanged(object sender, EventArgs e) => SaveSettings();

    private void cboShowCopyButton_SelectedIndexChanged(object sender, EventArgs e) => SaveSettings();

    private void chkOwner_CheckedChanged(object sender, EventArgs e) => SaveSettings();

    private void chkFileAttributes_CheckedChanged(object sender, EventArgs e) => SaveSettings();

    private void chkMarkOfTheWeb_CheckedChanged(object sender, EventArgs e) => SaveSettings();

    private void cboFileHashes_SelectedIndexChanged(object sender, EventArgs e)
    {
        UpdateHashLimitEnabled();
        SaveSettings();
    }

    private void numHashMaxSizeMb_ValueChanged(object sender, EventArgs e) => SaveSettings();

    private void cboTextualData_SelectedIndexChanged(object sender, EventArgs e) => SaveSettings();

    private void chkWebLinksClickable_CheckedChanged(object sender, EventArgs e) => SaveSettings();

    private void chkWarnWrongExtension_CheckedChanged(object sender, EventArgs e) => SaveSettings();

    private void chkCheckForUpdates_CheckedChanged(object sender, EventArgs e) => SaveSettings();

    private void cboContentWidth_SelectedIndexChanged(object sender, EventArgs e)
    {
        UpdateCustomWidthVisibility();
        SaveSettings();
    }

    private void txtCustomContentWidth_TextChanged(object sender, EventArgs e) => SaveSettings();

    private void optCustContWidthUnit_CheckedChanged(object sender, EventArgs e) => SaveSettings();

    private void cboReportStyle_SelectedIndexChanged(object sender, EventArgs e) => SaveSettings();

    private void cboStyle_SelectedIndexChanged(object sender, EventArgs e)
    {
        SaveSettings();
        SettingsService.ApplyStyle(cboStyle.SelectedItem?.ToString() ?? "System");
    }

    protected override bool ProcessCmdKey(ref Message msg, Keys keyData)
    {
        if (keyData == Keys.Escape)
        {
            ValidateChildren(); // commits a number that is still being typed
            Close();
            return true;
        }
        return base.ProcessCmdKey(ref msg, keyData);
    }
}
