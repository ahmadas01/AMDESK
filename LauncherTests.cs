using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.IO.Compression;
using System.Reflection;
using System.Security.Cryptography;
using System.Web.Script.Serialization;
static class LauncherTests {
    static readonly BindingFlags Flags = BindingFlags.NonPublic | BindingFlags.Static;
    static object Call(string name, params object[] values) { return typeof(Launcher).GetMethod(name, Flags).Invoke(null, values); }
    static void ExpectFailure(Action test) { try { test(); } catch (TargetInvocationException e) { if (e.InnerException is IOException) return; throw; } throw new Exception("Expected rejection"); }
    static void Entry(ZipArchive zip, string name, string text) { using (var writer = new StreamWriter(zip.CreateEntry(name).Open())) writer.Write(text); }
    static void Main() {
        string root=Path.Combine(Path.GetTempPath(),"AMDESK-test-"+Guid.NewGuid());
        Directory.CreateDirectory(root);
        typeof(Launcher).GetField("Versions",Flags).SetValue(null,root);
        try {
            var parsed = new JavaScriptSerializer().Deserialize<Dictionary<string,object>>("{\"assets\":[{\"name\":\"AMDESK-payload.zip\"}]}");
            int assets=0; foreach (Dictionary<string,object> item in (IEnumerable)parsed["assets"]) assets++;
            if (assets != 1 || !(bool)Call("ValidTag","amdesk-1.5.5") || (bool)Call("ValidTag","../../bad")) throw new Exception("Release parsing failed");
            string bundled = (string)typeof(Launcher).GetField("BundledTag",Flags).GetRawConstantValue();
            if (!(bool)Call("ValidTag","amdesk-1.5.5.2") ||
                !(bool)Call("NeedsBundledInstall","amdesk-1.5.5.1") ||
                !(bool)Call("NeedsBundledInstall",(object)null) ||
                !(bool)Call("NeedsBundledInstall","amdesk-0.0.1") ||
                (bool)Call("NeedsBundledInstall",bundled) ||
                (bool)Call("NeedsBundledInstall","amdesk-999.0.0"))
                throw new Exception("Bundled package upgrade decision failed");
            string file=Path.Combine(root,"hash.txt"); File.WriteAllText(file,"test");
            string hash; using(var sha=SHA256.Create()) hash=BitConverter.ToString(sha.ComputeHash(File.ReadAllBytes(file))).Replace("-","").ToLowerInvariant();
            Call("Verify",file,hash); ExpectFailure(()=>Call("Verify",file,new string('0',64)));
            string zipPath=Path.Combine(root,"bad.zip");
            using(var zip=ZipFile.Open(zipPath,ZipArchiveMode.Create)) Entry(zip,"../escaped.txt","bad");
            ExpectFailure(()=>Call("Extract",zipPath,"amdesk-1.5.5"));
            if (File.Exists(Path.Combine(Path.GetDirectoryName(root),"escaped.txt"))) throw new Exception("Archive escaped root");
            string mismatch=Path.Combine(root,"mismatch.zip");
            using(var zip=ZipFile.Open(mismatch,ZipArchiveMode.Create)) {
                Entry(zip,"AMDESK.exe","fixture"); Entry(zip,"AMDESK-BUILD.json","{\"name\":\"RustDesk\",\"server\":\"wrong\",\"key\":\"wrong\"}");
            }
            ExpectFailure(()=>Call("Extract",mismatch,"amdesk-1.5.5"));
            string good=Path.Combine(root,"good.zip");
            using(var zip=ZipFile.Open(good,ZipArchiveMode.Create)) {
                Entry(zip,"AMDESK.exe","fixture"); Entry(zip,"AMDESK-BUILD.json","{\"name\":\"AMDESK\",\"server\":\"43.129.43.226\",\"key\":\"yRydmq3bBjIqN4NkFZfrn0LesTj7y+nXiIq713hG7E8=\"}");
            }
            Call("Extract",good,"amdesk-1.5.5");
            if (!File.Exists(Path.Combine(root,"amdesk-1.5.5","AMDESK.exe"))) throw new Exception("Valid package failed");
            Console.WriteLine("PASS: bundled revision upgrade, release parsing, checksum rejection, archive containment, VPS identity, valid extraction");
        } finally { Directory.Delete(root,true); }
    }
}
