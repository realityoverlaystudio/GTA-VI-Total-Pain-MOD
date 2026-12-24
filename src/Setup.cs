using System;
using System.IO;
using System.Diagnostics;
using System.Threading;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Markup;
using System.Windows.Media;
using System.Windows.Media.Animation;
using System.Windows.Media.Imaging;
using System.Windows.Threading;
using Shape = System.Windows.Shapes.Path;
using Forms = System.Windows.Forms;
using System.Reflection;

[assembly: AssemblyTitle("Total Pain Setup")]
[assembly: AssemblyCompany("Reality Overlay")]
[assembly: AssemblyProduct("Total Pain")]
[assembly: AssemblyVersion("1.0.0.0")]

namespace RealityOverlay {
    public sealed class Setup : IDisposable {
        public readonly Grid View;
        public T Find<T>(string id) where T:class { return (T)View.FindName(id); }
        Button Btn(string id) { return Find<Button>(id); }
        TextBlock Text(string id) { return Find<TextBlock>(id); }
        TextBox Game { get {return Find<TextBox>("Game");} }
        TextBox Target { get {return Find<TextBox>("Target");} }
        MediaElement Video { get {return Find<MediaElement>("Pulse");} }
        readonly DispatcherTimer timer = new DispatcherTimer();
        readonly string[] slides={"Total Pain","Reality Overlay Pulse","Backward dive","Across the yellow lines","Split second","Roll into aim"};
        readonly string product="Total Pain "+Release.Revision;
        int slide;
        bool playing, disposed, closing, result, canOpen;
        CancellationTokenSource active;
        Window window;

