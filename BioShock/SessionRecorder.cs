using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Globalization;
using System.IO;
using System.IO.Compression;
using System.Runtime.InteropServices;
using System.Threading;
using System.Text;

namespace LegacyTrainer {
    // Observe every digital transition, even
    // simultaneous inputs, and distinguish the initial state from a press.
    internal sealed class SessionPad {
        static readonly string[] Names={"UP","DOWN","LEFT","RIGHT","START","BACK","LS","RS","LB","RB","BIT10","BIT11","A","B","X","Y","LT","RT"};
        int last=-1;
        internal bool Present { get { return last>=0; } }
        internal void Reset() { last=-1; }
        internal static string Labels(int mask) {
            string result="";
            for(int i=0;i<Names.Length;i++) if((mask&(1<<i))!=0) result+=(result.Length>0?"+":"")+Names[i];
            return result.Length==0?"NONE":result;
        }
        internal string Change(bool ok,XboxInput.State state,out string title) {
            title=null;
            if(!ok) {
                if(!Present) return null;
                Reset(); title="DISCONNECTED"; return title;
            }
            int now=state.Buttons|(state.LeftTrigger>30?65536:0)|(state.RightTrigger>30?131072:0);
            if(last==now) return null;
            int down=last<0?0:now&~last,up=last<0?0:last&~now;
            title=last<0?"HELD "+Labels(now):(down!=0?"DOWN "+Labels(down):"UP "+Labels(up));
            string action=last<0?"BASELINE":(down!=0?"DOWN "+Labels(down):"")+(down!=0&&up!=0?" | ":"")+(up!=0?"UP "+Labels(up):"");
            last=now;
            return action+" | held="+Labels(now)+" | digital=0x"+state.Buttons.ToString("X4")+" | LT="+state.LeftTrigger+" RT="+state.RightTrigger+" | packet="+state.Packet;
        }
    }

    internal sealed class SessionEvents {
        sealed class Entry {
            internal long Ms;
            internal int Order;
            internal string Source,Text;
        }
        readonly List<Entry> entries=new List<Entry>();
        const int Max=160000;
        internal bool Full { get { lock(entries) return entries.Count>=Max; } }
        string button="WAITING FOR XBOX",flow="SLOW FLOW OFF";
        internal void Add(long ms,string source,string text,string caption) {
            if(text==null) return;
            lock(entries) {
                if(entries.Count>=Max) return;
                entries.Add(new Entry { Ms=ms,Order=entries.Count,Source=source,Text=text.Replace('\t',' ').Replace('\n',' ').Replace('\r',' ') });
                if(caption!=null) {
                    if(source.StartsWith("PAD")||source=="FOCUS") button=caption;
                    else flow=caption;
                }
            }
        }
        internal void Hack(long ms,string message) {
            if(String.IsNullOrEmpty(message)||message.StartsWith("USER NOTE")) return;
            string[] parts=message.Split('|');
            string tag=parts[0].Trim(),caption=null;
            if(tag=="DEVICE WAIT"||tag=="DEVICE CONFIRMED"||tag=="DEVICE READY"||tag=="WRITE VERIFIED"||
               tag=="WRITE NOT VERIFIED"||tag=="DECK HOLD"||tag=="DECK RESET"||tag=="DECK REVALIDATED"||
               tag=="RESTORE VERIFIED"||tag=="SUSPEND"||tag=="RESUME"||tag=="ON"||tag=="OFF") {
                caption=tag;
                if(tag=="ON"&&parts.Length>2) caption="SLOW FLOW "+parts[2].Trim().Replace("factor=","")+"X";
                else if(parts.Length>1) caption+=" "+parts[1].Trim().Split(' ')[0];
                if(tag=="DEVICE READY"&&parts.Length>2) caption+=" "+parts[2].Trim().Replace("factor=","")+"X";
            }
            if(tag=="SCAN STALE"||tag=="SCAN INCOMPLETE"||tag=="SCAN CANCELLED") caption="RECHECKING PROFILES";
            Add(ms,"HACK",message,caption);
        }
        internal void Caption(VideoCanvas canvas,long ms,string replacement) {
            string p,f;
            lock(entries) { p=button; f=flow; }
            canvas.Caption(ms,p,replacement??f);
        }
        internal string Export() {
            List<Entry> snapshot;
            lock(entries) snapshot=new List<Entry>(entries);
            snapshot.Sort(delegate(Entry a,Entry b){ int c=a.Ms.CompareTo(b.Ms); return c==0?a.Order.CompareTo(b.Order):c; });
            var result=new StringBuilder("session_ms\tsource\tevent\r\n");
            foreach(Entry e in snapshot) result.Append(e.Ms).Append('\t').Append(e.Source).Append('\t').Append(e.Text).Append("\r\n");
            return result.ToString();
        }
    }

