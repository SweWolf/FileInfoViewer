using System.Globalization;
using System.Reflection;
using System.Text;
using System.Text.Json;
using System.Text.RegularExpressions;
using System.Web;
using FileInfoViewer.Models;
using FileInfoViewer.Services;

namespace FileInfoViewer.Services;

public static class HtmlReportGenerator
{
    public static string Generate(FileInfoModel model)
    {
        var tempFile = Path.Combine(Path.GetTempPath(), $"FileInfoViewer_{Path.GetRandomFileName()}.html");
        var html = BuildHtml(model);
        File.WriteAllText(tempFile, html, Encoding.UTF8);
        return tempFile;
    }

    private static readonly Lazy<string> FaviconData = new(BuildFaviconData);

    private static string FaviconLink() =>
        FaviconData.Value.Length == 0 ? "" : $"<link rel=\"icon\" type=\"image/png\" href=\"{FaviconData.Value}\">";

    // The app's own icon, scaled down to 64x64 and inlined as a data URI (the embedded PNG is 1.2 MB).
    private static string BuildFaviconData()
    {
        try
        {
            using var stream = Assembly.GetExecutingAssembly()
                .GetManifestResourceStream("FileInfoViewer.Resources.FileInfoViewer.png");
            if (stream == null) return "";
            using var src = new System.Drawing.Bitmap(stream);
            using var small = new System.Drawing.Bitmap(64, 64);
            using (var g = System.Drawing.Graphics.FromImage(small))
            {
                g.InterpolationMode = System.Drawing.Drawing2D.InterpolationMode.HighQualityBicubic;
                g.DrawImage(src, 0, 0, 64, 64);
            }
            using var ms = new MemoryStream();
            small.Save(ms, System.Drawing.Imaging.ImageFormat.Png);
            return "data:image/png;base64," + Convert.ToBase64String(ms.ToArray());
        }
        catch { return ""; }
    }

    // Dark color scheme for the report. The report's own inline styles (colors written into the HTML) are overridden
    // with attribute selectors, so the generator code doesn't need a second set of colors.
    private const string DarkCss = """
  body { background: #14161c; color: #d8dce6; color-scheme: dark; }
  .card { background: #1d2029; box-shadow: 0 2px 12px rgba(0,0,0,.5); }
  .card-header { background: #232733; border-bottom-color: #343a4a; color: #c4cada; }
  .card-header .badge { background: #3a5a9a; }
  td { border-bottom-color: #2a2f3c; }
  td:first-child { color: #9aa3b8; }
  td:last-child { color: #d8dce6; }
  tr:hover td { background: #242938; }
  .hash { color: #7fb3e6; }
  .attr-chip { background: #243656; color: #8ab4f8; }
  .warn-chip { background: #4a3d12; color: #f0c860; }
  .more-tags { border-top-color: #2a2f3c; }
  .more-tags summary, .inline-more summary { color: #8ab4f8; }
  .more-tags summary:hover { background: #242938; }
  .more-tags[open] summary { border-bottom-color: #2a2f3c; }
  .size-big { color: #8ab4f8; }
  .copy-btn { border-color: #444b5e; color: #8a92a8; }
  .copy-btn:hover { background: #243656; color: #8ab4f8; border-color: #4a6aa0; }
  .json-block { background: #181b23; border-color: #343a4a; color: #d0d5e2; }
  .jk { color: #c792ea; } .js { color: #8fc7e8; } .jn { color: #f28b82; }
  .jb { color: #82aaff; } .jz { color: #8a92a8; }
  a { color: #8ab4f8; }
  [style*="border-top:1px solid #e8eaf0"] { border-top-color: #343a4a !important; }
  [style*="border-bottom:1px solid #f0f2f5"] { border-bottom-color: #2a2f3c !important; }
  [style*="background:#fafbff"] { background: #232733 !important; }
  [style*="color:#666"] { color: #9aa3b8 !important; }
  [style*="color:#222"], [style*="color:#333"] { color: #d8dce6 !important; }
  [style*="color:#888"], [style*="color:#999"] { color: #8a92a8 !important; }
""";

    // "Dark" always, "System" only when the browser or Windows is in dark mode, anything else (Light) adds nothing.
    private static string ThemeCss(string style, string darkCss) => style switch
    {
        "Dark"   => darkCss,
        "System" => "@media (prefers-color-scheme: dark) {" + Environment.NewLine + darkCss + "}",
        _        => "",
    };

