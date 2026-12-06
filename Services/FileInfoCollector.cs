using System.Diagnostics;
using System.Reflection.Metadata;
using System.Reflection.PortableExecutable;
using System.Security.AccessControl;
using System.Security.Cryptography;
using System.Security.Principal;
using System.Text;
using FileInfoViewer.Models;
using MetadataExtractor;
using MetadataExtractor.Formats.Exif;
using SharpCompress.Archives;
using SharpCompress.Common;

namespace FileInfoViewer.Services;

public static class FileInfoCollector
{
    private static readonly HashSet<string> ImageExtensions =
        [".jpg", ".jpeg", ".png", ".gif", ".bmp", ".tiff", ".tif", ".webp", ".ico", ".heic", ".heif", ".avif", ".svg", ".psd", ".psb",
         ".nef", ".nrw", ".cr2", ".arw", ".dng", ".orf", ".rw2", ".raf", ".pef", ".srw"];

    // Camera RAW files (mostly TIFF-based): the pixel data is unreadable for GDI+, but the EXIF is fine
    private static readonly HashSet<string> RawExtensions =
        [".nef", ".nrw", ".cr2", ".arw", ".dng", ".orf", ".rw2", ".raf", ".pef", ".srw"];

    // Formats GDI+ can't decode: dimensions come from MetadataExtractor instead
    private static readonly HashSet<string> HeifExtensions = [".heic", ".heif", ".avif"];

    private static readonly HashSet<string> TextExtensions =
        [".txt", ".log", ".csv", ".xml", ".json", ".md", ".htm", ".html", ".css", ".js",
         ".ts", ".cs", ".vb", ".py", ".rb", ".sh", ".bat", ".cmd", ".ps1", ".yaml", ".yml",
         ".ini", ".cfg", ".conf", ".toml", ".sql", ".ts", ".jsx", ".tsx", ".rs", ".go",
         ".java", ".cpp", ".c", ".h", ".hpp", ".php", ".swift", ".kt", ".dart", ".r"];

    private static readonly HashSet<string> AssemblyExtensions = [".exe", ".dll"];

    /// <summary>Extensions treated as executables by the "Only on executables" hash setting.</summary>
    private static readonly HashSet<string> ExecutableExtensions = new(StringComparer.OrdinalIgnoreCase)
    {
        ".exe", ".dll", ".sys", ".ocx", ".scr", ".cpl", ".com", ".msi", ".msix", ".appx",
        ".bat", ".cmd", ".ps1", ".vbs", ".js", ".jar", ".lnk",
    };

    internal static bool HashesWanted(Models.AppSettings settings, string extension) =>
        settings.FileHashes switch
        {
            "Yes" => true,
            "No" => false,
            _ => ExecutableExtensions.Contains(extension),
        };

    private static readonly HashSet<string> SqliteExtensions =
        [".db", ".sqlite", ".sqlite3", ".db3", ".s3db"];

    private static readonly HashSet<string> AudioExtensions =
        [".mp3", ".flac", ".ogg", ".m4a", ".aac", ".wav", ".wma", ".opus", ".ape", ".aiff", ".aif"];

    private static readonly HashSet<string> VideoExtensions =
        [".mp4", ".avi", ".mkv", ".mov", ".wmv", ".flv", ".webm", ".m4v", ".mpg", ".mpeg", ".3gp", ".ts", ".mts", ".m2ts"];

    private static readonly HashSet<string> ArchiveExtensions =
        [".zip", ".rar", ".7z", ".tar", ".tgz", ".tbz2", ".txz"];

    private static readonly HashSet<string> ArchiveDoubleExtensions =
        [".tar.gz", ".tar.bz2", ".tar.xz", ".tar.zst"];

    private static readonly Dictionary<string, string> MimeTypes = new(StringComparer.OrdinalIgnoreCase)
    {
        { ".torrent", "application/x-bittorrent" }, { ".iso", "application/x-iso9660-image" },
        { ".sid", "audio/prs.sid" }, { ".psd", "image/vnd.adobe.photoshop" }, { ".psb", "image/vnd.adobe.photoshop" },
        { ".jpg", "image/jpeg" }, { ".jpeg", "image/jpeg" }, { ".png", "image/png" },
        { ".gif", "image/gif" }, { ".bmp", "image/bmp" }, { ".tiff", "image/tiff" },
        { ".tif", "image/tiff" }, { ".webp", "image/webp" }, { ".ico", "image/x-icon" },
        { ".heic", "image/heic" }, { ".heif", "image/heif" }, { ".avif", "image/avif" },
        { ".nef", "image/x-nikon-nef" }, { ".nrw", "image/x-nikon-nrw" }, { ".cr2", "image/x-canon-cr2" },
        { ".arw", "image/x-sony-arw" }, { ".dng", "image/x-adobe-dng" }, { ".orf", "image/x-olympus-orf" },
        { ".rw2", "image/x-panasonic-rw2" }, { ".raf", "image/x-fuji-raf" }, { ".pef", "image/x-pentax-pef" },
        { ".srw", "image/x-samsung-srw" },
        { ".pdf", "application/pdf" }, { ".zip", "application/zip" },
        { ".7z", "application/x-7z-compressed" }, { ".rar", "application/vnd.rar" },
        { ".tar", "application/x-tar" }, { ".gz", "application/gzip" },
        { ".exe", "application/vnd.microsoft.portable-executable" },
        { ".dll", "application/vnd.microsoft.portable-executable" },
        { ".msi", "application/x-msdownload" },
        { ".docx", "application/vnd.openxmlformats-officedocument.wordprocessingml.document" },
        { ".doc", "application/msword" },
        { ".xlsx", "application/vnd.openxmlformats-officedocument.spreadsheetml.sheet" },
        { ".xls", "application/vnd.ms-excel" },
        { ".pptx", "application/vnd.openxmlformats-officedocument.presentationml.presentation" },
        { ".ppt", "application/vnd.ms-powerpoint" },
        { ".txt", "text/plain" }, { ".csv", "text/csv" }, { ".html", "text/html" },
        { ".htm", "text/html" }, { ".xml", "text/xml" }, { ".json", "application/json" },
        { ".css", "text/css" }, { ".js", "text/javascript" }, { ".md", "text/markdown" },
        { ".mp3", "audio/mpeg" }, { ".mp4", "video/mp4" }, { ".avi", "video/x-msvideo" },
        { ".mkv", "video/x-matroska" }, { ".mov", "video/quicktime" },
        { ".wav", "audio/wav" }, { ".flac", "audio/flac" }, { ".ogg", "audio/ogg" },
        { ".svg", "image/svg+xml" }, { ".ttf", "font/ttf" }, { ".otf", "font/otf" },
        { ".woff", "font/woff" }, { ".woff2", "font/woff2" },
    };

