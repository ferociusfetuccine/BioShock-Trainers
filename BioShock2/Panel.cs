using System;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Markup;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Windows.Threading;

[assembly: AssemblyTitle("BioShock 2 Legacy Trainer")]
[assembly: AssemblyProduct("Rapture")]

sealed class PanelApp {
    readonly Window window;
    readonly Session session;
    Action<string> copyText=Clipboard.SetText;
    DateTime copyUntil;
    readonly string logFolder=Path.Combine(AppDomain.CurrentDomain.BaseDirectory,"Logs");
    readonly ToggleButton[] switches=new ToggleButton[5];
    readonly TextBlock[] values=new TextBlock[5], notes=new TextBlock[5], totals=new TextBlock[5];
    static readonly string[] names={"Health","EVE","ADAM","Money","Ammo/Fuel"};
    static readonly string[] hints={"Refills to your upgraded health capacity","Refills to your upgraded EVE capacity","Keeps at least 500 ADAM",
        "Refills to the wallet limit","Tracks new ammo and fuel. Reload normally."};
    static readonly string[] paths={
        "M12,21 L3,12 C-3,5 6,-1 12,6 C18,-1 27,5 21,12 Z",
        "M14,1 L4,14 L11,14 L9,23 L20,9 L13,9 Z",
        "M12,1 C10,6 4,10 4,15 A8,8 0 1 0 20,15 C20,10 14,6 12,1 Z M7,14 C8,18 9,19 13,20 C8,21 6,18 7,14 Z",
        "M12,1 V23 M18,6 C17,3 6,2 6,8 C6,13 18,10 18,16 C18,22 7,21 5,18",
        "M3,6 L6,1 L9,6 L9,18 L3,18 Z M3,20 H9 V22 H3 Z M13,6 L16,1 L19,6 V18 H13 Z M13,20 H19 V22 H13 Z"
    };
    static Brush Color(string h){var b=(Brush)new BrushConverter().ConvertFromString(h); b.Freeze();return b;}
    static readonly Brush sea=Color("#66E1CB"),gold=Color("#F3C98A"),muted=Color("#B2C3CB"),light=Color("#EFF6F8");
    T Find<T>(string n){return (T)window.FindName(n);}
    PanelApp():this(new Diagnostics()){}
    PanelApp(Diagnostics report) {
        session=new Session(report);
        using(var stream=Assembly.GetExecutingAssembly().GetManifestResourceStream("UI.xaml"))
            window=(Window)XamlReader.Load(stream);
        window.Height=Math.Min(window.Height,SystemParameters.WorkArea.Height);
        Find<TextBlock>("Edition").Text="LEGACY EDITION    /    "+TrainerVersion.Label;
        Find<TextBlock>("Supported").Text="Supported    "+Diagnostics.Supported;
        Find<Button>("CopyReport").Click+=delegate{
            var hint=Find<TextBlock>("ReportInfo");
            try{
                copyText(session.Report.Report());
                hint.Text="Copied. Review before sharing.";
            }catch(Exception){
                hint.Text=session.Report.Saved?"Clipboard busy. See Logs\\"+Diagnostics.FileName:"Clipboard unavailable. Try again.";
            }
            copyUntil=DateTime.UtcNow.AddSeconds(5);
        };
        try {
            string cache=Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ProgramFilesX86),
                @"Steam\appcache\librarycache\409720");
            string path=Directory.EnumerateFiles(cache,"library_hero.jpg",SearchOption.AllDirectories).FirstOrDefault();
            if(path!=null) {
                var img=new BitmapImage();img.BeginInit();img.CacheOption=BitmapCacheOption.OnLoad;
                img.UriSource=new Uri(path);img.EndInit();Find<Image>("Hero").Source=img;
            }
        } catch(Exception) { /* Optional Steam artwork. The built-in gradient also works offline. */ }
        for(int k=0;k<5;k++)Row(k);
        var reload=Find<ToggleButton>("NoReload");
        reload.Click+=delegate{session.Reload.Toggle(reload.IsChecked==true);Refresh();};
        var camera=Find<ToggleButton>("Accelerate");
        camera.Click+=delegate{session.Research.Toggle(camera.IsChecked==true);Refresh();};
        var progress=Find<Button>("ProgressButton");
        var list=Find<StackPanel>("ProgressRows");
        progress.Click+=delegate{
            bool open=list.Visibility!=Visibility.Visible;
            list.Visibility=open?Visibility.Visible:Visibility.Collapsed;
            progress.Content=open?"Hide":"Progress";
            Refresh();
            if(open)list.BringIntoView();
        };
        for(int i=0;i<ResearchFrame.Names.Length;i++){
            var line=new DockPanel{Margin=new Thickness(0,3,0,3)};
            var val=trackText[i]=new TextBlock{MinWidth=128,TextAlignment=TextAlignment.Right,Foreground=muted};
            DockPanel.SetDock(val,Dock.Right);line.Children.Add(val);
            var name=new TextBlock{Text=ResearchFrame.Names[i],MinWidth=126,Foreground=light};
            DockPanel.SetDock(name,Dock.Left);line.Children.Add(name);
            var level=rankText[i]=new TextBlock{Foreground=gold,Margin=new Thickness(6,0,0,0),Width=68};
            DockPanel.SetDock(level,Dock.Left);line.Children.Add(level);
            var bar=new Grid{Height=7,Margin=new Thickness(6,0,6,0)};
            bar.Children.Add(new Border{Background=Color("#34454C"),CornerRadius=new CornerRadius(3)});
            var fill=bars[i]=new Border{Background=sea,CornerRadius=new CornerRadius(3)};
            bar.Children.Add(fill);line.Children.Add(bar);list.Children.Add(line);
        }
        Find<Button>("Off").Click+=delegate{session.Journal.Write("ALL OFF","Campaign controls");session.Stop();Refresh();};
        var resume=Find<ToggleButton>("ResumeLoads");
        resume.Click+=delegate{session.SetResume(resume.IsChecked==true);Refresh();};
        Find<Button>("Record").Click+=delegate{
            if(session.Journal.Recording)session.Journal.Dispose();
            else session.StartLog(logFolder);
            RefreshLog();
        };
        Find<Button>("Mark").Click+=delegate{session.Journal.Mark();RefreshLog();};
        Find<Button>("OpenLogs").Click+=delegate{
            try{
                Directory.CreateDirectory(logFolder);
                System.Diagnostics.Process.Start(new System.Diagnostics.ProcessStartInfo(logFolder){UseShellExecute=true});
            }catch(Exception e){
                MessageBox.Show(window,"Could not open "+logFolder+Environment.NewLine+e.Message,"Gameplay log");
            }
        };
        window.Closed+=delegate{session.Dispose();};
    }
    void RefreshLog(){
        var log=session.Journal;
        var state=Find<TextBlock>("LogState");
        var info=Find<TextBlock>("LogInfo");
        Find<Button>("Mark").IsEnabled=log.Recording;
        var button=Find<Button>("Record");
        button.Content=log.Recording?"Stop log":"Start log";
        button.Background=log.Recording?gold:sea;
        bool error=log.Error!=null;
        state.Foreground=error?gold:log.Recording?sea:muted;
        state.Text=error?"ERROR":log.Recording?"●  RECORDING":log.FileName==null?"OFF":"SAVED";
        info.ToolTip=log.FileName??logFolder;
        info.Foreground=error?gold:muted;
        info.Text=error?log.Error:log.Recording?
            GameplayLog.Count(log.WeaponCount,"weapon")+"  ·  "+GameplayLog.Count(log.AmmoCount,"ammo type")+"  ·  "+GameplayLog.Count(log.Marks,"mark"):
            log.FileName==null?"Record inventory changes and refills locally.":Path.GetFileName(log.FileName);
    }
    void Row(int k) {
        var row=new DockPanel();
        var sw=switches[k]=new ToggleButton{IsEnabled=false};
        AutomationProperties.SetName(sw,"Unlimited "+names[k]);
        sw.Click+=delegate{session.Toggle((Feature)k,sw.IsChecked==true);Refresh();};
        DockPanel.SetDock(sw,Dock.Right);row.Children.Add(sw);
        var right=new StackPanel{Margin=new Thickness(6,0,17,0),VerticalAlignment=VerticalAlignment.Center};
        right.Children.Add(values[k]=new TextBlock{FontSize=16,FontWeight=FontWeights.SemiBold,TextAlignment=TextAlignment.Right});
        right.Children.Add(totals[k]=new TextBlock{FontSize=11,Foreground=muted,TextAlignment=TextAlignment.Right});
        DockPanel.SetDock(right,Dock.Right);row.Children.Add(right);
        var icon=new System.Windows.Shapes.Path{Data=Geometry.Parse(paths[k]),Stretch=Stretch.Uniform,Width=20,Height=21,
            HorizontalAlignment=HorizontalAlignment.Center,VerticalAlignment=VerticalAlignment.Center};
        if(k==3){icon.Stroke=gold;icon.StrokeThickness=2.2;}else icon.Fill=gold;
        row.Children.Add(new Border{Background=Color("#29383C"),CornerRadius=new CornerRadius(10),Width=40,Height=40,Child=icon});
        var label=new StackPanel{Margin=new Thickness(13,0,0,0),VerticalAlignment=VerticalAlignment.Center};
        label.Children.Add(new TextBlock{Text="Unlimited "+names[k],FontSize=16,FontWeight=FontWeights.SemiBold});
        label.Children.Add(notes[k]=new TextBlock{FontSize=12,Foreground=muted,TextWrapping=TextWrapping.Wrap,Margin=new Thickness(0,2,0,0)});
        row.Children.Add(label);
        Find<StackPanel>("Rows").Children.Add(new Border{Child=row,Background=Color("#18252D"),
            CornerRadius=new CornerRadius(12),Padding=new Thickness(14,11,17,11),Margin=new Thickness(0,0,0,8)});
    }
    readonly TextBlock[] trackText=new TextBlock[9],rankText=new TextBlock[9];
    readonly Border[] bars=new Border[9];
    void RefreshResearch(){
        var r=session.Research;var frame=r.Current;
        var toggle=Find<ToggleButton>("Accelerate");
        toggle.IsChecked=r.Enabled || r.Waiting;
        toggle.Tag=r.Waiting?"Waiting":null;
        toggle.IsEnabled=r.Enabled || r.Waiting || r.CanEnable;
        var note=Find<TextBlock>("ResearchNote");
        note.Text=r.Note;
        note.Foreground=r.Waiting?gold:r.Enabled?sea:muted;
        Find<Button>("ProgressButton").IsEnabled=frame!=null || Find<StackPanel>("ProgressRows").Visibility==Visibility.Visible;
        if(Find<StackPanel>("ProgressRows").Visibility!=Visibility.Visible)return;
        for(int i=0;i<9;i++){
            int rank=frame==null?0:frame.Ranks[i],score=frame==null?0:frame.Scores[i];
            int next=ResearchFrame.Thresholds[i,Math.Min(3,rank)];
            int from=rank==0?0:ResearchFrame.Thresholds[i,rank-1];
            double fraction=rank>=4?1:Math.Max(0,Math.Min(1,(double)(score-from)/(next-from)));
            rankText[i].Text=frame==null?"—":"Level "+rank+"/4";
            trackText[i].Text=frame==null?"—":rank>=4?"Complete":score.ToString("N0")+" / "+next.ToString("N0");
            trackText[i].Foreground=frame!=null && (frame.Index==i || rank==4)?sea:muted;
            bars[i].RenderTransform=new ScaleTransform(fraction,1);
        }
    }
    void Refresh(){
        var s=session.Current;
        Find<ToggleButton>("ResumeLoads").IsChecked=session.ResumeAfterLoads;
        for(int k=0;k<5;k++){
            bool on=session.Active[k];
            bool waiting=session.Pending[k] || (k==4 && session.AmmoPaused);
            var field=s==null?null:k==4?s.Equipped:s.Get((Feature)k);
            switches[k].IsEnabled=waiting || (s!=null && (k==4?on || s.AmmoReady:field!=null));
            switches[k].Tag=waiting?"Waiting":null;
            switches[k].IsChecked=on || waiting;
            string value=field==null?"—":(k==3?"$":"")+field.Value.ToString("#,0.##");
            if(field!=null && field.ExcessCount!=0)value=(k==3?"$":"")+field.Count.ToString("N0");
            string note=hints[k];
            if(k==3 && s!=null && s.PlayerData!=null){
                if(s.MoneyUnavailable)note=s.PlayerData.MoneyIssue+" Money off.";
                else if(s.PlayerData.Extended)note="Extended wallet · Refills up to $9,999";
            }
            if(k<2 && field!=null)note="Capacity "+field.Minimum.ToString("#,0.##")+" · Follows upgrades";
            if(k==4 && s!=null) {
                if(s.InvalidAmmoCount!=0)note="Unsupported ammo quantity. Copy diagnostics.";
                else if(s.AmmoUnavailable)note="Waiting for a valid inventory.";
                else if(!s.AmmoReady && !on)note="Collect ammunition or drill fuel first.";
                else if(field!=null && field.Name=="Drill fuel")note="Drill fuel · Hold attack to drill. Tap to swing.";
                else if(field!=null)note=field.Name+" total · Includes loaded rounds";
                else if(s.AmmoCount>0){
                    value=GameplayLog.Count(s.AmmoCount,"type");
                    note="Total ammunition and drill fuel.";
                }else note="Waiting for supported ammo or fuel.";
                if(s.HighAmmo)note="Large stacks · Refills up to 10,000";
            }
            notes[k].Text=waiting?(k==4 && s!=null?"Resumes when ammo is ready. Switch off to cancel.":
                "Waiting for a stable player. Switch off to cancel."):note;
            values[k].Foreground=waiting?gold:on?sea:light;
            notes[k].Foreground=k==3 && s!=null && s.MoneyUnavailable?gold:muted;
            values[k].FontSize=value.Length>10?13:16;
            values[k].Text=waiting?"Waiting":value;
            int hits=session.Refills[k];
            totals[k].Text=hits+(hits==1?" refill":" refills");
            totals[k].Visibility=(on||hits>0)?Visibility.Visible:Visibility.Collapsed;
        }
        int paused=session.AmmoPaused?1:0;
        var r=session.Reload;
        var toggle=Find<ToggleButton>("NoReload");
        bool waitingGun=r.Waiting || r.Paused;
        toggle.IsChecked=r.Enabled || r.Waiting;
        toggle.IsEnabled=session.Connected || r.Waiting;
        toggle.Tag=waitingGun?"Waiting":null;
        Find<TextBlock>("ReloadNote").Text=r.Waiting?"Waiting for a stable player. Switch off to cancel.":r.Note;
        var loaded=Find<TextBlock>("Loaded");
        loaded.Text=waitingGun?"Waiting":r.Amount;
        loaded.Foreground=waitingGun?gold:r.Enabled?sea:light;
        var transfers=Find<TextBlock>("Transfers");
        transfers.Text=GameplayLog.Count(r.Verified,"top-up");
        transfers.Visibility=r.Enabled || r.Verified>0?Visibility.Visible:Visibility.Collapsed;
        RefreshResearch();
        int pending=session.Pending.Count(x=>x)+paused+(session.Research.Waiting?1:0)+(waitingGun?1:0);
        int active=session.Active.Count(x=>x)-paused+(session.Research.Enabled?1:0)+(r.Enabled && !r.Paused?1:0);
        Find<TextBlock>("Count").Text=active+" / 7 active"+(pending>0?"   ·   "+pending+" waiting":"");
        var status=Find<TextBlock>("Status");status.Text="●  "+session.Status;
        status.Foreground=session.Connected?sea:gold;
        Find<TextBlock>("Detail").Text=session.Detail;
        Find<TextBlock>("Detected").Text="Detected      "+session.Report.Detected;
        if(DateTime.UtcNow>=copyUntil)Find<TextBlock>("ReportInfo").Text=session.Report.Saved?
            "Local report in Logs\\"+Diagnostics.FileName:"Report in memory only. Copy before closing.";
        RefreshLog();
    }
    void Run(string[] args) {
        if(args.Contains("--trace"))session.StartLog(logFolder);
        session.Report.Update(ConnectionStep.Searching);
        Refresh();
        var timer=new DispatcherTimer{Interval=TimeSpan.FromMilliseconds(25)};
        int ticks=0;
        timer.Tick+=delegate{
            session.Tick();
            if(++ticks%4==0)Refresh();
            if(ticks==8 && args.Contains("--preview")){
                var grid=Find<Grid>("Canvas");window.UpdateLayout();
                var bmp=new RenderTargetBitmap((int)grid.ActualWidth,(int)grid.ActualHeight,96,96,PixelFormats.Pbgra32);
                bmp.Render(grid);var encoder=new PngBitmapEncoder();encoder.Frames.Add(BitmapFrame.Create(bmp));
                using(var file=File.Create("preview.png"))encoder.Save(file);
                window.Close();
            }
        };
        timer.Start();Application.Current.Run(window);timer.Stop();
    }
    [STAThread] static void Main(string[] args) {
        bool first;
        using(var mutex=new System.Threading.Mutex(true,Session.Instance,out first)){
            if(!first){MessageBox.Show("The BioShock 2 trainer is already running.","Rapture");return;}
            var report=new Diagnostics(args.Contains("--verify-layout"));
            report.Start(Path.Combine(AppDomain.CurrentDomain.BaseDirectory,"Logs"));
            PanelApp panel;
            try{
                new Application();
                panel=new PanelApp(report);
            }catch(Exception){
                report.Update(ConnectionStep.StartupFailed);
                MessageBox.Show(report.Advice+(report.Saved?" See Logs\\"+Diagnostics.FileName:""),report.State);
                return;
            }
            panel.Run(args);
        }
    }
}
