using System;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.Diagnostics;
using System.Drawing;
using System.IO;
using System.Linq;
using System.Runtime.InteropServices;
using System.Threading;
using System.Windows.Forms;
using Microsoft.Win32;

class Prog { public string Name, Publisher, Comments, Cmd, RegKey, InstallDir; public long Size; public RegistryHive Hive; public RegistryView View; }
class Job { public string Path; public bool IsFile, KeepRoot, EmptyBin; public long Size = -1; }

partial class App : Form
{
    // ---------- groups ----------
    const int WIN = 0, PROG = 1, GAMES = 2, DEV = 3, INST = 4, MINE = 5, APPDATA = 6, CACHE = 7, RECYCLE = 8, OLDWIN = 9, OTHER = 10;
    static readonly string[] CatName = { "Windows", "Programs", "Games", "Developer tools", "Installers & archives", "Your files", "App data", "Caches & temporary files", "Recycle Bin", "Old Windows backup", "Other" };
    static readonly string[] CatGlyph = { "W", "P", "G", "</>", "EXE", "★", "A", "C", "♻", "OLD", "…" };
    static readonly Color[] CatColor = {
        Color.FromArgb(100, 116, 139), Color.FromArgb(59, 130, 246), Color.FromArgb(139, 92, 246), Color.FromArgb(6, 182, 212),
        Color.FromArgb(249, 115, 22), Color.FromArgb(236, 72, 153), Color.FromArgb(20, 184, 166), Color.FromArgb(34, 197, 94),
        Color.FromArgb(234, 179, 8), Color.FromArgb(239, 68, 68), Color.FromArgb(148, 163, 184) };
    static readonly string[] CatWhat = {
        "Windows itself and its memory files. Needed by your PC - protected.",
        "Apps you installed. Open to see each one and uninstall what you don't use.",
        "Installed games (Steam, GOG, Epic...). Uninstall games you've finished.",
        "Tools for making apps and games: Unity editors, Android SDK, Windows SDK...",
        "Setup files and zip/rar archives in Downloads. Usually safe to delete once installed or unpacked.",
        "Your pictures, videos, music, documents, desktop and downloads.",
        "Settings and data your apps keep. Open to see which app uses each folder.",
        "Temporary copies apps can rebuild. Safe to clean.",
        "Things you deleted. They still use space until the bin is emptied.",
        "A copy of your previous Windows from an upgrade. Safe to delete if all works.",
        "Everything else on the drive." };
    static readonly HashSet<string> InstExt = new HashSet<string>(new[] { ".exe", ".msi", ".msix", ".iso", ".zip", ".rar", ".7z", ".dmg", ".apk", ".img" }, StringComparer.OrdinalIgnoreCase);

    // ---------- window parts ----------
    AppBar bar = new AppBar(); Pill back = new Pill("‹  Back"), bin = new Pill("Recycle Bin");
    Label appTitle = new Label(), pageTitle = new Label(), pageSub = new Label();
    Panel pageHead = new Panel();
    UsageBar usage = new UsageBar();
    RowList list = new RowList();
    Progress prog = new Progress();
    Stack<Action> history = new Stack<Action>(); Action current;
    volatile int gen; volatile bool busy;
    static ConcurrentDictionary<string, long> sizeCache = new ConcurrentDictionary<string, long>(StringComparer.OrdinalIgnoreCase);
    List<Prog> programs = new List<Prog>();
    long binSize, binCount;

    // ---------- scan results ----------
    string root; long driveTotal, driveFree; bool scanned;
    long[] catSize = new long[CatName.Length];
    Dictionary<string, long> ruleSize = new Dictionary<string, long>(StringComparer.OrdinalIgnoreCase);
    Dictionary<string, int> ruleCat = new Dictionary<string, int>(StringComparer.OrdinalIgnoreCase);
    List<FileInfo> installers = new List<FileInfo>(), stale = new List<FileInfo>(), bigFiles = new List<FileInfo>();
    List<string> unityEditors = new List<string>(), sdks = new List<string>(), safeCachePaths = new List<string>();

    [STAThread]
    static void Main() { Application.EnableVisualStyles(); Application.Run(new App()); }

    App()
    {
        Text = "Space Freedom"; Width = 1200; Height = 800; MinimumSize = new Size(900, 600);
        Font = new Font("Segoe UI", 9.5f); BackColor = Theme.Bg; StartPosition = FormStartPosition.CenterScreen;

        appTitle.Text = "Space Freedom"; appTitle.ForeColor = Color.White; appTitle.BackColor = Color.Transparent;
        appTitle.Font = new Font("Segoe UI", 14f, FontStyle.Bold); appTitle.AutoSize = true;
        back.Click += delegate { Back(); }; back.Visible = false;
        bin.Click += delegate { EmptyBin(); };
        bar.Controls.Add(appTitle); bar.Controls.Add(back); bar.Controls.Add(bin);
        bar.Resize += delegate { Place(); };

        pageHead.Dock = DockStyle.Top; pageHead.Height = 92; pageHead.BackColor = Theme.Bg;
        pageTitle.Font = new Font("Segoe UI", 17f, FontStyle.Bold); pageTitle.ForeColor = Theme.Text; pageTitle.AutoSize = true; pageTitle.Location = new Point(18, 12);
        pageSub.ForeColor = Theme.Sub; pageSub.Location = new Point(21, 52); pageSub.AutoSize = false; pageSub.Height = 38;
        pageHead.Controls.Add(pageTitle); pageHead.Controls.Add(pageSub);
        pageHead.Resize += delegate { pageSub.Width = pageHead.Width - 40; };

        usage.PartClicked += i => OpenCat(i);
        usage.Describe = i => CatName[i] + "  -  " + Fmt(catSize[i]) + "  (click to open)";
        list.Font = Font;

        Controls.Add(list); Controls.Add(usage); Controls.Add(pageHead); Controls.Add(bar); Controls.Add(prog);
        Shown += delegate { Place(); LoadPrograms(); UpdateBin(); Go(ShowScanning); Scan(); };
    }
    void Place()
    {
        back.Location = new Point(14, 13);
        appTitle.Location = new Point(back.Visible ? back.Right + 14 : 18, 16);
        bin.Location = new Point(bar.Width - bin.Width - 16, 13);
    }

    // ================= helpers =================
    public static string Fmt(long b)
    {
        if (b < 0) return "";
        string[] u = { "B", "KB", "MB", "GB", "TB" }; double v = b; int i = 0;
        while (v >= 1024 && i < 4) { v /= 1024; i++; }
        return v.ToString(i == 0 ? "0" : "0.0") + " " + u[i];
    }
    void UI(Action a) { if (IsHandleCreated) BeginInvoke(a); }
    static bool Ask(string q, string title) { return MessageBox.Show(q, title, MessageBoxButtons.YesNo, MessageBoxIcon.Question) == DialogResult.Yes; }
    static void Say(string s, string title) { MessageBox.Show(s, title, MessageBoxButtons.OK, MessageBoxIcon.Information); }
    static string Ago(DateTime t)
    {
        var d = (DateTime.Now - t).TotalDays;
        if (d < 1) return "today"; if (d < 2) return "yesterday"; if (d < 60) return (int)d + " days ago";
        if (d < 730) return (int)(d / 30) + " months ago"; return (int)(d / 365) + " years ago";
    }
    static void Reveal(string p) { Process.Start("explorer.exe", "/select,\"" + p + "\""); }

