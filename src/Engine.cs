using System;
using System.IO;
using System.Diagnostics;
using System.IO.Compression;
using System.Collections.Generic;
using System.Security.Cryptography;
using System.Text;
using System.Threading;
using System.Web.Script.Serialization;

namespace RealityOverlay {
    public enum Job { CheckSetup, Install, CheckInstalled, Uninstall }

    public sealed class Engine {
        public string LauncherConfig {get;set;}
        public bool KeepSettings {get;set;}
        public const string SettingsRelative=@"runtime\pcport_slowmo\total_pain_settings.json";
        public const string SettingsBackup="TotalPain.settings.backup.json";
        // The UI can offer recovery, but only the engine can approve reuse.
        internal static bool HasLooseComponent(string game) {
            return File.Exists(Path.Combine(game,Release.Bridge)) &&
                !Directory.Exists(Destination(game)) && !File.Exists(Destination(game));
        }
        // The user explicitly selected Back up & repair for this exact file.
        public string ApprovedLooseHash {get;set;}
        public string ComponentBackup {get;private set;}
        internal static string LooseHash(string game) {
            string path=Path.Combine(game,Release.Bridge);
            if ((File.GetAttributes(Path.GetDirectoryName(path))&FileAttributes.ReparsePoint)!=0 ||
                (File.GetAttributes(path)&FileAttributes.ReparsePoint)!=0)
                throw new IOException("Setup cannot repair a linked mods folder or file.");
            using (var stream=File.OpenRead(path))
            using (var hash=new SHA256CryptoServiceProvider()) {
                if(stream.Length>8*1024*1024)throw new IOException("This TotalPain.dll is unusually large. Check the mods folder.");
                return Hex(hash.ComputeHash(stream));
            }
        }
        // An interrupted uninstall can leave runtime files without a manifest.
        // Only an empty folder or one holding our own files qualifies.
        internal static bool IsPartial(string folder) {
            if (!Directory.Exists(folder) || File.Exists(Path.Combine(folder,"manifest.json")) ||
                (File.GetAttributes(folder)&FileAttributes.ReparsePoint)!=0) return false;
            return File.Exists(Path.Combine(folder,"TotalPain.component")) ||
                Directory.Exists(Path.Combine(folder,@"runtime\python")) ||
                Directory.Exists(Path.Combine(folder,@"runtime\pcport_slowmo")) ||
                Directory.GetFileSystemEntries(folder).Length==0;
        }
        // A complete installation made by a different release of this setup.
        internal static bool IsOutdated(string folder) {
            string path=Path.Combine(folder,"manifest.json");
            if (!File.Exists(path) || (File.GetAttributes(folder)&FileAttributes.ReparsePoint)!=0) return false;
            using (var stream=File.OpenRead(path))
            using (var hash=new SHA256CryptoServiceProvider())
                return Hex(hash.ComputeHash(stream))!=Release.Record;
        }
        // The component the installed version shipped with, or null if its file list is unreadable.
        static string InstalledComponent(string folder) {
            try {
                string path=Path.Combine(folder,"manifest.json");
                if (new FileInfo(path).Length>4*1024*1024) return null;
                var record=new JavaScriptSerializer{MaxJsonLength=8*1024*1024}.Deserialize<Record>(File.ReadAllText(path));
                string hash;
                return record!=null && record.files!=null && record.files.TryGetValue("TotalPain.component",out hash)?hash:null;
            } catch (Exception ex) when (ex is ArgumentException || ex is InvalidOperationException) { return null; }
        }
        static void SwapFolder(string from,string to) {
            try { Directory.Move(from,to); }
            catch (Exception ex) when (ex is IOException || ex is UnauthorizedAccessException) {
                throw new IOException("Some Total Pain files are in use. Close the game and other programs using this folder, then try again. "+ex.Message);
            }
        }
        // Move the installed version aside, publish the new one, and put the old one back if anything fails.
        void Replace(string game,string folder,string stage) {
            string live=Path.Combine(game,Release.Bridge), shipped=InstalledComponent(folder);
            string old=Path.Combine(Path.GetDirectoryName(folder),".tp-"+Guid.NewGuid().ToString("N").Substring(0,16));
            string backup=Path.Combine(game,"TotalPain-"+Guid.NewGuid().ToString("N")+".dll.bak");
            bool hadComponent=File.Exists(live), ours=hadComponent && LooseHash(game)==shipped;
            File.Copy(Path.Combine(stage,"TotalPain.component"),Path.Combine(stage,"TotalPain.pending"));
            FileCheck(stage,"TotalPain.pending",Release.BridgeHash);
            stop.ThrowIfCancellationRequested();
            SwapFolder(folder,old);
            try {
                Directory.Move(stage,folder);
                try {
                    string pending=Path.Combine(folder,"TotalPain.pending");
                    if (hadComponent) File.Replace(pending,live,backup);
                    else File.Move(pending,live);
                } catch {
                    Directory.Move(folder,stage);
                    throw;
                }
            } catch {
                Directory.Move(old,folder);
                throw;
            }
            // The update is complete. Leftover cleanup must not report it as failed.
            // A component we did not ship stays in the runner folder as a backup.
            if (hadComponent && !ours) ComponentBackup=Path.GetFileName(backup);
            try {
                if (ours) File.Delete(backup);
                foreach (string file in Directory.GetFiles(old,"*",SearchOption.AllDirectories))
                    if ((File.GetAttributes(file)&FileAttributes.ReadOnly)!=0) File.SetAttributes(file,FileAttributes.Normal);
                Directory.Delete(old,true);
            } catch (Exception ex) when (ex is IOException || ex is UnauthorizedAccessException) {}
        }
        static bool RunnerOpen(string runner) {
            var names=new List<string>{Path.GetFileNameWithoutExtension(runner)};
            // LMB starts one of these in place of larp.exe on some processors.
            if (runner=="bin/larp.exe") names.AddRange(new[]{"larp-znver5","larp-alderlake"});
            bool open=false;
            foreach (string name in names)
                foreach (var process in Process.GetProcessesByName(name)) {open=true; process.Dispose();}
            return open;
        }
        bool restoreFiles, backupLoose, updating;
        FileStream OpenVerifiedComponent(string game) {
            var path=Path.Combine(game,Release.Bridge);
            if (!File.Exists(path) || (File.GetAttributes(path)&FileAttributes.ReparsePoint)!=0)
                throw new IOException(@"Check mods\TotalPain.dll. Setup needs a regular file to repair this installation.");
            var stream=File.Open(path,FileMode.Open,FileAccess.Read,FileShare.Read);
            try {
                Check(stream,backupLoose ? ApprovedLooseHash : Release.BridgeHash,Release.Bridge);
                return stream;
            } catch (InvalidDataException) {
                stream.Dispose();
                throw new IOException(@"A different mods\TotalPain.dll is here. Return to setup and select this folder again to review it.");
            } catch {
                stream.Dispose();
                throw;
            }
        }
        readonly CancellationToken stop;
        readonly Action<int,string,string> report;
        public int FilesDone { get; private set; }
        readonly byte[] buffer = new byte[128*1024];