    private static string BuildHtml(FileInfoModel model)
    {
        var sb = new StringBuilder();
        var icon = GetFileIcon(model.Extension);
        var localCreated = model.CreatedUtc.ToLocalTime();
        var localModified = model.ModifiedUtc.ToLocalTime();
        var localAccessed = model.AccessedUtc.ToLocalTime();
        var settings     = SettingsService.Current;
        var dtf          = CultureInfo.CurrentCulture.DateTimeFormat;
        var tsFmt        = dtf.ShortDatePattern + " " + (settings.ShowSeconds ? dtf.LongTimePattern : dtf.ShortTimePattern);
        var copyDisplay  = settings.CopyButtonDisplay; // "No", "Yes", "Yes on hover over"
        var showOwner    = settings.ShowOwner;
        var showAttribs  = settings.ShowFileAttributes;
        var showHashes   = settings.FileHashes != "No";
        var tzDisplay    = settings.TimeZoneDisplay;
        var contentWidth = settings.ContentMaxWidth switch {
            "Narrow (800px)"    => "800px",
            "Wide (1400px)"     => "1400px",
            "Very wide (1800px)"=> "1800px",
            "Full width"        => "100%",
            "Custom"            => ResolveCustomWidth(settings.CustomContentWidth, settings.CustomContentWidthUnit),
            _                   => "1100px",
        };

        sb.AppendLine($$"""
<!DOCTYPE html>
<html lang="en">
<head>
<meta charset="UTF-8">
<meta name="viewport" content="width=device-width, initial-scale=1.0">
<meta name="generator" content="FileInfoViewer v{{Assembly.GetExecutingAssembly().GetName().Version?.ToString(3) ?? "1.0.0"}} — {{DateTime.Now:yyyy-MM-dd HH:mm:ss}}">
<title>File Info: {{H(model.FileName)}}</title>
{{FaviconLink()}}
<style>
  * { box-sizing: border-box; margin: 0; padding: 0; }
  body { font-family: 'Segoe UI', system-ui, sans-serif; background: #f0f2f5; color: #1a1a2e; line-height: 1.6; }
  .header { background: linear-gradient(135deg, #1a1a2e 0%, #16213e 50%, #0f3460 100%);
            color: #fff; padding: 2rem 2.5rem; display: flex; align-items: center; gap: 1.5rem; }
  .header .icon { font-size: 3rem; }
  .header h1 { font-size: 1.8rem; font-weight: 600; word-break: break-all; }
  .header .subtitle { font-size: 0.9rem; opacity: 0.75; margin-top: 0.2rem; word-break: break-all; }
  .content { max-width: {{contentWidth}}; margin: 2rem auto; padding: 0 1.5rem 3rem; }
  .card { background: #fff; border-radius: 12px; box-shadow: 0 2px 12px rgba(0,0,0,.07);
          margin-bottom: 1.5rem; overflow: hidden; }
  .card-header { background: #f8f9fc; border-bottom: 1px solid #e8eaf0; padding: 0.9rem 1.4rem;
                 font-weight: 600; font-size: 0.95rem; color: #444; display: flex; align-items: center; gap: 0.5rem; }
  .card-header .badge { background: #0f3460; color: #fff; border-radius: 999px;
                        font-size: 0.75rem; padding: 0.1rem 0.6rem; }
  table { width: 100%; border-collapse: collapse; }
  td { padding: 0.65rem 1.4rem; font-size: 0.9rem; border-bottom: 1px solid #f0f2f5; vertical-align: top; }
  td:first-child { width: 200px; color: #666; font-weight: 500; white-space: nowrap; }
  td:last-child { color: #222; word-break: break-all; }
  tr:last-child td { border-bottom: none; }
  tr:hover td { background: #fafbff; }
  .hash { font-family: 'Consolas', 'Courier New', monospace; font-size: 0.82rem; color: #2c5f8a;
          word-break: break-all; }
  .attr-chip { display: inline-block; background: #e8f0fe; color: #1a73e8; border-radius: 999px;
               font-size: 0.78rem; padding: 0.15rem 0.7rem; margin: 0.15rem; font-weight: 500; }
  .warn-chip { background: #fff3cd; color: #856404; }
  .section-grid { display: grid; grid-template-columns: 1fr 1fr; gap: 1.5rem; }
  @media (max-width: 700px) { .section-grid { grid-template-columns: 1fr; } td:first-child { width: auto; } }
  .tag-table { table-layout: fixed; }
  .tag-table td:first-child { width: 34%; white-space: normal; overflow-wrap: anywhere; font-family: 'Consolas', monospace; font-size: 0.82rem; }
  .tag-table td:last-child { overflow-wrap: anywhere; word-break: normal; }
  .more-tags { border-top: 1px solid #f0f2f5; }
  .more-tags summary { padding: 0.6rem 1.4rem; font-size: 0.85rem; color: #1a73e8; cursor: pointer; }
  .more-tags summary:hover { background: #fafbff; }
  .more-tags[open] summary { border-bottom: 1px solid #f0f2f5; }
  .inline-more { margin-top: .2rem; }
  .inline-more summary { color: #1a73e8; cursor: pointer; font-size: .85rem; }
  .inline-more[open] summary { margin-bottom: .2rem; }
  .size-big { font-size: 1.2rem; font-weight: 700; color: #0f3460; }
  .copy-btn { background: none; border: 1px solid #ddd; border-radius: 4px; cursor: pointer;
              font-size: .75rem; padding: .1rem .35rem; margin-left: .5rem; color: #aaa;
              vertical-align: middle; transition: opacity .15s, color .15s, background .15s; }
  .copy-btn:hover { background: #e8f0fe; color: #1a73e8; border-color: #aac4f0; }
  .copy-hover { opacity: 0; }
  tr:hover .copy-hover { opacity: 1; }
  .hover-parent:hover .copy-hover { opacity: 1; }
  .json-block { background: #f8f9fc; border: 1px solid #e0e4ef; border-radius: 6px;
                padding: .75rem 1rem; font-family: 'Consolas','Courier New',monospace;
                font-size: .82rem; line-height: 1.55; white-space: pre-wrap; word-break: break-word;
                max-height: 420px; overflow-y: auto; color: #333; display: block; margin: .1rem 0; }
  .jk { color: #7b2fbe; } .js { color: #1a5276; } .jn { color: #c0392b; }
  .jb { color: #1565c0; } .jz { color: #999; }
{{ThemeCss(settings.ReportStyle, DarkCss)}}
</style>
<script>
function copyFileName(btn) {
  navigator.clipboard.writeText(btn.dataset.copy).then(() => {
    var orig = btn.textContent;
    btn.textContent = '✓';
    btn.style.color = '#0a8a50';
    setTimeout(function() { btn.textContent = orig; btn.style.color = ''; }, 1500);
  });
}
var webLinksClickable={{(settings.WebLinksClickable?"true":"false")}};
function esc(s){return s.replace(/&/g,'&amp;').replace(/</g,'&lt;').replace(/>/g,'&gt;');}
function decodeUni(s){return s.replace(/\\u([0-9a-fA-F]{4})/g,function(_,h){return String.fromCharCode(parseInt(h,16));});}
function trimUrl(u){for(;;){if(!u.length)break;var l=u[u.length-1];if(l==='.'||l===','||l===';'||l===':'){u=u.slice(0,-1);continue;}if(l===')'){var a=(u.match(/\(/g)||[]).length,b=(u.match(/\)/g)||[]).length;if(b>a){u=u.slice(0,-1);continue;} }if(l===']'){var c=(u.match(/\[/g)||[]).length,d=(u.match(/\]/g)||[]).length;if(d>c){u=u.slice(0,-1);continue;} }break;}return u;}
function linkifyInStr(raw){var re=/(https?:\/\/[^\s"\\]+)/g,out='',last=0,m;while((m=re.exec(raw))!==null){out+=esc(raw.slice(last,m.index));var u=trimUrl(m[1]);out+='<a href="'+esc(u)+'" target="_blank" rel="noopener noreferrer">'+esc(u)+'</a>'+esc(m[1].slice(u.length));last=m.index+m[0].length;}return out+esc(raw.slice(last));}
function highlightJson(el){
  var t=el.textContent; el._raw=t;
  el.innerHTML=t.replace(/("(?:\\u[0-9a-fA-F]{4}|\\[^u]|[^\\"])*"(\s*:)?|\b(?:true|false)\b|\bnull\b|-?\d+(?:\.\d*)?(?:[eE][+\-]?\d+)?)/g,function(m){
    if(/^"/.test(m)){if(/:$/.test(m)){var ki=decodeUni(m.slice(1,m.length-2));return'<span class="jk">"'+esc(ki)+'":</span>';}var inner=decodeUni(m.slice(1,m.length-1));return'<span class="js">"'+(webLinksClickable?linkifyInStr(inner):esc(inner))+'"</span>';}
    if(m==='true'||m==='false')return'<span class="jb">'+m+'</span>';
    if(m==='null')return'<span class="jz">'+m+'</span>';
    return'<span class="jn">'+m+'</span>';
  });
}
document.addEventListener('DOMContentLoaded',function(){document.querySelectorAll('.json-block').forEach(highlightJson);});
function openJsonView(btn){
  var blk=btn.parentNode.querySelector('.json-block'); if(!blk||blk._raw==null)return;
  var tr=btn.closest('tr'); var title=tr&&tr.firstElementChild?tr.firstElementChild.textContent.trim():'JSON';
  var data='var DATA_TEXT='+JSON.stringify(blk._raw).replace(/</g,'\\u003c')+';var TITLE='+JSON.stringify(title).replace(/</g,'\\u003c')+';';
  var html=document.getElementById('viewer-tpl').innerHTML.replace('/*DATA*/',function(){return data;});
  window.open(URL.createObjectURL(new Blob([html],{type:'text/html'})),'_blank');
}
</script>
</head>
<body>
<template id="viewer-tpl">{{JsonViewerPage.Template.Replace("/*THEME*/", ThemeCss(settings.ReportStyle, JsonViewerPage.DarkCss))}}</template>
<div class="header">
  <div class="icon">{{icon}}</div>
  <div>
    <h1>{{H(model.FileName)}}</h1>
    <div class="subtitle">{{H(model.FullPath)}}</div>
  </div>
</div>
<div class="content">
""");

        // Basic info + timestamps side by side
        sb.AppendLine("""<div class="section-grid">""");

        // Basic info card
        sb.AppendLine("""
  <div class="card">
    <div class="card-header">📄 Basic information</div>
    <table>
""");
        Row(sb, "File name", H(model.FileName) + CopyBtn(model.FileName, copyDisplay), raw: true);
        Row(sb, "Extension", string.IsNullOrEmpty(model.Extension) ? "(none)" : model.Extension);
        Row(sb, "Directory", H(model.DirectoryPath) + CopyBtn(model.DirectoryPath, copyDisplay), raw: true);
        Row(sb, "Size", $"""<span class="size-big">{H(model.SizeFormatted)}</span> &nbsp;<span style="color:#999;font-size:.85rem;">({model.SizeBytes:N0} bytes)</span>""", raw: true);
        Row(sb, "MIME type", model.MimeType);
        if (showOwner) Row(sb, "Owner", model.Owner);
        sb.AppendLine("    </table></div>");

        // Timestamps card
        sb.AppendLine("""
  <div class="card">
    <div class="card-header">🕐 Timestamps</div>
    <table>
""");
        // Taken: the camera's own clock (EXIF has no time zone unless OffsetTimeOriginal exists)
        if (model.TakenLocal is { } taken)
        {
            var offText = model.TakenOffset is { } o
                ? $" (UTC{(o < TimeSpan.Zero ? "-" : "+")}{Math.Abs(o.Hours):00}:{Math.Abs(o.Minutes):00})" : "";
            Row(sb, "Taken", taken.ToString(tsFmt) + offText);
            if (model.TakenOffset is { } off && (tzDisplay == "UTC" || tzDisplay == "Both"))
                Row(sb, "Taken (UTC)", (taken - off).ToString(tsFmt));
        }
        if (tzDisplay == "Local" || tzDisplay == "Both")
        {
            Row(sb, "Created",  localCreated.ToString(tsFmt));
            Row(sb, "Modified", localModified.ToString(tsFmt));
            Row(sb, "Accessed", localAccessed.ToString(tsFmt));
        }
        if (tzDisplay == "UTC" || tzDisplay == "Both")
        {
            Row(sb, "Created (UTC)",  model.CreatedUtc.ToString(tsFmt));
            Row(sb, "Modified (UTC)", model.ModifiedUtc.ToString(tsFmt));
            Row(sb, "Accessed (UTC)", model.AccessedUtc.ToString(tsFmt));
        }
        sb.AppendLine("    </table></div>");

        sb.AppendLine("</div>"); // end section-grid

        // Wrong-extension warning: shown here near the top as well as in the Warnings card at the bottom
        if (model.ExtensionWarning != null)
        {
            sb.AppendLine("""<div class="card"><div class="card-header">⚠️ Warning</div><div style="padding:1rem 1.4rem">""");
            sb.AppendLine($"""<span class="attr-chip warn-chip">{H(model.ExtensionWarning)}</span>""");
            sb.AppendLine("</div></div>");
        }

        // Attributes card
        if (showAttribs && !string.IsNullOrEmpty(model.FileAttributes))
        {
            sb.AppendLine("""<div class="card"><div class="card-header">🏷️ File attributes</div><div style="padding:1rem 1.4rem">""");
            foreach (var attr in model.FileAttributes.Split(',', StringSplitOptions.TrimEntries))
                sb.Append($"""<span class="attr-chip">{H(attr)}</span>""");
            sb.AppendLine("</div></div>");
        }

        // Mark of the Web card (only when the file has one)
        if (settings.ShowMarkOfTheWeb && model.WebOrigin is { } web)
        {
            sb.AppendLine("""
<div class="card">
  <div class="card-header">🌐 Mark of the Web</div>
  <table>
""");
            if (web.ZoneText != null) Row(sb, "Zone", web.ZoneText);
            // "about:internet" is a placeholder some programs write when they don't know the address: no information
            if (web.HostUrl != null && !web.HostUrl.Trim().Equals("about:internet", StringComparison.OrdinalIgnoreCase)) Row(sb, "Downloaded From", WebAddress(web.HostUrl) + CopyBtn(web.HostUrl, copyDisplay), raw: true);
            if (web.ReferrerUrl != null) Row(sb, "Referrer page", WebAddress(web.ReferrerUrl) + CopyBtn(web.ReferrerUrl, copyDisplay), raw: true);
            foreach (var (key, value) in web.Extra)
                Row(sb, key, WebAddress(value) + CopyBtn(value, copyDisplay), raw: true);
            sb.AppendLine("  </table></div>");
        }

        // Hashes card
        if (showHashes && (!string.IsNullOrEmpty(model.Md5) || !string.IsNullOrEmpty(model.Sha256)))
        {
            sb.AppendLine("""
<div class="card">
  <div class="card-header">🔑 File hashes</div>
  <table>
""");
            if (!string.IsNullOrEmpty(model.Md5))
                Row(sb, "MD5", $"""<span class="hash">{model.Md5}</span>""" + CopyBtn(model.Md5, copyDisplay), raw: true);
            if (!string.IsNullOrEmpty(model.Sha1))
                Row(sb, "SHA-1", $"""<span class="hash">{model.Sha1}</span>""" + CopyBtn(model.Sha1, copyDisplay), raw: true);
            if (!string.IsNullOrEmpty(model.Sha256))
                Row(sb, "SHA-256", $"""<span class="hash">{model.Sha256}</span>""" + CopyBtn(model.Sha256, copyDisplay), raw: true);
            sb.AppendLine("  </table></div>");
        }

        // Version info card
        if (model.VersionInfo is { } vi)
        {
            sb.AppendLine("""
<div class="card">
  <div class="card-header">⚙️ Version information</div>
  <table>
""");
            RowIfSet(sb, "Product name", vi.ProductName);
            RowIfSet(sb, "File version", vi.FileVersion);
            RowIfSet(sb, "Product version", vi.ProductVersion);
            RowIfSet(sb, "Company", vi.CompanyName);
            RowIfSet(sb, "Description", vi.FileDescription);
            RowIfSet(sb, "Copyright", vi.Copyright);
            RowIfSet(sb, "Trademarks", vi.LegalTrademarks);
            RowIfSet(sb, "Comments", vi.Comments);
            RowIfSet(sb, "Original filename", vi.OriginalFilename);
            RowIfSet(sb, "Internal name", vi.InternalName);
            RowIfSet(sb, "Private build", vi.PrivateBuild);
            RowIfSet(sb, "Special build", vi.SpecialBuild);
            RowIfSet(sb, "Language", vi.Language);
            Row(sb, "Is debug", vi.IsDebug ? "Yes" : "No");
            Row(sb, "Is pre-release", vi.IsPreRelease ? "Yes" : "No");
            Row(sb, "Is patched", vi.IsPatched ? "Yes" : "No");
            sb.AppendLine("  </table></div>");
        }

        // Assembly info card
        if (model.AssemblyInfo is { } ai)
        {
            sb.AppendLine("""
<div class="card">
  <div class="card-header">🔧 .NET assembly information</div>
  <table>
""");
            RowIfSet(sb, "Assembly version", ai.AssemblyVersion);
            RowIfSet(sb, "Target framework", ai.TargetFramework);
            RowIfSet(sb, "Architecture", ai.Architecture);
            Row(sb, "Is managed", ai.IsManaged ? "Yes" : "No");
            if (ai.ReferencedAssemblies.Count > 0)
                Row(sb, $"Referenced assemblies ({ai.ReferencedAssemblies.Count})", ReferenceList(ai.ReferencedAssemblies, copyDisplay), raw: true);
            sb.AppendLine("  </table></div>");
        }

        // Image info card
        if (model.ImageInfo is { } img)
        {
            sb.AppendLine("""
<div class="card">
  <div class="card-header">🖼️ Image information</div>
  <table>
""");
            if (img.IsVector)
            {
                if (img.Width > 0)
                    Row(sb, "Dimensions", $"{img.Width} × {img.Height} pixels (scalable)");
            }
            else
            {
                Row(sb, "Dimensions", $"{img.Width} × {img.Height} pixels");
                if (!string.IsNullOrEmpty(img.PixelFormat)) // not set for WebP/HEIC/AVIF (no GDI+ decoder)
                {
                    Row(sb, "DPI", $"{img.HorizontalDpi:F1} × {img.VerticalDpi:F1}");
                    Row(sb, "Pixel format", img.PixelFormat);
                    Row(sb, "Bit depth", img.BitDepth.ToString());
                }
                Row(sb, "Megapixels", $"{img.Width * (long)img.Height / 1_000_000.0:F2} MP");
            }
            foreach (var (key, value) in img.FormatDetails)
                Row(sb, key, value);
            sb.AppendLine("  </table>");

            var textualMode = SettingsService.Current.TextualDataDisplay;
            var showRaw       = textualMode is "Raw data" or "Both formatted and raw data";
            var showFormatted = textualMode is "Formatted" or "Both formatted and raw data";

            var allExif = img.ExifTags
                .Where(kv => showRaw || !kv.Key.StartsWith("PNG-tEXt", StringComparison.OrdinalIgnoreCase))
                .OrderBy(kv => kv.Key)
                .ToList();

            // Bulk tags nobody reads (Lightroom saved-settings snapshots, local-adjustment masks,
            // unknown DNG tags, strip/tile offsets) go in a collapsed section.
            var exifEntries = allExif.Where(kv => !IsNoiseTag(kv.Key)).ToList();
            var noiseTags = allExif.Where(kv => IsNoiseTag(kv.Key))
                .ToDictionary(kv => kv.Key, kv => kv.Value);

            if (exifEntries.Count > 0)
            {
                sb.AppendLine($"""  <div class="card-header" style="border-top:1px solid #e8eaf0">📷 EXIF / metadata</div><table class="tag-table">""");
                foreach (var (key, value) in exifEntries)
                {
                    var jsonHtml = TryRenderJson(value, copyDisplay);
                    if (jsonHtml != null)
                        Row(sb, key, jsonHtml, raw: true);
                    else
                        Row(sb, key, SmartFormatTagValue(key, value) + CopyBtn(value, copyDisplay), raw: true);
                }
                sb.AppendLine("  </table>");
            }
            MoreTagsSection(sb, noiseTags, copyDisplay);

            if (showFormatted && img.PngTextChunks.Count > 0)
            {
                sb.AppendLine($"""  <div class="card-header" style="border-top:1px solid #e8eaf0">📝 PNG text chunks</div><table class="tag-table">""");
                foreach (var (keyword, text) in img.PngTextChunks.OrderBy(x => x.Key))
                {
                    var jsonHtml = TryRenderJson(text, copyDisplay);
                    if (jsonHtml != null)
                        Row(sb, keyword, jsonHtml, raw: true);
                    else
                        Row(sb, keyword, MaybeLinkify(text) + CopyBtn(text, copyDisplay), raw: true);
                }
                sb.AppendLine("  </table>");
            }

            sb.AppendLine("</div>");
        }

        // AI origin card: only the unsigned XMP tag is there (no Content Credentials)
        if (model.AiSourceType is { } aiType)
        {
            sb.AppendLine("""
<div class="card">
  <div class="card-header">🤖 AI origin</div>
  <table>
""");
            Row(sb, "Origin", """<span class="attr-chip warn-chip">AI-generated</span>""", raw: true);
            Row(sb, "Digital source type", aiType);
            Row(sb, "Verification", "Not signed. The image's XMP metadata says so, but anyone can add or remove that tag.");
            sb.AppendLine("  </table></div>");
        }

        // AIGC label card (Chinese AI services)
        if (model.AigcLabel is { } aigc)
        {
            sb.AppendLine("""
<div class="card">
  <div class="card-header">🤖 AI origin (AIGC label)</div>
  <table>
""");
            Row(sb, "Origin", $"""<span class="attr-chip warn-chip">{H(aigc.LabelText)}</span>""", raw: true);
            foreach (var (key, value) in aigc.Fields.Where(f => f.Key != "Label"))
                Row(sb, key, value);
            Row(sb, "Verification", "Not checked. This is the label the AI service wrote into the file; anyone can remove or change it.");
            sb.AppendLine("  </table></div>");
        }

        // Content Credentials (C2PA) card: its own group, after the image information
        if (model.ContentCredentials is { } c2pa)
        {
            sb.AppendLine("""
<div class="card">
  <div class="card-header">🔏 Content credentials (C2PA)</div>
  <table>
""");
            if (c2pa.IsAiGenerated)
                Row(sb, "Origin", """<span class="attr-chip warn-chip">AI-generated</span>""", raw: true);
            foreach (var (key, value) in c2pa.Summary)
                Row(sb, key, value);
            if (c2pa.Actions.Count > 0)
                Row(sb, "Actions", string.Join("<br>", c2pa.Actions.Select(H)), raw: true);
            if (c2pa.OtherAssertions.Count > 0)
                Row(sb, "Also contains", string.Join("<br>", c2pa.OtherAssertions.Select(H)), raw: true);
            Row(sb, "Verification", "Not checked. This is what the file claims; the signature itself is not verified here.");
            sb.AppendLine("  </table></div>");
        }

        // Text info card
        if (model.TextInfo is { } ti)
        {
            sb.AppendLine("""
<div class="card">
  <div class="card-header">📝 Text file statistics</div>
  <table>
""");
            Row(sb, "Lines", $"{ti.LineCount:N0}");
            Row(sb, "Words", $"{ti.WordCount:N0}");
            Row(sb, "Characters", $"{ti.CharCount:N0}");
            Row(sb, "Encoding", ti.DetectedEncoding);
            Row(sb, "BOM present", ti.HasBom ? "Yes" : "No");
            sb.AppendLine("  </table></div>");
        }

        // Audio info card
        if (model.AudioInfo is { } aud)
        {
            sb.AppendLine("""
<div class="card">
  <div class="card-header">🎵 Audio information</div>
  <table>
""");
            RowIfSetCopy(sb, "Title",   aud.Title,   copyDisplay);
            RowIfSetCopy(sb, "Artist",  aud.Artist,  copyDisplay);
            RowIfSet(sb, "Album artist", aud.AlbumArtist);
            RowIfSet(sb, "Album", aud.Album);
            RowIfSet(sb, "Year", aud.Year);
            RowIfSet(sb, "Track number", aud.TrackNumber);
            RowIfSet(sb, "Genre", aud.Genre);
            RowIfSet(sb, "Composer", aud.Composer);
            RowIfSetCopy(sb, "Comment", aud.Comment, copyDisplay);
            AudioSourceRow(sb, aud.AudioSourceUrl, copyDisplay);
            RowIfSet(sb, "Duration", aud.Duration);
            RowIfSet(sb, "Container", aud.Container);
            RowIfSet(sb, "Encoding", aud.Encoding);
            RowIfSet(sb, "Bit rate", aud.BitRate);
            RowIfSet(sb, "Sample rate", aud.SampleRate);
            RowIfSet(sb, "Channels", aud.Channels);
            RowIfSet(sb, "Bit depth", aud.BitDepth);
            RowIfSet(sb, "Software", aud.Software);
            sb.AppendLine("  </table>");

            if (aud.HasCoverArt && aud.CoverArtBase64 != null)
            {
                var altText = string.IsNullOrWhiteSpace(aud.CoverArtDescription) ? "Cover art" : H(aud.CoverArtDescription);
                sb.AppendLine($$"""
  <div class="card-header" style="border-top:1px solid #e8eaf0">🖼️ Cover art</div>
  <div style="padding:1.2rem 1.4rem;display:flex;align-items:flex-start;gap:1.4rem">
    <img src="data:{{aud.CoverArtMimeType}};base64,{{aud.CoverArtBase64}}"
         alt="{{altText}}"
         style="max-width:220px;max-height:220px;border-radius:8px;box-shadow:0 2px 10px rgba(0,0,0,.18);object-fit:contain;flex-shrink:0" />
    <table style="border-collapse:collapse;font-size:.88rem;align-self:center">
      <tr><td style="color:#666;font-weight:500;padding:0.3rem 1rem 0.3rem 0;white-space:nowrap">Picture MIME Type</td><td style="color:#222">{{H(aud.CoverArtMimeType)}}</td></tr>
      <tr><td style="color:#666;font-weight:500;padding:0.3rem 1rem 0.3rem 0;white-space:nowrap">Picture Type</td><td style="color:#222">{{H(aud.CoverArtPictureType)}}</td></tr>
      <tr><td style="color:#666;font-weight:500;padding:0.3rem 1rem 0.3rem 0;white-space:nowrap">Picture Description</td><td style="color:#222">{{H(aud.CoverArtDescription)}}</td></tr>
    </table>
  </div>
""");
            }

            if (!string.IsNullOrWhiteSpace(aud.Lyrics))
            {
                sb.AppendLine("""  <div class="hover-parent">""");
                sb.AppendLine($"""    <div class="card-header" style="border-top:1px solid #e8eaf0">🎤 Lyrics{CopyBtn(aud.Lyrics, copyDisplay)}</div>""");
                sb.AppendLine($"""    <div style="padding:1rem 1.4rem;white-space:pre-wrap;font-size:.9rem;line-height:1.8;color:#333">{H(aud.Lyrics)}</div>""");
                sb.AppendLine("""  </div>""");
            }

            if (aud.AllTags.Count > 0 || aud.MoreTags.Count > 0)
            {
                sb.AppendLine($"""  <div class="card-header" style="border-top:1px solid #e8eaf0">🏷️ All metadata tags</div><table class="tag-table">""");
                foreach (var (key, value) in aud.AllTags.OrderBy(x => x.Key))
                    Row(sb, key, SmartFormatTagValue(key, value) + CopyBtn(value, copyDisplay), raw: true);
                sb.AppendLine("  </table>");
                MoreTagsSection(sb, aud.MoreTags, copyDisplay);
            }

            sb.AppendLine("</div>");
        }

        // Video info card
        if (model.VideoInfo is { } vid)
        {
            sb.AppendLine("""
<div class="card">
  <div class="card-header">🎬 Video information</div>
""");
            // Description group (matches Windows Explorer Details tab)
            bool hasDesc = !string.IsNullOrEmpty(vid.Title) || !string.IsNullOrEmpty(vid.Subject)
                        || !string.IsNullOrEmpty(vid.Comment) || !string.IsNullOrEmpty(vid.Tags)
                        || !string.IsNullOrEmpty(vid.Rating) || !string.IsNullOrEmpty(vid.AudioSourceUrl);
            if (hasDesc)
            {
                sb.AppendLine("""  <div class="card-header" style="font-size:.82rem;color:#888;padding:.4rem 1.4rem;background:#fafbff;border-bottom:1px solid #f0f2f5">Description</div><table>""");
                RowIfSetCopy(sb, "Title",    vid.Title,   copyDisplay);
                RowIfSet(sb, "Subtitle", vid.Subject);
                RowJsonOrCopy(sb, "Comment",  vid.Comment, copyDisplay);
                AudioSourceRow(sb, vid.AudioSourceUrl, copyDisplay);
                RowIfSetCopy(sb, "Tags",     vid.Tags,    copyDisplay);
                RowIfSet(sb, "Rating",   vid.Rating);
                sb.AppendLine("  </table>");
            }

            // Video group
            bool hasVideo = !string.IsNullOrEmpty(vid.Duration) || vid.Width > 0 || !string.IsNullOrEmpty(vid.FrameRate)
                         || !string.IsNullOrEmpty(vid.DataRate) || !string.IsNullOrEmpty(vid.TotalBitrate)
                         || !string.IsNullOrEmpty(vid.VideoCodec) || vid.MediaCreated != null
                         || !string.IsNullOrEmpty(vid.Container);
            if (hasVideo)
            {
                sb.AppendLine("""  <div class="card-header" style="font-size:.82rem;color:#888;padding:.4rem 1.4rem;background:#fafbff;border-top:1px solid #e8eaf0;border-bottom:1px solid #f0f2f5">Video</div><table>""");
                // As stored: meant to be UTC, but many cameras write their local time
                if (vid.MediaCreated is { } mediaCreated)
                    Row(sb, "Media created", mediaCreated.ToString(tsFmt));
                RowIfSet(sb, "Length",       vid.Duration);
                if (vid.Width > 0 && vid.Height > 0)
                    Row(sb, "Frame size", $"{vid.Width} × {vid.Height}");
                if (vid.Rotation != 0)
                    Row(sb, "Rotation", $"{vid.Rotation}°");
                RowIfSet(sb, "Frame rate",    vid.FrameRate);
                RowIfSet(sb, "Data rate",     vid.DataRate);
                RowIfSet(sb, "Total bitrate", vid.TotalBitrate);
                RowIfSet(sb, "Codec",         vid.VideoCodec);
                RowIfSet(sb, "Container",     vid.Container);
                if (vid.ChaptersKnown)
                    Row(sb, "Has chapters", vid.Chapters.Count > 0 ? $"Yes ({vid.Chapters.Count})" : "No");
                sb.AppendLine("  </table>");
            }

            // The chapter list is collapsed (same arrow as the technical tags)
            if (vid.Chapters.Count > 0)
            {
                var noun = vid.Chapters.Count == 1 ? "chapter" : "chapters";
                sb.AppendLine($"""  <details class="more-tags"><summary>Show {vid.Chapters.Count} {noun}</summary><table class="tag-table">""");
                int n = 1;
                foreach (var ch in vid.Chapters)
                {
                    var at = ch.Start.TotalHours >= 1 ? ch.Start.ToString(@"h\:mm\:ss") : ch.Start.ToString(@"m\:ss");
                    Row(sb, $"#{n++}  {at}", string.IsNullOrWhiteSpace(ch.Title) ? "(no title)" : ch.Title);
                }
                sb.AppendLine("  </table></details>");
            }

            // Audio group
            bool hasAudio = !string.IsNullOrEmpty(vid.AudioBitrate) || !string.IsNullOrEmpty(vid.AudioChannels)
                         || !string.IsNullOrEmpty(vid.AudioSampleRate);
            if (hasAudio)
            {
                sb.AppendLine("""  <div class="card-header" style="font-size:.82rem;color:#888;padding:.4rem 1.4rem;background:#fafbff;border-top:1px solid #e8eaf0;border-bottom:1px solid #f0f2f5">Audio</div><table>""");
                RowIfSet(sb, "Bit rate",         vid.AudioBitrate);
                RowIfSet(sb, "Channels",         vid.AudioChannels);
                RowIfSet(sb, "Audio sample rate", vid.AudioSampleRate);
                sb.AppendLine("  </table>");
            }

            // Extra tags from TagLib# (Creator, Year, Genre, Copyright)
            bool hasExtra = !string.IsNullOrEmpty(vid.Creator) || !string.IsNullOrEmpty(vid.Year)
                         || !string.IsNullOrEmpty(vid.Genre)   || !string.IsNullOrEmpty(vid.Copyright);
            if (hasExtra)
            {
                sb.AppendLine("""  <div class="card-header" style="font-size:.82rem;color:#888;padding:.4rem 1.4rem;background:#fafbff;border-top:1px solid #e8eaf0;border-bottom:1px solid #f0f2f5">Extra</div><table>""");
                RowIfSet(sb, "Creator",   vid.Creator);
                RowIfSet(sb, "Year",      vid.Year);
                RowIfSet(sb, "Genre",     vid.Genre);
                RowIfSet(sb, "Copyright", vid.Copyright);
                sb.AppendLine("  </table>");
            }

            if (vid.Tracks.Count > 0)
            {
                sb.AppendLine("""  <div class="card-header" style="border-top:1px solid #e8eaf0">📼 Embedded tracks</div><table>""");
                foreach (var tr in vid.Tracks.OrderBy(t => t.Number))
                {
                    var codec   = !string.IsNullOrEmpty(tr.CodecName) ? tr.CodecName
                                : string.IsNullOrEmpty(tr.CodecId)   ? ""
                                : MatroskaTrackReader.CodecDisplay(tr.CodecId);
                    var lang    = string.IsNullOrEmpty(tr.Language) ? "" : MatroskaTrackReader.LanguageDisplay(tr.Language);
                    var details = new List<string>();
                    if (!string.IsNullOrEmpty(lang))    details.Add(lang);
                    if (!string.IsNullOrEmpty(tr.Name)) details.Add(tr.Name);
                    if (tr.SampleRate > 0)  details.Add($"{tr.SampleRate / 1000:F1} kHz");
                    if (tr.Channels > 0)    details.Add(tr.Channels == 1 ? "mono" : tr.Channels == 2 ? "stereo" : $"{tr.Channels} ch");
                    if (tr.BitDepth > 0)    details.Add($"{tr.BitDepth}-bit");
                    if (tr.TrackWidth > 0 && tr.TrackHeight > 0) details.Add($"{tr.TrackWidth}×{tr.TrackHeight}");
                    if (tr.IsDefault) details.Add("default");
                    if (tr.IsForced)  details.Add("forced");
                    var badges = string.Join(" · ", details);
                    var label  = $"#{tr.Number} {tr.Type}";
                    var value  = string.IsNullOrEmpty(codec) ? badges : (string.IsNullOrEmpty(badges) ? codec : $"{codec} — {badges}");
                    Row(sb, label, H(value), raw: true);
                }
                sb.AppendLine("  </table>");
            }

            if (vid.HasCoverArt && vid.CoverArtBase64 != null)
            {
                var altText = string.IsNullOrWhiteSpace(vid.CoverArtDescription) ? "Cover art" : H(vid.CoverArtDescription);
                sb.AppendLine($$"""
  <div class="card-header" style="border-top:1px solid #e8eaf0">🖼️ Cover art</div>
  <div style="padding:1.2rem 1.4rem;display:flex;align-items:flex-start;gap:1.4rem">
    <img src="data:{{vid.CoverArtMimeType}};base64,{{vid.CoverArtBase64}}"
         alt="{{altText}}"
         style="max-width:220px;max-height:220px;border-radius:8px;box-shadow:0 2px 10px rgba(0,0,0,.18);object-fit:contain;flex-shrink:0" />
    <table style="border-collapse:collapse;font-size:.88rem;align-self:center">
      <tr><td style="color:#666;font-weight:500;padding:0.3rem 1rem 0.3rem 0;white-space:nowrap">Picture MIME Type</td><td style="color:#222">{{H(vid.CoverArtMimeType)}}</td></tr>
      <tr><td style="color:#666;font-weight:500;padding:0.3rem 1rem 0.3rem 0;white-space:nowrap">Picture Type</td><td style="color:#222">{{H(vid.CoverArtPictureType)}}</td></tr>
      <tr><td style="color:#666;font-weight:500;padding:0.3rem 1rem 0.3rem 0;white-space:nowrap">Picture Description</td><td style="color:#222">{{H(vid.CoverArtDescription)}}</td></tr>
    </table>
  </div>
""");
            }

            if (!string.IsNullOrWhiteSpace(vid.Lyrics))
            {
                sb.AppendLine("""  <div class="hover-parent">""");
                sb.AppendLine($"""    <div class="card-header" style="border-top:1px solid #e8eaf0">🎤 Lyrics{CopyBtn(vid.Lyrics, copyDisplay)}</div>""");
                sb.AppendLine($"""    <div style="padding:1rem 1.4rem;white-space:pre-wrap;font-size:.9rem;line-height:1.8;color:#333">{H(vid.Lyrics)}</div>""");
                sb.AppendLine("""  </div>""");
            }

            if (vid.AllTags.Count > 0 || vid.MoreTags.Count > 0)
            {
                sb.AppendLine($"""  <div class="card-header" style="border-top:1px solid #e8eaf0">🏷️ All metadata tags</div><table class="tag-table">""");
                foreach (var (key, value) in vid.AllTags.OrderBy(x => x.Key))
                {
                    var jsonHtml = TryRenderJson(value, copyDisplay);
                    if (jsonHtml != null)
                        Row(sb, key, jsonHtml, raw: true);
                    else
                        Row(sb, key, SmartFormatTagValue(key, value) + CopyBtn(value, copyDisplay), raw: true);
                }
                sb.AppendLine("  </table>");
                MoreTagsSection(sb, vid.MoreTags, copyDisplay);
            }

            sb.AppendLine("</div>");
        }

        // SQLite info card
        if (model.SqliteInfo is { } sq)
        {
            sb.AppendLine("""
<div class="card">
  <div class="card-header">🗄️ SQLite database</div>
  <table>
""");
            if (!string.IsNullOrEmpty(sq.SqliteVersion)) Row(sb, "SQLite version", sq.SqliteVersion);

            var schemaLine = new List<string>();
            if (sq.TableCount > 0) schemaLine.Add($"{sq.TableCount:N0} table{(sq.TableCount == 1 ? "" : "s")}");
            if (sq.ViewCount  > 0) schemaLine.Add($"{sq.ViewCount:N0} view{(sq.ViewCount == 1 ? "" : "s")}");
            if (sq.IndexCount > 0) schemaLine.Add($"{sq.IndexCount:N0} index{(sq.IndexCount == 1 ? "" : "es")}");
            if (schemaLine.Count > 0) Row(sb, "Schema", string.Join(", ", schemaLine));

            if (sq.PageSizeBytes > 0 && sq.PageCount > 0)
            {
                Row(sb, "Page size",  FormatSize(sq.PageSizeBytes));
                var usedPages = sq.PageCount - sq.FreePageCount;
                var freeStr   = sq.FreePageCount > 0 ? $" ({FormatSize(sq.FreePageCount * sq.PageSizeBytes)} free)" : "";
                Row(sb, "DB size",    $"{FormatSize(usedPages * sq.PageSizeBytes)} used of {FormatSize(sq.PageCount * sq.PageSizeBytes)}{freeStr}");
            }

            if (!string.IsNullOrEmpty(sq.TextEncoding)) Row(sb, "Encoding",     sq.TextEncoding);
            if (!string.IsNullOrEmpty(sq.JournalMode))  Row(sb, "Journal mode", sq.JournalMode);
            if (sq.UserVersion   != 0) Row(sb, "User version",    sq.UserVersion.ToString());
            if (sq.ApplicationId != 0) Row(sb, "Application ID",  $"{sq.ApplicationId} (0x{sq.ApplicationId:X8})");

            sb.AppendLine("  </table>");

            if (sq.Tables.Count > 0)
            {
                var shown  = sq.Tables.Count < sq.TableCount ? sq.Tables.Count : sq.TableCount;
                var header = shown < sq.TableCount
                    ? $"📋 Tables (showing {shown} of {sq.TableCount:N0})"
                    : "📋 Tables";
                sb.AppendLine($"""  <div class="card-header" style="border-top:1px solid #e8eaf0">{header}</div><table class="tag-table">""");
                foreach (var t in sq.Tables)
                {
                    var rowStr = t.RowCountFailed ? "—" : $"{t.RowCount:N0} row{(t.RowCount == 1 ? "" : "s")}";
                    Row(sb, H(t.Name), rowStr, raw: true);
                }
                sb.AppendLine("  </table>");
            }

            sb.AppendLine("</div>");
        }

        // PDF info card
        if (model.PdfInfo is { } pdf)
        {
            sb.AppendLine("""
<div class="card">
  <div class="card-header">📄 PDF information</div>
  <table>
""");
            Row(sb, "Pages", pdf.IsEncrypted ? "Encrypted — cannot read" : pdf.PageCount.ToString("N0"));
            if (!string.IsNullOrEmpty(pdf.PdfVersion)) Row(sb, "Version", pdf.PdfVersion);
            if (pdf.IsEncrypted)
            {
                Row(sb, "Encrypted", "Yes — document is password-protected");
            }
            else
            {
                RowIfSetCopy(sb, "Title",    pdf.Title,    copyDisplay);
                RowIfSetCopy(sb, "Author",   pdf.Author,   copyDisplay);
                RowIfSet(sb, "Subject",      pdf.Subject);
                RowIfSetCopy(sb, "Keywords", pdf.Keywords, copyDisplay);
                RowIfSet(sb, "Creator",      pdf.Creator);
                RowIfSet(sb, "Producer",     pdf.Producer);
                if (pdf.CreationDate.HasValue)
                {
                    var fmt = settings.ShowSeconds ? "yyyy-MM-dd HH:mm:ss" : "yyyy-MM-dd HH:mm";
                    Row(sb, "Created",  pdf.CreationDate.Value.ToString(fmt) + " UTC");
                }
                if (pdf.ModifiedDate.HasValue)
                {
                    var fmt = settings.ShowSeconds ? "yyyy-MM-dd HH:mm:ss" : "yyyy-MM-dd HH:mm";
                    Row(sb, "Modified", pdf.ModifiedDate.Value.ToString(fmt) + " UTC");
                }
            }
            sb.AppendLine("  </table></div>");
        }

        // SID (Commodore 64 music) info card
        if (model.SidInfo is { } sid)
        {
            sb.AppendLine("""
<div class="card">
  <div class="card-header">🎵 SID music information</div>
  <table>
""");
            RowIfSetCopy(sb, "Title", sid.Title, copyDisplay);
            RowIfSet(sb, "Author", sid.Author);
            RowIfSet(sb, "Released", sid.Released);
            Row(sb, "Format", $"{sid.Format} version {sid.Version}" + (sid.Format == "RSID" ? " (needs a real C64 environment)" : ""));
            Row(sb, "Songs", sid.Songs.ToString("N0"));
            Row(sb, "Default song", sid.StartSong.ToString("N0"));
            if (sid.Version >= 2)
            {
                if (sid.Clock != "Unknown") Row(sb, "Video standard", sid.Clock);
                if (sid.SidModel != "Unknown") Row(sb, "SID chip", sid.SidModel);
                Row(sb, "SID chips", sid.SidCount.ToString());
                if (sid.SecondSidAddress != 0)
                    Row(sb, "Second SID", $"${sid.SecondSidAddress:X4}" + (sid.SecondSidModel != "Unknown" ? $" ({sid.SecondSidModel})" : ""));
                if (sid.ThirdSidAddress != 0)
                    Row(sb, "Third SID", $"${sid.ThirdSidAddress:X4}" + (sid.ThirdSidModel != "Unknown" ? $" ({sid.ThirdSidModel})" : ""));
            }
            Row(sb, "Timing", sid.StartSongUsesCia ? "CIA timer" : "Vertical blank (screen refresh)");
            Row(sb, "Load address", $"${sid.LoadAddress:X4}");
            Row(sb, "Init address", $"${sid.InitAddress:X4}");
            Row(sb, "Play address", sid.PlayAddress == 0 ? "None (set by the tune)" : $"${sid.PlayAddress:X4}");
            Row(sb, "Data size", FormatSize(sid.DataLength));
            sb.AppendLine("  </table></div>");
        }

        // Torrent info card
        if (model.TorrentInfo is { } tor)
        {
            sb.AppendLine("""
<div class="card">
  <div class="card-header">📡 Torrent information</div>
  <table>
""");
            if (tor.IsMagnetLink)
            {
                Row(sb, "Type", "Magnet link (saved as .torrent)");
                if (!string.IsNullOrEmpty(tor.MagnetLink))
                    Row(sb, "Magnet link",
                        $"""<a href="{H(tor.MagnetLink)}">{H(tor.MagnetLink.Length > 80 ? tor.MagnetLink[..80] + "…" : tor.MagnetLink)}</a>""" + CopyBtn(tor.MagnetLink, copyDisplay),
                        raw: true);
            }
            else
            {
                RowIfSet(sb, "Name", tor.Name);
                RowIfSetCopy(sb, "Comment", tor.Comment, copyDisplay);
                RowIfSet(sb, "Created by", tor.CreatedBy);
                if (tor.CreationDate.HasValue)
                {
                    var cd = tor.CreationDate.Value;
                    var fmt = settings.ShowSeconds ? "yyyy-MM-dd HH:mm:ss" : "yyyy-MM-dd HH:mm";
                    Row(sb, "Created", cd.ToString(fmt) + " UTC");
                }
                if (!string.IsNullOrEmpty(tor.InfoHash))
                    Row(sb, "Info hash", $"""<span class="hash">{H(tor.InfoHash)}</span>""" + CopyBtn(tor.InfoHash, copyDisplay), raw: true);
                if (!string.IsNullOrEmpty(tor.MagnetLink))
                    Row(sb, "Magnet link",
                        $"""<a href="{H(tor.MagnetLink)}">{H(tor.MagnetLink.Length > 70 ? tor.MagnetLink[..70] + "…" : tor.MagnetLink)}</a>""" + CopyBtn(tor.MagnetLink, copyDisplay),
                        raw: true);
                if (tor.TotalSizeBytes > 0) Row(sb, "Total size", FormatSize(tor.TotalSizeBytes));
                if (tor.FileCount > 0) Row(sb, "File count", $"{tor.FileCount:N0}");
                if (tor.PieceSizeBytes > 0) Row(sb, "Piece size", FormatSize(tor.PieceSizeBytes));
                if (tor.IsPrivate) Row(sb, "Private", "Yes");
                RowIfSet(sb, "Source", tor.Source);
                RowIfSet(sb, "Publisher", tor.Publisher);
                if (!string.IsNullOrEmpty(tor.PublisherUrl))
                    Row(sb, "Publisher URL", $"""<a href="{H(tor.PublisherUrl)}" target="_blank" rel="noopener noreferrer">{H(tor.PublisherUrl)}</a>""", raw: true);
                if (tor.Trackers.Count == 1)
                    Row(sb, "Tracker", H(tor.PrimaryTracker), raw: true);
                else if (tor.Trackers.Count > 1)
                    Row(sb, "Trackers", $"{tor.Trackers.Count}: " + H(string.Join(", ", tor.Trackers.Take(10))), raw: true);
            }
            sb.AppendLine("  </table>");

            // File list sub-section (multi-file torrents)
            if (!tor.IsMagnetLink && tor.Files.Count > 1)
            {
                const int MaxFiles = 100;
                var sorted = tor.Files.OrderBy(f => f.Path).ToList();
                var shown  = sorted.Take(MaxFiles).ToList();
                var header = shown.Count < tor.Files.Count
                    ? $"📂 Files (showing {shown.Count} of {tor.Files.Count:N0})"
                    : "📂 Files";
                sb.AppendLine($"""  <div class="card-header" style="border-top:1px solid #e8eaf0">{header}</div><table class="tag-table">""");
                foreach (var f in shown)
                    Row(sb, H(f.Path), FormatSize(f.SizeBytes), raw: true);
                sb.AppendLine("  </table>");
            }

            sb.AppendLine("</div>");
        }

        // Disc image card (ISO), with a DVD-Video card when the disc is a DVD
        if (model.IsoInfo is { } iso)
        {
            sb.AppendLine("""
<div class="card">
  <div class="card-header">💿 Disc image</div>
  <table>
""");
            Row(sb, "Type", iso.Kind);
            RowIfSet(sb, "Volume label", iso.VolumeLabel);
            RowIfSet(sb, "Disc title", iso.DiscTitle);
            var isoFmt = settings.ShowSeconds ? "yyyy-MM-dd HH:mm:ss" : "yyyy-MM-dd HH:mm";
            if (iso.Created.HasValue)  Row(sb, "Created",  iso.Created.Value.ToString(isoFmt) + " UTC");
            if (iso.Modified.HasValue && iso.Modified != iso.Created) Row(sb, "Modified", iso.Modified.Value.ToString(isoFmt) + " UTC");
            RowIfSet(sb, "Application", iso.Application);
            RowIfSet(sb, "Publisher", iso.Publisher);
            RowIfSet(sb, "Prepared by", iso.Preparer);
            if (iso.ImageBytes > 0) Row(sb, "Image size", FormatSize(iso.ImageBytes));

            var isoCounts = new List<string>();
            if (iso.FileCount > 0)   isoCounts.Add($"{iso.FileCount:N0} file{(iso.FileCount == 1 ? "" : "s")}");
            if (iso.FolderCount > 0) isoCounts.Add($"{iso.FolderCount:N0} folder{(iso.FolderCount == 1 ? "" : "s")}");
            if (isoCounts.Count > 0) Row(sb, "Contents", string.Join(", ", isoCounts) + (iso.TotalFileBytes > 0 ? $" ({FormatSize(iso.TotalFileBytes)})" : ""));
            if (iso.VideoStreamFiles > 0)
                Row(sb, "Video files", $"{iso.VideoStreamFiles:N0} M2TS file{(iso.VideoStreamFiles == 1 ? "" : "s")} ({FormatSize(iso.VideoStreamBytes)})");
            if (iso.RootItems.Count > 0)
                Row(sb, "Top level", string.Join(", ", iso.RootItems.Take(12)) + (iso.RootItems.Count > 12 ? ", …" : ""));
            Row(sb, "Bootable", iso.IsBootable ? "Yes" : "No");
            if (iso.HasUdf) Row(sb, "UDF file system", "Yes");
            sb.AppendLine("  </table></div>");

            if (iso.Dvd is { } dvd)
            {
                static string Dur(TimeSpan t) => $"{(int)t.TotalHours}:{t.Minutes:00}:{t.Seconds:00}";

                sb.AppendLine("""
<div class="card">
  <div class="card-header">🎬 DVD-Video</div>
  <table>
""");
                if (dvd.MainTitle is { } main)
                {
                    Row(sb, "Main title", $"Title {main.Number}, {Dur(main.Duration)}" + (main.Chapters > 0 ? $", {main.Chapters} chapters" : ""));
                    if (main.Angles > 1) Row(sb, "Angles", main.Angles.ToString());
                }
                if (dvd.Titles.Count > 0) Row(sb, "Titles", dvd.Titles.Count.ToString());
                RowIfSet(sb, "Video", dvd.Video);
                for (int i = 0; i < dvd.Audio.Count; i++)
                    Row(sb, dvd.Audio.Count == 1 ? "Audio" : $"Audio {i + 1}", dvd.Audio[i]);
                if (dvd.Subtitles.Count > 0)
                    Row(sb, dvd.Subtitles.Count == 1 ? "Subtitle" : $"Subtitles ({dvd.Subtitles.Count})",
                        string.Join(", ", dvd.Subtitles));
                RowIfSet(sb, "Region", dvd.Regions);
                sb.AppendLine("  </table>");

                if (dvd.Titles.Count > 1)
                {
                    // Collapsed, like the chapter list and the technical tags
                    sb.AppendLine($"""  <details class="more-tags"><summary>Show all {dvd.Titles.Count} titles</summary><table class="tag-table">""");
                    foreach (var t in dvd.Titles)
                        Row(sb, $"Title {t.Number}", Dur(t.Duration) + (t.Chapters > 0 ? $", {t.Chapters} chapters" : "") + $" (title set {t.TitleSet})");
                    sb.AppendLine("  </table></details>");
                }
                sb.AppendLine("</div>");
            }
        }

        // Archive info card
        if (model.ArchiveInfo is { } arc)
        {
            sb.AppendLine("""
<div class="card">
  <div class="card-header">📦 Archive contents</div>
  <table>
""");
            Row(sb, "Format", arc.Format);

            var countParts = new List<string>();
            if (arc.FileCount > 0)   countParts.Add($"{arc.FileCount:N0} file{(arc.FileCount == 1 ? "" : "s")}");
            if (arc.FolderCount > 0) countParts.Add($"{arc.FolderCount:N0} folder{(arc.FolderCount == 1 ? "" : "s")}");
            if (countParts.Count > 0) Row(sb, "Contents", string.Join(", ", countParts));

            if (arc.TotalUncompressedBytes > 0)
            {
                if (arc.TotalCompressedBytes > 0 && arc.TotalCompressedBytes < arc.TotalUncompressedBytes)
                {
                    var ratio = (1.0 - (double)arc.TotalCompressedBytes / arc.TotalUncompressedBytes) * 100;
                    Row(sb, "Uncompressed size", FormatSize(arc.TotalUncompressedBytes));
                    Row(sb, "Compressed size",   $"{FormatSize(arc.TotalCompressedBytes)} ({ratio:F1}% saved)");
                }
                else
                {
                    Row(sb, "Uncompressed size", FormatSize(arc.TotalUncompressedBytes));
                }
            }

            if (arc.IsEncrypted) Row(sb, "Encrypted", "Yes");
            if (!string.IsNullOrEmpty(arc.Comment)) Row(sb, "Comment", arc.Comment);

            sb.AppendLine("  </table></div>");
        }

        // Warnings
        if (model.Warnings.Count > 0)
        {
            sb.AppendLine("""<div class="card"><div class="card-header">⚠️ Warnings</div><div style="padding:1rem 1.4rem">""");
            foreach (var w in model.Warnings)
                sb.AppendLine($"""<span class="attr-chip warn-chip">{H(w)}</span><br>""");
            sb.AppendLine("</div></div>");
        }

        sb.AppendLine("</div></body></html>");

        return sb.ToString();
    }

