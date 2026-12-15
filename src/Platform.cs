// The game folder, installed versions, files and network.
using System; using System.Collections.Generic; using System.Diagnostics; using System.IO; using System.Linq; using System.Net; using System.Text.RegularExpressions; using System.Threading.Tasks; using System.Windows.Forms; using System.Web.Script.Serialization; using Microsoft.Win32;

partial class SotfModsManager {
    string Game { get { return gamePath.Text.Trim(); } } string Undo { get { return Path.Combine(Game, ".sotfmm-undo"); } }
    bool Valid { get { return File.Exists(Path.Combine(Game, "SonsOfTheForest.exe")); } }
    string LoaderVersion { get { return Valid ? JsonVersion(@"_Redloader\info.json", "version.dll") : null; } }
    static bool Running { get { return Process.GetProcessesByName("SonsOfTheForest").Length > 0; } }
    static void EnsureClosed() { if (Running) throw new Exception("close Sons of the Forest first."); }
    string JsonVersion(string json, string dll) { // version from a manifest; "unknown" if only the dll is there; null if not installed
        json = Path.Combine(Game, json); if (!File.Exists(json)) return File.Exists(Path.Combine(Game, dll)) ? "unknown" : null;
        var m = Regex.Match(File.ReadAllText(json), "\"version\"\\s*:\\s*\"([^\"]+)\""); return m.Success ? m.Groups[1].Value : "unknown";
    }
    Dictionary<string, object> Manifest(string id) { try { return new JavaScriptSerializer().Deserialize<Dictionary<string, object>>(File.ReadAllText(Path.Combine(Game, @"Mods\" + id + @"\manifest.json"))) ?? new Dictionary<string, object>(); } catch (Exception) { return new Dictionary<string, object>(); } }
    static Version Ver(string s) { Version v; return Version.TryParse(Regex.Match(s ?? "", @"\d+(\.\d+){1,3}").Value, out v) ? v : null; }
    static bool Newer(string a, string b) { var x = Ver(a); return x != null && b != null && (Ver(b) == null || x > Ver(b)); } // an unreadable installed version counts as outdated
    static string Esc(object s) { return Uri.EscapeDataString((string)s); }
    static void MoveItem(string from, string to) { if (File.Exists(from)) File.Move(from, to); else if (Directory.Exists(from)) Directory.Move(from, to); }
    static void TryDelete(string dir) { try { if (Directory.Exists(dir)) Directory.Delete(dir, true); } catch { } }
    static void Register() { // per user, no admin rights: double-clicking a .sotfprofile file or an "Open in launcher" link (sotfmm://modpack/user/slug) opens this app
        var open = "\"" + Application.ExecutablePath + "\" \"%1\"";
        try { foreach (var k in new[] { new[] { ".sotfprofile", "", "SotfModsManager.Profile" }, new[] { @"SotfModsManager.Profile\shell\open\command", "", open },
                new[] { "sotfmm", "", "URL:SotF Mods Manager" }, new[] { "sotfmm", "URL Protocol", "" }, new[] { @"sotfmm\shell\open\command", "", open } })
            Registry.SetValue(@"HKEY_CURRENT_USER\Software\Classes\" + k[0], k[1], k[2]); } catch { }
    }
    static WebClient Web() { var w = new WebClient { Encoding = System.Text.Encoding.UTF8 }; w.Headers["User-Agent"] = "SotfModsManager/" + AppVersion; return w; }
    static async Task<string> LatestTag(string repo) { // null when offline or rate limited
        try { using (var web = Web()) return Regex.Match(await web.DownloadStringTaskAsync("https://api.github.com/repos/" + repo + "/releases/latest"), "\"tag_name\"\\s*:\\s*\"([^\"]+)\"").Groups[1].Value; } catch { return null; } }
    static bool VcInstalled() { // Visual C++ 2015-2022 x64, needed by RedLoader's native splash screen
        using (var k = RegistryKey.OpenBaseKey(RegistryHive.LocalMachine, RegistryView.Registry64).OpenSubKey(@"SOFTWARE\Microsoft\VisualStudio\14.0\VC\Runtimes\X64")) return k != null && Equals(k.GetValue("Installed"), 1); }
    // Finding the game. Order: the folder the user chose before (saved), Steam's uninstall key (both registry views), every Steam library in
    // libraryfolders.vdf (appmanifest installdir, then the default folder name), then the usual library folders on every fixed drive.
    // A folder only counts if SonsOfTheForest.exe is in it, so a leftover empty folder on C: no longer hides the real install.
    const string GameExe = "SonsOfTheForest.exe", AppId = "1326470";
    static readonly string SavedGameFile = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), @"SotfModsManager\game-folder.txt");
    static bool HasGame(string dir) { try { return !string.IsNullOrWhiteSpace(dir) && File.Exists(Path.Combine(dir.Trim(), GameExe)); } catch { return false; } }
    static string SavedGame() { try { return File.Exists(SavedGameFile) ? File.ReadAllText(SavedGameFile).Trim() : null; } catch { return null; } }
    static void SaveGame(string dir) { // remembered so the next start uses it, even when Steam can't tell where the game is
        try { dir = Path.GetFullPath(dir.Trim()).TrimEnd('\\'); if (!HasGame(dir) || string.Equals(dir, SavedGame(), StringComparison.OrdinalIgnoreCase)) return;
            Directory.CreateDirectory(Path.GetDirectoryName(SavedGameFile)); File.WriteAllText(SavedGameFile, dir); } catch { }
    }
    static string FindGame() { var dir = GameCandidates().FirstOrDefault(HasGame); return dir == null ? "" : Path.GetFullPath(dir.Trim()).TrimEnd('\\'); }
    static IEnumerable<string> GameCandidates() { // lazy: stops at the first folder that has the game
        yield return SavedGame();
        foreach (var view in new[] { RegistryView.Registry64, RegistryView.Registry32 }) yield return RegValue(RegistryHive.LocalMachine, view, @"SOFTWARE\Microsoft\Windows\CurrentVersion\Uninstall\Steam App " + AppId, "InstallLocation");
        foreach (var lib in SteamLibraries()) foreach (var dir in InLibrary(lib)) yield return dir;
        foreach (var d in FixedDrives()) foreach (var lib in new[] { "SteamLibrary", "Steam", @"Games\SteamLibrary", @"Games\Steam", @"Program Files (x86)\Steam", @"Program Files\Steam" })
            yield return Path.Combine(d, lib, @"steamapps\common\Sons Of The Forest");
    }
    static IEnumerable<string> InLibrary(string lib) { // the appmanifest names the folder; the default name covers a missing or unreadable manifest
        string dir = null;
        try { var acf = Path.Combine(lib, @"steamapps\appmanifest_" + AppId + ".acf"); var m = File.Exists(acf) ? Regex.Match(File.ReadAllText(acf), @"""installdir""\s+""([^""]+)""") : Match.Empty;
            if (m.Success) dir = Path.Combine(lib, @"steamapps\common", m.Groups[1].Value.Replace(@"\\", @"\")); } catch { }
        if (dir != null) yield return dir; yield return Path.Combine(lib, @"steamapps\common\Sons Of The Forest");
    }
    static List<string> SteamLibraries() { // Steam's own folder, then every library in its libraryfolders.vdf ("path" entries, and the old "1" "D:\\..." format)
        var libs = new List<string>();
        foreach (var steam in new[] { RegValue(RegistryHive.CurrentUser, RegistryView.Default, @"Software\Valve\Steam", "SteamPath"),
                RegValue(RegistryHive.LocalMachine, RegistryView.Registry32, @"SOFTWARE\Valve\Steam", "InstallPath"), RegValue(RegistryHive.LocalMachine, RegistryView.Registry64, @"SOFTWARE\Valve\Steam", "InstallPath") }) {
            if (string.IsNullOrWhiteSpace(steam)) continue; AddDir(libs, steam);
            try { foreach (var vdf in new[] { @"steamapps\libraryfolders.vdf", @"config\libraryfolders.vdf" }.Select(f => Path.Combine(steam, f)).Where(File.Exists))
                    foreach (Match m in Regex.Matches(File.ReadAllText(vdf), @"""(?:path|\d+)""[ \t]+""((?:[^""\\\r\n]|\\.)+)""" /* key and value on one line */)) {
                        var v = m.Groups[1].Value.Replace(@"\\", @"\"); if (v.Contains(@":\") || v.StartsWith(@"\\")) AddDir(libs, v); } } catch { } // "apps" entries are numbers, not paths
        }
        return libs;
    }
    static void AddDir(List<string> dirs, string dir) { try { dir = Path.GetFullPath(dir.Replace('/', '\\')).TrimEnd('\\'); if (!dirs.Contains(dir, StringComparer.OrdinalIgnoreCase)) dirs.Add(dir); } catch { } }
    static string RegValue(RegistryHive hive, RegistryView view, string key, string name) {
        try { using (var b = RegistryKey.OpenBaseKey(hive, view)) using (var k = b.OpenSubKey(key)) return k == null ? null : k.GetValue(name) as string; } catch { return null; } }
    static IEnumerable<string> FixedDrives() { try { return DriveInfo.GetDrives().Where(d => d.DriveType == DriveType.Fixed && d.IsReady).Select(d => d.RootDirectory.FullName).ToList(); } catch { return new string[0]; } }
    void Browse() { // the folder with SonsOfTheForest.exe; picking a Steam library, its steamapps or its common folder works too
        using (var d = new FolderBrowserDialog { Description = "Choose the Sons of the Forest folder (the one with " + GameExe + ")", SelectedPath = Valid ? Game : "" }) {
            if (d.ShowDialog(this) != DialogResult.OK) return; var pick = d.SelectedPath;
            var hit = new[] { pick, Path.Combine(pick, "Sons Of The Forest"), Path.Combine(pick, @"common\Sons Of The Forest") }.Concat(InLibrary(pick)).FirstOrDefault(HasGame);
            gamePath.Text = hit ?? pick; if (hit == null) Toast(Fail, GameExe + " is not in that folder. Choose the folder the game is installed in.");
        }
    }
    void Open(string sub) { var p = Path.Combine(Game, sub); if (Valid && Directory.Exists(p)) Process.Start(p); else Toast(Fail, "Folder not found: " + p); }
}