        public Engine(CancellationToken token, Action<int,string,string> progress) {
            stop = token;
            report = progress;
        }

        internal static Stream Resource(string name) {
            var stream = typeof(Engine).Assembly.GetManifestResourceStream(name);
            if (stream == null) throw new InvalidDataException("Setup is missing " + name + ".");
            return stream;
        }

        static string Hex(byte[] value) {
            return BitConverter.ToString(value).Replace("-", "").ToLowerInvariant();
        }

        void Check(Stream stream, string expected, string label) {
            using (var h = new SHA256CryptoServiceProvider()) {
                int n;
                while ((n = stream.Read(buffer,0,buffer.Length)) != 0) {
                    stop.ThrowIfCancellationRequested();
                    h.TransformBlock(buffer,0,n,null,0);
                }
                h.TransformFinalBlock(buffer,0,0);
                if (Hex(h.Hash) != expected)
                    throw new InvalidDataException("SHA-256 mismatch for " + label + ". Check the build or use a clean copy.");
            }
        }

        void FileCheck(string root, string name, string hash) {
            var path = Path.Combine(root,name);
            if (!File.Exists(path)) throw new FileNotFoundException("Missing " + name + ". Check the selected folder.");
            using (var file = File.OpenRead(path)) Check(file, hash, name);
        }

        public static string Local(string raw) {
            string path = (raw ?? "").Trim().Trim('"').Replace('/','\\');
            if (path.Length < 3 || !char.IsLetter(path[0]) || path[1] != ':' || path[2] != '\\'
                || path.IndexOf(':',2) >= 0)
                throw new IOException("Choose a local folder using its full drive path.");
            path = Path.GetFullPath(path);
            if (path.Length > 3) path = path.TrimEnd('\\');
            return path;
        }

