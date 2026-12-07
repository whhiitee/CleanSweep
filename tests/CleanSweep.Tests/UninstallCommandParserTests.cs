using CleanSweep.Core.Models;
using CleanSweep.Core.Parsers;

namespace CleanSweep.Tests;

public sealed class UninstallCommandParserTests
{
    [Fact]
    public void Parse_QuotedAndUnquotedWithSpaces_SplitsCorrectly()
    {
        var quoted = UninstallCommandParser.Parse("\"C:\\Program Files\\App\\uninstall.exe\" /S");
        Assert.Equal(@"C:\Program Files\App\uninstall.exe", quoted.FileName);
        Assert.Equal("/S", quoted.Arguments);
        Assert.Equal(InstallerKind.Nsis, quoted.Kind);

        var unquoted = UninstallCommandParser.Parse(@"C:\Program Files (x86)\My App\unins000.exe /SILENT");
        Assert.Equal(@"C:\Program Files (x86)\My App\unins000.exe", unquoted.FileName);
        Assert.Equal("/SILENT", unquoted.Arguments);
        Assert.Equal(InstallerKind.InnoSetup, unquoted.Kind);
    }

    [Fact]
    public void BuildExecutionCommand_MsiAndInno_SynthesizesQuietFlags()
    {
        var msiEntry = new InstalledEntry
        {
            Id = "msi:1",
            DisplayName = "Test MSI",
            UninstallString = "MsiExec.exe /I{12345678-1234-1234-1234-1234567890AB}"
        };

        var quietMsi = UninstallCommandParser.BuildExecutionCommand(msiEntry, preferSilent: true);
        Assert.Equal("msiexec.exe", quietMsi.FileName);
        Assert.Equal("/X{12345678-1234-1234-1234-1234567890AB} /qn /norestart", quietMsi.Arguments);

        var innoEntry = new InstalledEntry
        {
            Id = "inno:1",
            DisplayName = "Test Inno",
            UninstallString = "\"C:\\Apps\\Test\\unins000.exe\""
        };
        var quietInno = UninstallCommandParser.BuildExecutionCommand(innoEntry, preferSilent: true);
        Assert.Equal("/VERYSILENT /SUPPRESSMSGBOXES /NORESTART", quietInno.Arguments);
    }

    [Fact]
    public void Parse_SteamProtocol_RecognizesSteam()
    {
        var cmd = UninstallCommandParser.Parse("steam://uninstall/730");
        Assert.Equal(InstallerKind.SteamProtocol, cmd.Kind);
        Assert.Equal("steam://uninstall/730", cmd.FileName);
    }
}