        const string BrowseHelp=@"Select the folder containing vodka.exe, bin\larp.exe or AmericasLauncher.exe.";
        public bool KeepSettingsOnUninstall {get;set;}
        public Setup(bool present=false) {
            waitForInstall=present;
            using (var stream=Engine.Resource("layout")) View=(Grid)XamlReader.Load(stream);
            Find<Image>("Art").Source=Photo("cover");
            Text("Edition").Text="PC mod    /    "+Release.Revision+"    /    Beta";
            Text("Safety").Text=Release.Count.ToString("N0")+" files checked automatically";
            Text("Space").Text="Install size   ·   "+Math.Ceiling(Release.Size/1048576d)+" MiB";
            PrivateField(Game); PrivateField(Target);
            Target.IsReadOnly=true;
            Game.TextChanged+=(s,e)=>{
                try { Target.Text=Engine.Destination(Engine.Runner(ActualPath(Game.Text))); }
                catch (Exception ex) when (ex is IOException || ex is UnauthorizedAccessException || ex is ArgumentException) {
                    Target.Text="";
                }
                Refresh();
            };
            Text("DestinationLabel").Text="Install location (set automatically)";
            AutomationProperties.SetName(Target,Text("DestinationLabel").Text);
            AutomationProperties.SetName(Game,"Vodka or LarpCity folder");
            AutomationProperties.SetHelpText(Game,BrowseHelp);
            AutomationProperties.SetName(Btn("GameBrowse"),"Browse for Vodka, LarpCity or Americas Launcher");
            string requested=Environment.GetEnvironmentVariable("TOTAL_PAIN_GAME_ROOT");
            string app=AppDomain.CurrentDomain.BaseDirectory;
            if(!String.IsNullOrWhiteSpace(requested)) Game.Text=requested;
            else if(!ChooseLauncher(Americas.FromFolder(app)??Americas.StandardConfig)) Game.Text=DetectGame();
            Btn("GameBrowse").Click+=(s,e)=>Browse(Game);
            Show("TargetBrowse",false);
            Btn("Primary").Click+=async (s,e)=>{
                if (active!=null) return;
                if (result) {
                    if (canOpen) {
                        window.Close();
                    } else Refresh();
                } else await Start(Installed()
                    && !Outdated()
                    ?Job.CheckInstalled:Job.Install);
            };
            Btn("Secondary").Click+=async (s,e)=>{
                if (active!=null) { Cancel(); return; }
                if (!result) await Start(Job.CheckSetup);
                else if (canOpen) window.Close();
                else Refresh();
            };
            var uninstallBtn=Btn("Uninstall");
            if (uninstallBtn!=null) {
                uninstallBtn.Click+=async (s,e)=>{
                    if (active!=null || result || !(Installed() || Partial())) return;
                    var choice=MessageBox.Show(
                        "Remove Total Pain from this runner?\n\nYour saves, game files, and unrelated mods will not be touched.\n\n" +
                        "Yes — Uninstall and keep your Total Pain settings\n" +
                        "No — Uninstall everything including saved settings\n" +
                        "Cancel — Go back",
                        product+"  ·  Uninstall",
                        MessageBoxButton.YesNoCancel,
                        MessageBoxImage.Question);
                    if (choice==MessageBoxResult.Cancel) return;
                    KeepSettingsOnUninstall=(choice==MessageBoxResult.Yes);
                    await Start(Job.Uninstall);
                };
            }
            Btn("Min").Click+=(s,e)=>window.WindowState=WindowState.Minimized;
            Btn("Close").Click+=(s,e)=>window.Close();
            Find<Border>("Drag").MouseLeftButtonDown+=(s,e)=>{if(e.ButtonState==MouseButtonState.Pressed) window.DragMove();};
            Find<Shape>("DiscordIcon").Data=Geometry.Parse("M20.3 4.5c-1.6-.7-3-1.1-4.9-1.4l-.65 1.4c-1.8-.25-3.7-.25-5.5 0l-.65-1.4c-1.9.3-3.3.7-4.9 1.4C1 8.5.2 12.5.5 17.5c2.1 1.6 4 2.45 6.1 3.1l1.24-2c-.8-.3-1.55-.7-2.18-1.15l.54-.45c3.5 1.65 8 1.65 11.6 0l.54.45c-.63.45-1.38.85-2.18 1.15l1.24 2c2.1-.65 4-1.5 6.1-3.1.3-5-.5-9-3.2-13zM10 12.75a2 2.4 0 1 1-4 0 2 2.4 0 1 1 4 0m8 0a2 2.4 0 1 1-4 0 2 2.4 0 1 1 4 0");
            Link("Discord",Release.Discord);
            Link("Website",Release.Website);
            Show("Soon",!Btn("Discord").IsEnabled && !Btn("Website").IsEnabled);
            InitSlides();
            Refresh();
        }

        readonly System.Collections.Generic.List<Americas> choices=new System.Collections.Generic.List<Americas>();
        Americas Selection() {
            string path=ActualPath(Game.Text).TrimEnd('\\');
            return choices.Find(c=>String.Equals(c.Root,path,StringComparison.OrdinalIgnoreCase));
        }
        internal bool ChooseLauncher(string config) {
            var found=Americas.Discover(config);
            if(found.Count==0)return false;
            choices.Clear();
            choices.AddRange(found);
            var row=Find<StackPanel>("RunnerChoices");
            row.Children.Clear();
            foreach(var entry in choices) {
                var button=new Button{Content=entry.Name,Height=32,MinWidth=88,Margin=new Thickness(0,0,6,0),
                    Padding=new Thickness(12,0,12,0),FontSize=13,ToolTip=DisplayPath(entry.Root)};
                AutomationProperties.SetName(button,"Americas Launcher "+entry.Name);
                button.Click+=(s,e)=>Game.Text=entry.Root;
                row.Children.Add(button);
            }
            Game.Text=choices.Count==1?choices[0].Root:"";
            Refresh();
            return true;
        }
        static string DetectGame() {
            string root=Environment.GetEnvironmentVariable("TOTAL_PAIN_GAME_ROOT");
            foreach (string folder in new[]{root,AppDomain.CurrentDomain.BaseDirectory}) {
                if (String.IsNullOrEmpty(folder)) continue;
                try {return Engine.Runner(folder);}
                catch(Exception ex) when (ex is IOException || ex is ArgumentException || ex is UnauthorizedAccessException) {}
            }
            return "";
        }