    long DirSize(string p, int g)
    {
        long c; if (sizeCache.TryGetValue(p, out c)) return c;
        if (g != gen) throw new OperationCanceledException();
        long t = 0; FileInfo[] files = null; DirectoryInfo[] dirs = null;
        try { var di = new DirectoryInfo(p); files = di.GetFiles(); dirs = di.GetDirectories(); } catch { }
        if (files != null) foreach (var f in files) t += f.Length;
        if (dirs != null) foreach (var s in dirs) if ((s.Attributes & FileAttributes.ReparsePoint) == 0) t += DirSize(s.FullName, g);
        sizeCache[p] = t; return t;
    }
    static void Invalidate(string p)
    {
        long dummy; p = p.TrimEnd('\\');
        foreach (var k in sizeCache.Keys.Where(k => k.StartsWith(p + "\\", StringComparison.OrdinalIgnoreCase)).ToList()) sizeCache.TryRemove(k, out dummy);
        for (var d = p; !string.IsNullOrEmpty(d); d = Path.GetDirectoryName(d)) sizeCache.TryRemove(d, out dummy);
    }

    // ================= navigation =================
    void Go(Action page) { if (current != null) history.Push(current); current = page; page(); }
    void Back() { if (history.Count == 0) return; current = history.Pop(); current(); }
    void Home() { history.Clear(); current = ShowHome; ShowHome(); }

    void SetPage(string title, string sub, List<Row> rows, bool sort, bool showBar)
    {
        ++gen; pageTitle.Text = title; pageSub.Text = sub; usage.Visible = showBar;
        back.Visible = history.Count > 0; Place();
        list.SetRows(rows); if (sort) list.SortBySize();
        int g = gen;
        var pending = rows.Where(r => r.Size == -1 && (r.Data is List<string> || (r.Path != null && Directory.Exists(r.Path)))).ToList();
        if (pending.Count == 0) return;
        ThreadPool.QueueUserWorkItem(delegate
        {
            try
            {
                foreach (var r in pending)
                {
                    var paths = r.Data as List<string> ?? new List<string> { r.Path };
                    long s = 0; foreach (var p in paths) s += DirSize(p, g);
                    UI(delegate { if (g != gen) return; r.Size = s; if (sort) list.SortBySize(); else list.Invalidate(); });
                }
            }
            catch (OperationCanceledException) { }
        });
    }

    // ================= rows =================
    static string Kind(string ext, out Color c, out string glyph)
    {
        ext = (ext ?? "").ToLowerInvariant(); glyph = ext.TrimStart('.').ToUpperInvariant(); if (glyph.Length > 4 || glyph == "") glyph = "FILE";
        if (",.mp4,.mkv,.avi,.mov,.wmv,.webm,.flv,.m4v,.mpg,.ts,".Contains("," + ext + ",")) { c = Color.FromArgb(239, 68, 68); return "Video"; }
        if (",.jpg,.jpeg,.png,.gif,.bmp,.heic,.webp,.tif,.tiff,.raw,.psd,.svg,".Contains("," + ext + ",")) { c = Color.FromArgb(236, 72, 153); return "Picture"; }
        if (",.mp3,.wav,.flac,.aac,.ogg,.m4a,.wma,.flp,".Contains("," + ext + ",")) { c = Color.FromArgb(139, 92, 246); return "Music / audio"; }
        if (",.pdf,.doc,.docx,.xls,.xlsx,.ppt,.pptx,.txt,.odt,.rtf,.csv,".Contains("," + ext + ",")) { c = Color.FromArgb(59, 130, 246); return "Document"; }
        if (",.exe,.msi,.msix,.apk,".Contains("," + ext + ",")) { c = Color.FromArgb(249, 115, 22); return "Program / installer"; }
        if (",.zip,.rar,.7z,.tar,.gz,.iso,.img,.bin,.cab,".Contains("," + ext + ",")) { c = Color.FromArgb(234, 179, 8); return "Archive / disk image"; }
        c = Color.FromArgb(148, 163, 184); return "File";
    }
    Row FileRow(FileInfo f)
    {
        Color c; string glyph; var kind = Kind(f.Extension, out c, out glyph);
        var r = new Row { Title = f.Name, Sub = kind + "  ·  changed " + Ago(f.LastWriteTime) + "  ·  " + f.DirectoryName, Size = f.Length, Color = c, Glyph = glyph, Path = f.FullName, Actions = new[] { "Show", "Delete" } };
        r.Do["Show"] = delegate { Reveal(f.FullName); };
        r.Do["Delete"] = delegate { DeleteRows(new List<Row> { r }, f.Name, null); };
        return r;
    }
    Row DirRow(string path, string sub, string title = null, Func<FileInfo, bool> filter = null, string warn = null)
    {
        long c; var r = new Row { Title = title ?? Path.GetFileName(path.TrimEnd('\\')), Sub = sub ?? Know.Describe(path), Path = path, Color = Color.FromArgb(245, 158, 11),
            Size = sizeCache.TryGetValue(path, out c) ? c : -1, Actions = new[] { "Open", "Delete" } };
        if (r.Title == "") r.Title = path;
        r.Glyph = r.Title.TrimStart('.', '$').Length > 0 ? r.Title.TrimStart('.', '$').Substring(0, 1).ToUpperInvariant() : "D";
        r.Do["open"] = r.Do["Open"] = delegate { OpenFolder(path, filter, sub); };
        r.Do["Delete"] = delegate { DeleteRows(new List<Row> { r }, r.Title, warn); };
        return r;
    }

    // ================= pages =================
    void ShowScanning()
    {
        SetPage("Looking at your PC...", "Space Freedom is reading every folder on your drive to work out what is using the space. This takes a minute or two.", new List<Row>(), false, false);
    }