        static void ValidateDestination(string folder, string game, bool update=false) {
            if (folder.Length <= 3 || folder.Length+1+Release.MaxPath >= 259)
                throw new IOException("Choose a shorter installation path in a new folder.");
            foreach (string part in folder.Substring(3).Split('\\')) {
                if (part.EndsWith(".") || part.EndsWith(" "))
                    throw new IOException("Folder names cannot end in spaces or dots.");
            }
            for (var dir=new DirectoryInfo(folder); dir!=null; dir=dir.Parent) {
                if (dir.Exists && (dir.Attributes & FileAttributes.ReparsePoint)!=0)
                    throw new IOException("Choose a direct installation path outside linked folders.");
            }
            if (!String.Equals(folder,Destination(game),StringComparison.OrdinalIgnoreCase))
                throw new IOException("Choose the LarpCity folder for this installation.");
            if (!update && (Directory.Exists(folder) || File.Exists(folder)))
                throw new IOException("This location is already in use. Choose a new Total Pain folder.");
            var drive = new DriveInfo(Path.GetPathRoot(folder));
            if (drive.DriveType==DriveType.Network || drive.AvailableFreeSpace < Release.Size + 16L*1024*1024)
                throw new IOException("Choose a local drive with at least "+Math.Ceiling(Release.Size/1048576d+16)+" MiB free.");
        }

        public sealed class Record {
            public string build {get;set;}
            public Dictionary<string,string> files {get;set;}
        }

        byte[] Manifest(out Dictionary<string,string> files) {
            using (Stream stream=Resource("record")) {
                Check(stream,Release.Record,"the file list");
                stream.Position=0;
                var copy = new MemoryStream();
                stream.CopyTo(copy);
                byte[] bytes=copy.ToArray();
                var manifest = new JavaScriptSerializer().Deserialize<Record>(Encoding.UTF8.GetString(bytes));
                if (manifest.build!=Release.Build || manifest.files.Count!=Release.Count)
                    throw new InvalidDataException("Unexpected file list.");
                files=manifest.files;
                return bytes;
            }
        }

        void Step(int percent,string name,string detail) {
            stop.ThrowIfCancellationRequested();
            report(percent,name,detail);
        }

        public static string Runner(string input) {
            string dir=Local(input);
            if (String.Equals(Path.GetFileName(dir),"bin",StringComparison.OrdinalIgnoreCase))
                dir=Directory.GetParent(dir).FullName;
            foreach (var candidate in new[]{dir,Path.Combine(dir,"Larp"),Path.Combine(dir,"LarpCity","Larp"),Path.Combine(dir,"Vodka")})
                if (Profiles.RunnerFile(candidate)!=null) return candidate;
            throw new IOException("Choose a configured LarpCity or Vodka folder.");
        }

        public static string Destination(string game) {return Path.Combine(game,"Total Pain "+Release.Revision);}
        public const string PlayFile="Play Total Pain.exe";

        public static string Content(string game) {
            return Profiles.Content(game);
        }