    /// <summary>
    /// Collects everything about a file. Safe to call on a background thread. <paramref name="hashProgress"/>
    /// reports (bytes done, bytes total) while hashing; cancelling <paramref name="hashCancel"/> stops only the
    /// hashing (the report is then made without hashes and with a warning).
    /// </summary>
    public static FileInfoModel Collect(string filePath, IProgress<(long Done, long Total)>? hashProgress = null,
                                        CancellationToken hashCancel = default)
    {
        var model = new FileInfoModel();

        var fi = new FileInfo(filePath);
        if (!fi.Exists)
            throw new FileNotFoundException("File not found.", filePath);

        // Basic info
        model.FileName = fi.Name;
        model.FullPath = fi.FullName;
        model.Extension = fi.Extension.ToLowerInvariant();
        model.DirectoryPath = fi.DirectoryName ?? "";
        model.SizeBytes = fi.Length;
        model.SizeFormatted = FormatSize(fi.Length);
        model.FileAttributes = FormatAttributes(fi.Attributes);
        model.MimeType = MimeTypes.TryGetValue(model.Extension, out var mime) ? mime : "application/octet-stream";

        // Content doesn't match the extension (e.g. an MP4 renamed to .mkv)
        if (SettingsService.Current.WarnWrongExtension)
        {
            model.ExtensionWarning = FileSignature.WrongExtensionWarning(FileSignature.Detect(filePath), model.Extension);
            if (model.ExtensionWarning != null) model.Warnings.Add(model.ExtensionWarning);
        }

        // Timestamps
        model.CreatedUtc = fi.CreationTimeUtc;
        model.ModifiedUtc = fi.LastWriteTimeUtc;
        model.AccessedUtc = fi.LastAccessTimeUtc;

        // Owner
        try
        {
            var acl = fi.GetAccessControl();
            var owner = acl.GetOwner(typeof(NTAccount));
            model.Owner = owner?.ToString() ?? "Unknown";
        }
        catch (Exception ex)
        {
            model.Owner = "Unknown";
            model.Warnings.Add($"Could not read file owner: {ex.Message}");
        }

        var settings = SettingsService.Current;

        // Mark of the Web: where a downloaded file came from (null when the file has none)
        if (settings.ShowMarkOfTheWeb)
            model.WebOrigin = MarkOfTheWeb.Read(fi.FullName);

        // Hashes: not computed when off, for non-executables in "Only on executables" mode,
        // or for files above the size limit (long waits)
        if (HashesWanted(settings, fi.Extension))
        {
            var maxBytes = settings.HashMaxSizeMb * 1024L * 1024L;
            if (maxBytes > 0 && fi.Length > maxBytes)
            {
                model.Warnings.Add($"File is larger than {settings.HashMaxSizeMb} MB — hashes skipped (see Settings).");
            }
            else
            {
                try
                {
                    // One pass over the file for both hashes
                    using var stream = new FileStream(fi.FullName, FileMode.Open, FileAccess.Read, FileShare.Read, 1 << 20);
                    using var md5 = IncrementalHash.CreateHash(HashAlgorithmName.MD5);
                    using var sha1 = IncrementalHash.CreateHash(HashAlgorithmName.SHA1);
                    using var sha256 = IncrementalHash.CreateHash(HashAlgorithmName.SHA256);
                    var buffer = new byte[1 << 20];
                    var clock = Stopwatch.StartNew();
                    long lastReport = 0, done = 0;
                    int read;
                    while ((read = stream.Read(buffer, 0, buffer.Length)) > 0)
                    {
                        hashCancel.ThrowIfCancellationRequested();
                        md5.AppendData(buffer, 0, read);
                        sha1.AppendData(buffer, 0, read);
                        sha256.AppendData(buffer, 0, read);
                        done += read;
                        if (hashProgress != null && clock.ElapsedMilliseconds - lastReport >= 100)
                        {
                            lastReport = clock.ElapsedMilliseconds;
                            hashProgress.Report((done, fi.Length));
                        }
                    }
                    model.Md5 = Convert.ToHexString(md5.GetHashAndReset()).ToLowerInvariant();
                    model.Sha1 = Convert.ToHexString(sha1.GetHashAndReset()).ToLowerInvariant();
                    model.Sha256 = Convert.ToHexString(sha256.GetHashAndReset()).ToLowerInvariant();
                }
                catch (OperationCanceledException)
                {
                    model.Warnings.Add("Hash calculation was cancelled — hashes not shown.");
                }
                catch (Exception ex)
                {
                    model.Warnings.Add($"Could not compute hashes: {ex.Message}");
                }
            }
        }

        // Version info
        if (AssemblyExtensions.Contains(model.Extension))
        {
            try
            {
                var fvi = FileVersionInfo.GetVersionInfo(filePath);
                model.VersionInfo = new VersionInfoModel
                {
                    ProductName = fvi.ProductName ?? "",
                    FileVersion = fvi.FileVersion ?? "",
                    ProductVersion = fvi.ProductVersion ?? "",
                    CompanyName = fvi.CompanyName ?? "",
                    FileDescription = fvi.FileDescription ?? "",
                    Copyright = fvi.LegalCopyright ?? "",
                    OriginalFilename = fvi.OriginalFilename ?? "",
                    InternalName = fvi.InternalName ?? "",
                    Comments = fvi.Comments ?? "",
                    LegalTrademarks = fvi.LegalTrademarks ?? "",
                    PrivateBuild = fvi.PrivateBuild ?? "",
                    SpecialBuild = fvi.SpecialBuild ?? "",
                    IsDebug = fvi.IsDebug,
                    IsPatched = fvi.IsPatched,
                    IsPreRelease = fvi.IsPreRelease,
                    Language = fvi.Language ?? "",
                };
            }
            catch (Exception ex)
            {
                model.Warnings.Add($"Could not read version info: {ex.Message}");
            }

            // .NET assembly info
            try
            {
                CollectAssemblyInfo(filePath, model);
            }
            catch (Exception ex)
            {
                model.Warnings.Add($"Could not read assembly info: {ex.Message}");
            }
        }

        // Image info
        if (ImageExtensions.Contains(model.Extension))
        {
            try
            {
                CollectImageInfo(filePath, model);
            }
            catch (Exception ex)
            {
                model.Warnings.Add($"Could not read image info: {ex.Message}");
            }

            // Content Credentials (C2PA): who or what made the image, as the file itself says
            if (model.Extension is ".jpg" or ".jpeg" or ".png")
                model.ContentCredentials = C2paReader.Read(filePath);

            // Many AI tools only write the plain IPTC tag (XMP) "Digital Source Type", with no signature
            if (model.ContentCredentials == null
                && model.ImageInfo?.ExifTags.FirstOrDefault(kv => kv.Key.EndsWith("DigitalSourceType", StringComparison.OrdinalIgnoreCase)).Value is { } dst
                && dst.Contains("AlgorithmicMedia", StringComparison.OrdinalIgnoreCase))
                model.AiSourceType = C2paReader.FriendlySourceType(dst);
        }

        // Text file info
        if (TextExtensions.Contains(model.Extension))
        {
            try
            {
                CollectTextInfo(filePath, model);
            }
            catch (Exception ex)
            {
                model.Warnings.Add($"Could not read text info: {ex.Message}");
            }
        }

        // Audio file info
        if (AudioExtensions.Contains(model.Extension))
        {
            try
            {
                CollectAudioInfo(filePath, model);
            }
            catch (Exception ex)
            {
                model.Warnings.Add($"Could not read audio info: {ex.Message}");
            }
        }

        // Video file info
        if (VideoExtensions.Contains(model.Extension))
        {
            try
            {
                CollectVideoInfo(filePath, model);
            }
            catch (Exception ex)
            {
                model.Warnings.Add($"Could not read video info: {ex.Message}");
            }

            // Content Credentials (C2PA), e.g. Google Veo / Gemini videos
            if (model.Extension is ".mp4" or ".m4v" or ".mov")
            {
                model.ContentCredentials = C2paReader.Read(filePath);
                model.AigcLabel = AigcLabelReader.Read(filePath); // Chinese AI services (Vidu, Kling ...)
            }
        }

        // SQLite database info — check magic bytes first since .db is used by many non-SQLite apps
        if (SqliteExtensions.Contains(model.Extension) && SqliteInfoReader.IsSqliteFile(filePath))
        {
            try
            {
                model.SqliteInfo = SqliteInfoReader.Read(filePath);
            }
            catch (Exception ex)
            {
                model.Warnings.Add($"Could not read SQLite info: {ex.Message}");
            }
        }

        // PDF file info
        if (model.Extension == ".pdf")
        {
            try
            {
                model.PdfInfo = PdfInfoReader.Read(filePath);
            }
            catch (Exception ex)
            {
                model.Warnings.Add($"Could not read PDF info: {ex.Message}");
            }
        }

        // SID (Commodore 64 music) file info
        if (model.Extension == ".sid" && SidInfoReader.IsSidFile(filePath))
        {
            try
            {
                model.SidInfo = SidInfoReader.Read(filePath);
            }
            catch (Exception ex)
            {
                model.Warnings.Add($"Could not read SID info: {ex.Message}");
            }
        }

        // Torrent file info
        if (model.Extension == ".torrent")
        {
            try
            {
                model.TorrentInfo = TorrentInfoReader.Read(filePath);
            }
            catch (Exception ex)
            {
                model.Warnings.Add($"Could not read torrent info: {ex.Message}");
            }
        }

        // Disc image info (ISO 9660; DVD-Video details)
        if (model.Extension == ".iso")
        {
            try
            {
                if (IsoInfoReader.IsIsoFile(filePath))
                    model.IsoInfo = IsoInfoReader.Read(filePath);
                else
                    model.Warnings.Add("This .iso file has no ISO 9660 volume descriptor, so its contents are not listed.");
            }
            catch (Exception ex)
            {
                model.Warnings.Add($"Could not read disc image info: {ex.Message}");
            }
        }

        // Archive file info
        var doubleExt = GetDoubleExtension(filePath);
        if (ArchiveExtensions.Contains(model.Extension) || ArchiveDoubleExtensions.Contains(doubleExt))
        {
            try
            {
                CollectArchiveInfo(filePath, model);
            }
            catch (Exception ex)
            {
                model.Warnings.Add($"Could not read archive info: {ex.Message}");
            }
        }

        return model;
    }

