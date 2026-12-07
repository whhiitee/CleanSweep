using CleanSweep.Core.Parsers;

namespace CleanSweep.Tests;

public sealed class AppxManifestParserTests
{
    [Fact]
    public void Parse_ExtractsFriendlyMetadataAndIgnoresMsResourceTokens()
    {
        const string xml = """
        <?xml version="1.0" encoding="utf-8"?>
        <Package xmlns="http://schemas.microsoft.com/appx/manifest/foundation/windows10"
                 xmlns:uap="http://schemas.microsoft.com/appx/manifest/uap/windows10">
          <Properties>
            <DisplayName>Codex Desktop</DisplayName>
            <PublisherDisplayName>OpenAI</PublisherDisplayName>
            <Logo>Assets\StoreLogo.png</Logo>
          </Properties>
          <Applications>
            <Application Id="App">
              <uap:VisualElements Square44x44Logo="Assets\Square44x44Logo.png" />
            </Application>
          </Applications>
        </Package>
        """;

        var meta = AppxManifestParser.Parse(xml);
        Assert.Equal("Codex Desktop", meta.DisplayName);
        Assert.Equal("OpenAI", meta.PublisherDisplayName);
        Assert.Equal(@"Assets\StoreLogo.png", meta.LogoRelativePath);

        const string msResXml = """
        <Package xmlns="http://schemas.microsoft.com/appx/manifest/foundation/windows10">
          <Properties>
            <DisplayName>ms-resource:AppDisplayName</DisplayName>
            <PublisherDisplayName>Microsoft Corporation</PublisherDisplayName>
          </Properties>
        </Package>
        """;

        var resMeta = AppxManifestParser.Parse(msResXml);
        Assert.Null(resMeta.DisplayName);
        Assert.Equal("Microsoft Corporation", resMeta.PublisherDisplayName);
    }

    [Theory]
    [InlineData("AV1VideoExtension", true)]
    [InlineData("MicrosoftWindows.Client.WebExperience", true)]
    [InlineData("ApplicationCompatibilityEnhancements", true)]
    [InlineData("WindowsTerminal", false)]
    [InlineData("Codex", false)]
    public void IsTechnicalStoreComponent_ClassifiesSystemExtensions(string name, bool expected)
    {
        Assert.Equal(expected, AppxManifestParser.IsTechnicalStoreComponent(name));
    }
}
