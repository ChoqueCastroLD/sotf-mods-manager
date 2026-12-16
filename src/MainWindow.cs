// SotF Mods Manager: installs RedLoader and Sons of the Forest mods from sotf-mods.com. https://sotf-mods.com
// This file builds the window and keeps its state. The other files in src hold the rest.
using System; using System.Collections.Generic; using System.Data; using System.IO; using System.Web.Script.Serialization; using System.Diagnostics; using System.Drawing; using System.Linq; using System.Net; using System.Runtime.InteropServices; using System.Text.RegularExpressions; using System.Windows.Forms;

partial class SotfModsManager : Form {
    const string AppVersion = "1.0.0", SiteUrl = "https://sotf-mods.com", DiscordUrl = "https://huboftheforest.com/invite", RepoUrl = "https://github.com/ChoqueCastroLD/sotf-mods-manager";
    Label loaderState = new Label { Dock = DockStyle.Fill, ForeColor = Muted, Font = F(9.5f) }, deps = new Label { Dock = DockStyle.Right, Width = 330, ForeColor = Muted, Font = F(9f), TextAlign = ContentAlignment.MiddleLeft };
    TextBox gamePath = Box(), version = Box(), search = Box();
    FlowLayoutPanel settings = new FlowLayoutPanel { Dock = DockStyle.Top, Height = 250, BackColor = Surface, Padding = new Padding(21, 0, 24, 14), Visible = false };
    Button play, loaderBtn; string latest; static string opened; // the file or link Windows started the app with

    [DllImport("dwmapi.dll")] static extern int DwmSetWindowAttribute(IntPtr hwnd, int attr, ref int value, int size);
    [DllImport("user32.dll", CharSet = CharSet.Unicode)] static extern IntPtr SendMessage(IntPtr hwnd, int msg, IntPtr wParam, string lParam);
    [STAThread] static void Main(string[] args) {
        ServicePointManager.SecurityProtocol = SecurityProtocolType.Tls12; ServicePointManager.DefaultConnectionLimit = 6; // thumbnails download in parallel
        Application.EnableVisualStyles(); Application.SetCompatibleTextRenderingDefault(false); opened = args.FirstOrDefault();
        var game = FindGame(); // the launcher, once installed, owns sotfmm:// links and .sotfprofile files
        if (LauncherIn(game)) { if (opened != null && opened.StartsWith("sotfmm://", StringComparison.OrdinalIgnoreCase) && HandOff(game, opened)) return; } else Register();
        Application.Run(new SotfModsManager());
    }

    SotfModsManager() {
        Text = "SotF Mods Manager " + AppVersion; var area = Screen.PrimaryScreen.WorkingArea; Size = new Size(Math.Min(1280, area.Width), Math.Min(820, area.Height)); MinimumSize = new Size(1000, 600); StartPosition = FormStartPosition.CenterScreen;
        BackColor = Bg; ForeColor = Fg; Font = Body; Icon = Icon.ExtractAssociatedIcon(Application.ExecutablePath); var dark = 1; DwmSetWindowAttribute(Handle, 20, ref dark, 4); // dark title bar
        var logo = new Label { Image = Image.FromStream(typeof(SotfModsManager).Assembly.GetManifestResourceStream("logo.png")), ImageAlign = ContentAlignment.MiddleLeft, Dock = DockStyle.Left, Width = 160, Cursor = Cursors.Hand };
        logo.Click += (s, e) => Process.Start(SiteUrl); tip.SetToolTip(logo, "Open sotf-mods.com");
        play = Btn(Play, "Play", PlayGame, Red, 120); play.Dock = DockStyle.Right;
        loaderBtn = Btn(Reload, "Install", () => Run("Installing RedLoader", InstallLoader), Red, 170);
        var header = Strip(72, 40, Surface, loaderState, new Label { Text = "RedLoader", Dock = DockStyle.Top, Height = 22, Font = F(10.5f, true) }, deps, // one bar: logo, RedLoader state, its actions, Play
            Group(DockStyle.Right, loaderBtn, SetupLogs(), Btn(ChatIcon, null, () => Process.Start(DiscordUrl), Raised, 46, "Join the Discord"), Btn(Gear, null, () => settings.Visible = !settings.Visible, Raised, 46, "Settings")), new Panel { Dock = DockStyle.Right, Width = 12 }, play, logo);
        var defenderInfo = new Label { Text = InfoIcon.ToString(), Font = new Font(IconFont, 11f), ForeColor = Muted, AutoSize = true, Margin = new Padding(6, 24, 0, 0), Cursor = Cursors.Help };
        tip.SetToolTip(defenderInfo, "Microsoft Defender scans every RedLoader file the first time the game starts,\nwhich can take minutes. Excluding the game folder skips that scan. Asks for admin rights.");
        var browse = Btn(Folder, null, Browse, Raised, 40, "Choose folder"); browse.Margin = new Padding(3, 4, 3, 3); var versionField = Field(version, 140);
        settings.Controls.AddRange(new Control[] { Caption("Game folder"), Field(gamePath, 560), browse, Caption("RedLoader version: a release tag such as 0.8.6, or latest"), versionField,
            Group(DockStyle.None, Btn(Remove, "Uninstall RedLoader", UninstallLoader, Raised, 190), Btn(Shield, "Defender exclusion", () => Run("Adding Defender exclusion", DefenderExclusion), Raised, 180),
                Btn(Folder, "Game folder", () => Open(""), Raised, 140), Btn(Folder, "Mods folder", () => Open("Mods"), Raised, 140)), defenderInfo });
        foreach (var c in settings.Controls.OfType<Label>().Concat(new Control[] { browse, versionField })) settings.SetFlowBreak(c, true); // captions sit above their fields
        version.Text = "latest";
        Controls.AddRange(SetupList().Concat(new Control[] { settings, header, SetupLauncherBand() }).ToArray()); // docked bottom to top
        gamePath.TextChanged += (s, e) => RefreshState(); Resize += (s, e) => LayoutToasts();
        gamePath.Text = FindGame(); RefreshState(); if (Valid) TryDelete(Undo); // leftover from an uninstall that was not undone
        gamePath.TextChanged += (s, e) => { if (Valid) SaveGame(Game); }; // a folder the user chose or typed is used first on the next start
        Load += async (s, e) => { LoadMods(); latest = await LatestTag("ToniMacaroni/RedLoader"); RefreshState(); var me = await LatestTag("ChoqueCastroLD/sotf-mods-manager");
            if (Newer(me, AppVersion)) Toast(InfoIcon, "SotF Mods Manager " + me + " is available", "Download", () => Process.Start(RepoUrl + "/releases/latest")); };
    }