    private static string GetDoubleExtension(string filePath)
    {
        var ext   = Path.GetExtension(filePath).ToLowerInvariant();
        var inner = Path.GetExtension(Path.GetFileNameWithoutExtension(filePath)).ToLowerInvariant();
        return inner + ext;
    }

    private static void CollectArchiveInfo(string filePath, FileInfoModel model)
    {
        var info = new ArchiveInfoModel();

        using var archive = ArchiveFactory.OpenArchive(filePath, null);

        info.Format = archive.Type switch
        {
            ArchiveType.Zip      => "ZIP",
            ArchiveType.Rar      => "RAR",
            ArchiveType.SevenZip => "7-Zip",
            ArchiveType.Tar      => "TAR",
            ArchiveType.GZip     => "GZip",
            _                    => archive.Type.ToString(),
        };

        foreach (var entry in archive.Entries)
        {
            if (entry.IsDirectory)
            {
                info.FolderCount++;
            }
            else
            {
                info.FileCount++;
                info.TotalUncompressedBytes += entry.Size;
                if (entry.CompressedSize > 0)
                    info.TotalCompressedBytes += entry.CompressedSize;
                if (entry.IsEncrypted)
                    info.IsEncrypted = true;
            }
        }

        // ZIP archive-level comment — SharpCompress doesn't expose it; use System.IO.Compression
        if (archive.Type == ArchiveType.Zip)
        {
            try
            {
                using var zip = System.IO.Compression.ZipFile.OpenRead(filePath);
                info.Comment = zip.Comment ?? "";
            }
            catch { }
        }

        model.ArchiveInfo = info;
    }

    /// <summary>Frame count, total duration and frame rate of a GIF (Format Details), plus one "GIF Frame nnn" tag per frame.</summary>
    private static void AddGifFrameInfo(IEnumerable<MetadataExtractor.Directory> directories,
        ImageInfoModel imageInfo, Action<string, string?> addTag)
    {
        var controls = directories.OfType<MetadataExtractor.Formats.Gif.GifControlDirectory>().ToList();
        var frames = directories.OfType<MetadataExtractor.Formats.Gif.GifImageDirectory>().ToList();
        if (frames.Count == 0) return;

        // A frame's Control block comes just before its Image block
        double totalSeconds = 0;
        for (var i = 0; i < frames.Count; i++)
        {
            var f = frames[i];
            var c = i < controls.Count ? controls[i] : null;
            double delay = 0;
            if (c != null && c.TryGetInt32(MetadataExtractor.Formats.Gif.GifControlDirectory.TagDelay, out var d))
                delay = d / 100.0; // GIF delays are in hundredths of a second
            totalSeconds += delay;

            f.TryGetInt32(MetadataExtractor.Formats.Gif.GifImageDirectory.TagWidth, out var w);
            f.TryGetInt32(MetadataExtractor.Formats.Gif.GifImageDirectory.TagHeight, out var h);
            f.TryGetInt32(MetadataExtractor.Formats.Gif.GifImageDirectory.TagLeft, out var x);
            f.TryGetInt32(MetadataExtractor.Formats.Gif.GifImageDirectory.TagTop, out var y);
            var text = $"{w} × {h} at {x}, {y}; delay {delay:0.##} s";
            if (c?.GetDescription(MetadataExtractor.Formats.Gif.GifControlDirectory.TagDisposalMethod) is { Length: > 0 } disposal)
                text += $"; {disposal}";
            addTag($"GIF Frame {i + 1:D4}", text);
        }

        if (frames.Count > 1)
        {
            imageInfo.FormatDetails["Frames"] = frames.Count.ToString("N0");
            if (totalSeconds > 0)
            {
                imageInfo.FormatDetails["Duration"] = $"{totalSeconds:0.##} seconds";
                imageInfo.FormatDetails["Average frame rate"] = $"{frames.Count / totalSeconds:0.#} fps";
            }
        }
    }