    internal static class SessionArchive {
        internal static readonly string[] Files={"Summary.txt","Timeline.tsv","Frames.tsv","Gameplay.mp4"};
        internal static string Package(string work,bool withMovie) {
            string path=work+".zip",temporary=path+".partial";
            using(var file=new FileStream(temporary,FileMode.CreateNew,FileAccess.Write,FileShare.None))
            using(var zip=new ZipArchive(file,ZipArchiveMode.Create)) {
                foreach(string fileName in Files) {
                    bool movie=fileName==Files[3]; if(movie&&!withMovie) continue;
                    var entry=zip.CreateEntry(fileName,movie?CompressionLevel.NoCompression:CompressionLevel.Fastest);
                    using(var data=File.OpenRead(Path.Combine(work,fileName)))
                    using(var output=entry.Open()) data.CopyTo(output);
                }
            }
            // Publish only after the archive is closed and its central directory can be read.
            using(var file=File.OpenRead(temporary))
            using(var zip=new ZipArchive(file,ZipArchiveMode.Read)) {
                foreach(string n in Files) {
                    if(!withMovie&&n==Files[3]) continue;
                    var entry=zip.GetEntry(n);
                    if(entry==null||entry.Length==0||entry.Length!=new FileInfo(Path.Combine(work,n)).Length)
                        throw new InvalidDataException("Incomplete session archive");
                }
            }
            File.Move(temporary,path);
            try {
                foreach(string n in Files) if(n!=Files[3]||withMovie) File.Delete(Path.Combine(work,n));
                Directory.Delete(work,false);
            } catch(IOException) {} catch(UnauthorizedAccessException) {}
            return path;
        }
    }

    // The production capture path has only the connected process ID. A missing,
    // minimized or unrelated window never falls back to the desktop.
    internal class SessionHardware {
        [DefaultDllImportSearchPaths(DllImportSearchPath.System32)]
        [DllImport("user32.dll")] static extern IntPtr GetForegroundWindow();
        [DefaultDllImportSearchPaths(DllImportSearchPath.System32)]
        [DllImport("user32.dll")] static extern bool IsIconic(IntPtr hwnd);
        [DefaultDllImportSearchPaths(DllImportSearchPath.System32)]
        [DllImport("user32.dll")] static extern bool IsWindowVisible(IntPtr hwnd);
        [DefaultDllImportSearchPaths(DllImportSearchPath.System32)]
        [DllImport("user32.dll")] static extern uint GetWindowThreadProcessId(IntPtr hwnd,out uint process);
        [DefaultDllImportSearchPaths(DllImportSearchPath.System32)]
        [DllImport("winmm.dll")] static extern uint timeBeginPeriod(uint ms);
        [DefaultDllImportSearchPaths(DllImportSearchPath.System32)]
        [DllImport("winmm.dll")] static extern uint timeEndPeriod(uint ms);
        bool initialized,period;
        readonly Movie movie=new Movie();
        readonly GameWindowVideo window=new GameWindowVideo();
        long lastAttempt=-1000;
        internal virtual IntPtr Foreground(int pid) {
            IntPtr w=GetForegroundWindow(); uint owner;
            return pid>0&&w!=IntPtr.Zero&&GetWindowThreadProcessId(w,out owner)!=0&&owner==(uint)pid&&
                IsWindowVisible(w)&&!IsIconic(w)?w:IntPtr.Zero;
        }
        internal virtual bool ReadPad(int slot,out XboxInput.State state) { return XboxInput.TryState(slot,out state); }
        internal virtual void Precision(bool enable) {
            if(enable) period=timeBeginPeriod(1)==0;
            else if(period) timeEndPeriod(1);
        }
        internal virtual void Start(string path) {
            VideoNative.Check(VideoNative.RoInitialize(1)); initialized=true;
            movie.Start(path);
        }
        internal virtual void Pause() {
            if(window.Target==IntPtr.Zero) return;
            window.Dispose(); lastAttempt=-1000;
        }
        internal virtual bool Read(IntPtr w,VideoCanvas canvas,long now,out long ticks) {
            ticks=0;
            if(w!=window.Target) {
                Pause();
                if(now-lastAttempt<500) return false;
                lastAttempt=now;
                window.Open(w);
            }
            GameWindowVideo.Grab result=window.Read(canvas,out ticks);
            if(result==GameWindowVideo.Grab.Resize) { window.Dispose(); lastAttempt=now; }
            return result==GameWindowVideo.Grab.Image;
        }
        internal virtual void Write(VideoCanvas canvas,long ms,long duration) { movie.Write(canvas.Pixels,ms,duration); }
        internal virtual void Finish() {
            try { window.Dispose(); }
            finally {
                try { movie.Dispose(); }
                finally { if(initialized) VideoNative.RoUninitialize(); }
            }
        }
    }

