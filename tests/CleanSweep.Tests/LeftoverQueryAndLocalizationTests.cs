using CleanSweep.Core.Discovery;
using CleanSweep.Core.Models;
using CleanSweep.Core.Services;

namespace CleanSweep.Tests;

public sealed class LeftoverQueryAndLocalizationTests
{
    [Fact]
    public void LeftoverQueryBuilder_CleansVersionsAndScoresMatches()
    {
        var entry = new InstalledEntry
        {
            Id = "win32:test",
            DisplayName = "My Cool App (64-bit) v2.4.1",
            Publisher = "Cool Studio, Inc.",
            InstallLocation = @"C:\Program Files\MyCoolApp"
        };

        var query = LeftoverQueryBuilder.Build(entry);
        Assert.Contains("My Cool App", query.HighConfidenceNames);
        Assert.Contains("MyCoolApp", query.HighConfidenceNames);
        Assert.Equal("Cool Studio", query.PublisherName);

        Assert.Equal(LeftoverConfidence.High, LeftoverQueryBuilder.EvaluateFolderName("My Cool App", query));
        Assert.Equal(LeftoverConfidence.High, LeftoverQueryBuilder.EvaluateFolderName("MyCoolApp", query));
        Assert.Equal(LeftoverConfidence.Medium, LeftoverQueryBuilder.EvaluateFolderName("My Cool App Cache", query));
        Assert.Null(LeftoverQueryBuilder.EvaluateFolderName("Windows", query));
    }

    [Fact]
    public void Localization_RussianAndEnglishHaveExactKeyParity()
    {
        var ru = LocalizationService.Russian.Keys.OrderBy(k => k).ToArray();
        var en = LocalizationService.English.Keys.OrderBy(k => k).ToArray();

        Assert.Equal(ru, en);
        Assert.Equal("ru", LocalizationService.DetectDefaultLanguage("ru"));
        Assert.Equal("en", LocalizationService.DetectDefaultLanguage("de"));
    }
}
