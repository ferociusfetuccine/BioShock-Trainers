using System;
using System.Diagnostics;
using System.Runtime.InteropServices;
using Microsoft.Win32.SafeHandles;

interface ILayoutGuard {
    bool Extended {get;}
    void ConfirmLayout();
    void ReleaseLayout();
}

sealed partial class Game : IDisposable, ILayoutGuard {
    public const string Build = "27329463";
    public const string Hash = "4ED92C550254A0D31822E3EDB0D65B838DD5BDF1A23FA20E5003BEAF59B384A0";
    public const long Preferred = 0x10900000;
    public readonly long Delta;
    public readonly Process Process;
    readonly SafeProcessHandle reader;
    SafeProcessHandle handle;
    readonly bool writable;
    readonly string fingerprint;
    public bool Extended {get{return fingerprint!=null;}}
    [DllImport("kernel32.dll", SetLastError=true)]
    static extern SafeProcessHandle OpenProcess(int access, bool inherit, int pid);
    [DllImport("kernel32.dll", SetLastError=true)]
    static extern bool ReadProcessMemory(SafeProcessHandle h, IntPtr addr, [Out] byte[] dest, IntPtr len, out IntPtr done);
    public static bool Supported(string path) {
        return GameImage.Named(path) && new GameImage(path).Match;
    }
    public static Game Attach(bool write,Diagnostics report=null) {
        if(report!=null)report.BeginProbe();
        var games=Process.GetProcessesByName("Bioshock2HD");
        if(games.Length!=1) {
            foreach(var p in games) p.Dispose();
            if(games.Length>1)throw new ConnectionFailure(ConnectionStep.Multiple);
            if(report!=null){
                var classic=Process.GetProcessesByName("Bioshock2");
                foreach(var p in classic)p.Dispose();
                report.Update(classic.Length>0?ConnectionStep.Original:ConnectionStep.Missing);
            }
            return null;
        }
        try { return new Game(games[0],write,report); }
        catch { games[0].Dispose(); throw; }
    }
    Game(Process proc,bool write,Diagnostics report) {
        Process=proc;
        if(report!=null && (report.Step==ConnectionStep.Searching || report.Step==ConnectionStep.Missing ||
           report.Step==ConnectionStep.Multiple || report.Step==ConnectionStep.Original || report.Step==ConnectionStep.Exited))
            report.Update(ConnectionStep.Inspecting);
        var main=proc.MainModule;
        if(main==null)throw new ConnectionFailure(ConnectionStep.Unavailable);
        var file=new GameImage(main.FileName,report!=null && report.VerifyLayout);
        if(report!=null)report.Inspect(file);
        if(file.PublisherFailed)throw new ConnectionFailure(ConnectionStep.Publisher);
        if(!file.Match)throw new ConnectionFailure(ConnectionStep.Unrecognized);
        Delta=main.BaseAddress.ToInt64()-Preferred;
        writable=write;
        if(file.Layout)fingerprint=file.Digest;
        reader=handle=Open(write && !Extended);
        try {
            if(proc.HasExited)throw new ConnectionFailure(ConnectionStep.Exited);
            CheckCode();
            if(report!=null)report.Passed();
        } catch { handle.Dispose(); throw; }
    }
    SafeProcessHandle Open(bool write){
        var h=OpenProcess(0x410 | (write ? 0x28 : 0),false,Process.Id);
        if(h.IsInvalid){
            int code=Marshal.GetLastWin32Error();
            h.Dispose();
            throw new ConnectionFailure(code==5?ConnectionStep.Denied:ConnectionStep.Unavailable,code);
        }
        return h;
    }
    void CheckCode(){
        Check(0x1114d606,"D9-81-DC-05-00-00");
        Check(0x1114d646,"D9-81-1C-07-00-00");
        Check(0x110e1ba6,"D9-81-C0-0C-00-00");
        Check(0x110e1de6,"D9-81-C4-0C-00-00");
        Check(0x110e1bcc,"8B-89-B4-0C-00-00");
        Check(0x110b3d0f,"8B-80-BC-0C-00-00");
        if(Extended){
            if(Process.MainModule.ModuleMemorySize!=GameLayout.MappedSize)
                throw new ConnectionFailure(ConnectionStep.CodeMismatch);
            CheckResearchCode();
            CheckMagazineCode();
        }
    }
    // Only the session thread can promote a layout candidate. Recheck the
    // original process, disk identity and all code sites on the new handle.
    public void ConfirmLayout(){
        if(!Extended)return;
        ReleaseLayout();
        try{
            if(Process.HasExited)throw new ConnectionFailure(ConnectionStep.Exited);
            var main=Process.MainModule;
            if(main.BaseAddress.ToInt64()!=Preferred+Delta ||
               !GameImage.Unchanged(main.FileName,fingerprint))
                throw new ConnectionFailure(ConnectionStep.CodeMismatch);
            if(writable)handle=Open(true);
            if(Process.HasExited)throw new ConnectionFailure(ConnectionStep.Exited);
            CheckCode();
        }catch{ReleaseLayout();throw;}
    }
    public void ReleaseLayout(){
        if(handle!=reader){handle.Dispose();handle=reader;}
    }
    void Check(long va,string code) {
        var bytes=new byte[(code.Length+1)/3];
        if(!ReadInto(va+Delta,bytes,bytes.Length))throw new ConnectionFailure(ConnectionStep.CodeUnreadable);
        if(BitConverter.ToString(bytes)!=code)throw new ConnectionFailure(ConnectionStep.CodeMismatch);
    }
    public void Dispose() { ReleaseLayout();reader.Dispose();Process.Dispose(); }
    public bool ReadInto(long addr, byte[] buf, int n) {
        IntPtr got;
        return addr>=65536 && addr+n<=0x100000000L && n>0 && n<=buf.Length &&
            ReadProcessMemory(handle,(IntPtr)addr,buf,(IntPtr)n,out got) && got.ToInt64()==n;
    }
    public byte[] Read(long addr,int n) {
        byte[] b=new byte[n];
        if(!ReadInto(addr,b,n)) throw new InvalidOperationException("Game data unavailable.");
        return b;
    }
    public long U(long a) {return BitConverter.ToUInt32(Read(a,4),0);}
    public float F(long a) {return BitConverter.ToSingle(Read(a,4),0);}
}