    void ShowHome()
    {
        if (!scanned) { ShowScanning(); return; }
        var rows = new List<Row>();
        rows.Add(new Row { Header = true, Title = "What's using your space", Sub = "Click a group (or a colour in the bar) to look inside" });
        foreach (var i in Enumerable.Range(0, CatName.Length).OrderByDescending(k => catSize[k]))
        {
            if (catSize[i] < 1 << 20) continue;
            var ci = i; var r = new Row { Title = CatName[i], Sub = CatWhat[i], Size = catSize[i], Color = CatColor[i], Glyph = CatGlyph[i], Actions = new[] { i == WIN ? "Protected" : "Open" } };
            r.Do["open"] = r.Do[r.Actions[0]] = delegate { OpenCat(ci); };
            rows.Add(r);
        }
        var sug = Suggestions();
        if (sug.Count > 0) { rows.Add(new Row { Header = true, Title = "Suggestions", Sub = "Easiest space to free, biggest first" }); rows.AddRange(sug); }
        rows.Add(new Row { Header = true, Title = "Tools" });
        var t1 = new Row { Title = "Biggest files on your PC", Sub = "The " + bigFiles.Count + " largest files (50 MB or more), wherever they are", Size = -2, Color = Theme.Indigo, Glyph = "BIG", Actions = new[] { "Open" } };
        t1.Do["open"] = t1.Do["Open"] = delegate { Go(() => ShowFiles("Biggest files", "The largest files on your drive. Leave anything under Windows alone. Delete moves a file to the Recycle Bin.", bigFiles)); };
        var t2 = new Row { Title = "Browse every folder", Sub = "Look through the whole drive, biggest folders first", Size = -2, Color = Color.FromArgb(245, 158, 11), Glyph = root.Substring(0, 1), Actions = new[] { "Open" } };
        t2.Do["open"] = t2.Do["Open"] = delegate { OpenFolder(root, null, "Your whole drive"); };
        rows.Add(t1); rows.Add(t2);

        usage.Total = driveTotal; usage.Parts.Clear();
        foreach (var i in Enumerable.Range(0, CatName.Length).OrderByDescending(k => catSize[k])) if (catSize[i] > 0) usage.Parts.Add(Tuple.Create(CatColor[i], catSize[i], i));
        usage.Invalidate();
        int pct = (int)(100.0 * driveFree / Math.Max(1, driveTotal));
        SetPage(root.TrimEnd('\\') + "   " + Fmt(driveTotal - driveFree) + " used  ·  " + Fmt(driveFree) + " free",
            (pct < 10 ? "Your drive is almost full (" + pct + "% free). " : pct + "% of your drive is free. ") + "Grey at the end of the bar is free space.", rows, false, true);
        pageSub.ForeColor = pct < 10 ? Theme.Red : Theme.Sub;
    }

    void OpenCat(int i)
    {
        switch (i)
        {
            case WIN: Say("These are Windows' own files.\n\nDeleting or moving them can stop your PC from starting, so Space Freedom keeps them locked.\n\nTo free space used by Windows, use the Caches and Recycle Bin groups instead.", "Windows files are protected"); return;
            case PROG: Go(ShowPrograms); return;
            case MINE: Go(ShowYourFiles); return;
            case APPDATA: Go(ShowAppData); return;
            case CACHE: Go(ShowCaches); return;
            case RECYCLE: Go(ShowBin); return;
            case INST: Go(() => ShowFiles("Installers & archives", "Setup files and zip/rar archives in your Downloads. Once a program is installed, or an archive unpacked, these copies aren't needed.", installers)); return;
            default: Go(() => ShowRoots(i)); return;
        }
    }

    void ShowRoots(int cat)
    {
        var rows = ruleCat.Where(k => k.Value == cat && ruleSize.ContainsKey(k.Key) && ruleSize[k.Key] > 1 << 20)
            .Select(k => { var r = DirRow(k.Key, null); r.Size = ruleSize[k.Key]; r.Title = cat == OTHER ? k.Key : r.Title; return r; }).ToList();
        SetPage(CatName[cat], CatWhat[cat] + " Click a folder to look inside. Delete moves it to the Recycle Bin.", rows, true, false);
    }

    void ShowYourFiles()
    {
        var u = Environment.GetFolderPath(Environment.SpecialFolder.UserProfile);
        var rows = new List<Row>();
        Action<string, string, string> add = (p, t, s) => { if (Directory.Exists(p)) rows.Add(DirRow(p, s, t)); };
        add(Environment.GetFolderPath(Environment.SpecialFolder.MyPictures), "Pictures", "Your photos and images");
        add(Path.Combine(u, "Videos"), "Videos", "Your videos and screen recordings");
        add(Environment.GetFolderPath(Environment.SpecialFolder.MyMusic), "Music", "Your songs and audio");
        add(Environment.GetFolderPath(Environment.SpecialFolder.MyDocuments), "Documents", "Your documents and files apps save for you");
        add(Environment.GetFolderPath(Environment.SpecialFolder.DesktopDirectory), "Desktop", "Everything on your desktop");
        var dl = Path.Combine(u, "Downloads");
        if (Directory.Exists(dl))
        {
            var r = DirRow(dl, "Downloaded media and files (installers are under Installers & archives)", "Downloads", f => !InstExt.Contains(f.Extension));
            r.Do.Remove("Delete"); r.Actions = new[] { "Open" }; rows.Add(r);
        }
        add(Path.Combine(u, "OneDrive"), "OneDrive", "Files synced with OneDrive");
        foreach (var r in rows) if (r.Title != "Downloads") { r.Do.Remove("Delete"); r.Actions = new[] { "Open" }; } // never delete a whole personal folder by accident
        SetPage("Your files", "Your personal files. Open a folder to see every file with its size, biggest first, then click Delete on anything you don't want. Deleted files go to the Recycle Bin, so you can still get them back.", rows, true, false);
    }