    void RefreshState() { // reads what is installed and updates every label, button and row
        var v = LoaderVersion; var old = Newer(latest, v);
        loaderState.Text = !Valid ? "Sons of the Forest was not found. Choose the game folder in settings." : v == null ? "Not installed"
            : old ? "Version " + v + " installed, version " + latest + " is available" : "Version " + v + (latest == v ? ", up to date" : " installed");
        deps.Text = (VcInstalled() ? "Visual C++ runtime installed" : "Visual C++ runtime missing, installed with RedLoader") + "\n.NET runtime bundled with RedLoader";
        loaderBtn.Text = v == null ? "Install" : old ? "Update to " + latest : "Repair"; Tint(loaderBtn, v == null || old ? Red : Raised); loaderBtn.Enabled = play.Enabled = Valid; profileBtn.Text = Valid ? Active : "Profiles";
        var keep = shown != null && shown.RowState != DataRowState.Detached && (string)shown["User"] == "" ? (string)shown["Id"] : null; // a hand-installed mod stays selected
        foreach (var r in mods.Select("User = ''")) mods.Rows.Remove(r); authorNotes = Valid ? Notes(Active) : new Dictionary<string, string>();
        builds = Valid && Directory.Exists(LocalBuildings) ? Directory.GetFiles(LocalBuildings, "*.json").Select(f => new { f, m = BuildGuid.Match(Head(f)) }).Where(x => x.m.Success)
            .GroupBy(x => x.m.Groups[1].Value, StringComparer.OrdinalIgnoreCase).ToDictionary(g => g.Key, g => g.First().f, StringComparer.OrdinalIgnoreCase) : new Dictionary<string, string>();
        foreach (DataRow r in mods.Select("Kind = 'Build'")) { r["Installed"] = ""; r["Action"] = builds.ContainsKey((string)r["Id"]) ? Installed : "Install"; }
        foreach (DataRow r in mods.Select(ModsOnly)) { var id = (string)r["Id"]; var off = IsOff(id); var rel = Valid ? ModRel(id) : ""; var have = Valid ? JsonVersion(rel + @"\manifest.json", rel + ".dll" + (off ? Off : "")) : null; var upd = have != null && Newer((string)r["Latest"], have);
            r["Installed"] = upd ? "Installed " + have : ""; r["Action"] = have == null ? "Install" : off ? Disabled : upd ? "Update" : Installed; }
        var dir = Path.Combine(Game, "Mods"); if (Valid && Directory.Exists(dir)) foreach (var dll in Directory.GetFiles(dir, "*.dll").Concat(Directory.GetFiles(dir, "*.dll" + Off))) { // mods added by hand: listed, but not managed
            var id = Regex.Replace(Path.GetFileName(dll), @"\.dll(\.disabled)?$", "", RegexOptions.IgnoreCase); if (ById(id) != null) continue; var m = Manifest(id); Func<string, string> f = k => m.ContainsKey(k) ? m[k] as string : null;
            mods.Rows.Add(f("name") ?? id, f("author") ?? "", "Installed manually" + (f("author") == null ? "" : " by " + f("author")), 0, File.GetLastWriteTime(dll), "", f("version") ?? "unknown", IsOff(id) ? Disabled : Manual, id, "", "", "", "", "",
                (f("description") ?? "") + "\n\nThis mod is not on sotf-mods.com, so it was installed by hand. The manager lists it but does not update or remove it. Its files are in the Mods folder.", "Mod", "", ""); }
        if (keep != null) shown = ById(keep) ?? shown; if (!Valid) settings.Visible = true; Filter(); RefreshLauncher();
    }
    bool IsOff(string id) { var dll = Path.Combine(Game, ModRel(id) + ".dll"); return Valid && !File.Exists(dll) && File.Exists(dll + Off); }
}
