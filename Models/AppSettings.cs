namespace FileInfoViewer.Models;

public class AppSettings
{
    /// <summary>Show seconds in all timestamp fields in the HTML report.</summary>
    public bool ShowSeconds { get; set; } = false;

    /// <summary>Which timezone to display for timestamps: "Local", "UTC", or "Both".</summary>
    public string TimeZoneDisplay { get; set; } = "Local";

    /// <summary>Whether to show a copy button next to the file name: "No", "Yes", or "Yes on hover over".</summary>
    public string CopyButtonDisplay { get; set; } = "Yes on hover over";

    /// <summary>Whether to show the Owner row in the HTML report.</summary>
    public bool ShowOwner { get; set; } = false;

    /// <summary>Whether to show the File Attributes section in the HTML report.</summary>
    public bool ShowFileAttributes { get; set; } = false;

    /// <summary>Whether to show the Mark of the Web section (where a downloaded file came from) in the HTML report.</summary>
    public bool ShowMarkOfTheWeb { get; set; } = true;

    /// <summary>Whether to calculate and show file hashes: "No", "Yes", or "Only on executables". An older "Only on Executables" is accepted too.</summary>
    public string FileHashes
    {
        get => _fileHashes;
        set => _fileHashes = string.Equals(value, "Only on Executables", StringComparison.OrdinalIgnoreCase) ? "Only on executables" : value;
    }
    private string _fileHashes = "Only on executables";

    /// <summary>Old on/off setting, read only so a stored "off" carries over to <see cref="FileHashes"/>. Never written.</summary>
    [System.Text.Json.Serialization.JsonIgnore(Condition = System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingNull)]
    public bool? ShowFileHashes
    {
        get => null;
        set { if (value == false) FileHashes = "No"; }
    }

    /// <summary>Files larger than this many MB get no hashes (hashing a huge file takes long). 0 = no limit.</summary>
    public int HashMaxSizeMb { get; set; } = 500;

    /// <summary>How to display textual/JSON metadata: "None", "Formatted", "Raw data", or "Both formatted and raw data". An older "Both Formatted and Raw Data" is accepted too.</summary>
    public string TextualDataDisplay
    {
        get => _textualDataDisplay;
        set => _textualDataDisplay = string.Equals(value, "Both Formatted and Raw Data", StringComparison.OrdinalIgnoreCase) ? "Both formatted and raw data" : value;
    }
    private string _textualDataDisplay = "Formatted";

    /// <summary>Whether to render values starting with http:// or https:// as clickable hyperlinks.</summary>
    public bool WebLinksClickable { get; set; } = true;

    /// <summary>Whether to warn when the file content doesn't match its extension (e.g. an MP4 file named .mkv).</summary>
    public bool WarnWrongExtension { get; set; } = true;

    /// <summary>Max width of the HTML report content area: "Narrow (800px)", "Normal (1100px)", "Wide (1400px)", "Very wide (1800px)", "Full width", "Custom".</summary>
    public string ContentMaxWidth { get; set; } = "Normal (1100px)";

    /// <summary>Numeric part of the custom content width (e.g. "1200").</summary>
    public string CustomContentWidth { get; set; } = "1200";

    /// <summary>Unit for the custom content width: "px" or "%".</summary>
    public string CustomContentWidthUnit { get; set; } = "px";

    /// <summary>Whether to look for a newer version on GitHub when the program starts (shows "New version available" in the menu bar).</summary>
    public bool CheckForUpdatesOnStartup { get; set; } = true;

    /// <summary>Application window color scheme: "Light", "Dark", or "System".</summary>
    public string AppStyle { get; set; } = "System";

    /// <summary>Color scheme of the HTML report: "Light", "Dark", or "System" (follows the browser/Windows).</summary>
    public string ReportStyle { get; set; } = "Light";
}
