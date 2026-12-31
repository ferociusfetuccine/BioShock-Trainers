using System;
using System.Collections.Generic;
using System.ComponentModel;
using System.Diagnostics;
using System.Globalization;
using System.IO;
using System.Security.Cryptography;
using System.Text;
using System.Text.RegularExpressions;

// Only these states, fixed labels, numbers and binary fingerprints enter the
// support report. Never include exception messages, paths or gameplay data.
enum ConnectionStep {
    Starting, StartupFailed, Searching, Missing, Original, Multiple, Inspecting,
    FileUnreadable, Unrecognized, Denied, Unavailable, CodeMismatch, CodeUnreadable,
    Loading, DataUnavailable, Player, Checking, Resuming, Stopped, Connected, Exited
}

sealed class ConnectionFailure : InvalidOperationException {
    public readonly ConnectionStep Step;
    public readonly int Code;
    public ConnectionFailure(ConnectionStep step,int code=0):base(Diagnostics.Title(step)){
        Step=step;Code=code;
    }
}

sealed class GameImage {
    public const long Bytes=35681048;
    public const string Version="1.0.29853";
    public const string FileLabel="BioShock2HD.exe";
    public readonly long Size;
    public readonly string Digest,Change,Store;
    public bool Match {get{return Size==Bytes && Digest==Game.Hash;}}
    public static bool Named(string path){
        return String.Equals(Path.GetFileName(path),FileLabel,StringComparison.OrdinalIgnoreCase);
    }
    // Metadata is a support hint only. Do not read account or launcher files.
    static string ReadChange(string folder){
        try{
            using(var f=File.OpenRead(Path.Combine(folder,"Version.ini"))){
                if(f.Length>16384)return null;
                var buffer=new char[16384];
                using(var reader=new StreamReader(f)){
                    string text=new string(buffer,0,reader.ReadBlock(buffer,0,buffer.Length));
                    var m=Regex.Match(text,@"(?im)^[ \t]*ChangeNumber[ \t]*=[ \t]*([0-9]{1,9})[ \t]*\r?$");
                    if(m.Success)return m.Groups[1].Value;
                }
            }
        }catch(Exception){}
        return null;
    }
    static string StoreHint(string folder){
        try{
            var hints=new List<string>();
            if(File.Exists(Path.Combine(folder,"steam_api.dll")) ||
               File.Exists(Path.Combine(folder,"steam_api64.dll")))hints.Add("Steam");
            if(File.Exists(Path.Combine(folder,"Galaxy.dll")) ||
               File.Exists(Path.Combine(folder,"Galaxy64.dll")))hints.Add("GOG Galaxy");
            if(File.Exists(Path.Combine(folder,"EOSSDK-Win32-Shipping.dll")) ||
               File.Exists(Path.Combine(folder,"EOSSDK-Win64-Shipping.dll")))hints.Add("Epic Online Services");
            if(hints.Count!=0)return String.Join(", ",hints);
        }catch(Exception){}
        return "unknown";
    }
    public GameImage(string path){
        if(!Named(path))throw new ConnectionFailure(ConnectionStep.Unrecognized);
        string folder=Path.GetDirectoryName(path);
        Change=ReadChange(folder);
        Store=StoreHint(folder);
        using(var f=File.OpenRead(path)){
            Size=f.Length;
            // Avoid unbounded reads on unrelated, oversized executables.
            if(Size<=256L*1024*1024)
                using(var sha=SHA256.Create())Digest=BitConverter.ToString(sha.ComputeHash(f)).Replace("-","");
        }
    }
    public string Summary {
        get {
            if(Match)return FileLabel+"  ·  "+Version+" (exact match)";
            return FileLabel+"  ·  unverified"+(Change==null?"":"  ·  INI change "+Change)+
                (Digest==null?"":"  ·  SHA-256 "+Digest.Substring(0,12)+"…");
        }
    }
}

