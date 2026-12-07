namespace CleanSweep.Core.Models;

public enum AppSource
{
    Win32Registry = 0,
    Msi = 1,
    Steam = 2,
    EpicGames = 3,
    Gog = 4,
    MicrosoftStore = 5
}

public enum AppCategory
{
    Program = 0,
    Game = 1,
    StoreApp = 2,
    SystemComponent = 3
}

public enum LeftoverKind
{
    Directory = 0,
    File = 1,
    Shortcut = 2,
    RegistryKey = 3
}

public enum LeftoverConfidence
{
    High = 0,
    Medium = 1
}

public enum InstallerKind
{
    Unknown = 0,
    Msi = 1,
    InnoSetup = 2,
    Nsis = 3,
    Squirrel = 4,
    InstallShield = 5,
    SteamProtocol = 6,
    EpicProtocol = 7,
    AppxPackage = 8
}