    private static void Row(StringBuilder sb, string label, string value, bool raw = false)
    {
        var val = raw ? value : H(value);
        sb.AppendLine($"      <tr><td>{H(label)}</td><td>{val}</td></tr>");
    }

    private static bool IsNoiseTag(string key) =>
        key.StartsWith("XMP / crs:", StringComparison.Ordinal)            // Camera Raw edit settings
        || key.StartsWith("XMP / xmpMM:", StringComparison.Ordinal)      // document IDs and edit history
        || key.StartsWith("Exif Thumbnail /", StringComparison.Ordinal)
        || key.StartsWith("GIF Frame ", StringComparison.Ordinal)        // one row per animation frame
        || (key.StartsWith("ICC Profile /", StringComparison.Ordinal)    // keep only the name and copyright
            && !key.EndsWith("/ Profile Description", StringComparison.Ordinal)
            && !key.EndsWith("/ Profile Copyright", StringComparison.Ordinal))
        || key.Contains("crss:SavedSettings", StringComparison.Ordinal)
        || key.Contains("Corrections[", StringComparison.Ordinal)
        || key.Contains("Unknown tag", StringComparison.Ordinal)
        || key.Contains("Strip Offsets", StringComparison.Ordinal)
        || key.Contains("Strip Byte Counts", StringComparison.Ordinal)
        || key.Contains("Tile Offsets", StringComparison.Ordinal)
        || key.Contains("Tile Byte Counts", StringComparison.Ordinal);