    private static void CollectImageInfo(string filePath, FileInfoModel model)
    {
        var imageInfo = new ImageInfoModel();

        if (model.Extension == ".webp")
        {
            // GDI+ can't decode WebP: read the RIFF chunks instead
            WebpInfoReader.Read(filePath, imageInfo);
        }
        else if (model.Extension is ".psd" or ".psb")
        {
            // GDI+ can't decode Photoshop files: read the header, resources and layer count instead
            PsdInfoReader.Read(filePath, imageInfo);
        }
        else if (model.Extension == ".svg")
        {
            // Vector image: no pixels, read the XML instead (MetadataExtractor doesn't support SVG)
            SvgInfoReader.Read(filePath, imageInfo);
            model.ImageInfo = imageInfo;
            return;
        }
        else if (!HeifExtensions.Contains(model.Extension) && !RawExtensions.Contains(model.Extension))
        {
            using var img = System.Drawing.Image.FromFile(filePath);
            imageInfo.Width = img.Width;
            imageInfo.Height = img.Height;
            imageInfo.HorizontalDpi = img.HorizontalResolution;
            imageInfo.VerticalDpi = img.VerticalResolution;
            imageInfo.PixelFormat = img.PixelFormat.ToString();
            imageInfo.BitDepth = System.Drawing.Image.GetPixelFormatSize(img.PixelFormat);
        }

        // EXIF via MetadataExtractor
        try
        {
            var directories = ImageMetadataReader.ReadMetadata(filePath);
            void AddTag(string baseKey, string? value)
            {
                if (string.IsNullOrWhiteSpace(value)) return;
                // Deduplicate keys (e.g. multiple PNG-tEXt / Textual Data entries)
                var key = baseKey;
                var n = 2;
                while (imageInfo.ExifTags.ContainsKey(key))
                    key = $"{baseKey} ({n++})";
                imageInfo.ExifTags[key] = value;
            }

            // GIF: every frame has its own Control and Image block (an animation can have hundreds):
            // show a short summary, and one compact row per frame in the collapsed technical tags
            if (model.Extension == ".gif")
                AddGifFrameInfo(directories, imageInfo, AddTag);

            foreach (var directory in directories)
            {
                // WebpInfoReader already shows this (in more detail)
                if (directory is MetadataExtractor.Formats.WebP.WebPDirectory) continue;

                // GIF frames: handled above
                if (directory is MetadataExtractor.Formats.Gif.GifControlDirectory
                              or MetadataExtractor.Formats.Gif.GifImageDirectory) continue;

                // PSD: PsdInfoReader shows the header; the Photoshop resource tags are mostly binary internals
                if (model.Extension is ".psd" or ".psb")
                {
                    if (directory is MetadataExtractor.Formats.Photoshop.PsdHeaderDirectory) continue;
                    if (directory is MetadataExtractor.Formats.Photoshop.PhotoshopDirectory)
                    {
                        foreach (var t in directory.Tags.Where(t => t.Name == "Version Info"))
                            AddTag($"{directory.Name} / {t.Name}", t.Description);
                        continue;
                    }
                }

                // The XMP directory's only tag is a value count: list the properties themselves
                if (directory is MetadataExtractor.Formats.Xmp.XmpDirectory xmp)
                {
                    foreach (var (path, value) in xmp.GetXmpProperties())
                        AddTag($"XMP / {path}", value);
                    continue;
                }

                foreach (var tag in directory.Tags)
                    AddTag($"{directory.Name} / {tag.Name}", tag.Description);
            }

            // Date taken: EXIF DateTimeOriginal (camera wall-clock time) + offset tag when present
            foreach (var sub in directories.OfType<ExifSubIfdDirectory>())
            {
                if (!sub.TryGetDateTime(ExifDirectoryBase.TagDateTimeOriginal, out var taken)) continue;
                model.TakenLocal = DateTime.SpecifyKind(taken, DateTimeKind.Unspecified);
                var off = sub.GetString(ExifDirectoryBase.TagTimeZoneOriginal)?.Trim();
                if (!string.IsNullOrEmpty(off)
                    && TimeSpan.TryParse(off.TrimStart('+'), System.Globalization.CultureInfo.InvariantCulture, out var ts)
                    && Math.Abs(ts.TotalHours) <= 14)
                    model.TakenOffset = ts;
                break;
            }

            // HEIC/HEIF/AVIF: no GDI+ decoder, so take the size of the primary image from its properties
            if (HeifExtensions.Contains(model.Extension)
                && directories.OfType<MetadataExtractor.Formats.Heif.HeicImagePropertiesDirectory>().FirstOrDefault() is { } heif
                && heif.TryGetInt32(MetadataExtractor.Formats.Heif.HeicImagePropertiesDirectory.TagImageWidth, out var w)
                && heif.TryGetInt32(MetadataExtractor.Formats.Heif.HeicImagePropertiesDirectory.TagImageHeight, out var h))
            {
                imageInfo.Width = w;
                imageInfo.Height = h;
            }

            // RAW: the first IFD is usually a small thumbnail, so the picture size is the largest
            // image found in any EXIF directory
            if (RawExtensions.Contains(model.Extension))
            {
                foreach (var dir in directories.OfType<ExifDirectoryBase>())
                {
                    if (dir.TryGetInt32(ExifDirectoryBase.TagImageWidth, out var rw)
                        && dir.TryGetInt32(ExifDirectoryBase.TagImageHeight, out var rh)
                        && (long)rw * rh > (long)imageInfo.Width * imageInfo.Height)
                    {
                        imageInfo.Width = rw;
                        imageInfo.Height = rh;
                    }
                }
            }
        }
        catch
        {
            // EXIF read failure is non-critical
        }

        // For PNG files, read tEXt/iTXt chunks directly — MetadataExtractor can truncate or
        // mis-encode large text chunks (e.g. ComfyUI prompt/workflow JSON).
        if (model.Extension == ".png")
        {
            try { ReadPngTextChunks(filePath, imageInfo.PngTextChunks); }
            catch { }
        }

        model.ImageInfo = imageInfo;
    }

    /// <summary>Reads all tEXt/iTXt chunks of a PNG file into <paramref name="chunks"/> (keyword to text).</summary>
    internal static void ReadPngTextChunks(string filePath, Dictionary<string, string> chunks)
    {
        using var fs = File.OpenRead(filePath);
        Span<byte> hdr = stackalloc byte[8];
        fs.ReadExactly(hdr); // PNG signature

        Span<byte> buf4 = stackalloc byte[4];
        while (fs.Position <= fs.Length - 12)
        {
            fs.ReadExactly(buf4);
            int length = (buf4[0] << 24) | (buf4[1] << 16) | (buf4[2] << 8) | buf4[3];
            if (length < 0 || length > 50 * 1024 * 1024) break;

            fs.ReadExactly(buf4);
            var type = Encoding.ASCII.GetString(buf4);

            if (type is "tEXt" or "iTXt")
            {
                var data = new byte[length];
                fs.ReadExactly(data);
                fs.Seek(4, SeekOrigin.Current); // skip CRC

                int nullPos = Array.IndexOf(data, (byte)0);
                if (nullPos < 0) continue;

                var keyword = Encoding.UTF8.GetString(data, 0, nullPos);
                string text;

                if (type == "tEXt")
                {
                    text = Encoding.UTF8.GetString(data, nullPos + 1, length - nullPos - 1);
                }
                else // iTXt: keyword\0compFlag\0compMethod\0lang\0translatedKw\0text
                {
                    int pos = nullPos + 3; // skip compFlag, compMethod
                    while (pos < length && data[pos] != 0) pos++;  // skip lang
                    pos++;
                    while (pos < length && data[pos] != 0) pos++;  // skip translated keyword
                    pos++;
                    text = pos < length ? Encoding.UTF8.GetString(data, pos, length - pos) : "";
                }

                if (!string.IsNullOrWhiteSpace(text))
                    chunks[keyword] = text;
            }
            else if (type == "IEND")
            {
                break;
            }
            else
            {
                fs.Seek(length + 4, SeekOrigin.Current); // skip data + CRC
            }
        }
    }

    /// <summary>
    /// An M4A / MP4 from Suno keeps its comment in several pieces in the ©cmt atom ("made with suno", "created=...", "id=..."), and
    /// TagLib's Tag.Comment returns only the first one. When the atom has more than one piece they are joined with "; " (as ExifTool
    /// shows them) and used if that is longer than what was read before. A single piece (a Wan2GP JSON, an ordinary comment) is left as it was.
    /// </summary>
    private static string FullMp4Comment(TagLib.File tagFile, string current)
    {
        try
        {
            if (tagFile.GetTag(TagLib.TagTypes.Apple, false) is TagLib.Mpeg4.AppleTag apple)
            {
                var pieces = apple.GetText(new TagLib.ByteVector(new byte[] { 0xA9, (byte)'c', (byte)'m', (byte)'t' }));
                if (pieces.Length > 1)
                {
                    var joined = string.Join("; ", pieces);
                    if (joined.Length > current.Length) return joined;
                }
            }
        }
        catch { /* keep what was read */ }
        return current;
    }

