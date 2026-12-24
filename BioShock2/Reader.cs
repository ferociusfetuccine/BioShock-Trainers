using System;
using System.Diagnostics;
using System.IO;
using System.Runtime.InteropServices;
using System.Security.Cryptography;
using Microsoft.Win32.SafeHandles;

sealed partial class Game : IDisposable {
    public const string Build = "27329463";
    public const string Hash = "4ED92C550254A0D31822E3EDB0D65B838DD5BDF1A23FA20E5003BEAF59B384A0";
    public const long Preferred = 0x10900000;
    public readonly long Delta;
    public readonly Process Process;
    readonly SafeProcessHandle handle;
    [DllImport("kernel32.dll", SetLastError=true)]
    static extern SafeProcessHandle OpenProcess(int access, bool inherit, int pid);
    [DllImport("kernel32.dll", SetLastError=true)]
    static extern bool ReadProcessMemory(SafeProcessHandle h, IntPtr addr, [Out] byte[] dest, IntPtr len, out IntPtr done);
    public static bool Supported(string path) {
        if (!String.Equals(Path.GetFileName(path),"Bioshock2HD.exe",StringComparison.OrdinalIgnoreCase)) return false;
        using(var f = File.OpenRead(path))
        using(var sha = SHA256.Create())
            return f.Length == 35681048 && BitConverter.ToString(sha.ComputeHash(f)).Replace("-","") == Hash;
    }
    public static Game Attach(bool write) {
        var games=Process.GetProcessesByName("Bioshock2HD");
        if(games.Length!=1) {
            foreach(var p in games) p.Dispose();
            if(games.Length==0) return null;
            throw new InvalidOperationException("Keep just one copy of the game open.");
        }
        try { return new Game(games[0],write); }
        catch { games[0].Dispose(); throw; }
    }
    Game(Process proc,bool write) {
        Process=proc;
        var main=proc.MainModule;
        if(!Supported(main.FileName)) throw new InvalidOperationException("Unsupported game. Requires Legacy build "+Build+".");
        Delta=main.BaseAddress.ToInt64()-Preferred;
        handle=OpenProcess(0x410 | (write ? 0x28 : 0),false,proc.Id);
        if(handle.IsInvalid) throw new InvalidOperationException("Cannot access game. Run both at the same Windows privilege level.");
        try {
            if(proc.HasExited) throw new InvalidOperationException("Game exited.");
            Check(0x1114d606,"D9-81-DC-05-00-00");
            Check(0x1114d646,"D9-81-1C-07-00-00");
            Check(0x110e1ba6,"D9-81-C0-0C-00-00");
            Check(0x110e1de6,"D9-81-C4-0C-00-00");
            Check(0x110e1bcc,"8B-89-B4-0C-00-00");
            Check(0x110b3d0f,"8B-80-BC-0C-00-00");
        } catch { handle.Dispose(); throw; }
    }
    void Check(long va,string code) {
        if(BitConverter.ToString(Read(va+Delta,(code.Length+1)/3))!=code)
            throw new InvalidOperationException("Loaded code differs at "+va.ToString("X")+".");
    }
    public void Dispose() { handle.Dispose(); Process.Dispose(); }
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