    // Rarely useful tags, collapsed under the "All Metadata Tags" table
    private static void MoreTagsSection(StringBuilder sb, Dictionary<string, string> tags, string copyDisplay)
    {
        if (tags.Count == 0) return;
        var noun = tags.Count == 1 ? "tag" : "tags";
        sb.AppendLine($"""  <details class="more-tags"><summary>Show {tags.Count} more technical {noun}</summary><table class="tag-table">""");
        foreach (var (key, value) in tags.OrderBy(x => x.Key))
            Row(sb, key, SmartFormatTagValue(key, value) + CopyBtn(value, copyDisplay), raw: true);
        sb.AppendLine("  </table></details>");
    }

    /// <summary>The "Audio Source" row (the page a music or video file came from): a link when it is a web address, with a copy button.</summary>
    private static void AudioSourceRow(StringBuilder sb, string url, string copyDisplay)
    {
        if (string.IsNullOrWhiteSpace(url)) return;
        var isWebLink = url.StartsWith("http://", StringComparison.OrdinalIgnoreCase)
                     || url.StartsWith("https://", StringComparison.OrdinalIgnoreCase);
        if (isWebLink)
            Row(sb, "Audio source", $"""<a href="{H(url)}" target="_blank" rel="noopener noreferrer">{H(url)}</a>""" + CopyBtn(url, copyDisplay), raw: true);
        else
            Row(sb, "Audio source", H(url) + CopyBtn(url, copyDisplay), raw: true);
    }