    internal sealed class RecordingSession {
        internal const int Limit=300000;
        readonly SessionHardware hardware;
        readonly SessionEvents events=new SessionEvents();
        readonly StringBuilder frames=new StringBuilder("frame\tvideo_ms\twindow_ms\tfetched_ms\tkind\r\n");
        readonly long start=Qpc100ns();
        readonly DateTimeOffset local=DateTimeOffset.Now;
        readonly string work,build;
        readonly object gate=new object();
        readonly Thread input,worker;
        string reason;
        long endMs;
        int sampleCount,edges,longestGap,polls,litCount,skipped;
        volatile int videoCount,gameCount,controllerCount;
        volatile bool focused,done,stopping;
        volatile string videoIssue,inputIssue;
        internal readonly int Pid;
        internal string Result,FilePath;
        internal bool Warning;
        internal bool Done { get { return done; } }
        internal bool Stopping { get { return stopping; } }
        internal static long Qpc100ns() { return (long)(Stopwatch.GetTimestamp()*(10000000.0/Stopwatch.Frequency)); }
        internal long Ms { get { return Math.Max(0,(Qpc100ns()-start)/10000); } }
        internal static long Slot(long ms) { return ms/VideoCanvas.Period*VideoCanvas.Period; }
        internal static long SourceTime(long origin,long capture,long fetched) {
            if(capture<origin) return -1;
            long ms=(capture-origin)/10000;
            return ms<=fetched+2?ms:-1;
        }
        internal static string Folder { get { return Path.Combine(AppDomain.CurrentDomain.BaseDirectory,"Recordings"); } }
        internal static RecordingSession Create(int pid,string build) {
            if(pid<=0||String.IsNullOrEmpty(build)) throw new InvalidOperationException("Connect to BioShock first.");
            var disk=new DriveInfo(Path.GetPathRoot(Folder));
            if(disk.AvailableFreeSpace<300L*1024*1024) throw new IOException("Free at least 300 MB for the session and ZIP.");
            return new RecordingSession(pid,build,Folder,new SessionHardware());
        }
        internal RecordingSession(int pid,string version,string folder,SessionHardware source) {
            Pid=pid; build=version; hardware=source;
            work=Path.Combine(folder,"BioShock_"+DateTime.Now.ToString("yyyyMMdd_HHmmss",CultureInfo.InvariantCulture)+"_"+Guid.NewGuid().ToString("N").Substring(0,8));
            Directory.CreateDirectory(work);
            using(File.Create(Path.Combine(work,"Timeline.tsv"))) {}
            input=new Thread(Poll); input.IsBackground=true; input.Name="Session controller";
            worker=new Thread(Record); worker.Name="Session video and save";
        }
        internal void Start(string state) {
            events.Add(0,"SESSION","START | "+Program.VersionLabel+" | BioShock "+build,null);
            events.Add(0,"FLOW",state,state);
            if(Environment.OSVersion.Platform==PlatformID.Win32NT) worker.SetApartmentState(ApartmentState.MTA);
            worker.Start();
        }
        internal void Stop(string why) {
            lock(gate) {
                if(stopping) return;
                reason=why; endMs=Ms; stopping=true;
            }
        }
        // Record the time of the read, even when validation came later.
        // Pre-session reads and invalid clock ranges never enter the archive.
        internal static bool BlockWindow(long origin,long first,long last,long now,out long low,out long high) {
            low=SourceTime(origin,first,now); high=SourceTime(origin,last,now);
            return low>=0&&last>=first&&high>=low&&high<=now;
        }
        internal void ProfileRead(int scan,string name,long first,long last) {
            lock(gate) {
                long low,high;
                if(stopping||!BlockWindow(start,(long)(first*(10000000.0/Stopwatch.Frequency)),
                    (long)(last*(10000000.0/Stopwatch.Frequency)),Ms,out low,out high)) return;
                events.Add(high,"SCAN","PROFILE READ | "+name+" | scan="+scan+" | block start ms="+low+
                    " | block end ms="+high+" | name validated later",null);
            }
        }
        internal void Hack(string text) { lock(gate) if(!stopping) events.Hack(Ms,text); }
        // Present a single scan, independent of which profile row was enumerated last.
        internal static string ProfileCaption(List<Game.FlowRow> rows,string fallback) {
            Game.FlowRow issue=null,one=null;
            int count=0,best=0;
            foreach(Game.FlowRow row in rows) {
                if(row.Profile=="—"||row.State=="EXCLUDED") continue;
                if(row.State=="READY") { one=row; count++; continue; }
                int priority=row.State=="READ ONLY"?4:row.State=="VERIFYING 1/2"?3:row.State=="HELD"?2:1;
                if(priority>best) { best=priority; issue=row; }
            }
            if(issue!=null) return issue.Profile+" "+issue.State+(count==0?"":" +"+count+" READY");
            if(count==0) return fallback;
            if(count==1) return one.Profile+" READY "+one.Factor;
            return count+" PROFILES READY "+one.Factor;
        }
        internal void SnapshotProfiles(List<Game.FlowRow> rows,string fallback) {
            lock(gate) {
                if(stopping) return;
                foreach(Game.FlowRow row in rows)
                    if(row.Profile!="—") events.Add(Ms,"PROFILE",row.Profile+" | "+row.State+" | "+row.Factor+" | "+row.Detail,null);
                string status=ProfileCaption(rows,fallback);
                events.Add(Ms,"STATUS",status,status);
            }
        }
        internal void TimingStatus(string status) {
            lock(gate) if(!stopping) events.Add(Ms,"STATUS",status,status);
        }
        internal void Note(string source,string text) {
            lock(gate) if(!stopping) events.Add(Ms,source,text,null);
        }
        internal string Status {
            get {
                if(done) return Result;
                if(stopping) return "Saving the session ZIP...";
                long t=Ms/1000;
                return "REC   "+(t/60)+":"+(t%60).ToString("00")+" / 5:00    "+
                    (videoIssue!=null?"Video unavailable. Saving diagnostics.":!focused?"Waiting for BioShock focus":gameCount==0?"Waiting for game frames":gameCount+" game frames")+
                    "    /    "+(inputIssue!=null?"Input error":controllerCount+" Xbox controller(s)");
            }
        }
        static string Failure(Exception ex) { return ex.GetType().Name+" 0x"+ex.HResult.ToString("X8"); }
        void Poll() {
            var pads=new SessionPad[4]; var next=new long[4];
            for(int i=0;i<4;i++) pads[i]=new SessionPad();
            long last=-1;
            IntPtr prior=IntPtr.Zero;
            try {
                hardware.Precision(true);
                while(!stopping) {
                    long t=Ms;
                    if(t>=Limit) { Stop("5 minute limit"); break; }
                    if(events.Full) { Stop("event limit"); break; }
                    IntPtr w=hardware.Foreground(Pid);
                    if(w!=prior) {
                        bool active=w!=IntPtr.Zero;
                        events.Add(t,"FOCUS",active?"BioShock active":"BioShock background",active?"CHECKING XBOX":"PAUSED");
                        for(int i=0;i<4;i++) { pads[i].Reset(); next[i]=0; }
                        prior=w; focused=active; controllerCount=0; last=-1;
                    }
                    if(w==IntPtr.Zero) { Thread.Sleep(15); continue; }
                    polls++;
                    if(last>=0) {
                        long gap=t-last;
                        longestGap=(int)Math.Max(longestGap,gap);
                        if(gap>45) events.Add(t,"INPUT","Sample gap "+gap+" ms",null);
                    }
                    last=t;
                    int count=0;
                    for(int i=0;i<4&&!stopping;i++) {
                        if(t<next[i]) continue;
                        XboxInput.State state;
                        bool ok=hardware.ReadPad(i,out state);
                        long observed=Ms;
                        if(stopping||w!=hardware.Foreground(Pid)) break;
                        next[i]=ok?0:observed+750;
                        if(ok) { count++; sampleCount++; }
                        string title;
                        string change=pads[i].Change(ok,state,out title);
                        if(change==null) continue;
                        if(change.StartsWith("DOWN")||change.StartsWith("UP")) edges++;
                        string slot="PAD "+(i+1);
                        events.Add(observed,slot,change,slot+" "+title);
                    }
                    controllerCount=count;
                    Thread.Sleep(6);
                }
            } catch(Exception ex) { inputIssue=Failure(ex); events.Add(Ms,"INPUT","Unavailable | "+inputIssue,null); }
            finally { try { hardware.Precision(false); } catch(Exception) {} }
        }
        void VideoLoop() {
            var canvas=new VideoCanvas();
            long previous=-VideoCanvas.Period,source=-1,waitingSince=0;
            string kind="",prior="";
            IntPtr active=IntPtr.Zero;
            int failures=0;
            while(!stopping) {
                long now=Ms;
                if(now>=Limit) { Stop("5 minute limit"); break; }
                long pts=previous<0?0:Slot(now);
                if(pts<=previous) { Thread.Sleep((int)Math.Min(8,previous+VideoCanvas.Period-now)); continue; }
                if(previous>=0&&pts>previous+VideoCanvas.Period) skipped+=(int)((pts-previous)/VideoCanvas.Period)-1;
                IntPtr w=pts==0?IntPtr.Zero:hardware.Foreground(Pid);
                if(w!=active) {
                    hardware.Pause(); canvas.Clear(); source=-1; active=w; waitingSince=now;
                }
                long stamp=0;
                bool image=false;
                if(active!=IntPtr.Zero) {
                    try { image=hardware.Read(w,canvas,now,out stamp); }
                    catch(Exception ex) {
                        hardware.Pause(); canvas.Clear(); source=-1;
                        events.Add(Ms,"VIDEO","Window capture retry | "+Failure(ex),null);
                        if(++failures>=3) throw;
                        Thread.Sleep(100);
                    }
                }
                long fetched=Ms;
                if(stopping) break;
                if(w!=IntPtr.Zero&&hardware.Foreground(Pid)!=w) {
                    hardware.Pause(); active=IntPtr.Zero; canvas.Clear(); source=-1; image=false;
                }
                kind=active==IntPtr.Zero?"PAUSED":"WAITING";
                if(image) {
                    long observed=SourceTime(start,stamp,fetched);
                    bool estimated=observed<0;
                    if(estimated) observed=fetched;
                    if(observed<waitingSince-2||fetched-observed>500) { canvas.Clear(); source=-1; }
                    else {
                        source=observed; kind=estimated?"FETCH TIME":"GAME";
                        failures=0;
                    }
                } else if(source>=0) {
                    if(fetched-source<=400) kind="REPEAT";
                    else { canvas.Clear(); source=-1; }
                }
                if(active!=IntPtr.Zero&&source<0&&fetched-waitingSince>2500) {
                    hardware.Pause(); waitingSince=fetched;
                    events.Add(fetched,"VIDEO","No new frames | reopening game capture",null);
                }
                if(kind!=prior&&(kind=="PAUSED"||kind=="WAITING"||prior=="PAUSED"||prior=="WAITING"))
                    events.Add(fetched,"VIDEO",kind,null);
                prior=kind;
                events.Caption(canvas,pts,kind=="PAUSED"?"WAITING FOR BIOSHOCK":kind=="WAITING"?"WAITING FOR GAME FRAMES":null);
                if(stopping) break;
                hardware.Write(canvas,pts,VideoCanvas.Period);
                if(kind=="GAME"||kind=="FETCH TIME") { gameCount++; if(canvas.HasLight) litCount++; }
                frames.Append(videoCount++).Append('\t').Append(pts).Append('\t').Append(source).Append('\t').Append(fetched).Append('\t').Append(kind).Append("\r\n");
                previous=pts;
            }
        }
        void Record() {
            string video=Path.Combine(work,"Gameplay.mp4");
            bool finalize=false;
            try {
                input.Start();
                try {
                    hardware.Start(video);
                    VideoLoop();
                } catch(Exception ex) {
                    videoIssue=Failure(ex);
                    events.Add(Ms,"VIDEO","Capture unavailable | "+videoIssue,null);
                } finally {
                    try { hardware.Finish(); finalize=true; }
                    catch(Exception ex) { videoIssue="Finalize "+Failure(ex); }
                }
                // Preserve input and hacking events if recording is unsupported.
                while(!stopping) { if(Ms>=Limit) Stop("5 minute limit"); else Thread.Sleep(30); }
            } catch(Exception ex) { videoIssue=Failure(ex); Stop("recorder error"); }
            finally {
                try {
                    Stop("recorder stopped");
                    if(input.IsAlive&&!input.Join(2000)) inputIssue="Controller poll timeout";
                    events.Add(endMs,"SESSION","STOP | "+reason,null);
                    bool usable=finalize&&gameCount>0&&File.Exists(video)&&new FileInfo(video).Length>512;
                    Save(usable);
                } catch(Exception ex) {
                    Result="Could not finish ZIP ("+Failure(ex)+"). Check the session folder in Recordings.";
                    Warning=true;
                } finally { done=true; }
            }
        }
        void Save(bool usable) {
            string warning=!usable?"No game video. Try borderless or windowed mode and check Windows capture support.":
                litCount==0?"Game frames appear black. Try windowed or borderless mode.":
                videoIssue!=null?"Partial video. Check Summary.txt.":inputIssue!=null||sampleCount==0?"No reliable Xbox input. Check the controller connection.":
                edges==0?"No Xbox button changes detected. Check Summary.txt.":"";
            Warning=warning.Length>0;
            string summary=String.Join("\r\n",new string[] {
                "Legacy Trainer "+Program.VersionLabel+"   /   BioShock "+build,
                "Session start (local)   "+local.ToString("o",CultureInfo.InvariantCulture),
                "Duration ms   "+endMs+"   /   Stop   "+reason,
                "Video included   "+usable+"   /   H.264, silent, nominal 20 fps",
                "Encoded frames   "+videoCount+"   /   New game frames   "+gameCount+"   /   Non-dark   "+litCount+"   /   Skipped frame slots   "+skipped,
                "Video issue   "+(videoIssue??"none"),
                "Xbox poll cycles   "+polls+"   /   Successful slot samples   "+sampleCount+"   /   Transition samples   "+edges,
                "Longest foreground poll gap ms   "+longestGap+"   /   Input issue   "+(inputIssue??"none"),
                warning,"",
                "Use session_ms in Timeline.tsv and window_ms in Frames.tsv for comparisons.",
                "video_ms is the nominal presentation time printed below the picture.",
                "window_ms uses Windows frame time. FETCH TIME uses retrieval time if the frame clock was unavailable.",
                "fetched_ms is the time the frame was collected. REPEAT reuses a prior picture.",
                "PAUSED and WAITING use a blank image and window_ms -1. No desktop or audio track.",
                "PLAYER TIMING reports original and verified divisors. CHECK repeats a successful read about every two seconds while enabled.",
                "MACHINE SOUND records player requests, muted signals or playback errors. A request does not establish audibility.",
                "STATUS summarizes the player settings. READY applies to newly opened hacks. A puzzle may already have copied its timing.",
                "Captions show the latest observed transition and selected trainer events at encoding. See the full timeline for exact observations.",
                "Each PAD number is a separate XInput slot. BASELINE is a snapshot on connection or focus, not a press.",
                "LT and RT count as down above 30/255. Sticks, keyboard and unsupported buttons are excluded.",
                "Polling can miss fast transitions. Readback verifies the settings. Use the video to judge actual fluid movement.",""});
            File.WriteAllText(Path.Combine(work,"Summary.txt"),summary);
            File.WriteAllText(Path.Combine(work,"Timeline.tsv"),events.Export());
            File.WriteAllText(Path.Combine(work,"Frames.tsv"),frames.ToString());
            if(!usable&&gameCount==0) File.Delete(Path.Combine(work,"Gameplay.mp4"));
            FilePath=SessionArchive.Package(work,usable);
            Result=(Warning?warning+"  ":"Saved  ")+Path.GetFileName(FilePath);
        }
    }
}
namespace LegacyTrainer {
    using System.Windows.Forms;
    using System.Drawing;
    internal sealed partial class TrainerForm {
        RecordingSession recording;
        Button recordButton;
        Label recordStatus,recordFlow;
        int captureRevision=-1;
        string baseTitle;
        void StopRecording(string why) {
            if(recording!=null) recording.Stop(why);
            Game.Recording=null;
        }
        void ToggleRecording() {
            if(recording!=null) { StopRecording("Stop Recording"); UpdateRecording(); return; }
            if(!game.Connected) return;
            try {
                var next=RecordingSession.Create(game.DiscoveryProcessId,game.VerifiedBuild);
                string flow=game.HackingSuspended?"SLOW FLOW SUSPENDED":game.HackingEnabled?"SLOW FLOW "+game.HackingFactor+"X":"SLOW FLOW OFF";
                recording=next; captureRevision=-1;
                next.Start(flow);
                Game.Recording=next;
                next.Note("AUDIO","Timing sounds "+(machineSound.Checked?"ON":"OFF")+" | video is silent");
                Text="[REC] "+baseTitle;
                UpdateRecording();
            } catch(Exception ex) {
                StopRecording("start failure"); recording=null;
                Text=baseTitle; recordStatus.ForeColor=Gold; recordStatus.Text="Cannot record. "+ex.Message;
            }
        }
        void UpdateRecording() {
            if(recording!=null) {
                if(recording.Pid!=game.DiscoveryProcessId) StopRecording("BioShock disconnected");
                if(!recording.Stopping&&captureRevision!=game.FlowRevision) {
                    captureRevision=game.FlowRevision;
                    recording.Note("FLOW",game.FlowActivity+" | "+game.HackingStatus);
                    recording.Note("CHECK",game.FlowEvidence);
                    recording.TimingStatus(game.HackingSuspended?"SLOW FLOW SUSPENDED":game.HackingEnabled?
                        "PLAYER READY "+game.HackingFactor+"X":game.FlowActivity=="Check timing"?"TIMING WARNING":"SLOW FLOW OFF");
                }
                if(recording.Done) {
                    recordStatus.Text=recording.Result;
                    recordStatus.ForeColor=recording.Warning?Gold:Good;
                    Game.Recording=null; recording=null; Text=baseTitle;
                } else {
                    recordStatus.ForeColor=Gold; recordStatus.Text=recording.Status;
                }
            }
            bool active=recording!=null;
            if(!active && game.Connected && recordStatus.Text.StartsWith("Connect to BioShock,"))
                recordStatus.Text="Ready. Start recording and return to BioShock.";
            if(!active && !game.Connected && recordStatus.Text=="Ready. Start recording and return to BioShock.")
                recordStatus.Text="Connect to BioShock, start recording and return to the game.";
            string state=!game.Connected?"Connect to BioShock":game.HackingSuspended?"Slow Flow suspended":
                !game.HackingEnabled?"Slow Flow OFF":("Slow Flow ON  /  "+game.HackingFactor+"x");
            state+="     •     5 minute recording limit";
            if(recordFlow.Text!=state) recordFlow.Text=state;
            recordFlow.ForeColor=game.HackingEnabled?White:game.Connected?Gold:Muted;
            recordButton.Text=active?"Stop Recording":"Start Recording";
            recordButton.BackColor=active?Color.FromArgb(158,52,57):Accent;
            recordButton.Enabled=active?!recording.Stopping:game.Connected;
        }
    }
}
