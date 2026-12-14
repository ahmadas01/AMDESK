using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.IO.Compression;
using System.Net;
using System.Reflection;
using System.Security.Cryptography;
using System.Threading;
using System.Web.Script.Serialization;
using System.Windows.Forms;

[assembly: AssemblyTitle("AMDESK")]
[assembly: AssemblyProduct("AMDESK")]
[assembly: AssemblyDescription("AMDESK Remote Desktop, based on RustDesk")]
[assembly: AssemblyVersion("1.0.0.0")]

static class Launcher {
    const string Repository = "ahmadas01/AMDESK";
    const string BundledTag = "__AMDESK_TAG__";
    const string BundledHash = "__AMDESK_HASH__";
    static readonly string Root = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "AMDESK");
    static readonly string Versions = Path.Combine(Root, "versions");
    static readonly string Current = Path.Combine(Root, "current.txt");
    static readonly JavaScriptSerializer Json = new JavaScriptSerializer();

    [STAThread]
    static void Main(string[] args) {
        try {
            ServicePointManager.SecurityProtocol = SecurityProtocolType.Tls12;
            Directory.CreateDirectory(Versions);
            string tag;
            using (var guard = new Mutex(false, "Local\\AMDESK-Package-Update")) {
                if (!guard.WaitOne(TimeSpan.FromMinutes(2))) throw new IOException("AMDESK update is busy. Please try again.");
                try {
                    tag = ReadCurrent();
                    if (NeedsBundledInstall(tag)) {
                        using (var resource = Assembly.GetExecutingAssembly().GetManifestResourceStream("AMDESK.payload")) {
                            if (resource == null) throw new IOException("AMDESK payload is missing.");
                            string zip = Path.Combine(Root, Guid.NewGuid()+".zip");
                            try {
                                using (var output = File.Create(zip)) resource.CopyTo(output);
                                Verify(zip, BundledHash);
                                Extract(zip, BundledTag);
                                WriteCurrent(BundledTag);
                                tag = BundledTag;
                            } finally { if (File.Exists(zip)) File.Delete(zip); }
                        }
                    }
                    InstallShortcut();
                } finally { guard.ReleaseMutex(); }
            }
            string exe = Path.Combine(Versions, tag, "AMDESK.exe");
            // Updates only change the pointer for the next launch. Running sessions keep their files.
            var child = Process.Start(new ProcessStartInfo(exe) { WorkingDirectory = Path.GetDirectoryName(exe), UseShellExecute = true });
            try { CheckUpdate(); } catch (Exception e) { Log(e); }
        } catch (Exception e) {
            Log(e);
            MessageBox.Show(e.Message, "AMDESK", MessageBoxButtons.OK, MessageBoxIcon.Error);
        }
    }

    static bool NeedsBundledInstall(string current) {
        return current == null || VersionOf(current) < VersionOf(BundledTag);
    }

    static string ReadCurrent() {
        if (!File.Exists(Current)) return null;
        string tag = File.ReadAllText(Current).Trim();
        if (!ValidTag(tag) || !File.Exists(Path.Combine(Versions, tag, "AMDESK.exe"))) return null;
        return tag;
    }
    static bool ValidTag(string tag) { return System.Text.RegularExpressions.Regex.IsMatch(tag, @"^amdesk-[0-9]+\.[0-9]+\.[0-9]+(?:\.[0-9]+)?$"); }
    static Version VersionOf(string tag) { return new Version(tag.Substring(7)); }
    static void WriteCurrent(string tag) {
        string temp = Current+".new";
        File.WriteAllText(temp, tag);
        if (File.Exists(Current)) File.Replace(temp, Current, null); else File.Move(temp, Current);
    }
    static void Verify(string path, string expected) {
        using (var sha = SHA256.Create()) using (var input = File.OpenRead(path)) {
            string hash = BitConverter.ToString(sha.ComputeHash(input)).Replace("-", "").ToLowerInvariant();
            if (!String.Equals(hash, expected, StringComparison.OrdinalIgnoreCase)) throw new IOException("AMDESK download checksum mismatch.");
        }
    }
    static void Extract(string zip, string tag) {
        if (!ValidTag(tag)) throw new IOException("Invalid AMDESK release version.");
        string destination = Path.Combine(Versions, tag);
        if (File.Exists(Path.Combine(destination, "AMDESK.exe"))) return;
        string temp = Path.Combine(Versions, tag+"-"+Guid.NewGuid()+".staging");
        Directory.CreateDirectory(temp);
        string prefix = Path.GetFullPath(temp)+Path.DirectorySeparatorChar;
        try {
            using (var archive = ZipFile.OpenRead(zip)) foreach (var entry in archive.Entries) {
                string target = Path.GetFullPath(Path.Combine(temp, entry.FullName));
                if (!target.StartsWith(prefix, StringComparison.OrdinalIgnoreCase) || entry.FullName.Contains(":")) throw new IOException("Unsafe AMDESK archive path.");
                if (entry.Name == "") { Directory.CreateDirectory(target); continue; }
                Directory.CreateDirectory(Path.GetDirectoryName(target));
                entry.ExtractToFile(target);
            }
            if (!File.Exists(Path.Combine(temp, "AMDESK.exe")) || !File.Exists(Path.Combine(temp, "AMDESK-BUILD.json"))) throw new IOException("Incomplete AMDESK package.");
            var metadata = Json.Deserialize<Dictionary<string, object>>(File.ReadAllText(Path.Combine(temp, "AMDESK-BUILD.json")));
            if ((string)metadata["name"] != "AMDESK" || (string)metadata["server"] != "43.129.43.226" || (string)metadata["key"] != "yRydmq3bBjIqN4NkFZfrn0LesTj7y+nXiIq713hG7E8=") throw new IOException("AMDESK server configuration mismatch.");
            if (Directory.Exists(destination)) throw new IOException("Incomplete old AMDESK folder exists: "+destination);
            Directory.Move(temp, destination);
        } finally { if (Directory.Exists(temp)) Directory.Delete(temp, true); }
    }
    static WebClient Client() {
        var client = new WebClient();
        client.Headers["User-Agent"] = "AMDESK-Updater/1.0";
        client.Headers["Accept"] = "application/vnd.github+json";
        return client;
    }
    static void CheckUpdate() {
        string stamp = Path.Combine(Root, "last-check.txt");
        if (File.Exists(stamp) && DateTime.UtcNow-File.GetLastWriteTimeUtc(stamp) < TimeSpan.FromHours(24)) return;
        using (var client = Client()) {
            var release = Json.Deserialize<Dictionary<string, object>>(client.DownloadString("https://api.github.com/repos/"+Repository+"/releases/latest"));
            string tag = (string)release["tag_name"];
            if (!ValidTag(tag) || (bool)release["prerelease"] || (bool)release["draft"]) return;
            string current = ReadCurrent();
            if (VersionOf(tag) <= VersionOf(current)) { File.WriteAllText(stamp, tag); return; }
            Dictionary<string, object> asset = null;
            foreach (Dictionary<string, object> item in (System.Collections.IEnumerable)release["assets"]) if ((string)item["name"] == "AMDESK-payload.zip") asset = item;
            if (asset == null || !asset.ContainsKey("digest")) throw new IOException("AMDESK update digest is missing.");
            string digest = asset["digest"] as string;
            if (digest == null || !digest.StartsWith("sha256:") || digest.Length != 71) throw new IOException("Invalid AMDESK update digest.");
            string url = (string)asset["browser_download_url"];
            if (!url.StartsWith("https://github.com/"+Repository+"/releases/download/"+tag+"/", StringComparison.Ordinal)) throw new IOException("Unexpected AMDESK update source.");
            string zip = Path.Combine(Root, Guid.NewGuid()+".zip");
            try {
                client.DownloadFile(url, zip);
                Verify(zip, digest.Substring(7));
                using (var guard = new Mutex(false, "Local\\AMDESK-Package-Update")) {
                    if (!guard.WaitOne(TimeSpan.FromMinutes(1))) return;
                    try { Extract(zip, tag); WriteCurrent(tag); File.WriteAllText(stamp, tag); }
                    finally { guard.ReleaseMutex(); }
                }
            } finally { if (File.Exists(zip)) File.Delete(zip); }
        }
    }
    static void InstallShortcut() {
        string source = Assembly.GetExecutingAssembly().Location;
        string target = Path.Combine(Root, "AMDESK.exe");
        if (!String.Equals(source, target, StringComparison.OrdinalIgnoreCase) ) File.Copy(source, target, true);
        Type type = Type.GetTypeFromProgID("WScript.Shell");
        if (type == null) return;
        dynamic shell = Activator.CreateInstance(type);
        foreach (string folder in new [] { Environment.GetFolderPath(Environment.SpecialFolder.DesktopDirectory), Environment.GetFolderPath(Environment.SpecialFolder.Programs) }) {
            dynamic link = shell.CreateShortcut(Path.Combine(folder, "AMDESK.lnk"));
            link.TargetPath = target; link.WorkingDirectory = Root; link.Description = "AMDESK Remote Desktop"; link.Save();
        }
    }
    static void Log(Exception e) { try { Directory.CreateDirectory(Root); File.AppendAllText(Path.Combine(Root, "update.log"), DateTime.UtcNow.ToString("o")+" "+e+Environment.NewLine); } catch { } }
}