    private static void RowIfSet(StringBuilder sb, string label, string value)
    {
        if (!string.IsNullOrWhiteSpace(value))
            Row(sb, label, MaybeLinkify(value), raw: true);
    }

    private static void RowIfSetCopy(StringBuilder sb, string label, string value, string copyDisplay)
    {
        if (!string.IsNullOrWhiteSpace(value))
            Row(sb, label, MaybeLinkify(value) + CopyBtn(value, copyDisplay), raw: true);
    }

    private static void RowJsonOrCopy(StringBuilder sb, string label, string value, string copyDisplay)
    {
        if (string.IsNullOrWhiteSpace(value)) return;
        var jsonHtml = TryRenderJson(value, copyDisplay);
        if (jsonHtml != null)
            Row(sb, label, jsonHtml, raw: true);
        else
            Row(sb, label, H(value) + CopyBtn(value, copyDisplay), raw: true);
    }

    private static readonly JsonDocumentOptions _lenientJson = new()
    {
        AllowTrailingCommas = true,
        CommentHandling = JsonCommentHandling.Skip,
    };

    private static readonly JsonSerializerOptions _prettyJson = new()
    {
        WriteIndented = true,
    };

    private static string? TryRenderJson(string value, string copyDisplay)
    {
        var trimmed = value.Trim();
        if (!trimmed.StartsWith('{') && !trimmed.StartsWith('[')) return null;
        try
        {
            using var doc = JsonDocument.Parse(trimmed, _lenientJson);
            var pretty = JsonSerializer.Serialize(doc.RootElement, _prettyJson);
            return $"""<code class="json-block">{H(pretty)}</code>{CopyBtn(pretty, copyDisplay)}{OpenViewBtn(copyDisplay)}""";
        }
        catch
        {
            return $"""<code class="json-block">{H(trimmed)}</code>{CopyBtn(trimmed, copyDisplay)}""";
        }
    }

