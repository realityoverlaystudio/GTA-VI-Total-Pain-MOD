using System;
using System.Collections.Generic;
using System.IO;
using System.Web.Script.Serialization;

namespace RealityOverlay {
    // Mirrors the installed player check. All version hashes come from runners.json.
    internal static class Profiles {
        internal class Profile {
            public string name { get; set; }
            public string file { get; set; }
            public string sha256 { get; set; }
        }
        static readonly Profile[] Known=new JavaScriptSerializer().Deserialize<Profile[]>(Release.Profiles);
        internal static string RunnerFile(string game) {
            bool larp=File.Exists(Path.Combine(game,@"bin\larp.exe"));
            bool vodka=File.Exists(Path.Combine(game,"vodka.exe"));
            if (larp && vodka) throw new IOException("Choose a folder with only one runner.");
            return larp ? "bin/larp.exe" : vodka ? "vodka.exe" : null;
        }
        internal static bool ValidPe64(string path) {
            try {
                using (var s = File.OpenRead(path)) {
                    byte[] h = new byte[4096];
                    int got = s.Read(h, 0, h.Length);
                    if (got < 0x100 || h[0] != 'M' || h[1] != 'Z') return false;
                    int pe = BitConverter.ToInt32(h, 0x3C);
                    if (pe < 0 || pe + 24 > got) return false;
                    return h[pe] == 'P' && h[pe + 1] == 'E' && h[pe + 2] == 0 && h[pe + 3] == 0 &&
                           BitConverter.ToUInt16(h, pe + 4) == 0x8664;
                }
            } catch (IOException) {
                return false;
            }
        }
        internal static string Identify(string rel,string sha,string fullPath=null) {
            if(rel=="bin/larp.exe" && fullPath!=null && IsLmb(Path.GetDirectoryName(Path.GetDirectoryName(fullPath)))) {
                // Any LMB version: the hook checks the running game itself and stops safely if it cannot attach.
                if(!ValidPe64(fullPath))
                    throw new InvalidDataException("This runner executable is invalid or unsupported. No changes were made.");
                string root=Path.GetDirectoryName(Path.GetDirectoryName(fullPath));
                string variant=LmbVariant(root,CpuInfo("VendorIdentifier"),CpuInfo("Identifier"));
                if(variant!=null)
                    throw new IOException("LMB uses bin\\"+variant+" on this PC. Total Pain supports only bin\\larp.exe. "+
                        "Close LMB, add LARP_CPU_VARIANT = 'x86-64-v3' under [overrides] in lmb.toml, then retry.");
                return "LMB (Windows x64)";
            }
            foreach(var p in Known)
                if (p.file==rel && p.sha256==sha) return p.name;
            if (!String.IsNullOrEmpty(fullPath) && ValidPe64(fullPath))
                return rel == "vodka.exe" ? "Vodka (Windows x64)" : "LarpCity (Windows x64)";
            throw new InvalidDataException("This runner executable is invalid or unsupported. No changes were made.");
        }
        static string ReadConfig(string path,int maxBytes) {
            var f=new FileInfo(path);
            if(!f.Exists || f.Length>maxBytes || (f.Attributes & FileAttributes.ReparsePoint)!=0)
                throw new IOException("Start the runner once and select your game folder.");
            return File.ReadAllText(path);
        }
        static object Get(Dictionary<string,object> json,string key) {
            object value;
            return json!=null && json.TryGetValue(key,out value) ? value : null;
        }
        internal static bool IsLmb(string root) {
            return File.Exists(Path.Combine(root,"lmb.toml")) || File.Exists(Path.Combine(root,@"bin\larp-znver5.exe"));
        }
        static string CpuInfo(string name) {
            return Microsoft.Win32.Registry.GetValue(@"HKEY_LOCAL_MACHINE\HARDWARE\DESCRIPTION\System\CentralProcessor\0",name,null) as string ?? "";
        }
        // LMB's launcher selects a processor-specific executable that the
        // component does not accept. Returns that file, or null for larp.exe.
        // Only lmb.toml, the launcher's first choice, can opt back to larp.exe.
        internal static string LmbVariant(string root,string vendor,string identifier) {
            string choice="";
            string cfg=Path.Combine(root,"lmb.toml"), legacy=Path.Combine(root,"env.ini");
            const string rule=@"^\s*[""']?LARP_CPU_VARIANT[""']?\s*=\s*[""']?([\w-]*)";
            var ignore=System.Text.RegularExpressions.RegexOptions.IgnoreCase;
            if(File.Exists(cfg)) {
                bool section=false;
                foreach(string raw in ReadConfig(cfg,2097152).Split('\n')) {
                    if(raw.TrimStart().StartsWith("[")) {
                        section=System.Text.RegularExpressions.Regex.IsMatch(raw,@"^\s*\[\s*overrides\s*\]",ignore);
                        continue;
                    }
                    var match=System.Text.RegularExpressions.Regex.Match(raw,rule,ignore);
                    if(section && match.Success)choice=match.Groups[1].Value.ToLowerInvariant();
                }
            }
            if(choice=="") {
                string other=Environment.GetEnvironmentVariable("LARP_CPU_VARIANT")??"";
                if(File.Exists(legacy)) foreach(string raw in ReadConfig(legacy,4194304).Split('\n')) {
                    var match=System.Text.RegularExpressions.Regex.Match(raw,rule,ignore);
                    if(match.Success)other=match.Groups[1].Value;
                }
                other=other.Trim().ToLowerInvariant();
                var family=System.Text.RegularExpressions.Regex.Match(identifier,@"Family (\d+)");
                bool zen5=vendor=="AuthenticAMD" && family.Success && int.Parse(family.Groups[1].Value)>=26;
                choice=zen5?"znver5":other;
            }
            string file=choice=="znver5"?"larp-znver5.exe":choice=="alderlake"?"larp-alderlake.exe":null;
            return file!=null && File.Exists(Path.Combine(root,"bin",file)) ? file : null;
        }
        // Only the launcher's one-line [meta] game_dir is needed. A path may
        // contain a literal #. Leave both LMB and legacy settings untouched.
        static string LmbContent(string game) {
            const string help="Open LMB, choose the game folder, save settings and close LMB.";
            string cfg=Path.Combine(game,"lmb.toml");
            string legacy=Path.Combine(game,"game-dir.txt");
            string value=null;
            bool meta=false;
            if(File.Exists(cfg)) {
                foreach(string raw in ReadConfig(cfg,2097152).Split('\n')) {
                    string line=raw.Trim();
                    if(line.StartsWith("[")) {
                        meta=System.Text.RegularExpressions.Regex.IsMatch(line,@"^\[\s*meta\s*\]\s*([#;].*)?$");
                        continue;
                    }
                    int eq=line.IndexOf('=');
                    if(!meta || eq<0 || line.Substring(0,eq).Trim()!="game_dir")continue;
                    string field=line.Substring(eq+1).Trim();
                    if(value!=null || field.Length<2 || (field[0]!='\'' && field[0]!='"'))throw new IOException(help);
                    int end=field.IndexOf(field[0],1);
                    if(end<0)throw new IOException(help);
                    string tail=field.Substring(end+1).Trim();
                    if(tail.Length!=0 && tail[0]!='#' && tail[0]!=';')throw new IOException(help);
                    value=field.Substring(1,end-1).Trim();
                    if(field[0]=='"')value=value.Replace(@"\\",@"\");
                }
            }
            if(!String.IsNullOrWhiteSpace(value))return Engine.Local(value);
            if(File.Exists(legacy))return Engine.Local(ReadConfig(legacy,8192));
            throw new IOException(help);
        }
        static void CheckExtra(string game,string dir) {
            if(String.IsNullOrWhiteSpace(dir))return;
            dir=Engine.Local(dir);
            if(String.Equals(dir,Path.Combine(game,"mods"),StringComparison.OrdinalIgnoreCase))return;
            foreach(string name in new[]{"TotalPain.dll","payne_bridge.dll"})
                if(File.Exists(Path.Combine(dir,name))) throw new IOException("A conflicting component exists in an extra mods folder.");
        }
        internal static string Content(string game,string launcher=null) {
            if ((Environment.GetEnvironmentVariable("LARP_NO_MODS")??"").Trim()=="1")
                throw new IOException("Mods are turned off. Enable mods before installing.");
            CheckExtra(game,Environment.GetEnvironmentVariable("LARP_MODS_DIR"));
            if(launcher!=null)return Americas.Content(game,launcher);
            if(RunnerFile(game)=="bin/larp.exe" && IsLmb(game))return LmbContent(game);
            if (RunnerFile(game)=="bin/larp.exe")return Engine.Local(ReadConfig(Path.Combine(game,"game-dir.txt"),8192));
            string cfg=Path.Combine(game,"launcher-config.json");
            if(!File.Exists(cfg) && !File.Exists(Path.Combine(game,"vodka-portable.txt")))
                cfg=Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData),"app.skuza.vodka","launcher-config.json");
            try {
                var j=new JavaScriptSerializer { RecursionLimit=48 }.Deserialize<Dictionary<string,object>>(ReadConfig(cfg,2097152));
                var paths=Get(j,"paths") as Dictionary<string,object>;
                var launch=Get(j,"launch") as Dictionary<string,object>;
                if(Object.Equals(Get(launch,"disableNativeMods"),true))
                    throw new IOException("Enable native mods in Vodka, then try again.");
                string exe=Get(paths,"larpExe") as string;
                if(!String.IsNullOrWhiteSpace(exe) && !String.Equals(Engine.Local(exe),Path.Combine(game,"vodka.exe"),StringComparison.OrdinalIgnoreCase))
                    throw new IOException("Select the folder containing the runner used by Vodka.");
                CheckExtra(game,Get(paths,"modsDir") as string);
                return Engine.Local(Get(paths,"gameDir") as string);
            } catch(Exception ex) when (ex is ArgumentException || ex is InvalidOperationException || ex is FormatException) {
                throw new IOException("Open Vodka and select your game folder before installing.");
            }
        }
    }
}
