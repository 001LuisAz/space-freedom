using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;

// Plain-language descriptions of common programs and the folders they keep.
static class Know
{
    // keyword (lower case, most specific first) | app name | what it does
    static readonly string[] Items =
    {
        "visual studio code|VS Code|Code editor for programming",
        "code|VS Code|Code editor for programming",
        "visual studio build tools|Visual Studio Build Tools|Compilers some Python packages and dev tools need",
        "visual studio|Visual Studio|Microsoft's big programming environment",
        "windows software development kit|Windows SDK|Toolbox for building Windows apps - not needed to use your PC",
        "windows kits|Windows SDK|Toolbox for building Windows apps - not needed to use your PC",
        "microsoft visual c++|Visual C++ runtime|Shared files many programs and games need to run - keep these",
        "microsoft .net|.NET runtime|Shared files many programs need to run - keep these",
        "unity hub|Unity Hub|Launcher that installs and manages Unity editors",
        "unityhub|Unity Hub|Launcher that installs and manages Unity editors",
        "tools for unity|Visual Studio Tools for Unity|Lets Visual Studio work with Unity",
        "unity|Unity|Game engine for making games",
        "android studio|Android Studio|Tool for making Android apps",
        "androidstudio|Android Studio|Tool for making Android apps",
        "android|Android SDK|Files for building and testing Android apps",
        "google chrome|Google Chrome|Web browser",
        "chrome|Google Chrome|Web browser",
        "googleupdater|Google Updater|Keeps Chrome and Google apps up to date",
        "google|Google apps (Chrome and others)|Google software",
        "mozilla firefox|Firefox|Web browser",
        "firefox|Firefox|Web browser",
        "mozilla|Firefox|Web browser",
        "microsoft edge|Microsoft Edge|Web browser that comes with Windows",
        "edge|Microsoft Edge|Web browser that comes with Windows",
        "onedrive|OneDrive|Syncs your files with Microsoft's cloud",
        "copilot|Microsoft Copilot|Microsoft's AI assistant app",
        "github copilot|GitHub Copilot CLI|AI coding assistant for the terminal",
        "github-copilot|GitHub Copilot|AI coding assistant",
        "github|GitHub|Tools for working with code on GitHub",
        "git|Git|Version control tool used by programmers",
        "python|Python|Programming language",
        "pip|Python (pip)|Python package cache",
        "node.js|Node.js|Runs JavaScript programs - used by developer tools",
        "npm-cache|Node.js (npm)|Cache of JavaScript packages - safe to clean",
        "npm|Node.js (npm)|JavaScript packages installed for developer tools",
        "7-zip|7-Zip|Opens and creates zip/rar/7z archives",
        "winrar|WinRAR|Opens and creates rar/zip archives",
        "adobe acrobat|Adobe Acrobat|Opens and edits PDF files",
        "adobe genuine|Adobe Genuine Service|Checks your Adobe apps are licensed - not needed for Acrobat Reader",
        "adobe|Adobe apps|Adobe software (Acrobat and others)",
        "apowersoft|Apowersoft|Screen recorder / converter tools",
        "apple mobile device|Apple Mobile Device Support|Lets your PC talk to an iPhone or iPad",
        "apple application support|Apple Application Support|Shared files for iTunes and Apple apps",
        "suporte para aplica|Apple Application Support|Shared files for iTunes and Apple apps",
        "bonjour|Bonjour|Apple's network discovery service (used by iTunes and printers)",
        "itunes|iTunes|Apple's music and iPhone backup app",
        "apple computer|Apple apps (iTunes)|iTunes, iPhone backups and Apple software",
        "apple|Apple apps|Apple software",
        "assistente de atualiza|Windows 10 Update Assistant|Old Windows upgrade tool - safe to uninstall",
        "update assistant|Windows 10 Update Assistant|Old Windows upgrade tool - safe to uninstall",
        "audacity|Audacity|Audio recording and editing",
        "autodesk sketchbook|Autodesk SketchBook|Drawing and painting app",
        "autodesk|Autodesk|Design and drawing software",
        "avast|Avast Antivirus|Antivirus protection",
        "kvrt|Kaspersky Virus Removal Tool|One-time virus scanner - safe to delete",
        "bitdefender|Bitdefender|Antivirus protection",
        "discord|Discord|Voice and text chat for friends and gaming",
        "disk savvy|Disk Savvy|Disk space analyser",
        "dokan|Dokan|Lets some apps create virtual drives",
        "easeus mobimover|EaseUS MobiMover|Transfers files between iPhone and PC",
        "easeus|EaseUS|EaseUS tools",
        "fl studio|FL Studio|Music production (making beats and songs)",
        "image-line|FL Studio|Music production (making beats and songs)",
        "il download manager|Image-Line Download Manager|Downloads FL Studio plugins",
        "gimp|GIMP|Photo editing",
        "g'mic|G'MIC for GIMP|Extra photo filters for GIMP",
        "intel(r) processor graphics|Intel graphics driver|Makes your screen and graphics work - keep it",
        "intel|Intel drivers|Drivers for your Intel hardware - keep them",
        "nvidia|NVIDIA drivers|Graphics card drivers - keep them",
        "realtek|Realtek drivers|Sound / network drivers - keep them",
        "mtg arena|MTG Arena|Magic: The Gathering card game",
        "wizards of the coast|MTG Arena|Magic: The Gathering card game",
        "steam|Steam|Game store and launcher",
        "epic games|Epic Games|Game store and launcher",
        "gog|GOG Galaxy|Game store and launcher",
        "riot|Riot Games|League of Legends / Valorant",
        "wondershare filmora|Filmora|Video editing",
        "filmora|Filmora|Video editing",
        "pdfelement|PDFelement|PDF editing",
        "wondershare|Wondershare apps|Filmora, PDFelement and other Wondershare tools",
        "qbittorrent|qBittorrent|Downloads torrent files",
        "telegram|Telegram|Messaging app",
        "whatsapp|WhatsApp|Messaging app",
        "spotify|Spotify|Music streaming",
        "zoom|Zoom|Video calls",
        "microsoft teams|Microsoft Teams|Chat and video calls",
        "teams|Microsoft Teams|Chat and video calls",
        "microsoft office|Microsoft Office|Word, Excel, PowerPoint",
        "office|Microsoft Office|Word, Excel, PowerPoint",
        "wps office|WPS Office|Office suite (documents, spreadsheets)",
        "kingsoft|WPS Office|Office suite (documents, spreadsheets)",
        "vlc|VLC|Video player",
        "obs|OBS Studio|Screen recording and streaming",
        "java|Java|Runs Java programs",
        "ldplayer|LDPlayer|Android emulator for playing phone games on PC",
        "3utools|3uTools|iPhone management tool",
        "imobie|iMobie|iPhone backup and transfer tools",
        "jetbrains|JetBrains|Programming tools",
        "team foundation|Visual Studio Team Foundation|Old Visual Studio add-on for teams",
        "vs_community|Visual Studio installer parts|Pieces of the Visual Studio installer",
        "packages|Microsoft Store apps|Data for apps from the Microsoft Store",
        "temp|Temporary files|Leftovers from installers and apps - safe to clean",
        "crashdumps|Crash reports|Reports from programs that crashed - safe to delete",
        "d3dscache|Graphics shader cache|Rebuilt automatically - safe to clean",
        "squirreltemp|App updater leftovers|Safe to delete",
        "programs|Programs installed for you only|Apps installed into your user folder",
        "connecteddevicesplatform|Windows|Windows device sync",
        "comms|Windows Mail & Calendar|Windows Mail and Calendar data",
        "microsoft|Windows and Microsoft apps|Windows, Edge, Office, OneDrive...",
        "virtualstore|Windows|Compatibility copies Windows keeps for old apps",
        ".gradle|Gradle (Android Studio)|Build cache for Android apps",
        ".nuget|NuGet|Package cache for C#/.NET programming",
        ".android|Android emulator|Android emulator images and settings",
        ".vscode|VS Code extensions|Extensions for VS Code",
        "hub|Unity Hub|Unity editors installed by Unity Hub",
        "program files (x86)|Programs (32-bit)|Where older 32-bit programs are installed",
        "program files|Programs|Where programs are installed",
        "programdata|Shared program data|Data programs share between all users",
        "users|User folders|Every account's personal files",
        "$recycle.bin|Recycle Bin|Things you deleted",
        "windows.old|Old Windows backup|Copy of your previous Windows",
        "perflogs|Windows|Windows performance logs",
        "recovery|Windows recovery|Needed to repair Windows - leave it",
        "system volume information|Windows|System restore points - managed by Windows",
        "gog games|GOG games|Games installed from GOG",
    };