    /// <summary>One name per line. Over 5 names: the first 5, then a "Show N more" link that opens the rest. The copy button copies all names.</summary>
    private static string ReferenceList(List<string> names, string copyDisplay)
    {
        const int Visible = 5;
        var sb = new StringBuilder();
        sb.Append(string.Join("<br>", names.Take(Visible).Select(H)));
        if (names.Count > Visible)
        {
            var rest = names.Skip(Visible).ToList();
            sb.Append($"""<details class="inline-more"><summary>Show {rest.Count} more</summary>{string.Join("<br>", rest.Select(H))}</details>""");
        }
        return sb + CopyBtn(string.Join("\n", names), copyDisplay);
    }

    /// <summary>The button that opens a JSON block as a structured, foldable page in a new tab (see JsonViewerPage).</summary>
    private static string OpenViewBtn(string display)
    {
        if (display == "No") return "";   // shown like the copy button (Settings > Copy / open button)
        var cls = display == "Yes on hover over" ? "copy-btn copy-hover" : "copy-btn";
        return $"""<button class="{cls}" title="Open in a new tab as a structured view" onclick="openJsonView(this)"><svg viewBox="0 0 16 16" width="13" height="13" fill="none" stroke="currentColor" stroke-width="1.4" style="vertical-align:-2px"><path d="M9 2h5v5M14 2 7.5 8.5M12 9.5V13a1 1 0 0 1-1 1H3a1 1 0 0 1-1-1V5a1 1 0 0 1 1-1h3.5"/></svg></button>""";
    }

