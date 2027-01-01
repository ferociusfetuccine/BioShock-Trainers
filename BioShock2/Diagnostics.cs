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
// support report. Never include arbitrary exception messages or paths.
enum ConnectionStep {
    Starting, StartupFailed, Searching, Missing, Original, Multiple, Inspecting,
    FileUnreadable, Unrecognized, Denied, Unavailable, CodeMismatch, CodeUnreadable,
    Loading, DataUnavailable, Player, Checking, Resuming, Stopped, Connected, Exited, Publisher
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
    public readonly SteamRelease Steam;
    public readonly bool Exact,Signed,Layout,PublisherFailed;
    public bool Match {get{return !PublisherFailed && (Exact || Signed || Layout);}}
    public static bool Named(string path){
        return String.Equals(Path.GetFileName(path),FileLabel,StringComparison.OrdinalIgnoreCase);
    }
    // Only fixed SDK labels and numeric version fields enter the report.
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
    static string Fingerprint(FileStream f){
        if(f.Length>256L*1024*1024)return null;
        using(var sha=SHA256.Create())return BitConverter.ToString(sha.ComputeHash(f)).Replace("-","");
    }
    public static bool Unchanged(string path,string digest){
        if(digest==null || !Named(path))return false;
        using(var file=File.OpenRead(path))return Fingerprint(file)==digest;
    }
    public GameImage(string path):this(path,false){}
    public GameImage(string path,bool verifyLayout){
        if(!Named(path))throw new ConnectionFailure(ConnectionStep.Unrecognized);
        string folder=Path.GetDirectoryName(path);
        Change=ReadChange(folder);
        Store=StoreHint(folder);
        Steam=SteamRelease.Read(folder);
        using(var f=File.OpenRead(path)){
            Size=f.Length;
            // Avoid unbounded reads on unrelated, oversized executables.
            Digest=Fingerprint(f);
            Exact=Size==Bytes && Digest==Game.Hash;
            if(Exact && !verifyLayout)return;
            if(!verifyLayout && SignedImage.Matches(f)){Signed=true;return;}
            // The optional extended check can only add requirements, including
            // for an exact reference file. No switch skips publisher verification.
            if(GameLayout.Matches(f)){
                Layout=SignedImage.SamePublisher(f);
                PublisherFailed=!Layout;
            }else if(Exact)throw new ConnectionFailure(ConnectionStep.Unrecognized);
        }
    }
    public string Summary {
        get {
            string name=FileLabel+(Steam==null?"":"  ·  Steam build "+Steam.Build);
            if(PublisherFailed)return name+"  ·  publisher unverified";
            if(Layout)return (Steam==null?FileLabel:"Steam build "+Steam.Build)+
                (Exact?"  ·  exact + layout check":"  ·  signed layout match");
            if(Match)return (Steam==null?FileLabel:"Steam build "+Steam.Build)+"  ·  "+
                Version+(Exact?" (exact match)":" (signed image match)");
            return name+"  ·  unverified"+(Change==null?"":"  ·  INI change "+Change)+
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
    string resources,playerFailure;
    bool resourceChange;
    public string Resources {get{return resources;}}
    static string Reading(float value){
        return value.ToString("R",CultureInfo.InvariantCulture);
    }
    public void RecordPlayer(Snapshot sample,PlayerCheckFailure failure=null){
        var p=failure!=null?failure.Readings:sample==null?null:sample.PlayerData;
        string next=null;
        if(p!=null){
            next="Max health "+Reading(p.MaxHealth)+" | Max EVE "+Reading(p.MaxEve)+" | Wallet capacity "+p.Wallet;
            if(failure!=null)next+=" | Health "+Reading(p.Health)+" | EVE "+Reading(p.Eve)+
                " | Balance "+p.Cash+" | ADAM "+p.Adam+" | "+failure.Message;
            if(p.MoneyIssue!=null)next+=" | Money off: "+p.MoneyIssue+(failure==null?" Balance "+p.Cash:"");
            else if(p.Extended)next+=" | Money target capped at "+Field.MoneyLimit;
        }
        if(sample!=null){
            if(sample.InvalidAmmoCount!=0)next+=" | Invalid ammo quantity "+sample.InvalidAmmoCount;
            else if(sample.AmmoUnavailable)next=(next==null?"":next+" | ")+"Ammo inventory unavailable";
            else if(sample.HighAmmo)next=(next==null?"":next+" | ")+"Large ammo stacks | refill limit "+Field.AmmoLimit;
        }
        playerFailure=failure==null?null:failure.Message;
        if(next!=resources){resources=next;resourceChange=true;}
    }
    GameImage image;
    int error;
    public ConnectionStep Step {get;private set;}
    public bool Saved {get;private set;}
    public bool Verified {get;private set;}
    public int Revision {get;private set;}
    public readonly bool VerifyLayout;
    public Diagnostics():this(false){}
    public Diagnostics(bool verifyLayout){VerifyLayout=verifyLayout;Update(ConnectionStep.Starting);}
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
            case ConnectionStep.Publisher:return "Publisher unverified";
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
                case ConnectionStep.Unrecognized:return "Could not verify this game file. Controls are off. Copy diagnostics and report your store.";
                case ConnectionStep.Publisher:return "Could not confirm the reference signer using local trust data. Controls are off. Copy diagnostics.";
                case ConnectionStep.Denied:return "Use the same Windows account and privilege level for both apps. Keep security protections on.";
                case ConnectionStep.CodeMismatch:return "The loaded code failed validation. Controls are off. Report any mods with your diagnostics.";
                case ConnectionStep.CodeUnreadable:return "Wait for startup to finish. If this persists, copy diagnostics.";
                case ConnectionStep.DataUnavailable:return "Wait for the campaign to load. If you can move and this persists, copy diagnostics.";
                case ConnectionStep.Player:
                    if(playerFailure!=null && playerFailure!="Waiting for a living player")
                        return "Controls paused. Check resource mods and copy diagnostics.";
                    return "Wait until you can control a living player.";
                case ConnectionStep.Loading:return "Load a main campaign save and wait until you can control a living player.";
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
    public string State {get{
        if(playerFailure!=null && (Step==ConnectionStep.Player || Step==ConnectionStep.Resuming))
            return playerFailure+(Step==ConnectionStep.Resuming?" / waiting to resume":"");
        if(Step==ConnectionStep.Connected && image!=null && image.Layout)return "Connected   /   Layout verified";
        return Title(Step)+(error==0?"":" (Windows error "+error+")");
    }}
    public string Evidence {
        get {
            return Detected+(image==null?"":(image.Match && image.Steam!=null?" | "+GameImage.FileLabel:"")+
              " | bytes "+image.Size+" | SHA-256 "+(image.Digest??"skipped (size)")+
              " | Steam manifest 409721 "+(image.Steam==null?"unknown":image.Steam.Manifest??"unknown")+
              " | INI change "+(image.Change??"unknown")+" | SDK hints (unconfirmed) "+image.Store)+
              " | loaded code "+(Verified?"matched":Step==ConnectionStep.CodeMismatch?"different":"unverified")+
              (image!=null && image.Layout?" | extended checks: 13 code sites, 12 stable samples required":"");
        }
    }
    public string Report(){
        var b=new StringBuilder();
        b.AppendLine("Rapture "+TrainerVersion.Label+" | BioShock 2 Legacy | Windows x64");
        b.AppendLine("Supported: "+Supported+" | "+GameImage.FileLabel);
        b.AppendLine("Reference EXE SHA-256: "+Game.Hash);
        b.AppendLine("Detected: "+Evidence);
        if(resources!=null)b.AppendLine("Resource checks: "+resources);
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
        RecordPlayer(null);
        image=null;Verified=false;
    }
    public void Inspect(GameImage found){image=found;}
    public void Passed(){Verified=true;}
    public void Failed(Exception ex){
        RecordPlayer(null);
        Verified=false;
        var known=ex as ConnectionFailure;
        if(known!=null){Update(known.Step,known.Code);return;}
        var native=ex as Win32Exception;
        int code=native==null?0:native.NativeErrorCode;
        Update(code==5 || ex is UnauthorizedAccessException?ConnectionStep.Denied:
            ex is IOException?ConnectionStep.FileUnreadable:ConnectionStep.Unavailable,code);
    }
    public bool Update(ConnectionStep step,int code=0){
        if(!resourceChange && last!=null && step==Step && code==error && Verified &&
            (step==ConnectionStep.Connected || step==ConnectionStep.Checking || step==ConnectionStep.Resuming))return false;
        Step=step;error=code;
        resourceChange=false;
        string key=State+" | "+Evidence+" | "+resources;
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