sealed class Diagnostics {
    public const string FileName="Startup-diagnostics.txt";
    public const string Supported=GameImage.Version+"  /  reference build "+Game.Build;
    readonly Queue<string> recent=new Queue<string>();
    readonly Stopwatch elapsed=Stopwatch.StartNew();
    string destination,last;
    GameImage image;
    int error;
    public ConnectionStep Step {get;private set;}
    public bool Saved {get;private set;}
    public bool Verified {get;private set;}
    public int Revision {get;private set;}
    public Diagnostics(){Update(ConnectionStep.Starting);}
    public void Start(string folder){
        try{Directory.CreateDirectory(folder);destination=Path.Combine(folder,FileName);Save();}
        catch(Exception){destination=null;Saved=false;}
    }
    public static string Title(ConnectionStep step){
        switch(step){
            case ConnectionStep.Starting:return "Starting trainer";
            case ConnectionStep.StartupFailed:return "Trainer startup failed";
            case ConnectionStep.Searching:return "Looking for BioShock 2";
            case ConnectionStep.Missing:return "Waiting for BioShock 2";
            case ConnectionStep.Original:return "Original game detected";
            case ConnectionStep.Multiple:return "Multiple games open";
            case ConnectionStep.Inspecting:return "Checking game executable";
            case ConnectionStep.FileUnreadable:return "Cannot read game executable";
            case ConnectionStep.Unrecognized:return "Unrecognized game build";
            case ConnectionStep.Denied:return "Game access denied";
            case ConnectionStep.CodeMismatch:return "Loaded game code differs";
            case ConnectionStep.CodeUnreadable:return "Cannot verify loaded game";
            case ConnectionStep.Loading:return "Waiting for main campaign";
            case ConnectionStep.DataUnavailable:return "Waiting for campaign data";
            case ConnectionStep.Player:return "Waiting for a living player";
            case ConnectionStep.Checking:return "Checking campaign";
            case ConnectionStep.Resuming:return "Waiting to resume";
            case ConnectionStep.Stopped:return "Campaign checks stopped";
            case ConnectionStep.Connected:return "Connected   /   Build matched";
            case ConnectionStep.Exited:return "Game exited";
            default:return "Game unavailable";
        }
    }
    public string Advice {
        get {
            switch(Step){
                case ConnectionStep.StartupFailed:return "Check Windows x64 and .NET Framework 4.8 with WPF.";
                case ConnectionStep.Starting:case ConnectionStep.Searching:return "Looking for BioShock2HD.exe.";
                case ConnectionStep.Original:return "Start Legacy Edition (BioShock 2 Remastered). The 2010 game is unsupported.";
                case ConnectionStep.Missing:case ConnectionStep.Exited:return "Start Legacy Edition (BioShock2HD.exe) and load the main campaign.";
                case ConnectionStep.Multiple:return "Keep one copy of BioShock2HD.exe open. The trainer will retry.";
                case ConnectionStep.Inspecting:return "Reading the game file and checking the loaded code.";
                case ConnectionStep.FileUnreadable:return "Let the game finish starting. Check file access and copy diagnostics if this persists.";
                case ConnectionStep.Unrecognized:return "This executable differs from the tested build. Controls are off. Copy diagnostics and report your store.";
                case ConnectionStep.Denied:return "Use the same Windows account and privilege level for both apps. Keep security protections on.";
                case ConnectionStep.CodeMismatch:return "The loaded code failed validation. Controls are off. Report any mods with your diagnostics.";
                case ConnectionStep.CodeUnreadable:return "Wait for startup to finish. If this persists, copy diagnostics.";
                case ConnectionStep.DataUnavailable:return "Wait for the campaign to load. If you can move and this persists, copy diagnostics.";
                case ConnectionStep.Loading:case ConnectionStep.Player:return "Load a main campaign save and wait until you can control a living player.";
                case ConnectionStep.Resuming:case ConnectionStep.Checking:return "Waiting for a stable campaign player and inventory.";
                case ConnectionStep.Stopped:return "Check the campaign values before enabling controls again.";
                case ConnectionStep.Connected:return "Campaign player verified. Check the panel for individual control availability.";
                default:return "The game may still be starting or closing. Retrying automatically. Copy diagnostics if this persists.";
            }
        }
    }
    public string Detected {
        get {
            if(image!=null)return image.Summary;
            switch(Step){
                case ConnectionStep.Original:return "BioShock2.exe (2010)";
                case ConnectionStep.Multiple:return "multiple BioShock2HD.exe processes";
                case ConnectionStep.Starting:case ConnectionStep.Searching:case ConnectionStep.StartupFailed:return "not checked";
                case ConnectionStep.Exited:case ConnectionStep.Missing:return "no BioShock2HD.exe";
                case ConnectionStep.Unavailable:case ConnectionStep.Denied:return "unable to inspect game";
                default:return "BioShock2HD.exe  ·  build unknown";
            }
        }
    }
    public string State {get{return Title(Step)+(error==0?"":" (Windows error "+error+")");}}
    public string Evidence {
        get {
            return Detected+(image==null?"":" | bytes "+image.Size+" | SHA-256 "+(image.Digest??"skipped (size)")+
              " | INI change "+(image.Change??"unknown")+" | SDK hints (unconfirmed) "+image.Store)+
              " | loaded code "+(Verified?"matched":Step==ConnectionStep.CodeMismatch?"different":"unverified");
        }
    }
    public string Report(){
        var b=new StringBuilder();
        b.AppendLine("Rapture "+TrainerVersion.Label+" | BioShock 2 Legacy | Windows x64");
        b.AppendLine("Supported: "+Supported+" | "+GameImage.FileLabel);
        b.AppendLine("Expected SHA-256: "+Game.Hash);
        b.AppendLine("Detected: "+Evidence);
        b.AppendLine("Status: "+State);
        b.AppendLine("Next: "+Advice);
        b.AppendLine("Recent changes (seconds from startup):");
        foreach(string entry in recent)b.AppendLine(entry);
        return b.ToString();
    }
    void Save(){
        if(destination==null)return;
        try{
            File.WriteAllText(destination,Report(),new UTF8Encoding(false));
            Saved=true;
        }catch(Exception){Saved=false;}
    }
    public void BeginProbe(){
        image=null;Verified=false;
    }
    public void Inspect(GameImage found){image=found;}
    public void Passed(){Verified=true;}
    public void Failed(Exception ex){
        var known=ex as ConnectionFailure;
        if(known!=null){Update(known.Step,known.Code);return;}
        var native=ex as Win32Exception;
        int code=native==null?0:native.NativeErrorCode;
        Update(code==5 || ex is UnauthorizedAccessException?ConnectionStep.Denied:
            ex is IOException?ConnectionStep.FileUnreadable:ConnectionStep.Unavailable,code);
    }
    public bool Update(ConnectionStep step,int code=0){
        if(last!=null && step==Step && code==error && Verified &&
            (step==ConnectionStep.Connected || step==ConnectionStep.Checking || step==ConnectionStep.Resuming))return false;
        Step=step;error=code;
        string key=State+" | "+Evidence;
        if(key==last)return false;
        last=key;
        Revision++;
        if(recent.Count==12)recent.Dequeue();
        recent.Enqueue("+"+elapsed.Elapsed.TotalSeconds.ToString("0.0",CultureInfo.InvariantCulture)+"  "+State+
            (image!=null && !image.Match?" | "+(image.Digest??"unknown"):""));
        Save();
        return true;
    }
}
