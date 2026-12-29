using System;
using System.IO;
using System.Reflection;

// The version (shown in Settings > Apps) is in ADMIN_CARD\AdminVersion.cs, shared with the admin tool.
[assembly: AssemblyTitle("Card Studio Admin Setup")]
[assembly: AssemblyProduct("Card Studio Admin")]
[assembly: AssemblyCompany("NPIC")]

namespace CardStudio.Setup
{
    /// <summary>
    /// Card Studio Admin's identity for the shared setup engine (the .cs files of Installer\CardStudio.Setup, compiled
    /// into CardStudioAdmin-Setup.exe). Same members as Installer\CardStudio.Setup\ProductInfo.cs; only the values differ.
    ///
    /// The private key (admin-private.key) is NOT in this setup: the setup file may be copied around, the key must not be.
    /// After installing, the administrator opens the key once and ADMIN_CARD remembers where it is.
    /// </summary>
    internal static class ProductInfo
    {
        public const string Name = "Card Studio Admin";
        public const string Publisher = "NPIC";

        /// <summary>File name of this setup, for the command-line help.</summary>
        public const string SetupExeName = "CardStudioAdmin-Setup.exe";

        /// <summary>Only one copy of this setup at a time (independent of Card Studio's setup).</summary>
        public const string MutexName = @"Global\CardStudio.Admin.Setup";

        /// <summary>Setup log in %TEMP%.</summary>
        public const string LogFileName = "CardStudioAdmin-Setup.log";

        /// <summary>Tooltip of the desktop and Start Menu shortcuts.</summary>
        public const string Description = "Manage the PCs that run Card Studio (administrator tool)";

        /// <summary>The admin tool needs no card fonts.</summary>
        public static readonly bool InstallFonts = false;

        /// <summary>
        /// Administrator tool: no shortcut on every user's desktop unless ticked (or /Desktop). The Start Menu shortcut is
        /// still made by default.
        /// </summary>
        public static readonly bool DesktopShortcutByDefault = false;

        /// <summary>Extra line on the "installed" page.</summary>
        public const string FinishedNote =
            "First start: click Admin Key…, then Open Key…, and choose your admin-private.key (the backup of Installer\\admin-private.key). " +
            "Card Studio Admin remembers it. The key is not part of this setup.";

        /// <summary>Shown when updating an existing installation.</summary>
        public const string UpdateKeepsText = "Your PC list, labels and settings are kept; your key file is not touched.";

        /// <summary>Uninstall: option to delete <see cref="UserDataFolder"/>, and what happened to it.</summary>
        public const string PurgeOptionText = "Also delete the PC list, labels, settings and remembered key location";
        public const string PurgeProgressText = "Removing the PC list and settings";
        public const string PurgeDoneText = "The PC list and settings were deleted too. Your key file was not touched.";
        /// <summary>{0} = <see cref="UserDataFolder"/>.</summary>
        public const string PurgeKeptText = "The PC list and settings in {0} were kept. Your key file was not touched.";

        /// <summary>
        /// No rule: ADMIN_CARD only receives replies to what it sends, on a random port. The rule named "Card Studio Admin"
        /// belongs to Card Studio's setup (UDP 8766 on the PCs); never use that name here, uninstalling would remove it.
        /// </summary>
        public static readonly string FirewallRuleName = null;
        public static readonly string FirewallRule = null;

        /// <summary>Main executable inside the payload.</summary>
        public const string ExeName = "ADMIN_CARD.exe";
        public const string ProcessName = "ADMIN_CARD";

        /// <summary>Copy of this setup exe placed in the install folder; it runs the uninstall.</summary>
        public const string UninstallerName = "uninstall.exe";

        /// <summary>List of installed files (relative paths), used by upgrade and uninstall.</summary>
        public const string ManifestName = "install.manifest";

        /// <summary>HKLM key read by Settings > Apps.</summary>
        public const string UninstallKey = @"Software\Microsoft\Windows\CurrentVersion\Uninstall\CardStudioAdmin";

        /// <summary>devices.xml, settings.xml and key-path.txt (Inventory.DataFolder in ADMIN_CARD).</summary>
        public const string AppDataFolderName = "CardStudio.Admin";

        /// <summary>No folder users replace files in.</summary>
        public static readonly string UserEditableFolder = null;

        /// <summary>.NET Framework 4.8.1 "Release" registry value (any OS).</summary>
        public const int MinNetFrameworkRelease = 533320;
        public const string NetFrameworkDownloadUrl = "https://dotnet.microsoft.com/download/dotnet-framework/net481";

        public const string PayloadResource = "CardStudio.Setup.payload.zip";
        public const string LogoResource = "CardStudio.Setup.logo.png";

        public static string Version
        {
            get
            {
                Version v = Assembly.GetExecutingAssembly().GetName().Version;
                return v.ToString(v.Revision > 0 ? 4 : 3);
            }
        }

        public static string DefaultInstallDir
        {
            get { return Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ProgramFiles), Name); }
        }

        public static string DesktopShortcut
        {
            get { return Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.CommonDesktopDirectory), Name + ".lnk"); }
        }

        /// <summary>Own Start Menu folder: uninstalling Card Studio never removes these shortcuts, and the other way round.</summary>
        public static string StartMenuFolder
        {
            get { return Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.CommonPrograms), Name); }
        }

        public static string UserDataFolder
        {
            get { return Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), AppDataFolderName); }
        }
    }
}
