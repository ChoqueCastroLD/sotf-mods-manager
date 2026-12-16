// The SotF Mods Launcher replaces this app (mods, modpacks, profiles and servers in the game's own menu). A band at the top
// says so and installs it. Once it is installed this app steps aside: sotfmm:// links and .sotfprofile files are left to
// the launcher, RedLoader is not repaired over it, and profiles are not switched (the launcher brought them in).
using System; using System.Collections; using System.Collections.Generic; using System.Diagnostics; using System.Drawing; using System.IO; using System.Linq; using System.Net;
using System.Security.Cryptography; using System.Text; using System.Threading.Tasks; using System.Web.Script.Serialization; using System.Windows.Forms;

partial class SotfModsManager {
    const string LauncherPage = SiteUrl + "/launcher", LauncherRepo = "ChoqueCastroLD/sotf-mods-launcher";
    Label launcherText; Button launcherInstall;

    // The launcher is RedLoader with a menu: its RedLoader.dll holds the type RedLoader.Launcher.LauncherWindow.
    static string checkedDll; static DateTime checkedTime; static bool checkedResult;
    static bool LauncherIn(string game) {
        try { var dll = Path.Combine(game ?? "", @"_Redloader\net6\RedLoader.dll"); if (!File.Exists(dll)) return false; var time = File.GetLastWriteTimeUtc(dll);
            if (dll == checkedDll && time == checkedTime) return checkedResult;
            var bytes = File.ReadAllBytes(dll); var needle = Encoding.ASCII.GetBytes("LauncherWindow"); var found = false;
            for (int i = 0; i <= bytes.Length - needle.Length && !found; i++) { int j = 0; while (j < needle.Length && bytes[i + j] == needle[j]) j++; found = j == needle.Length; }
            checkedDll = dll; checkedTime = time; checkedResult = found; return found;
        } catch { return false; }
    }
    bool LauncherInstalled { get { return Valid && LauncherIn(Game); } }

    Control SetupLauncherBand() {
        launcherText = new Label { Dock = DockStyle.Fill, ForeColor = Fg, Font = Body, TextAlign = ContentAlignment.MiddleLeft, AutoEllipsis = true };
        launcherInstall = Btn(Reload, "Install the launcher", ConfirmInstallLauncher, Red, 200);
        var more = Btn(OpenIcon, "Learn more", OpenLauncherPage, Raised, 140);
        var icon = new Label { Text = InfoIcon.ToString(), Font = new Font(IconFont, 14f), ForeColor = RedHover, Dock = DockStyle.Left, Width = 34, TextAlign = ContentAlignment.MiddleLeft };
        return Strip(64, 40, C(0x2A1212), launcherText, Group(DockStyle.Right, launcherInstall, more), icon);
    }

    void RefreshLauncher() {
        if (launcherText == null) return; var on = LauncherInstalled;
        launcherText.Text = on ? "The SotF Mods Launcher is installed and manages your mods now, right in the game's menu. Press Play to open it. This app is no longer needed."
            : "The SotF Mods Manager is replaced by the SotF Mods Launcher: mods, modpacks, profiles and servers right in the game's menu. Your mods and profiles come along.";
        launcherInstall.Visible = Valid && !on;
        if (on) { loaderBtn.Text = "Launcher installed"; loaderBtn.Enabled = false; Tint(loaderBtn, Raised); profileBtn.Enabled = false; profileBtn.Text = "In the launcher"; }
        else profileBtn.Enabled = true;
    }

    void ConfirmInstallLauncher() {
        if (!Valid) { Toast(Fail, "Choose the game folder in settings first"); return; }
        if (Ask("Install the SotF Mods Launcher", "The launcher goes into " + Game + ". It is RedLoader 0.8.6 with a menu that opens when you press Play in Steam.\n\n" +
                "Your mods, saved games and settings stay as they are, and the profiles of this app become launcher profiles on its first start.",
                new[] { "Install", "Cancel" }) != "Install") return;
        Run("Installing the SotF Mods Launcher", InstallLauncher);
    }

    async Task<string> InstallLauncher(Panel t) {
        EnsureClosed(); var game = Game;
        string json; using (var web = Web()) json = await web.DownloadStringTaskAsync("https://api.github.com/repos/" + LauncherRepo + "/releases/latest");
        var release = new JavaScriptSerializer { MaxJsonLength = int.MaxValue }.Deserialize<Dictionary<string, object>>(json);
        var asset = ((ArrayList)release["assets"]).Cast<Dictionary<string, object>>()
            .FirstOrDefault(a => ((string)a["name"]).StartsWith("SotF-Mods-Launcher-", StringComparison.OrdinalIgnoreCase) && ((string)a["name"]).EndsWith(".zip", StringComparison.OrdinalIgnoreCase));
        if (asset == null) throw new Exception("the launcher release has no zip.");
        var digest = asset.ContainsKey("digest") ? asset["digest"] as string : null; // "sha256:..." from GitHub
        if (!VcInstalled()) await Fetch("https://aka.ms/vs/17/release/vc_redist.x64.exe", "Visual C++ runtime", t, f => Process.Start(f, "/install /passive /norestart").WaitForExit(), ".exe");
        await Fetch((string)asset["browser_download_url"], "SotF Mods Launcher", t, f => {
            if (digest != null && digest.StartsWith("sha256:")) { string have; using (var sha = SHA256.Create()) using (var s = File.OpenRead(f)) have = BitConverter.ToString(sha.ComputeHash(s)).Replace("-", "").ToLowerInvariant();
                if (have != digest.Substring(7).ToLowerInvariant()) throw new Exception("the download is damaged (checksum). Try again."); }
            Extract(f, game); }, ".zip");
        checkedDll = null;
        return "SotF Mods Launcher " + ((string)release["tag_name"]).TrimStart('v') + " installed. Press Play: the first start takes a few minutes, then its menu opens.";
    }

    // A sotfmm:// link while the launcher is installed (before its first start takes the links over): left for the launcher,
    // which opens that mod, and the game is started if it is not running.
    static bool HandOff(string game, string link) {
        try { var cache = Path.Combine(game, @"_Redloader\cache"); Directory.CreateDirectory(cache); File.WriteAllText(Path.Combine(cache, "open-link.txt"), link);
            if (!Running) Process.Start("steam://rungameid/1326470"); return true; } catch { return false; }
    }

    async void OpenLauncherPage() { // sotf-mods.com/launcher when it is up, else the launcher's own page
        var url = "https://github.com/" + LauncherRepo;
        try { var req = (HttpWebRequest)WebRequest.Create(LauncherPage); req.Method = "HEAD"; req.UserAgent = "SotfModsManager/" + AppVersion; req.Timeout = 5000;
            using (var r = (HttpWebResponse)await req.GetResponseAsync()) if ((int)r.StatusCode == 200) url = LauncherPage; } catch { }
        Process.Start(url);
    }
}
