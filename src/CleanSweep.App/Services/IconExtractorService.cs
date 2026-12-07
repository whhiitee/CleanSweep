using System.Collections.Concurrent;
using System.IO;
using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Interop;
using System.Windows.Media;
using System.Windows.Media.Imaging;

namespace CleanSweep.App.Services;

public static class IconExtractorService
{
    private const uint SHGFI_ICON = 0x000000100;
    private const uint SHGFI_SMALLICON = 0x000000001;

    private static readonly ConcurrentDictionary<string, ImageSource?> Cache = new(StringComparer.OrdinalIgnoreCase);

    private static readonly string[] IgnoredExePrefixes =
    [
        "unins", "setup", "install", "crash", "unitycrashhandler", "vc_redist", "vcredist", "dxsetup", "ue4prereq", "ueprereq", "dotnet"
    ];

    private static readonly HashSet<string> SkippedSubfolders = new(StringComparer.OrdinalIgnoreCase)
    {
        "logs", "log", "cache", "temp", "tmp", "redist", "_commonredist", "directx", "crashpad", "locales", "swiftshader"
    };

    public static ImageSource? GetIcon(string? displayIconPath, string? installLocation)
    {
        var candidate = CleanIconPath(displayIconPath);

        if ((string.IsNullOrWhiteSpace(candidate) || !File.Exists(candidate)) &&
            !string.IsNullOrWhiteSpace(installLocation) &&
            Directory.Exists(installLocation))
        {
            candidate = FindExecutableInFolder(installLocation, maxDepth: 3);
        }

        if (string.IsNullOrWhiteSpace(candidate) || !File.Exists(candidate))
            return null;

        return Cache.GetOrAdd(candidate, ExtractFromPath);
    }

    private static string? FindExecutableInFolder(string rootDir, int maxDepth)
    {
        var queue = new Queue<(string Dir, int Depth)>();
        queue.Enqueue((rootDir, 0));

        string? bestCandidate = null;
        long bestSize = -1;

        while (queue.Count > 0)
        {
            var (dir, depth) = queue.Dequeue();
            try
            {
                foreach (var file in Directory.EnumerateFiles(dir, "*.exe"))
                {
                    var name = Path.GetFileNameWithoutExtension(file);
                    if (IgnoredExePrefixes.Any(p => name.StartsWith(p, StringComparison.OrdinalIgnoreCase)))
                        continue;

                    var len = new FileInfo(file).Length;
                    // Prefer top-level executables, or largest binary in deeper game subdirs (e.g. game\bin\win64\cs2.exe)
                    var score = depth == 0 ? len + 500_000_000L : len;
                    if (score > bestSize)
                    {
                        bestSize = score;
                        bestCandidate = file;
                    }
                }

                if (depth < maxDepth)
                {
                    foreach (var sub in Directory.EnumerateDirectories(dir))
                    {
                        var folderName = Path.GetFileName(sub);
                        if (!SkippedSubfolders.Contains(folderName))
                            queue.Enqueue((sub, depth + 1));
                    }
                }
            }
            catch
            {
                // Ignore inaccessible subdirectories
            }
        }

        return bestCandidate;
    }

    private static string? CleanIconPath(string? raw)
    {
        if (string.IsNullOrWhiteSpace(raw))
            return null;

        var trimmed = raw.Trim().Trim('"');
        var commaIdx = trimmed.LastIndexOf(',');
        if (commaIdx > 0 && int.TryParse(trimmed[(commaIdx + 1)..].Trim(), out _))
            trimmed = trimmed[..commaIdx].Trim().Trim('"');

        return trimmed;
    }

    private static ImageSource? ExtractFromPath(string filePath)
    {
        try
        {
            var ext = Path.GetExtension(filePath);
            if (ext.Equals(".png", StringComparison.OrdinalIgnoreCase) ||
                ext.Equals(".jpg", StringComparison.OrdinalIgnoreCase) ||
                ext.Equals(".jpeg", StringComparison.OrdinalIgnoreCase))
            {
                var bitmap = new BitmapImage();
                bitmap.BeginInit();
                bitmap.UriSource = new Uri(filePath, UriKind.Absolute);
                bitmap.DecodePixelWidth = 32;
                bitmap.CacheOption = BitmapCacheOption.OnLoad;
                bitmap.EndInit();
                bitmap.Freeze();
                return bitmap;
            }

            var shinfo = new SHFILEINFO();
            var res = SHGetFileInfo(filePath, 0, ref shinfo, (uint)Marshal.SizeOf<SHFILEINFO>(), SHGFI_ICON | SHGFI_SMALLICON);
            if (res == nint.Zero || shinfo.hIcon == nint.Zero)
                return null;

            try
            {
                var source = Imaging.CreateBitmapSourceFromHIcon(
                    shinfo.hIcon,
                    Int32Rect.Empty,
                    BitmapSizeOptions.FromEmptyOptions());
                source.Freeze();
                return source;
            }
            finally
            {
                DestroyIcon(shinfo.hIcon);
            }
        }
        catch
        {
            return null;
        }
    }

    [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Unicode)]
    private struct SHFILEINFO
    {
        public nint hIcon;
        public int iIcon;
        public uint dwAttributes;
        [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 260)]
        public string szDisplayName;
        [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 80)]
        public string szTypeName;
    }

    [DllImport("shell32.dll", CharSet = CharSet.Unicode)]
    private static extern nint SHGetFileInfo(string pszPath, uint dwFileAttributes, ref SHFILEINFO psfi, uint cbFileInfo, uint uFlags);

    [DllImport("user32.dll")]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static extern bool DestroyIcon(nint hIcon);
}