    void ShowAppData()
    {
        var rows = new List<Row>();
        var warn = "The app that uses this folder may lose its settings, logins or saved data. Only delete folders of apps you no longer use.";
        foreach (var where in new[] { "Local", "Roaming", "LocalLow" })
        {
            var p = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.UserProfile), "AppData", where);
            try
            {
                foreach (var d in new DirectoryInfo(p).GetDirectories())
                    if ((d.Attributes & FileAttributes.ReparsePoint) == 0)
                        rows.Add(DirRow(d.FullName, "Used by " + Know.AppFor(d.Name, programs) + "   ·   AppData\\" + where, null, null, warn));
            }
            catch { }
        }
        SetPage("App data", "Settings and data your apps keep, one folder per app. Each card says which app uses it. Deleting a folder can make that app lose its settings - best for apps you've uninstalled.", rows, true, false);
    }

    void ShowCaches()
    {
        var rows = new List<Row>();
        var all = new Row { Title = "Clean all safe caches", Sub = "Empties every cache below that is marked safe. Apps rebuild them when needed.", Size = -1, Color = Theme.Green, Glyph = "✓", Actions = new[] { "Clean all" }, Data = new List<string>() };
        rows.Add(all);
        foreach (var c in Caches)
        {
            var paths = c.Skip(3).Cast<string>().SelectMany(Resolve).Distinct(StringComparer.OrdinalIgnoreCase).ToList();
            if (paths.Count == 0) continue;
            bool safe = (bool)c[1]; if (safe) ((List<string>)all.Data).AddRange(paths);
            var r = new Row { Title = (string)c[0], Sub = (safe ? "Safe to clean  ·  " : "Check first  ·  ") + (string)c[2], Color = safe ? CatColor[CACHE] : Color.FromArgb(249, 115, 22), Glyph = ((string)c[0]).Substring(0, 1), Data = paths, Actions = new[] { "Open", "Clean" } };
            r.Do["Clean"] = delegate { CleanRows(new List<Row> { r }, r.Title); };
            r.Do["open"] = r.Do["Open"] = delegate
            {
                if (paths.Count == 1) OpenFolder(paths[0], null, (string)c[2]);
                else Go(() => SetPage((string)c[0], (string)c[2], paths.Select(p => DirRow(p, p)).ToList(), true, false));
            };
            rows.Add(r);
        }
        all.Do["Clean all"] = delegate { CleanRows(new List<Row> { all }, "all safe caches"); };
        SetPage("Caches & temporary files", "Temporary copies apps keep to load faster. Cleaning them is safe - apps rebuild what they need. Close browsers and Discord first for the best result.", rows, true, false);
        list.Rows.Remove(all); list.Rows.Insert(0, all); list.Invalidate();
    }

    void ShowPrograms()
    {
        var rows = programs.Select(p =>
        {
            var r = new Row { Title = p.Name, Sub = Know.ProgramWhat(p.Name, p.Publisher, p.Comments) + (string.IsNullOrEmpty(p.Publisher) ? "" : "   ·   " + p.Publisher),
                Size = p.Size > 0 ? p.Size : -2, Color = Theme.Hash(p.Publisher ?? p.Name), Glyph = p.Name.Substring(0, 1).ToUpperInvariant(), Actions = new[] { "Uninstall" } };
            r.Do["Uninstall"] = delegate { Uninstall(p); };
            return r;
        }).ToList();
        SetPage("Programs", programs.Count + " programs installed, biggest first. Click Uninstall to remove one - its own uninstaller will open.", rows, true, false);
    }

    void ShowFiles(string title, string sub, List<FileInfo> files)
    {
        var rows = files.Where(f => File.Exists(f.FullName)).Select(f => FileRow(f)).ToList();
        if (rows.Count > 1)
        {
            var all = new Row { Title = "Delete all " + rows.Count + " files", Sub = "Moves every file on this page to the Recycle Bin", Size = rows.Sum(r => r.Size), Color = Theme.Red, Glyph = "ALL", Actions = new[] { "Delete all" } };
            all.Do["Delete all"] = delegate { DeleteRows(list.Rows.Where(r => r != all && r.Path != null).ToList(), rows.Count + " files", null); };
            rows.Insert(0, all);
        }
        SetPage(title, sub, rows, false, false);
    }

    void ShowBin()
    {
        UpdateBin();
        var r = new Row { Title = "Recycle Bin", Sub = binCount + " items you deleted. They still use space until the bin is emptied. Once emptied they can't be restored.", Size = binSize, Color = CatColor[RECYCLE], Glyph = "♻", Tall = true, Actions = new[] { "Open bin", "Empty bin" } };
        r.Do["Open bin"] = delegate { Process.Start("explorer.exe", "shell:RecycleBinFolder"); };
        r.Do["Empty bin"] = delegate { EmptyBin(); };
        SetPage("Recycle Bin", "Everything deleted with Space Freedom lands here first, so you can change your mind.", new List<Row> { r }, false, false);
    }

    static bool IsWindowsPath(string p)
    {
        var w = Environment.GetFolderPath(Environment.SpecialFolder.Windows).TrimEnd('\\');
        p = p.TrimEnd('\\');
        return p.Equals(w, StringComparison.OrdinalIgnoreCase) || p.StartsWith(w + "\\", StringComparison.OrdinalIgnoreCase);
    }
    void OpenFolder(string path, Func<FileInfo, bool> filter, string sub)
    {
        if (IsWindowsPath(path) && !path.TrimEnd('\\').EndsWith("SoftwareDistribution\\Download", StringComparison.OrdinalIgnoreCase) && !path.TrimEnd('\\').EndsWith("Windows\\Temp", StringComparison.OrdinalIgnoreCase))
        { OpenCat(WIN); return; }
        Go(() => ShowFolder(path, filter, sub));
    }
    void ShowFolder(string path, Func<FileInfo, bool> filter, string sub)
    {
        var rows = new List<Row>();
        try
        {
            var di = new DirectoryInfo(path);
            foreach (var d in di.GetDirectories()) if ((d.Attributes & FileAttributes.ReparsePoint) == 0) rows.Add(DirRow(d.FullName, Know.Describe(d.FullName)));
            foreach (var f in di.GetFiles()) if (filter == null || filter(f)) rows.Add(FileRow(f));
        }
        catch (Exception ex) { Say("Can't open this folder:\n" + ex.Message, "Space Freedom"); }
        var name = Path.GetFileName(path.TrimEnd('\\')); if (name == "") name = path;
        SetPage(name, (string.IsNullOrEmpty(sub) ? "" : sub + "   ·   ") + path + "\nClick a folder to look inside. Delete moves things to the Recycle Bin.", rows, true, false);
    }

    // ================= suggestions =================
    List<Row> Suggestions()
    {
        var rows = new List<Row>(); const long MIN = 20L << 20;
        Func<string, string, long, bool, string[], Row> card = (t, s, size, safe, acts) => new Row
        {
            Title = t, Sub = (safe ? "Safe to delete  ·  " : "Check first  ·  ") + s, Size = size, Tall = true, Actions = acts,
            Color = safe ? Theme.Green : Color.FromArgb(249, 115, 22), Glyph = safe ? "✓" : "!"
        };
        long cs = safeCachePaths.Sum(p => { long v; return ruleSize.TryGetValue(p, out v) ? v : 0; });
        if (cs > MIN)
        {
            var r = card("Clean app caches", "Temporary copies saved by Chrome, Unity, Windows, Discord and others. Apps rebuild them when needed - nothing personal is lost.", cs, true, new[] { "Choose", "Clean now" });
            r.Data = safeCachePaths.ToList();
            r.Do["Clean now"] = delegate { CleanRows(new List<Row> { r }, "app caches"); };
            r.Do["Choose"] = delegate { Go(ShowCaches); };
            rows.Add(r);
        }
        if (binSize > MIN)
        {
            var r = card("Empty the Recycle Bin", "These are files you already deleted. They keep using space until the bin is emptied.", binSize, true, new[] { "Empty bin" });
            r.Do["Empty bin"] = delegate { EmptyBin(); };
            rows.Add(r);
        }
        long ins = installers.Sum(f => f.Length);
        if (ins > MIN)
        {
            var r = card("Old installers and archives in Downloads", installers.Count + " setup files and zip/rar archives. Once a program is installed, these copies aren't needed.", ins, true, new[] { "See them", "Delete all" });
            r.Do["See them"] = delegate { OpenCat(INST); };
            r.Do["Delete all"] = delegate { DeleteRows(installers.Select(f => new Row { Path = f.FullName, Size = f.Length }).ToList(), installers.Count + " installers and archives", null, r); };
            rows.Add(r);
        }
        foreach (var w in ruleCat.Where(k => k.Value == OLDWIN).Select(k => k.Key))
        {
            long s; if (!ruleSize.TryGetValue(w, out s) || s < MIN) continue;
            var r = card("Old Windows backup (" + Path.GetFileName(w) + ")", "Left over from a Windows upgrade. If your PC works fine, it's not needed. Needs Run as administrator.", s, true, new[] { "Delete" });
            r.Path = w; r.Do["Delete"] = delegate { DeleteRows(new List<Row> { r }, Path.GetFileName(w), null); };
            rows.Add(r);
        }
        foreach (var u in unityEditors)
        {
            long s; if (!ruleSize.TryGetValue(u, out s) || s < MIN) continue;
            var r = card("Unity editor " + Path.GetFileName(u), "Only needed to make Unity games. If you've stopped using Unity, delete it - Unity Hub can reinstall it any time. Then uninstall Unity Hub from Programs.", s, false, new[] { "Open", "Delete" });
            r.Path = u; r.Do["Open"] = delegate { OpenFolder(u, null, "Unity editor"); };
            r.Do["Delete"] = delegate { DeleteRows(new List<Row> { r }, "Unity " + Path.GetFileName(u), null); };
            rows.Add(r);
        }
        foreach (var sd in sdks)
        {
            long s; if (!ruleSize.TryGetValue(sd, out s) || s < MIN) continue;
            var r = card("Android SDK", "Only needed to build Android apps. Android Studio downloads it again if you ever need it.", s, false, new[] { "Open", "Delete" });
            r.Path = sd; r.Do["Open"] = delegate { OpenFolder(sd, null, "Android SDK"); };
            r.Do["Delete"] = delegate { DeleteRows(new List<Row> { r }, "the Android SDK", null); };
            rows.Add(r);
        }
        long st = stale.Sum(f => f.Length);
        if (st > MIN)
        {
            var r = card("Big files you haven't touched in 6 months", stale.Count + " large files in your personal folders that haven't changed in over half a year. Keep what matters, delete the rest.", st, false, new[] { "Review" });
            r.Do["Review"] = delegate { Go(() => ShowFiles("Untouched for 6 months", "Big personal files that haven't changed in over half a year. Delete moves a file to the Recycle Bin.", stale)); };
            rows.Add(r);
        }
        var bp = programs.Where(p => p.Size > 300L << 20).OrderByDescending(p => p.Size).Take(4).ToList();
        if (bp.Count > 0)
        {
            var r = card("Your biggest programs", "Uninstall any you don't use: " + string.Join(",  ", bp.Select(p => p.Name + " (" + Fmt(p.Size) + ")")), bp.Sum(p => p.Size), false, new[] { "See programs" });
            r.Do["See programs"] = delegate { Go(ShowPrograms); };
            rows.Add(r);
        }
        return rows.OrderByDescending(r => r.Size).ToList();
    }

    // ================= scanning =================
    void Scan()
    {
        if (busy) return;
        root = Path.GetPathRoot(Environment.SystemDirectory);
        var d = new DriveInfo(root); driveTotal = d.TotalSize; driveFree = d.TotalFreeSpace;
        busy = true; scanBytes = 0; scanTarget = driveTotal - driveFree; scanning = true;
        prog.Begin("Scanning your PC"); StartPoll();
        ThreadPool.QueueUserWorkItem(delegate
        {
            var r = root;
            var rules = new Dictionary<string, int>(StringComparer.OrdinalIgnoreCase);
            Action<string, int> add = (p, c) => { rules[p.TrimEnd('\\')] = c; };
            add(r + "Windows", WIN); add(r + @"Windows\Temp", CACHE); add(r + @"Windows\SoftwareDistribution\Download", CACHE);
            add(r + "Program Files", PROG); add(r + "Program Files (x86)", PROG); add(r + "ProgramData", PROG);
            add(r + @"Program Files (x86)\Windows Kits", DEV); add(r + @"Program Files\Unity", DEV); add(r + @"Program Files\Android", DEV);
            foreach (var g in new[] { @"Program Files (x86)\Steam\steamapps", @"Program Files\Steam\steamapps", "GOG Games", @"Program Files\Epic Games", @"Program Files (x86)\Epic Games", "Riot Games", "XboxGames", @"Program Files (x86)\GOG Galaxy\Games" }) add(r + g, GAMES);
            add(r + "$Recycle.Bin", RECYCLE);
            try { foreach (var w in Directory.GetDirectories(r, "Windows.old*")) add(w, OLDWIN); } catch { }
            var sdkList = new List<string>();
            try
            {
                foreach (var u in Directory.GetDirectories(r + "Users"))
                {
                    add(u, MINE); add(u + @"\AppData", APPDATA); add(u + @"\Downloads", MINE);
                    add(u + @"\AppData\Local\Programs", PROG); add(u + @"\AppData\Local\Android", DEV); add(u + @"\AppData\Local\Android\Sdk", DEV);
                    if (Directory.Exists(u + @"\AppData\Local\Android\Sdk")) sdkList.Add(u + @"\AppData\Local\Android\Sdk");
                    foreach (var dv in new[] { ".gradle", ".nuget", ".android", ".m2", ".cargo", ".rustup", ".vscode" }) add(u + "\\" + dv, DEV);
                }
            }
            catch { }
            var safe = new List<string>();
            foreach (var c in Caches) foreach (var p in c.Skip(3).Cast<string>().SelectMany(Resolve))
                    if (p.StartsWith(r, StringComparison.OrdinalIgnoreCase)) { add(p, CACHE); if ((bool)c[1]) safe.Add(p.TrimEnd('\\')); }
            var editors = new List<string>();
            try { foreach (var v in Directory.GetDirectories(r + @"Program Files\Unity\Hub\Editor")) { add(v, DEV); editors.Add(v); } } catch { }

            var cs = new long[CatName.Length];
            var rsz = new Dictionary<string, long>(StringComparer.OrdinalIgnoreCase);
            var rcat = new Dictionary<string, int>(StringComparer.OrdinalIgnoreCase);
            var ins = new List<FileInfo>(); var old = new List<FileInfo>(); var big = new List<FileInfo>();
            var oldDate = DateTime.Now.AddMonths(-6); var rt = r.TrimEnd('\\');
            var stack = new Stack<Tuple<string, int, string>>(); stack.Push(Tuple.Create(rt, OTHER, ""));
            while (stack.Count > 0)
            {
                var it = stack.Pop(); string dir = it.Item1; int cat = it.Item2; string rule = it.Item3;
                int rc;
                if (rules.TryGetValue(dir, out rc)) { cat = rc; rule = dir; rcat[dir] = cat; }
                else if (rule == "" && dir != rt) { rule = dir; rcat[dir] = cat; } // top-level folders without a group
                jobCurrent = dir;
                FileInfo[] files = null; DirectoryInfo[] subs = null;
                try { var di = new DirectoryInfo(dir + "\\"); files = di.GetFiles(); subs = di.GetDirectories(); } catch { }
                bool inDownloads = rule.EndsWith(@"\Downloads", StringComparison.OrdinalIgnoreCase);
                if (files != null)
                {
                    long sum = 0;
                    foreach (var f in files)
                    {
                        long l = f.Length; sum += l; int fc = cat;
                        if (dir == rt && (f.Name.Equals("pagefile.sys", StringComparison.OrdinalIgnoreCase) || f.Name.Equals("hiberfil.sys", StringComparison.OrdinalIgnoreCase) || f.Name.Equals("swapfile.sys", StringComparison.OrdinalIgnoreCase))) fc = WIN;
                        if (inDownloads && InstExt.Contains(f.Extension)) { fc = INST; ins.Add(f); }
                        else if (cat == MINE && l >= 200L << 20 && f.LastWriteTime < oldDate) old.Add(f);
                        if (l >= 50L << 20) big.Add(f);
                        cs[fc] += l;
                    }
                    scanBytes += sum;
                    if (rule != "") { long v; rsz.TryGetValue(rule, out v); rsz[rule] = v + sum; }
                }
                if (subs != null) foreach (var s in subs) if ((s.Attributes & FileAttributes.ReparsePoint) == 0) stack.Push(Tuple.Create(s.FullName.TrimEnd('\\'), cat, rule));
            }
            UI(delegate
            {
                catSize = cs; ruleSize = rsz; ruleCat = rcat; installers = ins.OrderByDescending(f => f.Length).ToList(); stale = old.OrderByDescending(f => f.Length).ToList();
                bigFiles = big.OrderByDescending(f => f.Length).Take(300).ToList(); unityEditors = editors; sdks = sdkList; safeCachePaths = safe.Distinct(StringComparer.OrdinalIgnoreCase).ToList();
                scanned = true; busy = false; scanning = false; poll.Stop(); prog.Visible = false;
                UpdateBin(); Home();
            });
        });
    }

    // ================= deleting (to the Recycle Bin) =================
    [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Unicode)]
    struct SHFILEOPSTRUCT { public IntPtr hwnd; public uint wFunc; public string pFrom, pTo; public ushort fFlags; public bool fAnyOperationsAborted; public IntPtr hNameMappings; public string lpszProgressTitle; }
    [DllImport("shell32.dll", CharSet = CharSet.Unicode)] static extern int SHFileOperation(ref SHFILEOPSTRUCT op);
    [StructLayout(LayoutKind.Sequential)] struct SHQUERYRBINFO { public int cbSize; public long i64Size, i64NumItems; }
    [DllImport("shell32.dll", CharSet = CharSet.Unicode)] static extern int SHQueryRecycleBin(string root, ref SHQUERYRBINFO q);
    [DllImport("shell32.dll", CharSet = CharSet.Unicode)] static extern int SHEmptyRecycleBin(IntPtr hwnd, string root, int flags);

    // sends paths to the Recycle Bin; warns (instead of silently deleting) if something is too big for the bin
    static bool ToBin(IEnumerable<string> paths)
    {
        var op = new SHFILEOPSTRUCT { wFunc = 3, pFrom = string.Join("\0", paths) + "\0\0", fFlags = 0x4 | 0x10 | 0x40 | 0x400 | 0x4000 };
        return SHFileOperation(ref op) == 0 && !op.fAnyOperationsAborted;
    }

    long jobDone, jobTotal, scanBytes, scanTarget; int jobFailed; volatile string jobCurrent = ""; volatile bool scanning;
    System.Windows.Forms.Timer poll = new System.Windows.Forms.Timer { Interval = 60 };
    void StartPoll() { poll.Tick -= PollTick; poll.Tick += PollTick; poll.Start(); }
    void PollTick(object s, EventArgs e)
    {
        if (scanning) { prog.Value = scanTarget > 0 ? Math.Min(0.99, (double)scanBytes / scanTarget) : 0; prog.RightText = Fmt(scanBytes) + " looked at"; }
        else { prog.Value = Math.Min(1, (double)jobDone / Math.Max(1, jobTotal)); prog.RightText = Fmt(jobDone) + " of " + Fmt(jobTotal); }
        prog.Detail = jobCurrent; prog.Invalidate();
    }

    void RunDelete(string title, List<Job> jobs, Action done)
    {
        if (busy) { Say("Please wait - Space Freedom is still busy with the previous task.", "Busy"); return; }
        busy = true; jobDone = 0; jobFailed = 0; jobTotal = 0; jobCurrent = "Getting ready...";
        prog.Begin(title); StartPoll();
        bool emptying = jobs.Any(j => j.EmptyBin);
        ThreadPool.QueueUserWorkItem(delegate
        {
            // expand "clean this folder" jobs into its children, and measure what we don't know yet
            var work = new List<Job>();
            foreach (var j in jobs)
            {
                if (j.KeepRoot)
                {
                    try
                    {
                        var di = new DirectoryInfo(j.Path);
                        foreach (var f in di.GetFiles()) work.Add(new Job { Path = f.FullName, IsFile = true, Size = f.Length });
                        foreach (var s in di.GetDirectories()) work.Add(new Job { Path = s.FullName, Size = -1 });
                    }
                    catch { jobFailed++; }
                }
                else work.Add(j);
            }
            foreach (var j in work) if (j.Size < 0 && !j.EmptyBin) { jobCurrent = "Measuring " + j.Path; try { j.Size = Measure(j.Path); } catch { j.Size = 0; } }
            jobTotal = Math.Max(1, work.Sum(j => Math.Max(0, j.Size)));
            long moved = 0;
            // small items go to the bin in batches (fast), big ones one by one (smooth progress)
            var batch = new List<Job>(); long batchSize = 0;
            Action flush = () =>
            {
                if (batch.Count == 0) return;
                jobCurrent = batch.Count == 1 ? batch[0].Path : batch[0].Path + "  (+" + (batch.Count - 1) + " more)";
                if (ToBin(batch.Select(b => b.Path))) moved += batchSize;
                else foreach (var b in batch) { if (File.Exists(b.Path) || Directory.Exists(b.Path)) jobFailed++; else moved += Math.Max(0, b.Size); }
                foreach (var b in batch) Invalidate(b.Path);
                jobDone += batchSize; batch.Clear(); batchSize = 0;
            };
            foreach (var j in work)
            {
                if (j.EmptyBin)
                {
                    jobCurrent = "Emptying the Recycle Bin"; SHEmptyRecycleBin(IntPtr.Zero, null, 7);
                    moved += Math.Max(0, j.Size); jobDone += Math.Max(0, j.Size); continue;
                }
                batch.Add(j); batchSize += Math.Max(0, j.Size);
                if (batch.Count >= 40 || batchSize > jobTotal / 50) flush();
            }
            flush();
            UI(delegate
            {
                busy = false; poll.Stop(); UpdateBin();
                if (emptying) prog.End("Recycle Bin emptied  -  freed " + Fmt(moved), "That space is now free on your drive.");
                else prog.End("Moved " + Fmt(moved) + " to the Recycle Bin",
                    (jobFailed > 0 ? jobFailed + " item(s) were in use or protected and were left alone.  " : "") + "Empty the bin (button at the top right) to free the space for good.");
                if (done != null) done();
                var hide = new System.Windows.Forms.Timer { Interval = 6000 };
                hide.Tick += delegate { hide.Stop(); hide.Dispose(); if (!busy) prog.Visible = false; };
                hide.Start();
            });
        });
    }

    // delete the given rows' paths, then take the rows (and an optional summary card) off the page
    void DeleteRows(List<Row> rows, string what, string warn, Row card = null)
    {
        rows = rows.Where(r => r.Path != null).ToList();
        if (rows.Count == 0) return;
        if (rows.Any(r => IsWindowsPath(r.Path) || r.Path.TrimEnd('\\').Length <= 3)) { OpenCat(WIN); return; }
        long size = rows.Sum(r => Math.Max(0, r.Size));
        if (!Ask("Move " + what + (size > 0 ? " (" + Fmt(size) + ")" : "") + " to the Recycle Bin?\n\n" + (warn != null ? warn + "\n\n" : "") +
            "You can still restore it from the bin. To free the space for good, empty the bin afterwards.", "Delete")) return;
        RunDelete("Moving " + what + " to the Recycle Bin", rows.Select(r => new Job { Path = r.Path, IsFile = File.Exists(r.Path), Size = r.Size }).ToList(), delegate
        {
            foreach (var r in rows) if (!File.Exists(r.Path) && !Directory.Exists(r.Path)) list.Rows.Remove(r);
            if (card != null) list.Rows.Remove(card);
            installers.RemoveAll(f => !File.Exists(f.FullName)); stale.RemoveAll(f => !File.Exists(f.FullName)); bigFiles.RemoveAll(f => !File.Exists(f.FullName));
            list.Relayout();
        });
    }
    // empty the folders behind the given rows (caches), keeping the folders themselves
    void CleanRows(List<Row> rows, string what)
    {
        var paths = rows.SelectMany(r => (r.Data as List<string>) ?? new List<string>()).Distinct(StringComparer.OrdinalIgnoreCase).ToList();
        if (paths.Count == 0) return;
        if (!Ask("Clean " + what + "?\n\nThe files go to the Recycle Bin. Apps rebuild their caches when needed. Files that are in use are skipped.", "Clean")) return;
        RunDelete("Cleaning " + what, paths.Select(p => new Job { Path = p, KeepRoot = true }).ToList(), delegate
        {
            foreach (var r in rows) { r.Size = -1; }
            if (current != null) current();
        });
    }
    void UpdateBin()
    {
        var q = new SHQUERYRBINFO { cbSize = Marshal.SizeOf(typeof(SHQUERYRBINFO)) };
        if (SHQueryRecycleBin(null, ref q) == 0) { binSize = q.i64Size; binCount = q.i64NumItems; }
        bin.Text = binSize > 0 ? "♻  Empty Recycle Bin  ·  " + Fmt(binSize) : "♻  Recycle Bin is empty";
        bin.Fill = binSize > 0 ? Color.FromArgb(70, 255, 255, 255) : Color.FromArgb(30, 255, 255, 255);
        Place();
    }
    void EmptyBin()
    {
        UpdateBin();
        if (binSize <= 0) { Say("The Recycle Bin is already empty.", "Recycle Bin"); return; }
        if (!Ask("Empty the Recycle Bin?\n\nThis permanently deletes " + binCount + " item(s) and frees " + Fmt(binSize) + ". They can't be restored afterwards.", "Empty Recycle Bin")) return;
        RunDelete("Emptying the Recycle Bin", new List<Job> { new Job { EmptyBin = true, Size = binSize } }, delegate { if (current == (Action)ShowBin) ShowBin(); });
    }

    // ================= caches =================
    // name, safe (ticked), note, folders (a * matches any folder name, e.g. every browser profile)
    static readonly object[][] Caches =
    {
        new object[] { "Temporary files", true, "Leftovers from installers and apps", "%TEMP%", @"C:\Windows\Temp" },
        new object[] { "Unity package cache", true, "Unity downloads these again if you open a project", @"%LOCALAPPDATA%\Unity\cache" },
        new object[] { "Unity Hub cache", true, "Unity Hub rebuilds it", @"%APPDATA%\UnityHub\Cache", @"%APPDATA%\UnityHub\Code Cache", @"%APPDATA%\UnityHub\GPUCache" },
        new object[] { "Unity Asset Store downloads", false, "Assets you downloaded - you'd have to download them again", @"%APPDATA%\Unity\Asset Store-5.x" },
        new object[] { "Google updater cache", true, "Old Chrome update installers", @"%ProgramFiles(x86)%\Google\GoogleUpdater\crx_cache", @"%LOCALAPPDATA%\Google\GoogleUpdater\crx_cache" },
        new object[] { "Chrome cache", true, "Saved copies of websites. Logins and history are kept", @"%LOCALAPPDATA%\Google\Chrome\User Data\*\Cache", @"%LOCALAPPDATA%\Google\Chrome\User Data\*\Code Cache", @"%LOCALAPPDATA%\Google\Chrome\User Data\*\GPUCache" },
        new object[] { "Edge cache", true, "Saved copies of websites. Logins and history are kept", @"%LOCALAPPDATA%\Microsoft\Edge\User Data\*\Cache", @"%LOCALAPPDATA%\Microsoft\Edge\User Data\*\Code Cache" },
        new object[] { "Firefox cache", true, "Saved copies of websites. Logins and history are kept", @"%LOCALAPPDATA%\Mozilla\Firefox\Profiles\*\cache2" },
        new object[] { "Graphics shader cache", true, "Rebuilt automatically by your graphics driver", @"%USERPROFILE%\AppData\LocalLow\Intel\ShaderCache", @"%LOCALAPPDATA%\D3DSCache", @"%LOCALAPPDATA%\NVIDIA\DXCache" },
        new object[] { "Windows thumbnail cache", true, "Picture previews - Windows rebuilds them", @"%LOCALAPPDATA%\Microsoft\Windows\Explorer" },
        new object[] { "Internet Explorer cache", true, "Old web cache used by some apps", @"%LOCALAPPDATA%\Microsoft\Windows\INetCache" },
        new object[] { "Windows Update downloads", true, "Updates that are already installed (needs Run as administrator)", @"C:\Windows\SoftwareDistribution\Download" },
        new object[] { "Crash dumps", true, "Reports from programs that crashed", @"%LOCALAPPDATA%\CrashDumps" },
        new object[] { "Discord cache", true, "Images and videos Discord saved. Close Discord first", @"%APPDATA%\discord\Cache", @"%APPDATA%\discord\Code Cache" },
        new object[] { "VS Code cache", true, "VS Code rebuilds it", @"%APPDATA%\Code\Cache", @"%APPDATA%\Code\CachedData", @"%APPDATA%\Code\CachedExtensionVSIXs" },
        new object[] { "Steam web cache", true, "Steam store pages saved for speed", @"%LOCALAPPDATA%\Steam\htmlcache" },
        new object[] { "Android Studio caches", true, "Indexes and logs - your settings are kept", @"%LOCALAPPDATA%\Google\AndroidStudio*" },
        new object[] { "Developer caches (npm, pip, Gradle)", true, "Packages are downloaded again when needed", @"%LOCALAPPDATA%\npm-cache", @"%APPDATA%\npm-cache", @"%LOCALAPPDATA%\pip\Cache", @"%USERPROFILE%\.gradle\caches" },
    };
    static List<string> Resolve(string pattern)
    {
        var parts = Environment.ExpandEnvironmentVariables(pattern).Split('\\');
        var cur = new List<string> { parts[0] + "\\" };
        for (int i = 1; i < parts.Length; i++)
        {
            var next = new List<string>();
            foreach (var c in cur)
                try
                {
                    if (parts[i].Contains("*")) next.AddRange(Directory.GetDirectories(c, parts[i]));
                    else { var p = Path.Combine(c, parts[i]); if (Directory.Exists(p)) next.Add(p); }
                }
                catch { }
            cur = next;
        }
        return cur.Select(p => Path.GetFullPath(p).TrimEnd('\\')).ToList();
    }
    static long Measure(string path)
    {
        if (File.Exists(path)) return new FileInfo(path).Length;
        long t = 0; FileInfo[] files = null; DirectoryInfo[] dirs = null;
        try { var d = new DirectoryInfo(path); files = d.GetFiles(); dirs = d.GetDirectories(); } catch { return 0; }
        foreach (var f in files) t += f.Length;
        foreach (var s in dirs) if ((s.Attributes & FileAttributes.ReparsePoint) == 0) t += Measure(s.FullName);
        return t;
    }

    // ================= installed programs =================
    void LoadPrograms()
    {
        var seen = new HashSet<string>(); var list2 = new List<Prog>();
        const string key = @"SOFTWARE\Microsoft\Windows\CurrentVersion\Uninstall";
        foreach (var hive in new[] { RegistryHive.LocalMachine, RegistryHive.CurrentUser })
            foreach (var view in new[] { RegistryView.Registry64, RegistryView.Registry32 })
                try
                {
                    using (var b = RegistryKey.OpenBaseKey(hive, view))
                    using (var k = b.OpenSubKey(key))
                    {
                        if (k == null) continue;
                        foreach (var sub in k.GetSubKeyNames())
                            using (var s = k.OpenSubKey(sub))
                            {
                                if (s == null) continue;
                                var name = s.GetValue("DisplayName") as string; var un = (s.GetValue("UninstallString") as string) ?? "";
                                if (string.IsNullOrEmpty(name) || un == "") continue;
                                if (Convert.ToInt32(s.GetValue("SystemComponent", 0)) == 1 || s.GetValue("ParentKeyName") != null) continue;
                                if (!seen.Add(name)) continue;
                                var sz = s.GetValue("EstimatedSize");
                                list2.Add(new Prog { Name = name.Trim(), Publisher = (s.GetValue("Publisher") as string) ?? "", Comments = s.GetValue("Comments") as string, Cmd = un.Trim(),
                                    Hive = hive, View = view, RegKey = key + "\\" + sub, InstallDir = s.GetValue("InstallLocation") as string, Size = sz == null ? 0 : Convert.ToInt64(sz) * 1024 });
                            }
                    }
                }
                catch { }
        programs = list2.OrderByDescending(p => p.Size).ToList();
    }
    static void SplitCmd(string cmd, out string exe, out string args)
    {
        args = "";
        if (cmd.StartsWith("\"")) { int q = cmd.IndexOf('"', 1); if (q < 0) q = cmd.Length; exe = cmd.Substring(1, q - 1); if (q < cmd.Length) args = cmd.Substring(q + 1); }
        else { int x = cmd.IndexOf(".exe", StringComparison.OrdinalIgnoreCase); if (x > 0) { exe = cmd.Substring(0, x + 4); args = cmd.Substring(x + 4); } else exe = cmd; }
        exe = Environment.ExpandEnvironmentVariables(exe.Trim()); args = args.Trim();
    }
    void Uninstall(Prog p)
    {
        string exe, args; SplitCmd(p.Cmd, out exe, out args);
        if (Path.IsPathRooted(exe) && !File.Exists(exe)) { Leftovers(p, exe); return; }
        if (!Ask("Uninstall " + p.Name + "?\n\nIts own uninstaller will open - follow its steps.", "Uninstall")) return;
        try
        {
            var proc = Process.Start(new ProcessStartInfo(exe, args) { UseShellExecute = true, WorkingDirectory = Path.IsPathRooted(exe) ? Path.GetDirectoryName(exe) : "" });
            if (proc != null) ThreadPool.QueueUserWorkItem(delegate { proc.WaitForExit(); UI(delegate { LoadPrograms(); if (current == (Action)ShowPrograms) ShowPrograms(); }); });
        }
        catch (Exception ex) { Say("Could not start the uninstaller:\n" + ex.Message, "Uninstall"); }
    }
    void Leftovers(Prog p, string exe)
    {
        string dir = !string.IsNullOrEmpty(p.InstallDir) && Directory.Exists(p.InstallDir) ? p.InstallDir : null;
        if (dir == null) for (var d = Path.GetDirectoryName(exe); !string.IsNullOrEmpty(d); d = Path.GetDirectoryName(d)) if (Directory.Exists(d)) { dir = d; break; }
        if (!Ask(p.Name + " is already partly removed: its uninstaller no longer exists.\n\nRemove it from the list" + (dir != null ? " and show its leftover folder so you can delete it?\n\n" + dir : "?"), "Uninstaller missing")) return;
        try { using (var b = RegistryKey.OpenBaseKey(p.Hive, p.View)) b.DeleteSubKeyTree(p.RegKey, false); LoadPrograms(); if (current == (Action)ShowPrograms) ShowPrograms(); }
        catch (Exception ex) { Say("Could not remove the entry (try Run as administrator):\n" + ex.Message, "Uninstall"); }
        if (dir != null && !IsWindowsPath(dir)) OpenFolder(dir, null, "Leftovers of " + p.Name);
    }
}
