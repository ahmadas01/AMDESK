using System;
using System.IO;
using System.Net;
using System.Text;
using System.Diagnostics;
using System.Security.Cryptography;
using System.Text.RegularExpressions;
using System.Web.Script.Serialization;
using System.Collections.Generic;
using System.Windows.Forms;
using Microsoft.Win32;

// Optional status agent. No listener, remote-control capability or account token.
static class PresenceAgent {
    const string Api = "https://amdesk.amnet.web.id";
    static readonly string Root = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "AMDESK");
    static readonly string Home = Path.Combine(Root, "presence-agent");
    static readonly string ConfigFile = Path.Combine(Home, "enrollment.dpapi");
    static readonly JavaScriptSerializer Json = new JavaScriptSerializer { MaxJsonLength = 8192 };
    static Dictionary<string, object> Enrollment;
    static volatile bool Busy;

    static string Field(Dictionary<string, object> data, string key) {
        object value; return data.TryGetValue(key, out value) ? value as string : null;
    }
    static void Validate(Dictionary<string, object> data) {
        if (Field(data,"schema") != "amdesk-presence-device-v1" || Field(data,"api") != Api ||
            !Regex.IsMatch(Field(data,"device_id") ?? "", @"\A[0-9]{6,20}\z") ||
            !Regex.IsMatch(Field(data,"credential") ?? "", @"\Aamdesk-presence-[A-Za-z0-9_-]{43}\z"))
            throw new InvalidDataException("Invalid AMDESK status configuration.");
    }
    static bool Running(out string version) {
        version = "";
        string current = Path.Combine(Root,"current.txt");
        if (!File.Exists(current)) return false;
        string tag = File.ReadAllText(current).Trim();
        if (!Regex.IsMatch(tag, @"\Aamdesk-[0-9]+\.[0-9]+\.[0-9]+\.[0-9]+\z")) return false;
        string exe = Path.Combine(Root,"versions",tag,"AMDESK.exe");
        foreach (var process in Process.GetProcessesByName("AMDESK")) {
            using (process) {
                try {
                    if (String.Equals(process.MainModule.FileName,exe,StringComparison.OrdinalIgnoreCase)) {
                        version = tag.Substring(7); return true;
                    }
                } catch (System.ComponentModel.Win32Exception) { }
                  catch (InvalidOperationException) { }
            }
        }
        return false;
    }
    static void Heartbeat() {
        string version;
        bool running = Running(out version);
        var data = new Dictionary<string,object> {
            {"device_id", Field(Enrollment,"device_id")}, {"platform","Windows"},
            {"os_version",WindowsVersion()}, {"client_version",version},
            {"agent_version","1.0.1"}, {"app_running",running}
        };
        byte[] body = Encoding.UTF8.GetBytes(Json.Serialize(data));
        var request = (HttpWebRequest)WebRequest.Create(Api+"/presence-api/v1/heartbeat/");
        request.AllowAutoRedirect = false; request.Timeout = 8000; request.ReadWriteTimeout = 8000;
        request.Method = "POST"; request.ContentType = "application/json"; request.ContentLength = body.Length;
        request.Headers["Authorization"] = "Bearer "+Field(Enrollment,"credential");
        using (var stream=request.GetRequestStream()) stream.Write(body,0,body.Length);
        using (var response=(HttpWebResponse)request.GetResponse()) {
            if (response.StatusCode != HttpStatusCode.OK) throw new IOException("Status report rejected.");
        }
    }
    static string WindowsVersion() {
        using (var key=Registry.LocalMachine.OpenSubKey(@"SOFTWARE\Microsoft\Windows NT\CurrentVersion")) {
            if (key != null) {
                object major=key.GetValue("CurrentMajorVersionNumber");
                object minor=key.GetValue("CurrentMinorVersionNumber");
                string current=major != null && minor != null ? major+"."+minor : key.GetValue("CurrentVersion", "").ToString();
                string build=key.GetValue("CurrentBuildNumber", "").ToString();
                if (Regex.IsMatch(current,@"\A[0-9]+\.[0-9]+\z") && Regex.IsMatch(build,@"\A[0-9]+\z")) return current+"."+build;
            }
        }
        return Environment.OSVersion.Version.ToString();
    }
    [STAThread]
    static int Main(string[] args) {
        if (args.Length == 1 && args[0] == "--self-test") {
            var data = new Dictionary<string,object>{{"schema","amdesk-presence-device-v1"},{"api",Api},{"device_id","123456"},{"credential","amdesk-presence-"+new string('a',43)}};
            Validate(data);
            foreach (string key in new[]{"api","device_id","credential","schema"}) {
                object previous=data[key]; data[key]="invalid"; bool rejected=false;
                try { Validate(data); } catch (InvalidDataException) { rejected=true; }
                if (!rejected) return 2; data[key]=previous;
            }
            return 0;
        }
        try {
            Application.EnableVisualStyles();
            ServicePointManager.SecurityProtocol=SecurityProtocolType.Tls12;
            using (var mutex=new System.Threading.Mutex(false,"Local\\AMDESK-Presence-Agent")) {
                bool acquired;
                try { acquired=mutex.WaitOne(0); }
                catch (System.Threading.AbandonedMutexException) { acquired=true; }
                if (!acquired) return 0;
                Directory.CreateDirectory(Home);
                if (!File.Exists(ConfigFile) || (args.Length == 1 && args[0] == "--configure")) {
                    using (var picker=new OpenFileDialog { Filter="AMDESK status configuration|*.json",Title="Choose AMDESK-presence.json from your console" }) {
                        if (picker.ShowDialog()!=DialogResult.OK) return 0;
                        if (new FileInfo(picker.FileName).Length>8192) throw new InvalidDataException("Configuration too large.");
                        string content=File.ReadAllText(picker.FileName);
                        var parsed=Json.Deserialize<Dictionary<string,object>>(content); Validate(parsed);
                        if (MessageBox.Show("Send AMDESK running status, app version and Windows version to your AMDESK console every 30 seconds? No screen, files or account passwords are sent.","AMDESK device status",MessageBoxButtons.YesNo,MessageBoxIcon.Question)!=DialogResult.Yes) return 0;
                        File.WriteAllBytes(ConfigFile,ProtectedData.Protect(Encoding.UTF8.GetBytes(content),null,DataProtectionScope.CurrentUser));
                        string target=Path.Combine(Home,"AMDESK-Status.exe");
                        if (!String.Equals(Application.ExecutablePath,target,StringComparison.OrdinalIgnoreCase)) File.Copy(Application.ExecutablePath,target,true);
                        if (MessageBox.Show("Start the status agent automatically when you sign in to Windows?", "AMDESK device status",MessageBoxButtons.YesNo,MessageBoxIcon.Question)==DialogResult.Yes) {
                            using (var key=Registry.CurrentUser.CreateSubKey(@"Software\Microsoft\Windows\CurrentVersion\Run")) key.SetValue("AMDESK Status","\""+target+"\"");
                        }
                    }
                }
                Enrollment=Json.Deserialize<Dictionary<string,object>>(Encoding.UTF8.GetString(ProtectedData.Unprotect(File.ReadAllBytes(ConfigFile),null,DataProtectionScope.CurrentUser)));
                Validate(Enrollment);
                using (var tray=new NotifyIcon { Icon=System.Drawing.Icon.ExtractAssociatedIcon(Application.ExecutablePath), Text="AMDESK status agent",Visible=true })
                using (var timer=new System.Windows.Forms.Timer { Interval=30000 }) {
                    var menu=new ContextMenuStrip();
                    menu.Items.Add("Stop automatic startup",null,delegate {
                        using (var key=Registry.CurrentUser.OpenSubKey(@"Software\Microsoft\Windows\CurrentVersion\Run",true)) if(key!=null) key.DeleteValue("AMDESK Status",false);
                    });
                    menu.Items.Add("Exit status agent",null,delegate { Application.ExitThread(); });
                    tray.ContextMenuStrip=menu;
                    Action send=delegate {
                        if(Busy) return; Busy=true;
                        System.Threading.ThreadPool.QueueUserWorkItem(delegate {
                            try { Heartbeat(); } catch (Exception) { /* No secret-bearing exception logs. Next timer retries. */ }
                            finally { Busy=false; }
                        });
                    };
                    timer.Tick+=delegate { send(); }; send(); timer.Start(); Application.Run(); tray.Visible=false;
                }
                mutex.ReleaseMutex();
            }
            return 0;
        } catch (Exception) {
            MessageBox.Show("AMDESK status agent could not start. Check your status configuration or enroll again from the console.","AMDESK",MessageBoxButtons.OK,MessageBoxIcon.Error);
            return 1;
        }
    }
}