    private static void CollectAudioInfo(string filePath, FileInfoModel model)
    {
        var audio = new AudioInfoModel();

        // TagLib# — reliable reading of standard tags, lyrics, and technical properties
        using var tagFile = TagLib.File.Create(filePath);
        var tag = tagFile.Tag;


        audio.Title       = tag.Title ?? "";
        audio.Artist      = tag.Performers?.Length > 0 ? string.Join(", ", tag.Performers) : "";
        audio.AlbumArtist = tag.AlbumArtists?.Length > 0 ? string.Join(", ", tag.AlbumArtists) : "";
        audio.Album       = tag.Album ?? "";
        audio.Year        = tag.Year > 0 ? tag.Year.ToString() : "";
        audio.TrackNumber = tag.Track > 0 ? (tag.TrackCount > 0 ? $"{tag.Track}/{tag.TrackCount}" : tag.Track.ToString()) : "";
        audio.Genre       = tag.Genres?.Length > 0 ? string.Join(", ", tag.Genres) : "";
        audio.Composer    = tag.Composers?.Length > 0 ? string.Join(", ", tag.Composers) : "";
        audio.Comment     = FullMp4Comment(tagFile, tag.Comment ?? "");
        audio.Lyrics      = tag.Lyrics ?? "";
        audio.HasCoverArt = tag.Pictures?.Length > 0;

        // Extract cover art — prefer FrontCover type, fall back to first picture
        if (audio.HasCoverArt)
        {
            var pictures = tag.Pictures ?? [];
            var picture = pictures.FirstOrDefault(p => p.Type == TagLib.PictureType.FrontCover)
                       ?? pictures[0];

            audio.CoverArtMimeType    = picture.MimeType ?? "image/jpeg";
            audio.CoverArtPictureType = FormatPictureType(picture.Type);
            audio.CoverArtDescription = picture.Description ?? "";
            audio.CoverArtBase64      = Convert.ToBase64String(picture.Data.Data);
        }

        // Explicitly read ID3v2 frames that require direct access.
        var id3v2 = tagFile.GetTag(TagLib.TagTypes.Id3v2) as TagLib.Id3v2.Tag;
        if (id3v2 != null)
        {
            // USLT — Unsynchronised Lyrics (tag.Lyrics can miss these when ID3v1 is also present)
            if (string.IsNullOrEmpty(audio.Lyrics))
            {
                foreach (var frame in id3v2.GetFrames<TagLib.Id3v2.UnsynchronisedLyricsFrame>())
                {
                    if (!string.IsNullOrWhiteSpace(frame.Text))
                    {
                        audio.Lyrics = frame.Text;
                        break;
                    }
                }
            }

            // Custom TXXX frames (e.g. "LYRICS", "UNSYNCED LYRICS", "UNSYNCEDLYRICS")
            if (string.IsNullOrEmpty(audio.Lyrics))
            {
                foreach (var frame in id3v2.GetFrames<TagLib.Id3v2.UserTextInformationFrame>())
                {
                    if (frame.Description.Contains("lyric", StringComparison.OrdinalIgnoreCase)
                        && frame.Text?.Length > 0)
                    {
                        audio.Lyrics = string.Join("\n", frame.Text);
                        break;
                    }
                }
            }

            // WOAS — Official audio source webpage (WWWAUDIOSOURCE)
            var woasFrame = id3v2.GetFrames<TagLib.Id3v2.UrlLinkFrame>()
                .FirstOrDefault(f => f.FrameId.ToString() == "WOAS");
            if (woasFrame != null)
                audio.AudioSourceUrl = woasFrame.Text?.FirstOrDefault() ?? "";
        }

        // No WOAS tag: a Suno WAV / M4A names the song in its comment (the page address is made from the id)
        if (string.IsNullOrWhiteSpace(audio.AudioSourceUrl))
            audio.AudioSourceUrl = AudioSourceReader.Read(filePath) ?? "";

        var props = tagFile.Properties;
        if (props != null)
        {
            audio.Duration   = FormatDuration(props.Duration);
            audio.Encoding   = props.Description?.Trim() ?? "";
            var aacProfile   = ReadAacProfile(props);
            if (aacProfile != "") audio.Encoding = audio.Encoding == "" ? aacProfile : $"{audio.Encoding}, {aacProfile}";
            audio.BitRate    = props.AudioBitrate > 0 ? $"{props.AudioBitrate} kbps" : "";
            audio.SampleRate = props.AudioSampleRate > 0 ? $"{props.AudioSampleRate} Hz" : "";
            audio.Channels   = props.AudioChannels > 0 ? props.AudioChannels.ToString() : "";
            audio.BitDepth   = props.BitsPerSample > 0 ? $"{props.BitsPerSample} bit" : "";
        }

        audio.Software = ReadEncoderSoftware(tagFile);

        // MetadataExtractor — supplementary raw tags (EXIF-style extended metadata)
        try
        {
            var directories = ImageMetadataReader.ReadMetadata(filePath);
            var brand = directories.OfType<MetadataExtractor.Formats.QuickTime.QuickTimeFileTypeDirectory>().FirstOrDefault()
                ?.GetString(MetadataExtractor.Formats.QuickTime.QuickTimeFileTypeDirectory.TagMajorBrand)?.Trim();
            if (!string.IsNullOrEmpty(brand))
                audio.Container = brand.ToLowerInvariant() is "m4a" or "m4b" ? BrandDisplay(brand) : $"{BrandDisplay(brand)} ({brand})";
            AddMetadataTags(directories, audio.AllTags, audio.MoreTags, (tagName, value) =>
            {
                // Skip binary picture data
                if (tagName.Contains("picture", StringComparison.OrdinalIgnoreCase) ||
                    tagName.Contains("cover", StringComparison.OrdinalIgnoreCase) ||
                    tagName.Contains("artwork", StringComparison.OrdinalIgnoreCase))
                    return "(binary data)";

                // Skip lyrics — already captured via TagLib#
                if (tagName.Contains("lyric", StringComparison.OrdinalIgnoreCase))
                    return null;

                return value;
            });
        }
        catch
        {
            // MetadataExtractor supplementary pass is non-critical
        }

        model.AudioInfo = audio;
    }

    // "m:ss (123.4s)", with the m:ss part rounded to the nearest second (like ExifTool)
    private static string FormatDuration(TimeSpan duration)
    {
        if (duration.TotalSeconds <= 0) return "";
        var rounded = TimeSpan.FromSeconds(Math.Round(duration.TotalSeconds, MidpointRounding.AwayFromZero));
        return $"{(int)rounded.TotalMinutes}:{rounded.Seconds:D2} ({duration.TotalSeconds:F1}s)";
    }

    // AAC profile of an MP4/M4A file, from the audio object type in the esds decoder config ("AAC-LC", "HE-AAC"...)
    private static string ReadAacProfile(TagLib.Properties props)
    {
        try
        {
            foreach (var codec in props.Codecs)
            {
                if (codec is not TagLib.Mpeg4.IsoAudioSampleEntry entry) continue;
                foreach (var box in entry.Children)
                {
                    if (box is not TagLib.Mpeg4.AppleElementaryStreamDescriptor esds) continue;
                    if (esds.ObjectTypeId != 0x40 || esds.DecoderConfig.Count == 0) continue; // 0x40 = MPEG-4 audio
                    return (esds.DecoderConfig[0] >> 3) switch
                    {
                        1  => "AAC Main",
                        2  => "AAC-LC",
                        3  => "AAC-SSR",
                        4  => "AAC-LTP",
                        5  => "HE-AAC",
                        29 => "HE-AAC v2",
                        _  => ""
                    };
                }
            }
        }
        catch
        {
            // Non-critical
        }
        return "";
    }