    private static string CopyBtn(string value, string display)
    {
        if (display == "No") return "";
        var cls = display == "Yes on hover over" ? "copy-btn copy-hover" : "copy-btn";
        return $"""<button class="{cls}" data-copy="{H(value)}" onclick="copyFileName(this)">📋</button>""";
    }

    private static string H(string s) => HttpUtility.HtmlEncode(s);

    private static string FormatSize(long bytes)
    {
        if (bytes < 1024) return $"{bytes} B";
        if (bytes < 1024 * 1024) return $"{bytes / 1024.0:F2} KB";
        if (bytes < 1024L * 1024 * 1024) return $"{bytes / (1024.0 * 1024):F2} MB";
        return $"{bytes / (1024.0 * 1024 * 1024):F2} GB";
    }

    private static readonly Regex _urlRx =
        new(@"https?://[^\s""'<>\\]+", RegexOptions.IgnoreCase | RegexOptions.Compiled);

    // Strip trailing punctuation that is likely not part of the URL.
    private static string ResolveCustomWidth(string value, string unit)
    {
        if (unit == "%")
        {
            if (int.TryParse(value, out int pct) && pct >= 1 && pct <= 100)
                return $"{pct}%";
        }
        else
        {
            if (int.TryParse(value, out int px) && px >= 100 && px <= 9999)
                return $"{px}px";
        }
        return "1100px"; // fallback for invalid input
    }