    static string[] Find(string s)
    {
        s = (s ?? "").ToLowerInvariant();
        foreach (var it in Items) { var p = it.Split('|'); if (s == p[0]) return p; }
        foreach (var it in Items) { var p = it.Split('|'); if (p[0].Length >= 3 && s.Contains(p[0])) return p; }
        return null;
    }

    public static string ProgramWhat(string name, string publisher, string comments)
    {
        var p = Find(name);
        if (p != null) return p[2];
        if (!string.IsNullOrEmpty(comments) && comments.Length < 90) return comments;
        p = Find(publisher);
        if (p != null) return "From " + p[1];
        return "Installed program";
    }

    public static string AppFor(string folder, List<Prog> programs)
    {
        var p = Find(folder);
        if (p != null) return p[1] + "  -  " + p[2];
        var f = folder.ToLowerInvariant();
        if (f.Length >= 4)
        {
            var m = programs.FirstOrDefault(x => x.Name.ToLowerInvariant().Contains(f) || (x.Publisher ?? "").ToLowerInvariant().Contains(f));
            if (m != null) return m.Name;
            return "an app that may no longer be installed (no matching program found)";
        }
        return "an app or a Windows component";
    }

    public static string Describe(string path)
    {
        var name = Path.GetFileName((path ?? "").TrimEnd('\\'));
        var p = Find(name);
        if (p != null) return p[1] + "  -  " + p[2];
        return "Folder";
    }
}