    // The software that wrote the file: RIFF INFO "ISFT" (WAV), ID3v2 "TSSE" (MP3), Xiph "ENCODER" (FLAC/Ogg), MP4 "©too" (M4A)
    private static string ReadEncoderSoftware(TagLib.File tagFile)
    {
        try
        {
            if (tagFile.GetTag(TagLib.TagTypes.RiffInfo) is TagLib.Riff.InfoTag info)
            {
                var isft = info.GetValuesAsStrings("ISFT").FirstOrDefault(s => !string.IsNullOrWhiteSpace(s));
                if (isft != null) return isft.Trim('\0', ' ');
            }
            if (tagFile.GetTag(TagLib.TagTypes.Id3v2) is TagLib.Id3v2.Tag id3v2)
            {
                var tsse = id3v2.GetTextAsString("TSSE");
                if (!string.IsNullOrWhiteSpace(tsse)) return tsse.Trim();
            }
            if (tagFile.GetTag(TagLib.TagTypes.Xiph) is TagLib.Ogg.XiphComment xiph)
            {
                var encoder = xiph.GetFirstField("ENCODER");
                if (!string.IsNullOrWhiteSpace(encoder)) return encoder.Trim();
            }
            if (tagFile.GetTag(TagLib.TagTypes.Apple) is TagLib.Mpeg4.AppleTag apple)
            {
                var too = apple.GetText(new TagLib.ByteVector(new byte[] { 0xA9, (byte)'t', (byte)'o', (byte)'o' })).FirstOrDefault(s => !string.IsNullOrWhiteSpace(s));
                if (too != null) return too.Trim();
            }
        }
        catch
        {
            // Non-critical
        }
        return "";
    }

    private static void CollectVideoInfo(string filePath, FileInfoModel model)
    {
        var video = new VideoInfoModel();

        // Primary source: Windows Shell property store (matches what Explorer shows)
        var shell = ShellPropertyReader.ReadVideo(filePath);
        video.Title   = shell.Title;
        video.Subject = shell.Subject;
        video.Comment = shell.Comment;
        video.Tags    = shell.Tags.Length > 0 ? string.Join("; ", shell.Tags) : "";
        video.Rating  = FormatRating(shell.Rating);
        video.AudioSourceUrl = AudioSourceReader.Read(filePath) ?? "";   // a Suno MP4: the song's page (C2PA provenance data)

        video.Duration = FormatDuration(shell.Duration);
        if (shell.FrameWidth > 0)  video.Width  = shell.FrameWidth;
        if (shell.FrameHeight > 0) video.Height = shell.FrameHeight;
        if (shell.FrameRate > 0)    video.FrameRate    = $"{shell.FrameRate:F2} fps";
        if (shell.DataRate > 0)     video.DataRate      = $"{shell.DataRate:N0} kbps";
        if (shell.TotalBitrate > 0) video.TotalBitrate  = $"{shell.TotalBitrate:N0} kbps";
        if (shell.AudioBitrate > 0)    video.AudioBitrate    = $"{shell.AudioBitrate:N0} kbps";
        if (shell.AudioSampleRate > 0) video.AudioSampleRate = $"{shell.AudioSampleRate / 1000.0:F3} kHz";
        if (shell.AudioChannels > 0)   video.AudioChannels   = shell.AudioChannels == 1 ? "1 (mono)"
                                                              : shell.AudioChannels == 2 ? "2 (stereo)"
                                                              : shell.AudioChannels.ToString();

        // Secondary source: TagLib# for any tags the Shell property store doesn't expose
        try
        {
            using var tagFile = TagLib.File.Create(filePath);
            var tag = tagFile.Tag;
            if (string.IsNullOrEmpty(video.Title))   video.Title   = tag.Title ?? "";
            if (string.IsNullOrEmpty(video.Comment)) video.Comment = tag.Comment ?? "";
            video.Comment = FullMp4Comment(tagFile, video.Comment);
            video.Creator   = tag.Performers?.Length > 0 ? string.Join(", ", tag.Performers) : "";
            video.Year      = tag.Year > 0 ? tag.Year.ToString() : "";
            video.Genre     = tag.Genres?.Length > 0 ? string.Join(", ", tag.Genres) : "";
            video.Copyright = tag.Copyright ?? "";
            video.Lyrics    = tag.Lyrics ?? "";

            // Cover art — prefer FrontCover type, fall back to first picture
            video.HasCoverArt = tag.Pictures?.Length > 0;
            if (video.HasCoverArt)
            {
                var pictures = tag.Pictures ?? [];
                var picture  = pictures.FirstOrDefault(p => p.Type == TagLib.PictureType.FrontCover)
                               ?? pictures[0];
                video.CoverArtMimeType    = picture.MimeType ?? "image/jpeg";
                video.CoverArtPictureType = FormatPictureType(picture.Type);
                video.CoverArtDescription = picture.Description ?? "";
                video.CoverArtBase64      = Convert.ToBase64String(picture.Data.Data);
            }

            // ID3v2 USLT frames (more reliable than tag.Lyrics when mixed tags are present)
            if (string.IsNullOrEmpty(video.Lyrics)
                && tagFile.TagTypes.HasFlag(TagLib.TagTypes.Id3v2))
            {
                var id3v2 = (TagLib.Id3v2.Tag)tagFile.GetTag(TagLib.TagTypes.Id3v2);
                foreach (var frame in id3v2.GetFrames<TagLib.Id3v2.UnsynchronisedLyricsFrame>())
                {
                    if (!string.IsNullOrWhiteSpace(frame.Text))
                    {
                        video.Lyrics = frame.Text;
                        break;
                    }
                }
            }

            var props = tagFile.Properties;
            if (props != null)
            {
                if (video.Width == 0)  video.Width  = props.VideoWidth;
                if (video.Height == 0) video.Height = props.VideoHeight;
                if (!string.IsNullOrEmpty(props.Description))
                    video.VideoCodec = props.Description;
            }
        }
        catch { }

        // Tertiary source: MetadataExtractor for raw atoms → AllTags table
        try
        {
            var directories = ImageMetadataReader.ReadMetadata(filePath);
            AddMetadataTags(directories, video.AllTags, video.MoreTags);
            ReadQuickTimeSummary(directories, video);
        }
        catch { }

        // Embedded track list: pick the reader from the file content, since files are
        // sometimes renamed (e.g. an MP4 saved as .mkv); fall back to the extension
        var ext = Path.GetExtension(filePath).ToLowerInvariant();
        var container = FileSignature.Detect(filePath);
        if (container == FileSignature.Matroska || (container == null && ext is ".mkv" or ".mka" or ".mks" or ".webm"))
            video.Tracks = MatroskaTrackReader.ReadTracks(filePath);
        else if (container == FileSignature.Mp4 || (container == null && ext is ".mp4" or ".m4v" or ".m4a" or ".mov" or ".3gp"))
            video.Tracks = Mp4TrackReader.ReadTracks(filePath);

        // Chapters: read from the container itself, no FFmpeg needed
        bool isMkv = container == FileSignature.Matroska || (container == null && ext is ".mkv" or ".mka" or ".mks" or ".webm");
        bool isMp4 = container == FileSignature.Mp4 || (container == null && ext is ".mp4" or ".m4v" or ".m4a" or ".mov" or ".3gp");
        if (isMkv || isMp4)
        {
            video.Chapters = ChapterReader.Read(filePath, isMkv, isMp4);
            video.ChaptersKnown = true;
        }

        if (video.Container == "" && container != null) video.Container = container.DisplayName;

        model.VideoInfo = video;
    }

    // QuickTime/MP4 dates count from 1904-01-01, so a 0 (= not set) shows as that date
    private static readonly DateTime QuickTimeEpoch = new(1904, 1, 1);

