using CleanSweep.Core.Safety;

namespace CleanSweep.Tests;

public sealed class SafetyGuardTests
{
    [Theory]
    [InlineData(@"C:\")]
    [InlineData(@"D:\")]
    [InlineData(@"C:\Windows")]
    [InlineData(@"C:\Windows\System32")]
    [InlineData(@"C:\Program Files")]
    [InlineData(@"C:\Program Files (x86)")]
    [InlineData(@"C:\ProgramData")]
    [InlineData(@"C:\Users\TestUser\AppData\Roaming")]
    [InlineData(@"C:\Program Files (x86)\Steam")]
    [InlineData(@"D:\SteamLibrary\steamapps\common")]
    [InlineData(@"C:\Program Files\Microsoft")]
    public void IsSafeFileSystemTarget_BlocksCriticalAndSharedFolders(string path)
    {
        Assert.False(SafetyGuard.IsSafeFileSystemTarget(path));
    }

    [Theory]
    [InlineData(@"C:\Program Files\7-Zip")]
    [InlineData(@"C:\Users\TestUser\AppData\Roaming\Spotify")]
    [InlineData(@"D:\SteamLibrary\steamapps\common\Cyberpunk 2077")]
    [InlineData(@"C:\ProgramData\Epic\UnrealEngineLauncher\OldCache")]
    public void IsSafeFileSystemTarget_AllowsSpecificApplicationFolders(string path)
    {
        Assert.True(SafetyGuard.IsSafeFileSystemTarget(path));
    }

    [Theory]
    [InlineData(@"HKLM\SOFTWARE")]
    [InlineData(@"HKLM\SOFTWARE\Microsoft")]
    [InlineData(@"HKLM\SOFTWARE\Microsoft\Windows\CurrentVersion\Uninstall")]
    [InlineData(@"HKLM\SOFTWARE\WOW6432Node")]
    [InlineData(@"HKCU\Software\Valve")]
    [InlineData(@"HKCU\Software\Microsoft\Windows")]
    public void IsSafeRegistryTarget_BlocksSystemAndRootKeys(string keyPath)
    {
        Assert.False(SafetyGuard.IsSafeRegistryTarget(keyPath));
    }

    [Theory]
    [InlineData(@"HKCU\Software\Notion")]
    [InlineData(@"HKLM\SOFTWARE\7-Zip")]
    [InlineData(@"HKLM\SOFTWARE\Microsoft\Windows\CurrentVersion\Uninstall\MyApp_is1")]
    public void IsSafeRegistryTarget_AllowsAppSpecificKeys(string keyPath)
    {
        Assert.True(SafetyGuard.IsSafeRegistryTarget(keyPath));
    }

    [Theory]
    [InlineData("app", false)]
    [InlineData("game", false)]
    [InlineData("ab", false)]
    [InlineData("Cyberpunk 2077", true)]
    [InlineData("Obsidian", true)]
    public void IsMeaningfulToken_RejectsGenericTokens(string token, bool expected)
    {
        Assert.Equal(expected, SafetyGuard.IsMeaningfulToken(token));
    }
}
