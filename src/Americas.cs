using System;
using System.IO;
using System.Collections.Generic;
using System.Web.Script.Serialization;

namespace RealityOverlay {
    // Launcher settings supply paths only. Engine still verifies the runner and game hashes.
    internal sealed class Americas {
        internal const string Link="americas.txt";
        internal readonly string Config, Root, Name;
        internal readonly bool Vodka;
        // The launcher switched between its own Vodka build and a downloaded release; the mod is still in the other folder.
        internal readonly bool Moved;
        // The launcher always keeps Vodka releases and LMB here, even in portable mode.
        internal static string LocalData=Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData);
        const string ConfigName=@"AmericasLauncher\config.json";
        const string VodkaPath=@"sources\vodka\target\release";

        static bool Same(string a,string b) {return String.Equals(a,b,StringComparison.OrdinalIgnoreCase);}
        internal static string Direct(string path) {
            string full=Engine.Local(path);
            if (new DriveInfo(Path.GetPathRoot(full)).DriveType!=DriveType.Fixed)
                throw new IOException("Choose a local installation on a fixed drive.");
            for(var info=new DirectoryInfo(full);info!=null;info=info.Parent)
                if(info.Exists && (info.Attributes&FileAttributes.ReparsePoint)!=0)
                    throw new IOException("Choose the original installation outside linked folders.");
            return full;
        }
        static string Read(string path,int limit=2097152) {
            Direct(Path.GetDirectoryName(path));
            var file=new FileInfo(path);
            if(!file.Exists || file.Length>limit || (file.Attributes&FileAttributes.ReparsePoint)!=0)
                throw new IOException("Check the selected Americas Launcher installation.");
            return File.ReadAllText(path);
        }
        static Dictionary<string,object> Json(string path) {
            try {
                var result=new JavaScriptSerializer{RecursionLimit=48}.Deserialize<Dictionary<string,object>>(Read(path));
                if(result!=null)return result;
            } catch(Exception e) when (e is ArgumentException || e is FormatException || e is InvalidOperationException) {}
            throw new IOException("Open Americas Launcher and check its saved configuration.");
        }
        static object Get(object obj,string key) {
            var dict=obj as Dictionary<string,object>;
            if(dict!=null)foreach(var pair in dict) if(Same(pair.Key,key))return pair.Value;
            return null;
        }
        static string Field(object obj,string key,string fallback="") {
            var value=Get(obj,key);
            if(value!=null && !(value is string))throw new IOException("Invalid launcher setting.");
            return String.IsNullOrWhiteSpace(value as string)?fallback:((string)value).Trim();
        }
        static string ResolveVodka(string home, Dictionary<string,object> data, out string other) {
            string releaseDir=Direct(Field(data,"VodkaInstallDir",Path.Combine(LocalData,"vodka")));
            string releaseFile=Path.Combine(releaseDir,".al-release.txt");
            bool releaseActive=false;
            if(File.Exists(releaseFile)) {
                string relText=Read(releaseFile,4096);
                bool named=false, active=true;
                foreach(string line in relText.Split('\n')) {
                    string t=line.Trim();
                    if(t.StartsWith("active=",StringComparison.OrdinalIgnoreCase))
                        active=t.Substring(7).Trim()!="0";
                    if(t.StartsWith("exe=",StringComparison.OrdinalIgnoreCase))
                        named=t.Length>4;
                }
                releaseActive=named && active;
            }
            string sourceDir=Direct(Path.Combine(Direct(Field(data,"CustomRunnersDir",home)),VodkaPath));
            other=sourceDir;
            if(releaseActive && Profiles.RunnerFile(releaseDir)=="vodka.exe") return releaseDir;
            other=releaseDir;
            if(Profiles.RunnerFile(sourceDir)=="vodka.exe") return sourceDir;
            other=sourceDir;
            if(Profiles.RunnerFile(releaseDir)=="vodka.exe") return releaseDir;
            other=releaseDir;
            return sourceDir;
        }
        // LMB keeps the launcher's game folder in its own lmb.toml, so it installs like a standalone copy: Config stays null.
        Americas(string lmb) {
            Root=lmb;
            Name="LMB";
        }
        Americas(string config,Dictionary<string,object> data,bool vodka) {
            Config=Engine.Local(config);
            if(!Config.EndsWith(@"\"+ConfigName,StringComparison.OrdinalIgnoreCase))
                throw new IOException("Select the Americas Launcher folder.");
            Vodka=vodka;
            Name=vodka?"Vodka":"LarpCity";
            string home=Path.GetDirectoryName(Config);
            if(!vodka) {
                Root=Direct(Field(data,"CnfCommunityFolder",Path.Combine(Path.GetDirectoryName(home),"CNF-Larp-Community")));
            } else {
                string other;
                Root=ResolveVodka(home,data,out other);
                Moved=!Same(other,Root) && File.Exists(Path.Combine(Engine.Destination(other),"manifest.json"));
            }
        }
        internal static string StandardConfig {
            get {return Path.Combine(LocalData,ConfigName);}
        }
        internal static string FromFolder(string folder) {
            var root=Engine.Local(folder);
            if(File.Exists(Path.Combine(root,"portable.txt")) && File.Exists(Path.Combine(root,"AmericasLauncher.exe")))
                return Path.Combine(root,"LauncherData",ConfigName);
            if(Same(Path.GetFileName(root),"AmericasLauncher") && File.Exists(Path.Combine(root,"config.json")))
                return Path.Combine(root,"config.json");
            return File.Exists(Path.Combine(root,"AmericasLauncher.exe"))?StandardConfig:null;
        }
        internal static List<Americas> Discover(string config) {
            var found=new List<Americas>();
            if(String.IsNullOrEmpty(config))return found;
            foreach(bool vodka in new[]{false,true}) {
                try {
                    var item=new Americas(config,Json(config),vodka);
                    if(Profiles.RunnerFile(item.Root)==(vodka?"vodka.exe":"bin/larp.exe"))
                        found.Add(item);
                } catch(Exception e) when (e is IOException || e is ArgumentException || e is UnauthorizedAccessException || e is NotSupportedException) {}
            }
            try {
                string lmb=Direct(Path.Combine(LocalData,"larp-more-better"));
                if(File.Exists(config) && Profiles.RunnerFile(lmb)=="bin/larp.exe" && Profiles.IsLmb(lmb))
                    found.Add(new Americas(lmb));
            } catch(Exception e) when (e is IOException || e is ArgumentException || e is UnauthorizedAccessException || e is NotSupportedException) {}
            return found;
        }
        internal static string InstalledConfig(string folder) {
            string path=Path.Combine(folder,Link);
            return File.Exists(path)?Engine.Local(Read(path,2048)):null;
        }
        internal static string Content(string game,string config) {
            var data=Json(config);
            var item=new Americas(config,data,Profiles.RunnerFile(game)=="vodka.exe");
            if(!Same(game,item.Root))throw new IOException("The launcher runner changed. Select it again.");
            string home=Path.GetDirectoryName(config);
            if(item.Vodka) {
                string linked=Field(Get(data,"LinkedRunners"),"vodka");
                string exe=Path.Combine(game,"vodka.exe");
                bool isSource=game.EndsWith(@"\"+VodkaPath,StringComparison.OrdinalIgnoreCase);
                string marker=isSource?Path.Combine(game,@"..\..\.al-exe.txt"):"";
                if(linked.Length>0 && !Same(Engine.Local(linked),exe) ||
                   marker.Length>0 && File.Exists(marker) && !Same(Engine.Local(Path.Combine(game,@"..\..",Read(marker,2048).Trim())),exe))
                    throw new IOException("Americas Launcher uses a different Vodka executable.");
                string file=Path.Combine(home,"launch-options.json");
                if(File.Exists(file)) {
                    object env=Get(Get(Get(Json(file),"runners"),"vodka"),"env");
                    string mods=Field(env,"LARP_MODS_DIR");
                    if(Field(env,"LARP_NO_MODS")=="1" || mods.Length>0 && !Same(Engine.Local(mods),Path.Combine(game,"mods")))
                        throw new IOException("Enable mods and use the standard Vodka mods folder in Americas Launcher.");
                }
            }
            string title=Direct(Field(data,"GameFolder"));
            string selected=Field(data,"GameExe");
            if(selected.Length>0 && !Same(Direct(Path.Combine(title,selected)),Path.Combine(title,Release.Game)))
                throw new IOException("Check the game executable selected in Americas Launcher.");
            string path=Path.Combine(game,"game-dir.txt");
            if(!item.Vodka) {
                if(!File.Exists(path))throw new IOException("Configure LarpCity in Americas Launcher before installing.");
                if(!Same(Direct(Read(path,8192)),title))
                    throw new IOException("LarpCity and Americas Launcher point to different game folders.");
            }
            return title;
        }
    }
}