    /// <summary>
    /// Adds MetadataExtractor tags as "Directory / Tag" rows. Repeated directories (e.g. one
    /// QuickTime Track Header per track) are numbered so they don't overwrite each other.
    /// Rarely useful tags and unset dates go to <paramref name="more"/> (shown collapsed).
    /// <paramref name="transform"/> can change a value (tag name, value) or skip it (null).
    /// </summary>
    private static void AddMetadataTags(IReadOnlyList<MetadataExtractor.Directory> directories,
        Dictionary<string, string> tags, Dictionary<string, string> more,
        Func<string, string, string?>? transform = null)
    {
        var totals  = directories.GroupBy(d => d.Name.Trim()).ToDictionary(g => g.Key, g => g.Count());
        var counter = new Dictionary<string, int>();

        // Track Header durations are in the movie's time units: Time Scale units per second
        long timeScale = 0;
        directories.OfType<MetadataExtractor.Formats.QuickTime.QuickTimeMovieHeaderDirectory>().FirstOrDefault()
            ?.TryGetInt64(MetadataExtractor.Formats.QuickTime.QuickTimeMovieHeaderDirectory.TagTimeScale, out timeScale);

        foreach (var directory in directories)
        {
            var dirName = directory.Name.Trim();
            if (totals[dirName] > 1)
            {
                counter[dirName] = counter.GetValueOrDefault(dirName) + 1;
                dirName = $"{dirName} {counter[dirName]}";
            }

            foreach (var rawTag in directory.Tags)
            {
                var value = rawTag.Description ?? "";
                if (string.IsNullOrWhiteSpace(value)) continue;
                var tagName = rawTag.Name.Trim();

                if (transform != null)
                {
                    if (transform(tagName, value) is not { } changed) continue;
                    value = changed;
                }

                bool isMore = IsTechnicalTag(directory, rawTag.Type);
                var raw = directory.GetObject(rawTag.Type);

                if (raw is DateTime dt && dt == QuickTimeEpoch)
                {
                    value  = "Not set";
                    isMore = true;
                }
                else if (directory is MetadataExtractor.Formats.QuickTime.QuickTimeMovieHeaderDirectory)
                {
                    // MetadataExtractor calls the time scale "TrackId"
                    if (rawTag.Type == MetadataExtractor.Formats.QuickTime.QuickTimeMovieHeaderDirectory.TagTimeScale)
                        tagName = "Time scale";
                    else if (raw is TimeSpan ts)
                        value = FormatTimecode(ts);
                }
                else if (directory is MetadataExtractor.Formats.QuickTime.QuickTimeTrackHeaderDirectory
                         && rawTag.Type == MetadataExtractor.Formats.QuickTime.QuickTimeTrackHeaderDirectory.TagDuration
                         && timeScale > 0 && directory.TryGetInt64(rawTag.Type, out var units))
                {
                    value = FormatTimecode(TimeSpan.FromSeconds((double)units / timeScale));
                }

                (isMore ? more : tags)[$"{dirName} / {tagName}"] = value;
            }
        }
    }

    // File-structure details that hardly anyone needs (shown collapsed in the report)
    private static bool IsTechnicalTag(MetadataExtractor.Directory directory, int tagType)
    {
        switch (directory)
        {
            case MetadataExtractor.Formats.FileSystem.FileMetadataDirectory:
                return true; // file name, size and date: already in Basic Information
            case MetadataExtractor.Formats.QuickTime.QuickTimeFileTypeDirectory:
                return tagType == MetadataExtractor.Formats.QuickTime.QuickTimeFileTypeDirectory.TagMinorVersion;
            case MetadataExtractor.Formats.QuickTime.QuickTimeMovieHeaderDirectory:
                return tagType is not (MetadataExtractor.Formats.QuickTime.QuickTimeMovieHeaderDirectory.TagCreated
                                    or MetadataExtractor.Formats.QuickTime.QuickTimeMovieHeaderDirectory.TagModified
                                    or MetadataExtractor.Formats.QuickTime.QuickTimeMovieHeaderDirectory.TagDuration);
            case MetadataExtractor.Formats.QuickTime.QuickTimeTrackHeaderDirectory:
                return tagType is MetadataExtractor.Formats.QuickTime.QuickTimeTrackHeaderDirectory.TagVersion
                               or MetadataExtractor.Formats.QuickTime.QuickTimeTrackHeaderDirectory.TagFlags
                               or MetadataExtractor.Formats.QuickTime.QuickTimeTrackHeaderDirectory.TagLayer
                               or MetadataExtractor.Formats.QuickTime.QuickTimeTrackHeaderDirectory.TagAlternateGroup
                               or MetadataExtractor.Formats.QuickTime.QuickTimeTrackHeaderDirectory.TagVolume
                               or MetadataExtractor.Formats.QuickTime.QuickTimeTrackHeaderDirectory.TagMatrix;
            default:
                return false;
        }
    }

    // "1:30:11.456" (or "5.506" s → "0:00:05.506")
    private static string FormatTimecode(TimeSpan ts) => $"{(int)ts.TotalHours}:{ts:mm\\:ss\\.fff}";

    // Recording date, rotation and container brand from the QuickTime/MP4 headers
    private static void ReadQuickTimeSummary(IReadOnlyList<MetadataExtractor.Directory> directories, VideoInfoModel video)
    {
        if (directories.OfType<MetadataExtractor.Formats.QuickTime.QuickTimeMovieHeaderDirectory>().FirstOrDefault() is { } mvhd
            && mvhd.GetObject(MetadataExtractor.Formats.QuickTime.QuickTimeMovieHeaderDirectory.TagCreated) is DateTime created
            && created > QuickTimeEpoch)
            video.MediaCreated = created;

        // The video track is the one with a frame size
        foreach (var tkhd in directories.OfType<MetadataExtractor.Formats.QuickTime.QuickTimeTrackHeaderDirectory>())
        {
            if (tkhd.TryGetDouble(MetadataExtractor.Formats.QuickTime.QuickTimeTrackHeaderDirectory.TagWidth, out var w) && w > 0)
            {
                if (tkhd.TryGetDouble(MetadataExtractor.Formats.QuickTime.QuickTimeTrackHeaderDirectory.TagRotation, out var rot))
                    video.Rotation = ((int)Math.Round(rot) % 360 + 360) % 360;
                break;
            }
        }

        var brand = directories.OfType<MetadataExtractor.Formats.QuickTime.QuickTimeFileTypeDirectory>().FirstOrDefault()
            ?.GetString(MetadataExtractor.Formats.QuickTime.QuickTimeFileTypeDirectory.TagMajorBrand)?.Trim();
        if (!string.IsNullOrEmpty(brand))
            video.Container = $"{BrandDisplay(brand)} ({brand})";
    }

    // Friendly name for an MP4/QuickTime major brand ("ftyp" box)
    private static string BrandDisplay(string brand) => brand.ToLowerInvariant() switch
    {
        "qt"                                              => "QuickTime movie",
        "isom" or "iso2" or "iso4" or "iso5" or "iso6"
            or "mp41" or "mp42" or "avc1" or "dash"       => "MP4",
        "m4v" or "m4vh" or "m4vp"                         => "MP4 video (Apple M4V)",
        "m4a"                                             => "Apple iTunes AAC-LC (.M4A) Audio",
        "m4b"                                             => "Apple iTunes AAC-LC (.M4B) Audio Book",
        "3gp4" or "3gp5" or "3gp6" or "3ge6" or "3gg6"    => "3GPP",
        "3g2a" or "3g2b" or "3g2c"                        => "3GPP2",
        "xavc"                                            => "Sony XAVC",
        "msnv"                                            => "Sony MP4",
        "f4v"                                             => "Flash Video (F4V)",
        _                                                 => "MP4",
    };

    private static string FormatRating(uint rating) => rating switch
    {
        0         => "",
        <= 12     => "★☆☆☆☆ (1/5)",
        <= 37     => "★★☆☆☆ (2/5)",
        <= 62     => "★★★☆☆ (3/5)",
        <= 87     => "★★★★☆ (4/5)",
        _         => "★★★★★ (5/5)",
    };

