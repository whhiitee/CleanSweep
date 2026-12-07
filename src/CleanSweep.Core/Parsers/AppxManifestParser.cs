using System.Xml.Linq;

namespace CleanSweep.Core.Parsers;

public readonly record struct AppxMetadata(
    string? DisplayName,
    string? PublisherDisplayName,
    string? LogoRelativePath);

/// <summary>
/// Extracts friendly display name, publisher name, and logo path from Store AppxManifest.xml.
/// </summary>
public static class AppxManifestParser
{
    private static readonly string[] TechnicalStoreSuffixes =
    [
        "VideoExtension",
        "VideoExtensions",
        "ImageExtension",
        "ImageExtensions",
        "MediaExtensions",
        "EncoderVideoExtension"
    ];

    private static readonly HashSet<string> TechnicalStoreExactNames = new(StringComparer.OrdinalIgnoreCase)
    {
        "Client.WebExperience",
        "ApplicationCompatibilityEnhancements",
        "WindowsAppRuntime",
        "VCLibs",
        "NET.Native"
    };

    public static AppxMetadata Parse(string? xmlContent)
    {
        if (string.IsNullOrWhiteSpace(xmlContent))
            return default;

        try
        {
            var doc = XDocument.Parse(xmlContent);
            var root = doc.Root;
            if (root is null)
                return default;

            var props = root.Elements().FirstOrDefault(e => e.Name.LocalName == "Properties");
            if (props is null)
                return default;

            var displayName = CleanResourceValue(props.Elements().FirstOrDefault(e => e.Name.LocalName == "DisplayName")?.Value);
            var publisher = CleanResourceValue(props.Elements().FirstOrDefault(e => e.Name.LocalName == "PublisherDisplayName")?.Value);
            var logo = CleanResourceValue(props.Elements().FirstOrDefault(e => e.Name.LocalName == "Logo")?.Value);

            // Also look for uap:VisualElements Square44x44Logo if Properties/Logo is absent
            if (string.IsNullOrWhiteSpace(logo))
            {
                var visual = root.Descendants().FirstOrDefault(e => e.Name.LocalName == "VisualElements");
                logo = CleanResourceValue(visual?.Attribute("Square44x44Logo")?.Value)
                    ?? CleanResourceValue(visual?.Attribute("Square150x150Logo")?.Value);
            }

            return new AppxMetadata(displayName, publisher, logo?.Replace('/', '\\'));
        }
        catch
        {
            return default;
        }
    }

    public static bool IsTechnicalStoreComponent(string packageName)
    {
        if (string.IsNullOrWhiteSpace(packageName))
            return false;

        foreach (var exact in TechnicalStoreExactNames)
        {
            if (packageName.Contains(exact, StringComparison.OrdinalIgnoreCase))
                return true;
        }

        foreach (var suffix in TechnicalStoreSuffixes)
        {
            if (packageName.EndsWith(suffix, StringComparison.OrdinalIgnoreCase))
                return true;
        }

        return false;
    }

    private static string? CleanResourceValue(string? value)
    {
        if (string.IsNullOrWhiteSpace(value))
            return null;

        var trimmed = value.Trim();
        if (trimmed.StartsWith("ms-resource:", StringComparison.OrdinalIgnoreCase))
            return null;

        return trimmed;
    }
}