        void CheckGame(string game, bool creating, bool final=false) {
            var runner=Profiles.RunnerFile(game);
            if(runner==null)throw new IOException("Runner unavailable.");
            var path=Path.Combine(game,runner);
            if((File.GetAttributes(path)&FileAttributes.ReparsePoint)!=0)
                throw new IOException("Choose the original runner file.");
            string version;
            using(var h=new SHA256CryptoServiceProvider())
            using(var stream=File.OpenRead(path)) version=Profiles.Identify(runner,Hex(h.ComputeHash(stream)),path);
            if (!final) Step(2,"Checking compatibility",version);
            if (!final) Step(5,"Checking compatibility","Game version");
            FileCheck(Profiles.Content(game,LauncherConfig),Release.Game,Release.GameHash);
            var mods=Path.Combine(game,"mods");
            if (Directory.Exists(mods) && (File.GetAttributes(mods)&FileAttributes.ReparsePoint)!=0)
                throw new IOException("Choose an installation with a local mods folder.");
            string global=Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),"larp","mods");
            string beside=Path.Combine(game,@"bin\mods");
            if (File.Exists(Path.Combine(mods,"payne_bridge.dll")) ||
                File.Exists(Path.Combine(beside,"payne_bridge.dll")) ||
                File.Exists(Path.Combine(global,"payne_bridge.dll")))
                throw new IOException("A development bridge is already installed. Select a clean runner folder.");
            if (File.Exists(Path.Combine(beside,"TotalPain.dll")) || File.Exists(Path.Combine(global,"TotalPain.dll")))
                throw new IOException("Another copy of Total Pain is present. Select a clean runner folder.");
            if (creating && Directory.Exists(Path.Combine(game,Release.Bridge)))
                throw new IOException(@"mods\TotalPain.dll is a folder. Move that folder outside the runner before installing.");
            if (creating && restoreFiles) {
                using (OpenVerifiedComponent(game)) {}
            } else if (creating && updating) {
                if (File.Exists(Path.Combine(game,Release.Bridge))) LooseHash(game);
            } else if (creating && File.Exists(Path.Combine(game,Release.Bridge))) {
                throw new IOException(@"mods\TotalPain.dll appeared during setup. Close the game and retry.");
            }
            if (!creating) FileCheck(game,Release.Bridge,Release.BridgeHash);
            if (creating) {
                if (RunnerOpen(runner)) throw new IOException("Close "+version+" before installing Total Pain.");
            }
        }

        public static ProcessStartInfo Runtime(string folder,string args) {
            return new ProcessStartInfo(Path.Combine(folder,@"runtime\python\python.exe"),"-I -B -u "+args) {
                WorkingDirectory=folder, UseShellExecute=false, CreateNoWindow=true
            };
        }

        void CheckRuntime(string folder,string game) {
            Step(99,"Verifying installed files","Testing the bundled runtime");
            FileCheck(folder,"TotalPain.component",Release.BridgeHash);
            var info=Runtime(folder,"check_install.py --game-root \""+game+"\"");
            using (var proc=Process.Start(info)) {
                if (!proc.WaitForExit(90000)) {
                    proc.Kill();
                    proc.WaitForExit();
                    throw new IOException("The runtime check timed out. Please try again.");
                }
                if (proc.ExitCode!=0)
                    throw new IOException("The bundled runtime did not pass its startup check. Check the game folder and try again.");
            }
            stop.ThrowIfCancellationRequested();
        }

        void CheckFolder(string folder, Dictionary<string,string> files) {
            FilesDone=0;
            Step(65,"Verifying installed files","manifest.json");
            FileCheck(folder,"manifest.json",Release.Record);
            int i=0;
            foreach (var file in files) {
                FilesDone=i;
                if (i%10==0) Step(65+34*i/files.Count,"Verifying installed files",file.Key);
                FileCheck(folder,file.Key,file.Value);
                i++;
            }
        }

        void Unpack(Stream archive, Dictionary<string,string> files, string stage) {
            bool writing=stage!=null;
            using (var zip = new ZipArchive(archive, ZipArchiveMode.Read, true)) {
                if (zip.Entries.Count!=files.Count) throw new InvalidDataException("Incomplete archive.");
                var used = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
                long size=0;
                foreach (var item in zip.Entries) {
                    string name=item.FullName;
                    if (!files.ContainsKey(name) || !used.Add(name) || name.StartsWith("/") ||
                        name.Contains("\\") || name.Contains(":") || name.Contains("../"))
                        throw new InvalidDataException("Unexpected archive entry.");
                    if (item.Length > Release.Size-size) throw new InvalidDataException("Unexpected file size.");
                    FilesDone=used.Count-1;
                    if (used.Count%10==1)
                        Step(15+(writing?49:84)*used.Count/files.Count,writing?"Installing Total Pain":"Checking packaged files",name);
                    using (var source=item.Open()) {
                        if (writing) {
                            string path=Path.GetFullPath(Path.Combine(stage,name));
                            if (!path.StartsWith(stage+"\\",StringComparison.OrdinalIgnoreCase))
                                throw new InvalidDataException("File outside the installation folder.");
                            Directory.CreateDirectory(Path.GetDirectoryName(path));
                            using (var target=new FileStream(path,FileMode.CreateNew,FileAccess.Write,FileShare.None))
                                source.CopyTo(target);
                        } else Check(source,files[name],name);
                    }
                    size+=item.Length;
                }
                if (size!=Release.Size) throw new InvalidDataException("Unexpected installation size.");
            }
        }

        public void Run(Job action, string game, string folder) {
            FilesDone=0;
            Step(0,"Reading setup","Release file list");
            Dictionary<string,string> files;
            byte[] manifest=Manifest(out files);
            if (action==Job.Uninstall) {
                Uninstall(game,folder);
                return;
            }
            if (action!=Job.CheckSetup) {
                game=Runner(game);
                folder=Local(folder);
                if (!String.Equals(folder,Destination(game),StringComparison.OrdinalIgnoreCase))
                    throw new IOException("Select the installation for this runner.");
                updating=action==Job.Install && IsOutdated(folder);
                if (action==Job.Install) ValidateDestination(folder,game,updating);
                ComponentBackup=null;
                backupLoose=action==Job.Install && !String.IsNullOrEmpty(ApprovedLooseHash) && ApprovedLooseHash!=Release.BridgeHash;
                restoreFiles=backupLoose || (action==Job.Install && HasLooseComponent(game));
                if (action==Job.CheckInstalled || (updating && LauncherConfig==null)) LauncherConfig=Americas.InstalledConfig(folder);
                CheckGame(game,action==Job.Install);
            }
            if (action==Job.CheckInstalled) {
                CheckFolder(folder,files);
                CheckRuntime(folder,game);
            }
            else using (var archive=Resource("payload")) {
                Step(9,"Verifying setup","Checking the embedded archive");
                Check(archive,Release.Payload,"the setup archive");
                archive.Position=0;
                if (action==Job.CheckSetup) Unpack(archive,files,null);
                else {
                    string parent=Path.GetDirectoryName(folder);
                    string stage=Path.Combine(parent,".tp-"+Guid.NewGuid().ToString("N").Substring(0,16));
                    if (stage.Length+1+Release.MaxPath>=259) throw new IOException("Choose a shorter installation path.");
                    Directory.CreateDirectory(parent);
                    if (Directory.Exists(stage)) throw new IOException("Please try another install location.");
                    Directory.CreateDirectory(stage);
                    try {
                        Unpack(archive,files,stage);
                        File.WriteAllBytes(Path.Combine(stage,"manifest.json"),manifest);
                        // Keep the launcher selection with the mod. Never write runner or launcher settings.
                        if(LauncherConfig!=null) File.WriteAllText(Path.Combine(stage,Americas.Link),LauncherConfig);
                        // Restore preserved user settings if left by a previous "Keep settings" uninstall.
                        // An update takes the settings from the version it replaces.
                        string savedBackup=updating?Path.Combine(folder,SettingsRelative):Path.Combine(game,SettingsBackup);
                        if (File.Exists(savedBackup) && (File.GetAttributes(savedBackup)&FileAttributes.ReparsePoint)==0 &&
                            new FileInfo(savedBackup).Length<=65536) {
                            string dstSettings=Path.Combine(stage,SettingsRelative);
                            Directory.CreateDirectory(Path.GetDirectoryName(dstSettings));
                            File.Copy(savedBackup,dstSettings,true);
                            File.SetAttributes(dstSettings,FileAttributes.Normal);
                        }
                        CheckFolder(stage,files);
                        CheckRuntime(stage,game);
                        Step(99,"Finishing installation","Registering Total Pain in the game’s mods folder");
                        CheckGame(game,true,true);
                        stop.ThrowIfCancellationRequested();
                        Directory.CreateDirectory(Path.Combine(game,"mods"));
                        CheckGame(game,true,true);
                        if (updating) Replace(game,folder,stage);
                        else if (restoreFiles && !backupLoose) {
                            // Hold the original DLL read-only while publishing its matching runtime.
                            using (OpenVerifiedComponent(game)) {
                                stop.ThrowIfCancellationRequested();
                                Directory.Move(stage,folder);
                            }
                        } else {
                            File.Copy(Path.Combine(stage,"TotalPain.component"),Path.Combine(stage,"TotalPain.pending"));
                            FileCheck(stage,"TotalPain.pending",Release.BridgeHash);
                            Directory.Move(stage,folder);
                            try {
                                var pending=Path.Combine(folder,"TotalPain.pending");
                                var live=Path.Combine(game,Release.Bridge);
                                if (backupLoose) {
                                    // The new runtime and component have both passed verification.
                                    // Use a same-volume replace with a unique, inactive backup.
                                    string backup=Path.Combine(game,"TotalPain-"+Guid.NewGuid().ToString("N")+".dll.bak");
                                    using(OpenVerifiedComponent(game)) {}
                                    stop.ThrowIfCancellationRequested();
                                    File.Replace(pending,live,backup);
                                    ComponentBackup=Path.GetFileName(backup);
                                } else File.Move(pending,live);
                            } catch {
                                Directory.Move(folder,stage);
                                throw;
                            }
                        }
                        string oldBackup=Path.Combine(game,SettingsBackup);
                        if (File.Exists(oldBackup) && (File.GetAttributes(oldBackup)&FileAttributes.ReparsePoint)==0) {
                            // The installation is complete. Leftover cleanup must not report it as failed.
                            try {
                                File.SetAttributes(oldBackup,FileAttributes.Normal);
                                File.Delete(oldBackup);
                            } catch (Exception ex) when (ex is IOException || ex is UnauthorizedAccessException) {}
                        }
                    } catch {
                        try { if (Directory.Exists(stage)) Directory.Delete(stage,true); }
                        catch (Exception ex) when (ex is IOException || ex is UnauthorizedAccessException) {
                            throw new IOException("Setup stopped. Temporary files remain in " + stage + ".");
                        }
                        throw;
                    }
                }
            }
            FilesDone=Release.Count;
            report(100,"Complete",Release.Count.ToString("N0")+" files verified");
        }
        void Uninstall(string game, string folder) {
            game=Runner(game);
            folder=Local(folder);
            if (!String.Equals(folder,Destination(game),StringComparison.OrdinalIgnoreCase))
                throw new IOException("Select the installation for this runner.");
            var runner=Profiles.RunnerFile(game);
            if (runner==null) throw new IOException("Runner unavailable.");
            if (RunnerOpen(runner))
                throw new IOException("Close the game before uninstalling Total Pain.");
            for (var dir=new DirectoryInfo(folder); dir!=null; dir=dir.Parent) {
                if (dir.Exists && (dir.Attributes & FileAttributes.ReparsePoint)!=0)
                    throw new IOException("Refusing to remove a linked folder.");
            }
            string bridge=Path.Combine(game,Release.Bridge);
            bool partial=IsPartial(folder);
            bool hasFolder=partial || (Directory.Exists(folder) && File.Exists(Path.Combine(folder,"manifest.json")));
            bool hasBridge=File.Exists(bridge);
            // While finishing an interrupted uninstall, leave a different DLL for Back up & repair.
            if (partial && hasBridge && LooseHash(game)!=Release.BridgeHash) hasBridge=false;
            if (!hasFolder && !hasBridge)
                throw new IOException("Total Pain is not installed in this runner.");
            Step(20,"Uninstalling Total Pain","Checking settings and game component");
            if (KeepSettings && hasFolder) {
                string settingsPath=Path.Combine(folder,SettingsRelative);
                if (File.Exists(settingsPath) && (File.GetAttributes(settingsPath)&FileAttributes.ReparsePoint)==0 &&
                    new FileInfo(settingsPath).Length<=65536) {
                    File.Copy(settingsPath,Path.Combine(game,SettingsBackup),true);
                }
            }
            Step(45,"Uninstalling Total Pain","Removing TotalPain.dll from mods");
            if (hasBridge) {
                if ((File.GetAttributes(bridge)&FileAttributes.ReparsePoint)!=0)
                    throw new IOException("Refusing to remove a linked game component.");
                File.Delete(bridge);
            }
            Step(75,"Uninstalling Total Pain","Removing Total Pain runtime folder");
            if (hasFolder) {
                try {
                    // Keep the manifest until last so an interrupted uninstall can be retried.
                    foreach (string dir in Directory.GetDirectories(folder)) Directory.Delete(dir,true);
                    foreach (string file in Directory.GetFiles(folder))
                        if (!String.Equals(Path.GetFileName(file),"manifest.json",StringComparison.OrdinalIgnoreCase)) File.Delete(file);
                    Directory.Delete(folder,true);
                } catch (Exception ex) when (ex is IOException || ex is UnauthorizedAccessException) {
                    throw new IOException("Some Total Pain files are in use. Close other programs using this folder, then click Uninstall again. "+ex.Message);
                }
            }
            FilesDone=Release.Count;
            report(100,"Complete",KeepSettings?"Total Pain removed (settings preserved)":"Total Pain removed");
        }
    }
}