    private static void CollectTextInfo(string filePath, FileInfoModel model)
    {
        var encoding = DetectEncoding(filePath, out bool hasBom);
        long lines = 0, words = 0, chars = 0;

        using var reader = new StreamReader(filePath, encoding, detectEncodingFromByteOrderMarks: true);
        string? line;
        while ((line = reader.ReadLine()) != null)
        {
            lines++;
            chars += line.Length + Environment.NewLine.Length;
            words += CountWords(line);
        }

        model.TextInfo = new TextInfoModel
        {
            LineCount = lines,
            WordCount = words,
            CharCount = chars,
            DetectedEncoding = encoding.EncodingName,
            HasBom = hasBom,
        };
    }

    private static void CollectAssemblyInfo(string filePath, FileInfoModel model)
    {
        using var stream = File.OpenRead(filePath);
        using var peReader = new PEReader(stream);

        if (!peReader.HasMetadata)
        {
            model.Warnings.Add("File is not a managed .NET assembly.");
            return;
        }

        var metadataReader = peReader.GetMetadataReader();
        var assemblyDef = metadataReader.GetAssemblyDefinition();
        var version = assemblyDef.Version;
        var assemblyVersion = $"{version.Major}.{version.Minor}.{version.Build}.{version.Revision}";

        var headers = peReader.PEHeaders;
        var architecture = headers.CoffHeader.Machine switch
        {
            Machine.I386 => "x86",
            Machine.Amd64 => "x64",
            Machine.Arm => "ARM",
            Machine.Arm64 => "ARM64",
            _ => headers.CoffHeader.Machine.ToString(),
        };

        string targetFramework = "";
        string runtimeVersion = "";

        foreach (var attrHandle in assemblyDef.GetCustomAttributes())
        {
            try
            {
                var attr = metadataReader.GetCustomAttribute(attrHandle);
                var ctorHandle = attr.Constructor;
                if (ctorHandle.Kind == HandleKind.MemberReference)
                {
                    var memberRef = metadataReader.GetMemberReference((MemberReferenceHandle)ctorHandle);
                    if (memberRef.Parent.Kind == HandleKind.TypeReference)
                    {
                        var typeRef = metadataReader.GetTypeReference((TypeReferenceHandle)memberRef.Parent);
                        var typeName = metadataReader.GetString(typeRef.Name);
                        if (typeName == "TargetFrameworkAttribute")
                        {
                            var value = attr.DecodeValue(new SimpleAttributeTypeProvider());
                            if (value.FixedArguments.Length > 0)
                                targetFramework = value.FixedArguments[0].Value?.ToString() ?? "";
                        }
                    }
                }
            }
            catch { }
        }

        // Referenced assemblies: all of them, sorted by name (the file lists them in the order the code first used them)
        var refs = new List<string>();
        foreach (var refHandle in metadataReader.AssemblyReferences)
        {
            var asmRef = metadataReader.GetAssemblyReference(refHandle);
            refs.Add(metadataReader.GetString(asmRef.Name));
        }
        refs.Sort(StringComparer.OrdinalIgnoreCase);

        model.AssemblyInfo = new AssemblyInfoModel
        {
            AssemblyVersion = assemblyVersion,
            TargetFramework = targetFramework,
            RuntimeVersion = runtimeVersion,
            IsManaged = true,
            Architecture = architecture,
            ReferencedAssemblies = refs,
        };
    }

    private static Encoding DetectEncoding(string filePath, out bool hasBom)
    {
        hasBom = false;
        byte[] bom = new byte[4];
        using var fs = File.OpenRead(filePath);
        int read = fs.Read(bom, 0, 4);

        if (read >= 3 && bom[0] == 0xEF && bom[1] == 0xBB && bom[2] == 0xBF)
        { hasBom = true; return Encoding.UTF8; }
        if (read >= 4 && bom[0] == 0x00 && bom[1] == 0x00 && bom[2] == 0xFE && bom[3] == 0xFF)
        { hasBom = true; return Encoding.UTF32; }
        if (read >= 2 && bom[0] == 0xFF && bom[1] == 0xFE)
        { hasBom = true; return Encoding.Unicode; }
        if (read >= 2 && bom[0] == 0xFE && bom[1] == 0xFF)
        { hasBom = true; return Encoding.BigEndianUnicode; }

        return Encoding.UTF8; // default assumption
    }

    private static long CountWords(string line)
    {
        if (string.IsNullOrWhiteSpace(line)) return 0;
        long count = 0;
        bool inWord = false;
        foreach (char c in line)
        {
            if (char.IsWhiteSpace(c)) inWord = false;
            else if (!inWord) { inWord = true; count++; }
        }
        return count;
    }

    internal static string FormatSize(long bytes)
    {
        if (bytes < 1024) return $"{bytes} B";
        if (bytes < 1024 * 1024) return $"{bytes / 1024.0:F2} KB";
        if (bytes < 1024L * 1024 * 1024) return $"{bytes / (1024.0 * 1024):F2} MB";
        return $"{bytes / (1024.0 * 1024 * 1024):F2} GB";
    }

    private static string FormatPictureType(TagLib.PictureType type)
    {
        // Insert a space before each capital letter after the first, e.g. "FrontCover" → "Front Cover"
        var name = type.ToString();
        var sb = new System.Text.StringBuilder();
        for (int i = 0; i < name.Length; i++)
        {
            if (i > 0 && char.IsUpper(name[i]))
                sb.Append(' ');
            sb.Append(name[i]);
        }
        return sb.ToString();
    }

    private static string FormatAttributes(FileAttributes attrs)
    {
        var parts = new List<string>();
        if (attrs.HasFlag(FileAttributes.ReadOnly)) parts.Add("ReadOnly");
        if (attrs.HasFlag(FileAttributes.Hidden)) parts.Add("Hidden");
        if (attrs.HasFlag(FileAttributes.System)) parts.Add("System");
        if (attrs.HasFlag(FileAttributes.Archive)) parts.Add("Archive");
        if (attrs.HasFlag(FileAttributes.Compressed)) parts.Add("Compressed");
        if (attrs.HasFlag(FileAttributes.Encrypted)) parts.Add("Encrypted");
        if (attrs.HasFlag(FileAttributes.Temporary)) parts.Add("Temporary");
        if (attrs.HasFlag(FileAttributes.Offline)) parts.Add("Offline");
        if (attrs.HasFlag(FileAttributes.NotContentIndexed)) parts.Add("NotContentIndexed");
        if (attrs.HasFlag(FileAttributes.ReparsePoint)) parts.Add("ReparsePoint");
        if (attrs.HasFlag(FileAttributes.SparseFile)) parts.Add("SparseFile");
        return parts.Count > 0 ? string.Join(", ", parts) : "Normal";
    }
}

// Minimal type provider for reading TargetFrameworkAttribute via System.Reflection.Metadata
internal sealed class SimpleAttributeTypeProvider
    : ICustomAttributeTypeProvider<object>
{
    public object GetPrimitiveType(PrimitiveTypeCode typeCode) => typeCode;
    public object GetSystemType() => typeof(Type);
    public object GetSZArrayType(object elementType) => Array.CreateInstance(typeof(object), 0).GetType();
    public object GetTypeFromDefinition(MetadataReader reader, TypeDefinitionHandle handle, byte rawTypeKind) => typeof(object);
    public object GetTypeFromReference(MetadataReader reader, TypeReferenceHandle handle, byte rawTypeKind) => typeof(object);
    public object GetTypeFromSerializedName(string name) => typeof(object);
    public PrimitiveTypeCode GetUnderlyingEnumType(object type) => PrimitiveTypeCode.Int32;
    public bool IsSystemType(object type) => type is Type t && t == typeof(Type);
}