    // Handles unbalanced closing parens/brackets (e.g. markdown "[text](url)").
    private static string TrimUrlTrail(string url)
    {
        bool changed;
        do {
            changed = false;
            if (url.Length == 0) break;
            char last = url[^1];
            if (last is '.' or ',' or ';' or ':') { url = url[..^1]; changed = true; }
            else if (last == ')' && url.Count(c => c == ')') > url.Count(c => c == '('))
                { url = url[..^1]; changed = true; }
            else if (last == ']' && url.Count(c => c == ']') > url.Count(c => c == '['))
                { url = url[..^1]; changed = true; }
        } while (changed);
        return url;
    }

    private static readonly string[] SensitiveQueryKeys = ["expires", "sig", "signature", "token", "key", "client_ip", "ip=", "auth", "password", "secret"];

    /// <summary>
    /// A web address for display. Download links are often temporary, signed links with a very long query that holds an expiry
    /// time, a signature, sometimes the user's own IP address: such a link is dead soon and not nice to show or share. When the
    /// query is long or looks like that, only the address up to the "?" is shown (not clickable), with the full address as
    /// the tooltip and in the copy button. Short, harmless queries (e.g. a video page "?v=...") stay as a normal link.
    /// </summary>
    private static string WebAddress(string value)
    {
        int q = value.IndexOf('?');
        if (q < 0 || !value.StartsWith("http", StringComparison.OrdinalIgnoreCase))
            return MaybeLinkify(value);

        var query = value[(q + 1)..];
        bool hide = query.Length > 80
            || SensitiveQueryKeys.Any(k => query.Contains(k, StringComparison.OrdinalIgnoreCase));
        if (!hide) return MaybeLinkify(value);

        return $"""<span title="{H(value)}">{H(value[..q])}<span style="color:#999;font-size:.85rem"> ? … (temporary link: query hidden)</span></span>""";
    }

    private static string MaybeLinkify(string value)
    {
        if (!SettingsService.Current.WebLinksClickable)
            return H(value);

        var matches = _urlRx.Matches(value);
        if (matches.Count == 0)
            return H(value);

        var sb = new StringBuilder();
        int last = 0;
        foreach (Match m in matches)
        {
            sb.Append(H(value[last..m.Index]));
            var url = TrimUrlTrail(m.Value);
            sb.Append($"""<a href="{H(url)}" target="_blank" rel="noopener noreferrer">{H(url)}</a>""");
            if (url.Length < m.Length) sb.Append(H(m.Value[url.Length..]));
            last = m.Index + m.Length;
        }
        sb.Append(H(value[last..]));
        return sb.ToString();
    }

    // Format a tag value with thousand separators when it looks like a large integer,
    // but leave it untouched when the key suggests it's a seed, hash, or identifier.
    private static readonly Regex _signatureRx =
        new(@"^Signature:\s*([A-Za-z0-9+/\s]{200,}={0,2})\s*$", RegexOptions.Compiled);

    /// <summary>
    /// A long "Signature: ..." value (Grok Imagine writes one into Image Description and User Comment) is base64 of a
    /// cryptographic signature: not readable, so it is shown as a one-line summary. The full text is the tooltip and the copy button.
    /// </summary>
    private static string? ShortSignature(string value)
    {
        var m = _signatureRx.Match(value.Trim());
        if (!m.Success) return null;
        var b64 = Regex.Replace(m.Groups[1].Value, @"\s+", "");
        var bytes = new byte[b64.Length];
        if (!Convert.TryFromBase64String(b64, bytes, out int len)) return null;
        return $"""<span title="{H(value)}">Signature (base64, {len:N0} bytes) <span style="color:#999;font-size:.85rem">- not readable text; hover to see it all</span></span>""";
    }

    private static string SmartFormatTagValue(string key, string value)
    {
        if (ShortSignature(value) is { } shortSig) return shortSig;
        var lk = key.ToLowerInvariant();
        if (lk.Contains("seed") || lk.Contains("hash") || lk.Contains("crc") ||
            lk.Contains("checksum") || lk.Contains("unique id") || lk.Contains("uniqueid"))
            return H(value);

        var trimmed = value.Trim();
        var spaceIdx = trimmed.IndexOf(' ');
        var numPart  = spaceIdx > 0 ? trimmed[..spaceIdx] : trimmed;
        var unitPart = spaceIdx > 0 ? trimmed[spaceIdx..] : "";  // keeps the leading space

        if (long.TryParse(numPart, out long num) && num >= 10_000)
            return H($"{num:N0}{unitPart}");

        return MaybeLinkify(value);
    }

    private static string GetFileIcon(string ext) => ext.ToLowerInvariant() switch
    {
        ".jpg" or ".jpeg" or ".png" or ".gif" or ".bmp" or ".tiff" or ".tif" or ".webp" or ".ico" or ".heic" or ".heif" or ".avif" or ".svg" or ".psd" or ".psb"
            or ".nef" or ".nrw" or ".cr2" or ".arw" or ".dng" or ".orf" or ".rw2" or ".raf" or ".pef" or ".srw" => "🖼️",
        ".mp4" or ".avi" or ".mkv" or ".mov" or ".wmv" or ".flv" => "🎬",
        ".mp3" or ".wav" or ".flac" or ".ogg" or ".aac" or ".m4a" => "🎵",
        ".pdf" => "📕",
        ".doc" or ".docx" => "📝",
        ".xls" or ".xlsx" => "📊",
        ".ppt" or ".pptx" => "📊",
        ".zip" or ".rar" or ".7z" or ".tar" or ".gz" => "🗜️",
        ".exe" => "⚙️",
        ".dll" => "🔧",
        ".msi" => "📦",
        ".txt" or ".log" or ".md" => "📄",
        ".xml" or ".json" or ".yaml" or ".yml" or ".toml" => "📋",
        ".cs" or ".vb" or ".js" or ".ts" or ".py" or ".rb" or ".java" or ".cpp" or ".c" or ".go" or ".rs" => "💻",
        ".html" or ".htm" or ".css" => "🌐",
        ".sql" => "🗄️",
        ".bat" or ".cmd" or ".sh" or ".ps1" => "⚡",
        _ => "📁",
    };
}
