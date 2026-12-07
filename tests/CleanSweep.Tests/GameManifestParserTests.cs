using CleanSweep.Core.Models;
using CleanSweep.Core.Parsers;

namespace CleanSweep.Tests;

public sealed class GameManifestParserTests
{
    [Fact]
    public void ParseSteamLibraryFolders_ExtractsAllLibraryRoots()
    {
        const string vdf = """
        "libraryfolders"
        {
            "0"
            {
                "path"		"C:\\Program Files (x86)\\Steam"
            }
            "1"
            {
                "path"		"D:\\SteamLibrary"
            }
        }
        """;

        var libs = GameManifestParser.ParseSteamLibraryFolders(vdf);
        Assert.Equal(2, libs.Count);
        Assert.Equal(@"C:\Program Files (x86)\Steam", libs[0]);
        Assert.Equal(@"D:\SteamLibrary", libs[1]);
    }

    [Fact]
    public void ParseSteamAppManifest_ParsesGameAndSkipsRedist()
    {
        const string acf = """
        "AppState"
        {
            "appid"		"1091500"
            "name"		"Cyberpunk 2077"
            "installdir"		"Cyberpunk 2077"
            "LastUpdated"		"1700000000"
            "SizeOnDisk"		"75161927680"
        }
        """;

        var game = GameManifestParser.ParseSteamAppManifest(acf, @"D:\SteamLibrary");
        Assert.NotNull(game);
        Assert.Equal("Cyberpunk 2077", game.DisplayName);
        Assert.Equal(AppSource.Steam, game.Source);
        Assert.Equal(AppCategory.Game, game.Category);
        Assert.Equal(@"D:\SteamLibrary\steamapps\common\Cyberpunk 2077", game.InstallLocation);
        Assert.Equal("steam://uninstall/1091500", game.UninstallString);
        Assert.Equal(75161927680L, game.EstimatedSizeBytes);

        const string redist = """
        "AppState"
        {
            "appid"		"228980"
            "name"		"Steamworks Common Redistributables"
        }
        """;
        Assert.Null(GameManifestParser.ParseSteamAppManifest(redist, @"D:\SteamLibrary"));
    }

    [Fact]
    public void ParseEpicManifest_ParsesMainGameAndSkipsDlc()
    {
        const string mainGameJson = """
        {
          "DisplayName": "Alan Wake 2",
          "InstallLocation": "D:/EpicGames/AlanWake2",
          "InstallSize": 85899345920,
          "AppName": "AlanWake2",
          "MainGameAppName": "AlanWake2",
          "AppVersionString": "1.2.0",
          "LaunchExecutable": "AlanWake2.exe"
        }
        """;

        var entry = GameManifestParser.ParseEpicManifest(mainGameJson, @"C:\ProgramData\Epic\Manifests\aw2.item");
        Assert.NotNull(entry);
        Assert.Equal("Alan Wake 2", entry.DisplayName);
        Assert.Equal(AppSource.EpicGames, entry.Source);
        Assert.Equal(@"D:\EpicGames\AlanWake2", entry.InstallLocation);
        Assert.Equal(@"D:\EpicGames\AlanWake2\AlanWake2.exe", entry.DisplayIconPath);

        const string dlcJson = """
        {
          "DisplayName": "Alan Wake 2 Deluxe Upgrade",
          "AppName": "AlanWake2DLC",
          "MainGameAppName": "AlanWake2"
        }
        """;
        Assert.Null(GameManifestParser.ParseEpicManifest(dlcJson, @"C:\ProgramData\Epic\Manifests\dlc.item"));
    }
}