        bool Installed() {
            try {return File.Exists(Path.Combine(Engine.Local(ActualPath(Target.Text)),"manifest.json"));}
            catch(Exception ex) when (ex is IOException || ex is ArgumentException) { return false; }
        }

        bool Outdated() {
            try {return Engine.IsOutdated(Engine.Local(ActualPath(Target.Text)));}
            catch(Exception ex) when (ex is IOException || ex is ArgumentException || ex is UnauthorizedAccessException) { return false; }
        }
        bool Partial() {
            try {return Engine.IsPartial(Engine.Local(ActualPath(Target.Text)));}
            catch(Exception ex) when (ex is IOException || ex is ArgumentException || ex is UnauthorizedAccessException) { return false; }
        }
        void Browse(TextBox field) {
            using (var picker=new Forms.FolderBrowserDialog()) {
                picker.Description=BrowseHelp;
                picker.ShowNewFolderButton=field==Target;
                if (Directory.Exists(ActualPath(field.Text))) picker.SelectedPath=ActualPath(field.Text);
                if (picker.ShowDialog()!=Forms.DialogResult.OK) return;
                string dir=picker.SelectedPath;
                try {
                    string config=Americas.FromFolder(dir);
                    if(config!=null) {
                        if(!ChooseLauncher(config))MessageBox.Show("Open Americas Launcher and install Vodka, LarpCity or LMB first.",product);
                        return;
                    }
                } catch(Exception ex) when (ex is IOException || ex is ArgumentException || ex is UnauthorizedAccessException) {
                    MessageBox.Show(DisplayPath(ex.Message),product);return;
                }
                if (field==Target && !File.Exists(Path.Combine(dir,"manifest.json")) &&
                    !String.Equals(Path.GetFileName(dir),product,StringComparison.OrdinalIgnoreCase)) dir=Path.Combine(dir,product);
                field.Text=dir;
            }
        }

        void Link(string id, string url) {
            var button=Btn(id);
            button.IsEnabled=url.Length>0;
            button.ToolTip=button.IsEnabled?url:"Coming soon";
            button.Click+=(s,e)=>{
                if (!button.IsEnabled) return;
                try { Process.Start(new ProcessStartInfo(url){UseShellExecute=true}); }
                catch(Exception ex) {MessageBox.Show(ex.Message,product);}
            };
        }

        void Show(string name, bool on) {Find<UIElement>(name).Visibility=on?Visibility.Visible:Visibility.Collapsed;}
        string looseHash;
        void Refresh() {
            result=canOpen=false;
            bool exists=Installed();
            Show("Status",false); Show("Form",true); Show("Arrow",true);
            Show("Secondary",true); Show("Primary",true);
            Btn("Secondary").Content="Verify setup";
            Btn("Secondary").ToolTip="Check the offline package without installing anything";
            looseHash=null;
            var uninstall=Btn("Uninstall");
            if (uninstall!=null) uninstall.Visibility=exists||Partial()?Visibility.Visible:Visibility.Collapsed;
            Text("Action").Text=exists?"Verify install":"Install";
            var selected=Selection();
            var row=Find<StackPanel>("RunnerChoices");
            for(int i=0;i<row.Children.Count;i++)
                ((Button)row.Children[i]).Background=Ink(choices[i]==selected?"#DB2938":"#28282F");
            bool empty=String.IsNullOrWhiteSpace(Game.Text);
            bool ready=!String.IsNullOrEmpty(Target.Text);
            Btn("Primary").IsEnabled=ready;
            Text("FolderLabel").Text=choices.Count>0?"Choose where you play":"Choose your Vodka, LarpCity or LMB folder";
            Text("FolderPrompt").Text=choices.Count>1
                ?"Choose a version above, or click Browse to select another folder."
                :@"Click Browse and select the folder containing vodka.exe or bin\larp.exe.";
            Show("FolderPrompt",empty);
            Text("Hint").Text=exists?"Total Pain is installed here. Click Verify install to check the files."
                :selected!=null && selected.Moved?"Americas Launcher now starts Vodka from a different folder. Close the game, then click Install to add Total Pain there."
                :selected!=null?"Close the game, then click Install. Start "+selected.Name+" from Americas Launcher as usual."
                :ready?"Close the game, then click Install."
                :!empty?"Folder not recognized. "+BrowseHelp
                :choices.Count>1?"Americas Launcher found. Choose the version you normally start."
                :"Using Americas Launcher? Click Browse and select its folder instead.";
            if (exists && Outdated()) {
                Text("Action").Text="Update";
                Text("Hint").Text="Another version of Total Pain is installed here. Close the game, then click Update. Your settings are kept.";
            }
            if (ready && !exists) {
                string destination=Engine.Local(ActualPath(Target.Text));
                string root=Directory.GetParent(destination).FullName;
                if (Profiles.IsLmb(root) && File.Exists(Path.Combine(root,@"bin\larp.exe"))) {
                    Text("FolderLabel").Text="LMB";
                    if(selected==null) Text("Hint").Text=@"Standard bin\larp.exe only. Close LMB and the game, then click Install.";
                }
                if (Engine.HasLooseComponent(root)) {
                    try {
                        string hash=Engine.LooseHash(root);
                        if(hash==Release.BridgeHash) {
                            Text("Action").Text="Repair";
                            Text("Hint").Text="Found the correct TotalPain.dll. Close the game and click Repair to restore the missing files.";
                        } else {
                            looseHash=hash;
                            Show("Arrow",false);
                            Text("Action").Text="Back up & repair";
                            Text("Hint").Text="Different TotalPain.dll found. Close the game. Setup will save it as a .bak in this folder before replacing it.";
                        }
                    } catch(Exception ex) when (ex is IOException || ex is UnauthorizedAccessException) {
                        Btn("Primary").IsEnabled=false;
                        Text("Hint").Text="Cannot check mods\\TotalPain.dll. Close the game and select the original folder again.";
                    }
                } else if (Directory.Exists(destination) || File.Exists(destination)) {
                    Btn("Primary").IsEnabled=false;
                    Text("Hint").Text=Partial()
                        ?"An uninstall was interrupted here. Click Uninstall to remove the leftover files, then install again."
                        :"Back up the incomplete Total Pain "+Release.Revision+" folder outside the runner, then select the runner again.";
                }
            }
        }
        static readonly string Profile=Environment.GetFolderPath(Environment.SpecialFolder.UserProfile);
        static readonly string LocalData=Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData);
        static string ReplaceRoot(string text,string path,string alias) {
            if (String.IsNullOrEmpty(path)) return text;
            return System.Text.RegularExpressions.Regex.Replace(text,
                System.Text.RegularExpressions.Regex.Escape(path)+@"(?=$|[\\/""'\s.,])",
                m=>alias,System.Text.RegularExpressions.RegexOptions.IgnoreCase);
        }
        public static string DisplayPath(string text) {
            text=ReplaceRoot(text,LocalData,"%LOCALAPPDATA%");
            text=ReplaceRoot(text,Profile,"%USERPROFILE%");
            return System.Text.RegularExpressions.Regex.Replace(text,@"(?i)[a-z]:[\\/]users[\\/][^\\/:*?""<>|\r\n]+",@"%PRIVATE_PROFILE%");
        }
        static string ActualPath(string text) {
            text=text.Trim().Trim('"');
            foreach(var key in new[]{"%LOCALAPPDATA%","%USERPROFILE%"})
                if (text.Equals(key,StringComparison.OrdinalIgnoreCase) || text.StartsWith(key+"\\",StringComparison.OrdinalIgnoreCase))
                    return (key=="%LOCALAPPDATA%"?LocalData:Profile)+text.Substring(key.Length);
            return text;
        }
        void PrivateField(TextBox field) {
            field.IsUndoEnabled=false;
            field.TextChanged+=(s,e)=>{
                string raw=field.Text, safe=DisplayPath(raw.Replace('/','\\'));
                if (safe==raw) return;
                int cursor=field.CaretIndex+safe.Length-raw.Length;
                field.Text=safe;
                field.CaretIndex=Math.Max(0,Math.Min(cursor,safe.Length));
            };
        }
        static Brush Ink(string hex) {return (Brush)new BrushConverter().ConvertFromString(hex);}
        int currentStep=-1;
        void Stage(int stage) {
            if (stage==currentStep) return;
            currentStep=stage;
            var row=Find<StackPanel>("Steps");
            row.Children.Clear();
            string[] labels={"Compatibility","Installation","Verification"};
            for (int i=0;i<3;i++) {
                if (i>0) row.Children.Add(new Border{Width=39,Height=1,Background=Ink("#48484E"),Margin=new Thickness(16,0,16,0)});
                var dot=new Border{Width=17,Height=17,CornerRadius=new CornerRadius(10),VerticalAlignment=VerticalAlignment.Center};
                dot.BorderThickness=new Thickness(1.5);
                dot.BorderBrush=Ink(i==stage?"#FF4449":i<stage?"#C9C9CF":"#66666E");
                if(i<stage) dot.Child=new Shape{Data=Geometry.Parse("M0 4L3 7L9 0"),Stroke=Brushes.White,StrokeThickness=1.5,VerticalAlignment=VerticalAlignment.Center,HorizontalAlignment=HorizontalAlignment.Center};
                if(i==stage) dot.Child=new Border{Width=7,Height=7,CornerRadius=new CornerRadius(4),Background=dot.BorderBrush};
                row.Children.Add(dot);
                row.Children.Add(new TextBlock{Text=labels[i],Margin=new Thickness(8,0,0,0),FontSize=14,
                    Foreground=Ink(i==stage?"#FFFFFF":i<stage?"#CCCCD2":"#9696A0"),VerticalAlignment=VerticalAlignment.Center,
                    FontWeight=i==stage?FontWeights.SemiBold:FontWeights.Normal});
            }
        }
        public void Progress(int pct, string title, string line,int done=0) {
            bool copying=title=="Installing Total Pain", verifying=title=="Verifying installed files";
            bool checking=title=="Checking packaged files";
            Text("Heading").Text=title;
            Text("Percent").Text=pct+"%";
            Text("Count").Text=(copying||verifying||checking)?done.ToString("N0")+" / "+Release.Count.ToString("N0")+" files":"";
            if(copying) {
                if(line.StartsWith("runtime/python/")) line="Installing the bundled runtime";
                else if(line.Contains("/bake/") || line.Contains("/dive/") || line.StartsWith("mods/stream/")) line="Installing animations and movement data";
                else if(line.Contains("dive-contact") || line.Contains("panel") || line.StartsWith("TotalPain/pair/")) line="Installing the menu and HUD";
                else line="Copying mod files";
            }
            if(verifying || checking) line="Checking file integrity with SHA-256";
            Text("Detail").Text=DisplayPath(line);
            Find<Border>("Bar").Width=848*pct/100d;
            Stage(pct<15?0:pct<65?1:2);
        }
        public void BeginProgress(Job action) {
            Show("Form",false);Show("Status",true);Show("Track",true);
            Show("Arrow",false);Show("Primary",false);Show("Secondary",true);
            var uninstall=Btn("Uninstall"); if (uninstall!=null) uninstall.Visibility=Visibility.Collapsed;
            Show("Steps",action==Job.Install);Show("Shortcut",false);Show("Note",false);
            Btn("Secondary").Content="Cancel";
            Btn("Secondary").ToolTip=null;
            Text("Detail").ToolTip=null;
            Progress(0,"Reading setup","Preparing file checks");
        }
        public void FinishProgress(Job action,string error,string folder) {
            result=true;
            Btn("Primary").IsEnabled=true;
            bool removed=action==Job.Uninstall;
            canOpen=error==null && action!=Job.CheckSetup && !removed;
            Show("Track",error==null);Show("Primary",true);Show("Secondary",canOpen);
            var uninstall=Btn("Uninstall"); if (uninstall!=null) uninstall.Visibility=Visibility.Collapsed;
            Show("Steps",false);Show("Shortcut",canOpen);Show("Note",!canOpen);
            Text("Count").Text="";
            Btn("Secondary").Content="Finish";
            Text("Action").Text=canOpen?"Play now":"Back to setup";
            Show("Secondary",false);
            if (canOpen) Text("Action").Text="Finish";
            if (error!=null) {
                Text("Heading").Text="Setup stopped";
                Text("Percent").Text="";
                Text("Detail").Text=DisplayPath(error);
                Text("Detail").ToolTip=Text("Detail").Text;
                Text("Note").Text=removed?"Total Pain was not fully removed.":"No existing installation was replaced.";
            } else if (removed) {
                Text("Heading").Text="Uninstall complete";
                Text("Percent").Text="100%";
                Text("Detail").Text=
                    KeepSettingsOnUninstall
                    ?"Total Pain was removed from this runner. Your saves, unrelated mods, and Total Pain settings were preserved."
                    :"Total Pain was removed from this runner. Your saves, game files, and unrelated mods were left untouched.";
                Text("Note").Text="You can reinstall anytime using this setup.";
            } else {
                Text("Heading").Text=action==Job.Install?"Setup complete":action==Job.CheckSetup?"Setup verified":"Installation verified";
                Text("Detail").Text=canOpen?"Play now or open Play Total Pain "+Release.Revision+" from Start. Once in the world, turn on Enable Mode in the menu."
                                          :"All packaged files match the approved "+Release.Revision+" release. No files were installed.";
                Text("Note").Text=canOpen?"":"Manifest    "+Release.Record;
                if(canOpen) Text("Detail").Text=Selection()==null?
                    "Start your game normally. Total Pain starts on by default. Wait for READY. Press F3 or L1/LB + L3 + R3 for settings.":
                    "In Americas Launcher, press Play on "+Selection().Name+". Total Pain starts on by default. Press F3 or L1/LB + L3 + R3 for settings.";
            }
        }
        void Cancel() {
            if (active==null) return;
            active.Cancel();
            Btn("Secondary").IsEnabled=false;
            Btn("Secondary").Content="Cancelling…";
        }
        public async Task Start(Job action) {
            if (active!=null) return;
            if (action==Job.Install && waitForInstall && slide==0) {waitForInstall=false; Play(true);}
            if (action==Job.Install && playing && slide==0) Advance(1);
            string game=ActualPath(Game.Text), folder=ActualPath(Target.Text);
            var source=active=new CancellationTokenSource();
            BeginProgress(action);
            string error=null;
            bool cancelled=false;
            Engine engine=null;
            try {
                engine=new Engine(source.Token,(p,t,d)=>View.Dispatcher.Invoke(()=>Progress(p,t,d,engine.FilesDone)));
                engine.LauncherConfig=Selection()?.Config;
                engine.KeepSettings=KeepSettingsOnUninstall;
                if(action==Job.Install) engine.ApprovedLooseHash=looseHash;
                await Task.Run(()=>engine.Run(action,game,folder));
            } catch(OperationCanceledException) {cancelled=true;}
              catch(Exception ex) {error=ex.Message;}
            finally { active=null; source.Dispose(); Btn("Secondary").IsEnabled=true; }
            if (closing) {window.Close();return;}
            if (cancelled) {Refresh();return;}
            FinishProgress(action,error,folder);
            if (error==null && engine!=null && engine.ComponentBackup!=null) {
                Show("Shortcut",false);
                Text("Note").Text="Previous file saved in your runner folder as "+engine.ComponentBackup;
                Show("Note",true);
            }
        }

        static BitmapImage Photo(string name) {
            using(var src=Engine.Resource(name)) {
                var image=new BitmapImage();
                image.BeginInit();image.StreamSource=src;image.CacheOption=BitmapCacheOption.OnLoad;
                image.EndInit();image.Freeze();
                return image;
            }
        }

        readonly DispatcherTimer positionTimer=new DispatcherTimer{Interval=TimeSpan.FromMilliseconds(90)};
        readonly int[] clipMs={0,4400,9000,13200};
        readonly bool[] failed=new bool[2];
        readonly string[] movies=new string[2];
        MediaElement Gameplay { get {return Find<MediaElement>("Gameplay");} }
        bool waitForInstall;
        void InitSlides() {
            for (int i=0;i<slides.Length;i++) {
                int index=i;
                var b=new Button{Width=22,Height=28,Padding=new Thickness(0),ToolTip=slides[i]};
                AutomationProperties.SetName(b,slides[i]);
                b.Content=new Border{Width=7,Height=7,CornerRadius=new CornerRadius(5)};
                b.Click+=(s,e)=>Select(index);
                Find<StackPanel>("Dots").Children.Add(b);
            }
            timer.Interval=TimeSpan.FromSeconds(5);
            timer.Tick+=(s,e)=>Advance(1);
            positionTimer.Tick+=(s,e)=>{
                if(slide<2 || !playing || disposed) return;
                int next=2;
                for(int i=1;i<clipMs.Length;i++) if (Gameplay.Position.TotalMilliseconds>=clipMs[i]) next=2+i;
                if(next!=slide) Mark(next);
            };
            Btn("Next").Click+=(s,e)=>Advance(1);
            Btn("Previous").Click+=(s,e)=>Advance(-1);
            Btn("Play").Click+=(s,e)=>{waitForInstall=false;Play(!playing);};
            Btn("Sound").Click+=(s,e)=>{ Video.IsMuted=!Video.IsMuted; Sound(); };
            Video.MediaEnded+=(s,e)=>{if (!disposed && playing && slide==1) Select(failed[1]?0:2);};
            Gameplay.MediaEnded+=(s,e)=>{
                if (!disposed && playing && slide>=2) {
                    Gameplay.Position=TimeSpan.Zero;Mark(2);Gameplay.Play();
                }
            };
            Video.MediaFailed+=(s,e)=>SkipVideo(0);
            Gameplay.MediaFailed+=(s,e)=>SkipVideo(1);
            Sound(); Select(0);
        }
        void Mark(int index) {
            slide=index;
            int n=0;
            foreach (Button b in Find<StackPanel>("Dots").Children) {
                var dot=(Border)b.Content;
                dot.Background=n==index?Brushes.White:Brushes.Gray;
                dot.Width=n++==index?16:7;
            }
        }
        void Sound() {
            Find<Shape>("SoundIcon").Data=Geometry.Parse("M0 5H3L7 1V13L3 9H0Z "+
                (Video.IsMuted?"M10 5L15 10 M10 10L15 5":"M10 4Q13 7 10 10 M13 1Q19 7 13 13"));
            Btn("Sound").ToolTip=Video.IsMuted?"Unmute intro":"Mute intro";
            AutomationProperties.SetName(Btn("Sound"),(string)Btn("Sound").ToolTip);
        }
        public void Play(bool run) {
            playing=run;
            timer.Stop();positionTimer.Stop();
            if (slide==0) {
                if(run && !failed[0]) timer.Start();
            } else {
                var view=slide==1?Video:Gameplay;
                if (run) view.Play(); else view.Pause();
                if (run && slide>=2) positionTimer.Start();
            }
            Find<Shape>("PlayIcon").Data=Geometry.Parse(run?"M0 0H3V12H0Z M7 0H10V12H7Z":"M0 0L10 6 0 12Z");
            Btn("Play").ToolTip=run?"Pause slideshow":"Play slideshow";
            AutomationProperties.SetName(Btn("Play"),(string)Btn("Play").ToolTip);
        }
        void SkipVideo(int idx) {
            if(disposed || failed[idx]) return;
            failed[idx]=true;
            for(int i=1;i<slides.Length;i++) if((i==1?0:1)==idx) Find<StackPanel>("Dots").Children[i].Visibility=Visibility.Collapsed;
            if ((idx==0 && slide==1) || (idx==1 && slide>=2)) Select(idx==0 && !failed[1]?2:0);
        }
        void Advance(int dir) {
            int i=slide;
            do {i=(i+slides.Length+dir)%slides.Length;} while(i>0 && failed[i==1?0:1]);
            Select(i);
        }
        public void LayoutSlide(int index,bool animate) {
            Mark(index);
            Show("Gallery",index!=0); Show("Pulse",index==1); Show("Sound",index==1); Show("Gameplay",index>1);
            var art=Find<Image>("Art");var gallery=Find<Grid>("Gallery");
            var duration=TimeSpan.FromMilliseconds(animate?300:0);
            art.BeginAnimation(UIElement.OpacityProperty,new DoubleAnimation(index==0?1:.08,duration));
            if (index!=0) gallery.BeginAnimation(UIElement.OpacityProperty,new DoubleAnimation(animate?0:1,1,duration));
        }
        public void Select(int index) {
            if (disposed || index<0 || index>=slides.Length) return;
            if(index>0 && failed[index==1?0:1]) return;
            timer.Stop();positionTimer.Stop();
            bool seek=slide>=2 && index>=2;
            if (slide==1 && Video.Source!=null) Video.Stop();
            if (slide>=2 && !seek && Gameplay.Source!=null) Gameplay.Stop();
            LayoutSlide(index,!seek);
            if (index>0) {
                int idx=index==1?0:1;
                var view=idx==0?Video:Gameplay;
                try {
                    if (movies[idx]==null) {
                        movies[idx]=Path.Combine(Path.GetTempPath(),"RO-"+Guid.NewGuid().ToString("N")+".mp4");
                        using (Stream src=Engine.Resource(idx==0?"intro":"gameplay"))
                        using (var file=new FileStream(movies[idx],FileMode.CreateNew,FileAccess.Write,FileShare.None))
                            src.CopyTo(file);
                        view.Source=new Uri(movies[idx]);
                    }
                    view.Position=TimeSpan.FromMilliseconds(idx==0?0:clipMs[index-2]);
                } catch (Exception) { SkipVideo(idx); return; }
            }
            Play(playing);
        }
        public void Dispose() {
            disposed=true;
            timer.Stop();positionTimer.Stop();
            Video.Close();Gameplay.Close();
            foreach(string movie in movies) if (movie!=null) {
                try { File.Delete(movie); }
                catch (Exception ex) when (ex is IOException || ex is UnauthorizedAccessException) {}
            }
        }
        void Run() {
            var area=SystemParameters.WorkArea;
            double scale=Math.Min(1,Math.Min((area.Width-16)/View.Width,(area.Height-16)/View.Height));
            window=new Window {Content=new Viewbox{Child=View},Width=View.Width*scale,Height=View.Height*scale,
                WindowStyle=WindowStyle.None,ResizeMode=ResizeMode.CanMinimize,Background=Brushes.Black,
                WindowStartupLocation=WindowStartupLocation.CenterScreen,
                Title=product+" Beta  ·  Reality Overlay Setup"};
            window.Closing+=(s,e)=>{if (active!=null) { e.Cancel=true;closing=true;Cancel(); }};
            window.KeyDown+=(s,e)=>{if (e.Key==Key.Escape) { if (active!=null) Cancel();else if (result) Refresh();else window.Close(); }};
            window.Loaded+=(s,e)=>Play(!waitForInstall && SystemParameters.ClientAreaAnimation);
            new Application().Run(window);
        }
        [STAThread] public static int Main(string[] args) {
            try { using (var app=new Setup(Array.IndexOf(args,"--present")>=0)) app.Run(); return 0; }
            catch(Exception ex) {MessageBox.Show(DisplayPath(ex.GetBaseException().Message),"Total Pain setup");return 1;}
        }
    }
}
