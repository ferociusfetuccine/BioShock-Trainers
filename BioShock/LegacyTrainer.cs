using System;
using System.Diagnostics;
using System.Collections.Generic;
using System.Drawing;
using System.IO;
using System.Runtime.InteropServices;
using System.Security.Cryptography;
using System.Windows.Forms;

[assembly: System.Reflection.AssemblyTitle("Legacy Trainer for BioShock: Legacy Edition")]
[assembly: System.Reflection.AssemblyProduct("BioShock Legacy Trainer")]
[assembly: System.Reflection.AssemblyDescription("Standalone single-player campaign trainer for BioShock: Legacy Edition on Steam.")]
[assembly: System.Reflection.AssemblyVersion(LegacyTrainer.Program.Release + ".0")]
[assembly: System.Reflection.AssemblyFileVersion(LegacyTrainer.Program.Release + ".0")]
[assembly: System.Reflection.AssemblyInformationalVersion(LegacyTrainer.Program.Release)]

namespace LegacyTrainer {
    internal static class Program {
        internal const string Release="1.0.0";
        internal const string VersionLabel="v"+Release;
        [STAThread] static void Main() { Application.EnableVisualStyles(); Application.SetCompatibleTextRenderingDefault(false); Application.Run(new TrainerForm()); }
    }
    internal static class InventoryLog {
        static string path = Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "Inventory_Diagnostic.txt");
        public static string LogPath { get { return path; } }
        static readonly object sync=new object();
        public static void Add(string message) { lock(sync) Append(message); }
        static void Append(string message) {
            string line = DateTime.Now.ToString("yyyy-MM-dd HH:mm:ss.fff") + " | " + message + Environment.NewLine;
            try { File.AppendAllText(path, line); }
            catch { try { path=Path.Combine(Path.GetTempPath(), "LegacyTrainer_Inventory_Diagnostic.txt"); File.AppendAllText(path, line); } catch {} }
        }
    }
    // Diagnostic-only catalog. Never used by AmmoSnapshot or any write method.
    internal static class DiscoveryRegistry {
        static readonly Dictionary<string,string> entries = Load();
        static string Key(uint leaf,uint id,uint size,uint index) {
            return leaf.ToString()+"/"+id.ToString()+"/"+size.ToString()+"/"+index.ToString();
        }
        static Dictionary<string,string> Load() {
            var defaults=new Dictionary<string,string>();
            defaults.Add(Key(20106,2119,244,781),"OBSERVED_AMMO Frag Grenade (read-only)");
            defaults.Add(Key(20109,20105,276,15975),"OBSERVED_AMMO Proximity Mine (read-only)");
            defaults.Add(Key(20117,1969,204,630),"OBSERVED_AMMO Pistol Anti-Personnel (read-only)");
            defaults.Add(Key(20108,2119,244,781),"OBSERVED_AMMO Heat-Seeking RPG (read-only)");
            defaults.Add(Key(18739,1969,204,630),"OBSERVED_AMMO Machine Gun Armor-Piercing (read-only)");
            var result=new Dictionary<string,string>(defaults);
            try {
                string path=Path.Combine(AppDomain.CurrentDomain.BaseDirectory,"Ammo_Discovery_Registry.tsv");
                if(!File.Exists(path)) { InventoryLog.Add("Read-only discovery registry absent; built-in entries retained"); return result; }
                foreach(string line in File.ReadAllLines(path)) {
                    if(String.IsNullOrWhiteSpace(line)||line.StartsWith("#")) continue;
                    string[] v=line.Split('\t'); uint leaf,id,size,index;
                    if(v.Length!=6||!UInt32.TryParse(v[0],out leaf)||!UInt32.TryParse(v[1],out id)||!UInt32.TryParse(v[2],out size)||!UInt32.TryParse(v[3],out index)) throw new FormatException("Malformed discovery registry row");
                    if((v[4]!="OBSERVED"&&v[4]!="PROVISIONAL")||String.IsNullOrWhiteSpace(v[5])||v[5].Length>100||v[5].IndexOf('|')>=0) throw new FormatException("Invalid discovery registry status or name");
                    string key=Key(leaf,id,size,index), label=v[4]+"_AMMO "+v[5]+" (read-only)";
                    string prior;
                    if(result.TryGetValue(key,out prior)&&prior!=label) throw new FormatException("Conflicting registry entry: "+key);
                    result[key]=label;
                }
                InventoryLog.Add("Read-only discovery registry loaded: "+result.Count+" entries; no write permissions");
                return result;
            } catch(Exception ex) { InventoryLog.Add("Discovery registry rejected; built-in entries retained: "+ex.Message); return defaults; }
        }
        public static string Find(uint leaf,uint id,uint size,uint index) {
            string value; return entries.TryGetValue(Key(leaf,id,size,index),out value)?value:null;
        }
    }
    // Compiled, build-specific allowlist. External discovery labels never grant write access.
    internal static class RestorationRegistry {
        public const int Count=25;
        public const int SteelBolt=22, IncendiaryBolt=23, TrapBolt=24;
        public static bool Crossbow(int i) { return i>=SteelBolt&&i<=TrapBolt; }
        public const int ElectricGel=17, Alcohol=18, BrassTube=19;
        public const int ExplodingBuck=16;
        public const int ChemicalStart=6, CraftStart=8, QuestChlorophyll=15, QuestEnzyme=20, QuestWater=21;
        public static bool Quest(int i) { return i==QuestChlorophyll||i==QuestEnzyme||i==QuestWater; }
        public static bool Craft(int i) { return (i>=CraftStart&&i<QuestChlorophyll)||i==Alcohol||i==BrassTube; }
        public static bool Chemical(int i) { return (i>=ChemicalStart&&i<CraftStart)||i==ElectricGel; }
        public const int MachineAP=4;
        public const int Film=5;
        public static readonly string[] Names={"Pistol Anti-Personnel","Frag Grenade","Proximity Mine","Heat-Seeking RPG","Machine Gun Armor-Piercing","Camera Film","Napalm","Liquid Nitrogen","Steel Screw","Battery","Empty Hypo","Kerosene","Glue","Shell Casing","Rubber Hose","Chlorophyll (quest; read-only)","Shotgun Exploding Buck","Electrified Gel","Alcohol","Brass Tube","Enzyme Sample (quest; read-only)","Distilled Water (quest; read-only)","Steel-Tip Bolt","Incendiary Bolt","Trap Bolt"};
        static readonly uint[,] Signatures={{20117,1969,204,630},{20106,2119,244,781},{20109,20105,276,15975},{20108,2119,244,781},{18739,1969,204,630},{19131,1968,124,629},{20098,1969,204,630},{20099,1969,204,630},{0,0,0,0},{0,0,0,0},{0,0,0,0},{0,0,0,0},{0,0,0,0},{0,0,0,0},{0,0,0,0},{0,0,0,0},{18744,1969,204,630},{20097,1969,204,630},{0,0,0,0},{0,0,0,0},{0,0,0,0},{0,0,0,0},{20101,1969,204,630},{20103,1969,204,630},{20104,2119,244,781}};
        public static int Match(uint leaf,uint id,uint size,uint index) {
            for(int i=0;i<Count;i++) if(!Craft(i)&&!Quest(i)&&Signatures[i,0]==leaf && Signatures[i,1]==id && Signatures[i,2]==size && Signatures[i,3]==index) return i;
            return -1;
        }
        public static bool HasLeaf(uint leaf) { for(int i=0;i<Count;i++) if(!Craft(i)&&!Quest(i)&&Signatures[i,0]==leaf) return true; return false; }
    }
    // Pure decisions shared by live reconciliation and offline regression.
    internal static class HackRediscoveryPolicy {
        internal enum Values { Unknown, Original, Target, Mixed }
        internal enum Action { Hold, Retire, KeepReady, Reapply, RestoreThenRescan }
        internal static bool ValidFactor(int factor) { return factor==5||factor==20||factor==100; }
        internal static Action Decide(bool retired, bool unique, bool same, Values values) {
            if(retired) return Action.Retire;
            if(!unique||!same) return Action.Hold;
            if(values==Values.Target) return Action.KeepReady;
            if(values==Values.Original) return Action.Reapply;
            if(values==Values.Mixed) return Action.RestoreThenRescan;
            return Action.Hold;
        }
        internal static bool MayApply(int matches,bool addressHeld,bool deferred,bool original,bool contextValid) {
            return matches==1&&!addressHeld&&!deferred&&original&&contextValid;
        }
        internal static bool Consume(bool cancelled,bool complete,bool contextValid,double ageMs) {
            return !cancelled&&complete&&contextValid&&ageMs>=0&&ageMs<=3000;
        }
        internal static Values Classify(float[] current,float[] original,int factor,bool[] attempted) {
            if(!ValidFactor(factor)||current==null||original==null||attempted==null||current.Length!=4||original.Length!=4||attempted.Length!=4) return Values.Unknown;
            int originals=0,targets=0;
            for(int i=0;i<4;i++) {
                if(current[i]==original[i]) originals++;
                else if(attempted[i]&&current[i]==original[i]*factor) targets++;
                else return Values.Unknown;
            }
            return originals==4?Values.Original:targets==4?Values.Target:Values.Mixed;
        }
    }
    internal static class ResearchProgressPolicy {
        static readonly uint[] Standard={25,300,600,1000,1750}, Extended={25,400,800,1200,2000};
        internal static uint Threshold(uint maximum,int level) {
            if(level<1||level>5||(maximum!=1750&&maximum!=2000)) throw new ArgumentOutOfRangeException();
            return (maximum==1750?Standard:Extended)[level-1];
        }
        internal static int Level(uint score,uint maximum) {
            int level=0;
            for(int i=1;i<=5;i++) if(score>=Threshold(maximum,i)) level=i;
            return level;
        }
        internal static int Percent(uint score,uint maximum) {
            if(maximum!=1750&&maximum!=2000) throw new ArgumentOutOfRangeException();
            return (int)(Math.Min(score,maximum)*100UL/maximum);
        }
        internal static string Status(uint score,uint maximum) {
            return score>maximum?"Above cap":score==maximum?"Complete":score==0?"Not started":"In progress";
        }
    }
    internal sealed class NoAmmoAnchorException : InvalidOperationException {
        internal NoAmmoAnchorException() : base("No ammunition anchor") {}
        internal NoAmmoAnchorException(string reason) : base(reason) {}
    }
    internal static class LighthousePolicy {
        internal static bool WaitForGroup(string build,int candidates,bool incomplete,ulong expected,ulong observed) {
            return build=="27327739" && candidates==1 && incomplete && expected!=0 && expected==observed;
        }
        internal static bool ChangedReadback(bool identity,float before,float after,float cap,bool living) {
            return identity&&cap>0f&&cap<=1000f&&before>=0f&&before<cap&&after>=0f&&after<cap
                &&(!living||(before>0f&&after>0f))&&after!=before;
        }
        // Called only after a complete transfer. A matching, living player
        // can take damage in the same frame, including the same damage again.
        internal static bool RecheckHealth(bool identity,float before,float after,float cap) {
            return identity&&cap>0f&&cap<=1000f&&before>0f&&before<cap&&after>0f&&after<cap;
        }
        internal static bool HasProgress(uint[] scores) {
            if(scores==null||scores.Length!=11) return false;
            foreach(uint value in scores) if(value>0) return true;
            return false;
        }
        internal static bool ResetLikely(bool hadProgress,uint[] scores) {
            return hadProgress&&scores!=null&&scores.Length==11&&!HasProgress(scores);
        }
        internal static bool MayBind(bool current,bool connected,int pid,int actual,ulong owner,ulong cash,double age) {
            return current&&connected&&TrainerForm.ScanCurrent(pid,actual,owner,cash,age);
        }
        internal static bool KeepInventoryIntent(bool consent,bool empty,bool possibleReset) {
            return consent&&!empty&&!possibleReset;
        }
        internal static int Delay(int empty) { return empty<=1?5:empty==2?10:20; }
        internal static bool Retry(int consecutive) { return consecutive>0&&consecutive<4; }
    }
    // Scheduling never supplies evidence of eligibility. Every attempt still needs a full sweep.
    internal static class FlowPolicy {
        internal enum Mode { Legacy, Prepare, Confirm, Watch }
        internal static Mode Choose(int stable,bool pending) {
            if(pending) return Mode.Confirm;
            return stable>=2?Mode.Watch:Mode.Prepare;
        }
        internal static int DelaySeconds(bool pending,bool retry,int stable,bool empty,long scanMs) {
            if(pending||retry||stable<2) return 1;
            return empty||scanMs<2500?2:4;
        }
        // Budget work by elapsed time, independent of how fragmented the game's memory is.
        // Longer observed scheduler sleeps allow longer work slices, within a strict ceiling.
        internal static int SliceMs(Mode mode,int lastPauseMs) {
            if(mode==Mode.Legacy) return 0;
            if(mode==Mode.Watch) return Math.Max(4,Math.Min(12,lastPauseMs));
            if(mode==Mode.Confirm) return Math.Max(16,Math.Min(12,lastPauseMs)*2);
            return Math.Max(8,Math.Min(12,lastPauseMs)*2);
        }
        internal static long Millis(long ticks) {
            return (long)(ticks*1000.0/Stopwatch.Frequency);
        }
        // Return the first match in [start,end). Never search the stale tail of a short read.
        internal static int FindWord(uint[] data,int start,int end,uint value) {
            int i=start;
            for(;i<=end-4;i+=4) {
                if(data[i]==value) return i;
                if(data[i+1]==value) return i+1;
                if(data[i+2]==value) return i+2;
                if(data[i+3]==value) return i+3;
            }
            for(;i<end;i++) if(data[i]==value) return i;
            return end;
        }
    }
    internal sealed partial class Game : IDisposable {
        const string OriginalHash = "2DA35071D01CEC27FDA7210D5280252A839DE29DB17F12FCBF4ECE3F96A7C8F3";
        const string UpdatedHash = "18D4543E888DFAC47413B3D78E389D3D52281CD72E98E9FD733B4364B77EE14D";
        public string VerifiedBuild { get; private set; }
        const uint Query = 0x1000, Read = 0x10, Write = 0x20, Operation = 0x8;
        static readonly uint[] Chain06 = {0x40,0x21C,0x3EC,0,0xAF0};
        static readonly uint[] Chain08 = {0x40,0x34C,0x3EC,0,0xAF0};
        static readonly uint[] Chain10 = {0x40,0x7C,0x724,0x450,0xAF0};
        static readonly uint[] Chain09 = {0x40,0x3C,0x724,0x450,0xAF0};
        [DllImport("kernel32.dll", SetLastError=true)] static extern IntPtr OpenProcess(uint access, bool inherit, int pid);
        [DllImport("kernel32.dll", SetLastError=true)] [return: MarshalAs(UnmanagedType.Bool)] static extern bool CloseHandle(IntPtr handle);
        [DllImport("kernel32.dll", SetLastError=true)] [return: MarshalAs(UnmanagedType.Bool)] static extern bool ReadProcessMemory(IntPtr handle, IntPtr address, byte[] bytes, UIntPtr size, out UIntPtr read);
        // Same read API and byte count. A blittable output array avoids a second full-block copy.
        [DllImport("kernel32.dll", EntryPoint="ReadProcessMemory", ExactSpelling=true, SetLastError=true)]
        [return: MarshalAs(UnmanagedType.Bool)]
        static extern bool ReadProcessWords(IntPtr handle,IntPtr address,[Out] uint[] words,UIntPtr bytes,out UIntPtr read);
        [DllImport("kernel32.dll", SetLastError=true)] [return: MarshalAs(UnmanagedType.Bool)] static extern bool WriteProcessMemory(IntPtr handle, IntPtr address, byte[] bytes, UIntPtr size, out UIntPtr written);
        Process process; IntPtr handle; ulong module;
        public bool Connected { get { try { return process != null && handle != IntPtr.Zero && !process.HasExited; } catch { return false; } } }
        public void Attach() {
            Dispose();
            Process[] games = Process.GetProcessesByName("BioshockHD");
            if(games.Length != 1) { foreach(Process p in games) p.Dispose(); throw new InvalidOperationException(games.Length==0?"Start BioShock through Steam first.":"Close duplicate game processes first."); }
            process=games[0];
            try {
                ProcessModule main=process.MainModule;
                string path=main.FileName;
                if(!String.Equals(Path.GetFileName(path),"BioshockHD.exe",StringComparison.OrdinalIgnoreCase)) throw new InvalidOperationException("Unexpected executable.");
                using(FileStream fs=File.OpenRead(path)) {
                    long length=fs.Length;
                    if(length!=26464032L && length!=26464024L) throw new InvalidOperationException("Unsupported executable size ("+length+" bytes); writes blocked.");
                    using(SHA256 sha=SHA256.Create()) {
                        string hash=BitConverter.ToString(sha.ComputeHash(fs)).Replace("-","");
                        if(length==26464032L && hash==OriginalHash) VerifiedBuild="27242374";
                        else if(length==26464024L && hash==UpdatedHash) VerifiedBuild="27327739";
                        else throw new InvalidOperationException("Unsupported size/SHA256 combination; writes blocked.");
                    }
                }
                module=unchecked((ulong)main.BaseAddress.ToInt64());
                if(module==0 || module+0x0189177CUL>UInt32.MaxValue) throw new InvalidOperationException("Unexpected 32-bit module location.");
                handle=OpenProcess(Query|Read,false,process.Id);
                if(handle==IntPtr.Zero) throw new InvalidOperationException("Could not open game for reading (Windows error "+Marshal.GetLastWin32Error()+").");
                if(!Connected) throw new InvalidOperationException("Game closed during connection.");
            } catch { Dispose(); throw; }
        }
        static bool AddressOK(ulong addr) { return addr>=0x10000 && addr<=0xFFFFFFFC && (addr&3)==0; }
        bool Read32(ulong addr, out uint value) {
            value=0; if(!AddressOK(addr)||!Connected) return false;
            byte[] data=new byte[4]; UIntPtr n;
            if(!ReadProcessMemory(handle,new IntPtr((long)addr),data,new UIntPtr(4),out n)||n.ToUInt64()!=4) return false;
            value=BitConverter.ToUInt32(data,0); return true;
        }
        bool Resolve(uint[] offsets,out ulong result) {
            result=0; ulong cursor=module+0x0189177CUL;
            foreach(uint offset in offsets) { uint next; if(!Read32(cursor,out next)||!AddressOK(next)) return false; cursor=(ulong)next+offset; if(!AddressOK(cursor)) return false; }
            result=cursor; return true;
        }
        // Both route families share the same global root. They provide redundant
        // traversal, not independent proof of object identity. Path 11 is not a vote.
        public string PlayerResolution { get; private set; }
        string lastResolutionLog, lastStatProfileLog;
        DateTime lastStatProfileTime;
        void Resolution(string label, string detail) {
            PlayerResolution=label;
            if(detail!=lastResolutionLog) {
                lastResolutionLog=detail;
                InventoryLog.Add("Player resolver | PID "+(process==null?"—":process.Id.ToString())+" | "+detail);
            }
        }
        bool ReadSingle(ulong address,out float value) {
            value=0f; uint bits;
            if(!Read32(address,out bits)) return false;
            value=BitConverter.ToSingle(BitConverter.GetBytes(bits),0);
            return Finite(value);
        }
        bool PlayerCandidate(ulong cash,out int balance) {
            balance=0;
            if(cash<0x10AF0UL||!AddressOK(cash+0x14UL)) return false;
            ulong p=cash-0xAF0UL;
            uint money,limit,adam;
            float hp,hpMax,hpBonus,hpBase,eve,eveMax,eveBonus;
            if(!Read32(cash,out money)||!Read32(cash+4,out limit)||!Read32(cash+8,out adam)) {
                LogStatProfile("Player stat profile | cash=0x"+cash.ToString("X8")+" | money/ADAM read failed"); return false;
            }
            if(money>500||limit!=500||adam>AdamReadSanityLimit) {
                LogStatProfile("Player stat profile | cash=0x"+cash.ToString("X8")+" | money="+money+" limit="+limit+" ADAM="+adam+" | rejected"); return false;
            }
            if(!ReadSingle(p+0x57CUL,out hp)||!ReadSingle(p+0x774UL,out hpMax)
                ||!ReadSingle(p+0x778UL,out hpBonus)||!ReadSingle(p+0x8B8UL,out hpBase)
                ||!ReadSingle(p+0xAFCUL,out eve)||!ReadSingle(p+0xB00UL,out eveMax)
                ||!ReadSingle(p+0xB04UL,out eveBonus)) {
                LogStatProfile("Player stat profile | cash=0x"+cash.ToString("X8")+" | unreadable or nonfinite HP/EVE field"); return false;
            }
            bool hpOK=HealthCapacityValid(p,hpBase,hpBonus,hpMax)&&hp>0f&&hp<=hpMax;
            bool eveOK=EveCapacityValid(p,eveBonus,eveMax)&&eve>=0f&&eve<=eveMax;
            bool normal=hpBase==200f&&CapacityValid(hpBase,hpBonus,hpMax,1000f)&&CapacityValid(35f,eveBonus,eveMax,93f);
            if(!hpOK||!eveOK||!normal) {
                uint lsScore; bool evidence=LittleSisterResearchEvidence(p,out lsScore);
                LogStatProfile("Player stat profile | cash=0x"+cash.ToString("X8")+" | HP="+StatNumber(hp)+" max="+StatNumber(hpMax)+" upgrade="+StatNumber(hpBonus)+" baseField="+StatNumber(hpBase)+" | EVE="+StatNumber(eve)+" max="+StatNumber(eveMax)+" upgrade="+StatNumber(eveBonus)+" | LS identity="+evidence+" score="+lsScore+" | reduced cap="+(hpOK&&DrainStep(hpBase,hpBonus,hpMax))+" | HP valid="+hpOK+" EVE valid="+eveOK+" | "+(hpOK&&eveOK?"validated capacity accepted":"rejected"));
            }
            if(!hpOK||!eveOK) return false;
            balance=(int)money; return true;
        }
        public bool Snapshot(out ulong address,out int balance) {
            address=0; balance=0;
            if(!Connected) return false;
            // Older executable: retain original pair and validation, no untested offsets.
            if(VerifiedBuild!="27327739") {
                ulong a,b; uint value;
                if(!Resolve(Chain06,out a)||!Resolve(Chain09,out b)||a!=b||!Read32(a,out value)||value>500) {
                    Resolution("06 + 09 unavailable", "Original profile: 06/09 agreement or balance failed"); return false;
                }
                address=a; balance=(int)value;
                Resolution("06 + 09 agree", "Original profile: 06/09 agree 0x"+a.ToString("X8")); return true;
            }
            uint[][] routes={Chain06,Chain08,Chain09,Chain10};
            string[] names={"06","08","09","10"};
            var candidates=new Dictionary<ulong,int>();
            var rejected=new HashSet<ulong>();
            var matches=new Dictionary<ulong,List<string>>();
            var details=new List<string>();
            for(int i=0;i<routes.Length;i++) {
                ulong cash; int value;
                if(!Resolve(routes[i],out cash)) { details.Add(names[i]+"=unresolved"); continue; }
                if(!candidates.ContainsKey(cash)&&!rejected.Contains(cash)) {
                    if(PlayerCandidate(cash,out value)) { candidates.Add(cash,0); matches.Add(cash,new List<string>()); }
                    else rejected.Add(cash);
                }
                if(rejected.Contains(cash)) { details.Add(names[i]+"=invalid 0x"+cash.ToString("X8")); continue; }
                candidates[cash]|=i<2?1:2;
                matches[cash].Add(names[i]);
                details.Add(names[i]+"=valid 0x"+cash.ToString("X8"));
            }
            string trace=String.Join(", ",details.ToArray());
            if(candidates.Count!=1) {
                string reason=candidates.Count==0?"No valid player":"Conflicting valid players";
                Resolution(reason,reason+" | "+trace); return false;
            }
            foreach(KeyValuePair<ulong,int> candidate in candidates) {
                if(candidate.Value!=3) { Resolution("One route family only","No cross-family agreement | "+trace); return false; }
                // Repeat the matching routes and structural checks before accepting.
                // Any route that had matched and moved during the snapshot blocks it.
                for(int i=0;i<routes.Length;i++) {
                    if(!matches[candidate.Key].Contains(names[i])) continue;
                    ulong repeat;
                    if(!Resolve(routes[i],out repeat)||repeat!=candidate.Key) { Resolution("Player changed during validation","Route changed | "+trace); return false; }
                }
                int live;
                if(!PlayerCandidate(candidate.Key,out live)) { Resolution("Player changed during validation","Resource checks changed | "+trace); return false; }
                address=candidate.Key; balance=live;
                string agreeing=String.Join(" + ",matches[address].ToArray());
                Resolution(agreeing+" agree","Accepted "+agreeing+" | "+trace); return true;
            }
            return false;
        }
        public bool Set(ulong expectedAddress,int expectedBalance,int amount) {
            if(amount<0||amount>500||!Connected) return false;
            ulong address; int balance;
            if(!Snapshot(out address,out balance)||address!=expectedAddress||balance!=expectedBalance) return false;
            IntPtr writer=OpenProcess(Query|Write|Operation,false,process.Id);
            if(writer==IntPtr.Zero) return false;
            try {
                if(!Snapshot(out address,out balance)||address!=expectedAddress||balance!=expectedBalance) return false;
                UIntPtr count;
                if(!WriteProcessMemory(writer,new IntPtr((long)address),BitConverter.GetBytes(amount),new UIntPtr(4),out count)||count.ToUInt64()!=4) return false;
                return Snapshot(out address,out balance)&&address==expectedAddress&&balance==amount;
            } finally { CloseHandle(writer); }
        }
        // ADAM offset verified only on updated build. The write ceiling is the
        // normal campaign harvest total, not a verified engine capacity.
        public const int AdamWriteLimit=3360;
        const uint AdamReadSanityLimit=10000;
        internal sealed class AdamState {
            public ulong MoneyAddress, Address;
            public int Current;
            public bool Same(AdamState other) { return other!=null && MoneyAddress==other.MoneyAddress && Address==other.Address; }
        }
        internal enum AdamResult { Verified, Recheck, Stop }
        public bool AdamSnapshot(out AdamState state) {
            string why;
            return ReadAdam(out state,out why)==AdamResult.Verified;
        }
        internal AdamResult ReadAdam(out AdamState state,out string why) {
            state=null;
            if(VerifiedBuild!="27327739") { why="unsupported game build"; return AdamResult.Stop; }
            ulong cash, check; int balance, unused; uint limit, current, repeat;
            if(!Snapshot(out cash,out balance)) { why="player unavailable"; return AdamResult.Recheck; }
            if(!Read32(cash+4,out limit)) { why="balance limit unavailable"; return AdamResult.Recheck; }
            if(limit!=500) { why="unexpected balance limit"; return AdamResult.Stop; }
            if(!Read32(cash+8,out current)) { why="balance unavailable"; return AdamResult.Recheck; }
            if(current>AdamReadSanityLimit) { why="balance out of range"; return AdamResult.Stop; }
            if(!Snapshot(out check,out unused)) { why="player unavailable during repeat"; return AdamResult.Recheck; }
            if(check!=cash) { why="player changed during repeat"; return AdamResult.Stop; }
            if(!Read32(cash+8,out repeat)) { why="repeat balance unavailable"; return AdamResult.Recheck; }
            if(repeat>AdamReadSanityLimit) { why="repeat balance out of range"; return AdamResult.Stop; }
            if(repeat!=current) { why="balance changed during read "+current+" -> "+repeat; return AdamResult.Recheck; }
            state=new AdamState { MoneyAddress=cash, Address=cash+8, Current=(int)current };
            why=null; return AdamResult.Verified;
        }
        // A recheck ends this tick. Never retry a transfer from a cached value.
        internal static AdamResult CheckAdamTransfer(AdamState expected,AdamState live,int amount,bool floor,bool after,out string why) {
            if(expected==null||!expected.Same(live)||live.Address!=live.MoneyAddress+8) {
                why="player or ADAM address changed"; return AdamResult.Stop;
            }
            if(amount<0||amount>AdamWriteLimit||(floor&&amount==0)||live.Current<0||live.Current>AdamReadSanityLimit) {
                why="invalid ADAM target or balance"; return AdamResult.Stop;
            }
            if(after) {
                if(live.Current==amount||(floor&&live.Current>amount)) { why=null; return AdamResult.Verified; }
                why="readback="+live.Current+" target="+amount;
            } else {
                if(expected.Current==live.Current) { why=null; return AdamResult.Verified; }
                why="balance changed before write "+expected.Current+" -> "+live.Current;
            }
            return floor?AdamResult.Recheck:AdamResult.Stop;
        }
        AdamResult ValidateAdam(AdamState expected,int amount,bool floor,bool after,out AdamState live,out string why) {
            AdamResult result=ReadAdam(out live,out why);
            if(result!=AdamResult.Verified) {
                why=(after?"after write, ":"before write, ")+why;
                return result;
            }
            return CheckAdamTransfer(expected,live,amount,floor,after,out why);
        }
        internal AdamResult SetAdam(AdamState expected,int amount,bool floor,out AdamState live,out string why) {
            AdamResult result=ValidateAdam(expected,amount,floor,false,out live,out why);
            if(result!=AdamResult.Verified) return result;
            if(live.Current==amount||(floor&&live.Current>amount)) return AdamResult.Verified;
            IntPtr writer=OpenProcess(Query|Write|Operation,false,process.Id);
            if(writer==IntPtr.Zero) { why="write handle unavailable"; return AdamResult.Stop; }
            try {
                result=ValidateAdam(expected,amount,floor,false,out live,out why);
                if(result!=AdamResult.Verified) return result;
                UIntPtr count;
                if(!WriteProcessMemory(writer,new IntPtr((long)live.Address),BitConverter.GetBytes(amount),new UIntPtr(4),out count)||count.ToUInt64()!=4) {
                    why="write failed or incomplete"; return AdamResult.Stop;
                }
            } finally { CloseHandle(writer); }
            result=ValidateAdam(expected,amount,floor,true,out live,out why);
            if(result!=AdamResult.Verified) return result;
            return ValidateAdam(expected,amount,floor,true,out live,out why);
        }
        static bool Finite(float value) { return !Single.IsNaN(value)&&!Single.IsInfinity(value); }
        static bool CapacityValid(float baseValue,float bonus,float capacity,float sanityMax) {
            return Finite(baseValue)&&Finite(bonus)&&Finite(capacity)&&baseValue>0f&&bonus>=0f
                &&capacity>=baseValue&&capacity<=sanityMax&&Math.Abs(capacity-(baseValue+bonus))<=0.0001f;
        }
        static string StatNumber(float value) { return value.ToString("R",System.Globalization.CultureInfo.InvariantCulture); }
        void LogStatProfile(string detail) {
            // Avoid logging each poll while current health/EVE changes.
            DateTime now=DateTime.UtcNow;
            if(detail!=lastStatProfileLog&&(now-lastStatProfileTime).TotalSeconds>=2) {
                lastStatProfileLog=detail; lastStatProfileTime=now; InventoryLog.Add(detail);
            }
        }
        // Game source applies separate MaxHealth_Bonus, MaxHealth_PercentBonus,
        // and MaxBioAmmo_Bonus modifiers after the purchase-upgrade term.
        // The fallback is limited to positive adjustments on a player with
        // independently validated research arrays and a Little Sister rank.
        // These ceilings are provisional trainer sanity limits, not game caps.
        static bool PositiveCapacityAdjustment(float baseValue,float bonus,float capacity,float ceiling) {
            return Finite(baseValue)&&Finite(bonus)&&Finite(capacity)&&baseValue>0f&&bonus>=0f
                &&capacity>=baseValue&&capacity<=ceiling&&capacity+0.0001f>=baseValue+bonus;
        }
        // Observed 427.5 -> 405 with base 200, purchased bonus 210 and LS 2000.
        // Additional 22.5 steps are inferred. Never calculate or write a replacement cap.
        // Match the step only. Keep the exact live cap for confirmation and restoration.
        // The game reported 382.499969 instead of 382.5 on the second reduction.
        internal static int DrainIndex(float capacity) {
            if(!Finite(capacity)) return 0;
            for(int n=1;n<=19;n++) if(Math.Abs(capacity-22.5f*n)<=0.0001f) return n;
            return 0;
        }
        internal static bool DrainStep(float baseField,float bonus,float capacity) {
            if(baseField!=200f||bonus!=210f) return false;
            int index=DrainIndex(capacity);
            return index>=1&&index<=18;
        }
        internal static bool DrainEvidence(string build,float baseField,float bonus,float capacity,bool validated,uint score) {
            return build=="27327739"&&validated&&score==2000&&DrainStep(baseField,bonus,capacity);
        }
        bool HealthCapacityValid(ulong player,float baseField,float bonus,float capacity) {
            if(baseField!=200f) return false;
            if(CapacityValid(baseField,bonus,capacity,1000f)) return true;
            uint score;
            if(PositiveCapacityAdjustment(baseField,bonus,capacity,1000f)) return LittleSisterResearchEvidence(player,out score);
            if(!DrainStep(baseField,bonus,capacity)) return false;
            bool validated=LittleSisterResearchEvidence(player,out score);
            return DrainEvidence(VerifiedBuild,baseField,bonus,capacity,validated,score);
        }
        bool EveCapacityValid(ulong player,float bonus,float capacity) {
            if(CapacityValid(35f,bonus,capacity,93f)) return true;
            uint score;
            return PositiveCapacityAdjustment(35f,bonus,capacity,200f)&&LittleSisterResearchEvidence(player,out score);
        }
        internal sealed class EveState {
            public ulong MoneyAddress, Address;
            public float Current, Capacity;
            public float Bonus;
            public bool Upgrade(EveState other) {
                return other!=null&&MoneyAddress==other.MoneyAddress&&Address==other.Address
                    &&Bonus>=0&&other.Bonus-Bonus==6f&&other.Capacity-Capacity==6f;
            }
            public bool Same(EveState other) { return other!=null && MoneyAddress==other.MoneyAddress && Address==other.Address && Capacity==other.Capacity && Bonus==other.Bonus; }
        }
        public bool EveSnapshot(out EveState state) {
            state=null;
            // EVE discovery and persistence were tested on build 27327739 only.
            if(VerifiedBuild!="27327739") return false;
            ulong cash, check; int balance, unused; uint currentBits, capacityBits, bonusBits, moneyLimit, capRepeat, bonusRepeat;
            if(!Snapshot(out cash,out balance)||!Read32(cash+4,out moneyLimit)||moneyLimit!=500
                ||!Read32(cash+0xCUL,out currentBits)||!Read32(cash+0x10UL,out capacityBits)
                ||!Read32(cash+0x14UL,out bonusBits)) return false;
            float current=BitConverter.ToSingle(BitConverter.GetBytes(currentBits),0);
            float capacity=BitConverter.ToSingle(BitConverter.GetBytes(capacityBits),0);
            float bonus=BitConverter.ToSingle(BitConverter.GetBytes(bonusBits),0);
            // The first upgrade changed capacity 35 -> 41 and bonus 0 -> 6.
            // Research can add a separate modifier; verify its owner and rank.
            if(!EveCapacityValid(cash-0xAF0UL,bonus,capacity)||!Finite(current)||current<0f||current>capacity) return false;
            if(!Snapshot(out check,out unused)||check!=cash
                ||!Read32(cash+0x10UL,out capRepeat)||capRepeat!=capacityBits
                ||!Read32(cash+0x14UL,out bonusRepeat)||bonusRepeat!=bonusBits) return false;
            state=new EveState { MoneyAddress=cash, Address=cash+0xCUL, Current=current, Capacity=capacity, Bonus=bonus };
            return true;
        }
        public bool RestoreEve(EveState expected,out bool deferred) {
            deferred=false;
            EveState live;
            InventoryLog.Add("EVE RESTORE ATTEMPT | observed="+(expected==null?"null":expected.Current.ToString("R"))+" | capacity="+(expected==null?"null":expected.Capacity.ToString("R")));
            if(expected==null||!EveSnapshot(out live)||!expected.Same(live)) { InventoryLog.Add("EVE RESTORE REJECTED | snapshot or identity changed"); return false; }
                if(live.Current!=expected.Current) { deferred=true; InventoryLog.Add("EVE RESTORE DEFERRED | current value changed before write; no write"); return true; }
            if(live.Current>=live.Capacity) return true;
            IntPtr writer=OpenProcess(Query|Write|Operation,false,process.Id);
            if(writer==IntPtr.Zero) { InventoryLog.Add("EVE RESTORE FAILED | write handle unavailable"); return false; }
            try {
                if(!EveSnapshot(out live)||!expected.Same(live)) { InventoryLog.Add("EVE RESTORE REJECTED | snapshot or identity changed"); return false; }
                if(live.Current!=expected.Current) { deferred=true; InventoryLog.Add("EVE RESTORE DEFERRED | current value changed before write; no write"); return true; }
                UIntPtr count;
                if(!WriteProcessMemory(writer,new IntPtr((long)live.Address),BitConverter.GetBytes(live.Capacity),new UIntPtr(4),out count)||count.ToUInt64()!=4) { InventoryLog.Add("EVE RESTORE FAILED | write API or byte count"); return false; }
                bool same=EveSnapshot(out live)&&expected.Same(live);
                if(same&&LighthousePolicy.ChangedReadback(same,expected.Current,live.Current,live.Capacity,false)) {
                    deferred=true;
                    InventoryLog.Add("EVE READBACK CHANGED | before="+expected.Current+" | now="+live.Current+" | target="+live.Capacity+" | revalidate next tick");
                    return true;
                }
                bool verified=same&&live.Current==live.Capacity;
                InventoryLog.Add("EVE RESTORE "+(verified?"VERIFIED":"FAILED")+" | readback="+(live==null?"unavailable":live.Current.ToString("R"))); return verified;
            } finally { CloseHandle(writer); }
        }
        internal sealed class HealthState {
            public ulong MoneyAddress, Address;
            public float Current, Capacity;
            public float Bonus;
            public bool Same(HealthState other) { return other!=null && MoneyAddress==other.MoneyAddress && Address==other.Address && Capacity==other.Capacity && Bonus==other.Bonus; }
            public bool Upgrade(HealthState other) {
                return other!=null&&MoneyAddress==other.MoneyAddress&&Address==other.Address
                    &&Bonus>=0&&other.Bonus-Bonus==35f&&other.Capacity-Capacity==35f
                    &&Capacity>=200f+Bonus&&other.Capacity>=200f+other.Bonus;
            }
            public bool ReturnedToFull(HealthState other) {
                return other!=null&&MoneyAddress==other.MoneyAddress&&Address==other.Address&&Bonus==other.Bonus
                    &&Game.DrainStep(200f,Bonus,Capacity)&&other.Capacity==450f;
            }
            public bool NextDrain(HealthState other) {
                return other!=null&&MoneyAddress==other.MoneyAddress&&Address==other.Address&&Bonus==other.Bonus
                    &&Game.DrainStep(200f,other.Bonus,other.Capacity)&&Game.DrainIndex(Capacity)==Game.DrainIndex(other.Capacity)+1;
            }
        }
        public bool HealthSnapshot(out HealthState state) {
            state=null;
            if(VerifiedBuild!="27327739") return false;
            ulong cash, check; int balance, unused; uint moneyLimit, currentBits, cap01Bits, cap02Bits, bonusBits, capRepeat, baseRepeat, bonusRepeat;
            if(!Snapshot(out cash,out balance)||cash<0xAF0UL+0x10000UL||!Read32(cash+4,out moneyLimit)||moneyLimit!=500) return false;
            ulong player=cash-0xAF0UL;
            if(!Read32(player+0x57CUL,out currentBits)||!Read32(player+0x774UL,out cap01Bits)
                ||!Read32(player+0x778UL,out bonusBits)||!Read32(player+0x8B8UL,out cap02Bits)) return false;
            float current=BitConverter.ToSingle(BitConverter.GetBytes(currentBits),0);
            float cap01=BitConverter.ToSingle(BitConverter.GetBytes(cap01Bits),0);
            float cap02=BitConverter.ToSingle(BitConverter.GetBytes(cap02Bits),0);
            float bonus=BitConverter.ToSingle(BitConverter.GetBytes(bonusBits),0);
            // 200 and 235 were observed; later capacities are provisional.
            // 1000 is a trainer sanity bound, not a game maximum.
            // Capacity and bonus fields are read-only; restore living player HP only.
            if(!HealthCapacityValid(player,cap02,bonus,cap01)||!Finite(current)||current<=0f||current>cap01) return false;
            if(!Snapshot(out check,out unused)||check!=cash
                ||!Read32(player+0x774UL,out capRepeat)||capRepeat!=cap01Bits
                ||!Read32(player+0x778UL,out bonusRepeat)||bonusRepeat!=bonusBits
                ||!Read32(player+0x8B8UL,out baseRepeat)||baseRepeat!=cap02Bits) return false;
            state=new HealthState { MoneyAddress=cash, Address=player+0x57CUL, Current=current, Capacity=cap01, Bonus=bonus };
            return true;
        }
        public bool RestoreHealth(HealthState expected,out bool deferred) {
            deferred=false;
            HealthState live;
            InventoryLog.Add("HEALTH RESTORE ATTEMPT | observed="+(expected==null?"null":expected.Current.ToString("R"))+" | capacity="+(expected==null?"null":expected.Capacity.ToString("R")));
            if(expected==null||!HealthSnapshot(out live)||!expected.Same(live)) { InventoryLog.Add("HEALTH RESTORE REJECTED | snapshot or identity changed"); return false; }
                if(live.Current!=expected.Current) { deferred=true; InventoryLog.Add("HEALTH RESTORE DEFERRED | current value changed before write; no write"); return true; }
            if(live.Current>=live.Capacity) return true;
            IntPtr writer=OpenProcess(Query|Write|Operation,false,process.Id);
            if(writer==IntPtr.Zero) { InventoryLog.Add("HEALTH RESTORE FAILED | write handle unavailable"); return false; }
            try {
                if(!HealthSnapshot(out live)||!expected.Same(live)) { InventoryLog.Add("HEALTH RESTORE REJECTED | snapshot or identity changed"); return false; }
                if(live.Current!=expected.Current) { deferred=true; InventoryLog.Add("HEALTH RESTORE DEFERRED | current value changed before write; no write"); return true; }
                UIntPtr count;
                if(!WriteProcessMemory(writer,new IntPtr((long)live.Address),BitConverter.GetBytes(live.Capacity),new UIntPtr(4),out count)||count.ToUInt64()!=4) { InventoryLog.Add("HEALTH RESTORE FAILED | write API or byte count"); return false; }
                bool same=HealthSnapshot(out live)&&expected.Same(live);
                if(!same) { InventoryLog.Add("HEALTH RESTORE FAILED | readback unavailable or player, capacity or bonus changed"); return false; }
                if(LighthousePolicy.RecheckHealth(same,expected.Current,live.Current,live.Capacity)) {
                    deferred=true;
                    string kind=expected.Current==live.Current?"UNCHANGED":"CHANGED";
                    InventoryLog.Add("HEALTH READBACK "+kind+" | before="+expected.Current.ToString("R")+" | now="+live.Current.ToString("R")+" | target="+live.Capacity+" | revalidate next tick");
                    return true;
                }
                bool verified=live.Current==live.Capacity;
                InventoryLog.Add("HEALTH RESTORE "+(verified?"VERIFIED":"FAILED")+" | readback="+live.Current.ToString("R")); return verified;
            } finally { CloseHandle(writer); }
        }
        // Native x64 layout; this application is built /platform:x64.
        [StructLayout(LayoutKind.Sequential)] struct RegionInfo {
            public IntPtr BaseAddress, AllocationBase;
            public uint AllocationProtect, PartitionAndPadding;
            public UIntPtr RegionSize;
            public uint State, Protect, Type, Padding;
        }
        [DllImport("kernel32.dll", SetLastError=true)] static extern UIntPtr VirtualQueryEx(IntPtr h, IntPtr address, out RegionInfo info, UIntPtr length);
        internal sealed class AmmoState {
            public ulong MoneyAddress, Inventory, Standard, Piercing, Machine, MachineAnti, Buck, Electric, Tool;
            public uint[] SlotKeys;
            public int StandardQty, PiercingQty, MachineQty, MachineAntiQty, BuckQty, ElectricQty, ToolQty, Slots;
            public readonly ulong[] Extra=new ulong[RestorationRegistry.Count];
            public readonly int[] ExtraQty=new int[RestorationRegistry.Count];
            public bool SameExtra(AmmoState other) { if(other==null) return false; for(int i=0;i<RestorationRegistry.Film;i++) if(Extra[i]!=other.Extra[i]) return false; return Extra[RestorationRegistry.ExplodingBuck]==other.Extra[RestorationRegistry.ExplodingBuck]; }
            public bool SameExtraCounts(AmmoState other) { if(!SameExtra(other)) return false; for(int i=0;i<Extra.Length;i++) if(Extra[i]!=other.Extra[i]||ExtraQty[i]!=other.ExtraQty[i]) return false; return true; }
            public bool SameOrAdded(AmmoState other) {
                if(other==null||MoneyAddress!=other.MoneyAddress||Inventory!=other.Inventory) return false;
                ulong[] old={Standard,Piercing,Machine,MachineAnti,Buck,Electric};
                ulong[] now={other.Standard,other.Piercing,other.Machine,other.MachineAnti,other.Buck,other.Electric};
                for(int i=0;i<old.Length;i++) if(old[i]!=0&&old[i]!=now[i]) return false;
                for(int i=0;i<RestorationRegistry.Film;i++) if(Extra[i]!=0&&Extra[i]!=other.Extra[i]) return false;
                int e=RestorationRegistry.ExplodingBuck; return Extra[e]==0||Extra[e]==other.Extra[e];
            }
            public bool SameTool(AmmoState other) { return Same(other) && Tool!=0 && Tool==other.Tool; }
            public bool HasPistol { get { return (AmmoProgression.Groups(this,1)&1)!=0; } }
            public bool Same(AmmoState other) { return other!=null && MoneyAddress==other.MoneyAddress && Inventory==other.Inventory && Standard==other.Standard && Piercing==other.Piercing && Machine==other.Machine && MachineAnti==other.MachineAnti && Buck==other.Buck && Electric==other.Electric && SameExtra(other); }
        }
        bool IsAmmo(ulong item, out uint leaf) {
            leaf=0; uint cls,parent,ancestor,id,size,index;
            return AddressOK(item) && Read32(item+0x50,out cls) && AddressOK(cls)
                && Read32((ulong)cls+0x40,out parent) && AddressOK(parent)
                && Read32((ulong)parent+0x40,out ancestor) && AddressOK(ancestor)
                && Read32((ulong)ancestor+0x28,out id) && id==1969
                && Read32((ulong)ancestor+0x60,out size) && size==204
                && Read32((ulong)ancestor+4,out index) && index==630
                && Read32((ulong)cls+0x28,out leaf);
        }
        // Returns -1 for non-allowlisted items. A known leaf with a mismatched
        // ancestry is not accepted as ammunition by the restoration registry.
        int ExtraAmmoIndex(ulong item) {
            uint cls,leaf,parent,ancestor,id,size,index;
            if(VerifiedBuild!="27327739"||!AddressOK(item)||!Read32(item+0x50,out cls)||!AddressOK(cls)
                ||!Read32((ulong)cls+0x28,out leaf)
                ||!Read32((ulong)cls+0x40,out parent)||!AddressOK(parent)
                ||!Read32((ulong)parent+0x40,out ancestor)||!AddressOK(ancestor)
                ||!Read32((ulong)ancestor+0x28,out id)||!Read32((ulong)ancestor+0x60,out size)||!Read32((ulong)ancestor+4,out index)) return -1;
            int known=RestorationRegistry.Match(leaf,id,size,index);
            if(known>=0) {
                if(RestorationRegistry.Crossbow(known)) {
                    uint kind;
                    if(!Read32(item+0x28,out kind)||kind!=2075) return -1;
                    string name=DiscoveryClassIdentity(item,cls,parent,ancestor);
                    string expected=known==RestorationRegistry.SteelBolt?"Crossbow_Bolt#0/ProjectileAmmo#0/Ammunition#0":known==RestorationRegistry.IncendiaryBolt?"Crossbow_SuperHeatedBolt#0/ProjectileAmmo#0/Ammunition#0":"Crossbow_TrapBolt#0/Crossbow_Bolt#0/ProjectileAmmo#0";
                    if(!String.Equals(name,expected,StringComparison.Ordinal)) return -1;
                }
                return known;
            }
            if(id!=1968||size!=124||index!=629||!HasCraftNames) return -1;
            string key,baseName,detail;
            if(!CraftNameIdentity(item,out key,out baseName,out detail)) return -1;
            int mapped;
            return craftNames.TryGetValue(key,out mapped)?mapped:-1;
        }

        // Name-table layout recovered from exact build 27327739 executable:
        // 0x7003E0 FName -> FString reads module+0x1897F14, [array+id*4], entry+0x10 UTF-16.
        // 0x6FCC40 initializes entry index at +0, flags +4/+8, hash next +0xC.
        // 0x7004A0 uses count +4 and capacity +8. Never invokes game code.
        const ulong NameTableRva=0x1897F14UL;
        // Exact identities confirmed in v0.5.10c/d diagnostics. No session IDs,
        // cached addresses, external configuration or slot order grant write access.
        static readonly Dictionary<string,int> craftNames=new Dictionary<string,int>(StringComparer.Ordinal) {
            {"SteelScrewComponent#0/CraftingComponent#0/Collectable#0",8},
            {"BatteryComponent#0/CraftingComponent#0/Collectable#0",9},
            {"EmptyHypoComponent#0/CraftingComponent#0/Collectable#0",10},
            {"KeroseneComponent#0/CraftingComponent#0/Collectable#0",11},
            {"GlueComponent#0/CraftingComponent#0/Collectable#0",12},
            {"ShellCasingComponent#0/CraftingComponent#0/Collectable#0",13},
            {"RubberHoseComponent#0/CraftingComponent#0/Collectable#0",14},
            {"ChlorophyllSolutionComponent#0/CraftingComponent#0/Collectable#0",15},
            {"AlcoholComponent#0/CraftingComponent#0/Collectable#0",18},
            {"BrassTubeComponent#0/CraftingComponent#0/Collectable#0",19},
            {"EnzymeSampleComponent#0/CraftingComponent#0/Collectable#0",20},
            {"DistilledWaterComponent#0/CraftingComponent#0/Collectable#0",21}
        };
        public bool HasCraftNames { get { return VerifiedBuild=="27327739" && Connected; } }
        bool ReadEngineName(uint id,out string name) {
            name=null; uint table,count,capacity,entry,again,tableAgain,countAgain,capacityAgain;
            ulong h=module+NameTableRva;
            if(VerifiedBuild!="27327739"||!Connected||!Read32(h,out table)||!AddressOK(table)
                ||!Read32(h+4,out count)||!Read32(h+8,out capacity)||count==0||count>capacity||capacity>2000000||id>=count
                ||!Read32((ulong)table+4UL*id,out entry)||!AddressOK(entry)) return false;
            byte[] bytes,repeat;
            if(!ResearchRead(entry,208,out bytes)||RWord(bytes,0)!=id) return false;
            int n=0;
            while(n<96&&BitConverter.ToUInt16(bytes,16+2*n)!=0) n++;
            if(n==0||n==96) return false;
            string value=System.Text.Encoding.Unicode.GetString(bytes,16,2*n);
            foreach(char c in value) if(!((c>='A'&&c<='Z')||(c>='a'&&c<='z')||(c>='0'&&c<='9')||c=='_'||c=='-'||c=='.')) return false;
            // Recheck only meaningful bytes, not unrelated trailing allocation data.
            if(!ResearchRead(entry,16+2*(n+1),out repeat)||RWord(repeat,0)!=id) return false;
            for(int i=16;i<repeat.Length;i++) if(bytes[i]!=repeat[i]) return false;
            if(!Read32(h,out tableAgain)||!Read32(h+4,out countAgain)||!Read32(h+8,out capacityAgain)
                ||tableAgain!=table||countAgain!=count||capacityAgain!=capacity
                ||!Read32((ulong)table+4UL*id,out again)||again!=entry) return false;
            name=value; return true;
        }
        bool ReadObjectEngineName(uint obj,out string identity,out string baseName) {
            identity=null; baseName=null; uint id,num,a,b;
            if(!AddressOK(obj)||!Read32((ulong)obj+0x28,out id)||!Read32((ulong)obj+0x2C,out num)||num>1000000
                ||!ReadEngineName(id,out baseName)||baseName=="None"
                ||!Read32((ulong)obj+0x28,out a)||a!=id||!Read32((ulong)obj+0x2C,out b)||b!=num) return false;
            identity=baseName+"#"+num; return true;
        }
        string DiscoveryClassIdentity(ulong item,uint cls,uint parent,uint ancestor) {
            string leafName,parentName,ancestorName,unused; uint a,b,c;
            if(!ReadObjectEngineName(cls,out leafName,out unused)||!ReadObjectEngineName(parent,out parentName,out unused)||!ReadObjectEngineName(ancestor,out ancestorName,out unused)) return "name-unverified";
            if(!Read32(item+0x50,out a)||a!=cls||!Read32((ulong)cls+0x40,out b)||b!=parent||!Read32((ulong)parent+0x40,out c)||c!=ancestor) return "name-unverified";
            return leafName+"/"+parentName+"/"+ancestorName;
        }
        bool CraftNameIdentity(ulong item,out string key,out string baseName,out string detail) {
            key=null; baseName=null; detail="name-unverified";
            uint kind,cls,parent,ancestor,id,size,index,a,b,c;
            if(!AddressOK(item)||!Read32(item+0x28,out kind)||kind!=2075||!Read32(item+0x50,out cls)||!AddressOK(cls)
                ||!Read32((ulong)cls+0x40,out parent)||!AddressOK(parent)||!Read32((ulong)parent+0x40,out ancestor)||!AddressOK(ancestor)
                ||!Read32((ulong)ancestor+0x28,out id)||id!=1968||!Read32((ulong)ancestor+0x60,out size)||size!=124
                ||!Read32((ulong)ancestor+4,out index)||index!=629) return false;
            string leafName,parentName,ancestorName,parentBase,ancestorBase;
            if(!ReadObjectEngineName(cls,out leafName,out baseName)||!ReadObjectEngineName(parent,out parentName,out parentBase)
                ||!ReadObjectEngineName(ancestor,out ancestorName,out ancestorBase)) return false;
            detail=leafName+"/"+parentName+"/"+ancestorName;
            // ShockGame.U declares CraftingComponent extends Collectable. The names
            // corroborate the numeric ancestry; Film has a different direct parent.
            if(!String.Equals(parentBase,"CraftingComponent",StringComparison.OrdinalIgnoreCase)
                ||!String.Equals(ancestorBase,"Collectable",StringComparison.OrdinalIgnoreCase)) return false;
            if(!Read32(item+0x50,out a)||a!=cls||!Read32((ulong)cls+0x40,out b)||b!=parent||!Read32((ulong)parent+0x40,out c)||c!=ancestor) return false;
            key=leafName+"/"+parentName+"/"+ancestorName; detail=key; return true;
        }
        bool IsAutoHackTool(ulong item) {
            uint cls,parent,ancestor,leaf,id,size,index;
            return VerifiedBuild=="27327739" && AddressOK(item) && Read32(item+0x50,out cls) && AddressOK(cls)
                && Read32((ulong)cls+0x28,out leaf) && leaf==1979
                && Read32((ulong)cls+0x40,out parent) && AddressOK(parent)
                && Read32((ulong)parent+0x40,out ancestor) && AddressOK(ancestor)
                && Read32((ulong)ancestor+0x28,out id) && id==1023
                && Read32((ulong)ancestor+0x60,out size) && size==124
                && Read32((ulong)ancestor+4,out index) && index==611;
        }
        // Fourteen positions are observed in this build. Extension is bounded,
        // structural and read-only until the normal exact item allowlist matches.
        // Neither the ordinary prefix nor the guarded 48-position ceiling proves allocation length.
        int AmmoSlots { get { return VerifiedBuild=="27327739" ? 14 : 4; } }
        bool PlausibleInventoryEntry(uint item) {
            uint kind,cls,leaf,parent,ancestor,id,size,index,q;
            return AddressOK(item)&&Read32((ulong)item+0x28,out kind)&&kind==2075
                &&Read32((ulong)item+0x50,out cls)&&AddressOK(cls)
                &&Read32((ulong)cls+0x28,out leaf)&&leaf>0
                &&Read32((ulong)cls+0x40,out parent)&&AddressOK(parent)
                &&Read32((ulong)parent+0x40,out ancestor)&&AddressOK(ancestor)
                &&Read32((ulong)ancestor+0x28,out id)&&id>0
                &&Read32((ulong)ancestor+0x60,out size)&&size>0&&size<=65536
                &&Read32((ulong)ancestor+4,out index)&&index>0
                &&Read32((ulong)item+0x54,out q)&&q<=10000;
        }
        // Exact known trailing consumables corroborate a sparse or extended window.
        // This is a conservative heuristic, not proof of the game allocation size.
        bool TailConsumable(uint item,uint expectedLeaf) {
            uint kind,cls,leaf,parent,ancestor,id,size,index;
            return PlausibleInventoryEntry(item)&&Read32((ulong)item+0x28,out kind)&&kind==2075
                &&Read32((ulong)item+0x50,out cls)&&Read32((ulong)cls+0x28,out leaf)&&leaf==expectedLeaf
                &&Read32((ulong)cls+0x40,out parent)&&Read32((ulong)parent+0x40,out ancestor)
                &&Read32((ulong)ancestor+0x28,out id)&&id==1987
                &&Read32((ulong)ancestor+0x60,out size)&&size==124
                &&Read32((ulong)ancestor+4,out index)&&index==648;
        }
        bool KnownInventoryTail(List<uint> items) {
            int n=items.Count;
            return n>=3&&TailConsumable(items[n-3],4138)&&TailConsumable(items[n-2],18418)
                &&PlausibleInventoryEntry(items[n-1])&&IsAutoHackTool(items[n-1]);
        }
        bool InventoryWindow(ulong inventory,out List<uint> pointers) {
            pointers=new List<uint>();
            for(int i=0;i<AmmoSlots;i++) {
                uint item;
                if(!Read32(inventory+0x44UL+(ulong)i*4,out item))
                    return InventoryReject("Inventory base slot unreadable: "+i);
                pointers.Add(item);
            }
            if(VerifiedBuild!="27327739") return true;
            var seen=new HashSet<uint>();
            int firstGap=-1;
            bool suffix=false, baseGap=false, extendedNonzero=false;
            // A zero in the base window is an empty position, NOT a bad object.
            // The recorded slot-11 Spider Splicer Organ removal left a hole while
            // the exact trailing consumables still corroborated all 35 positions.
            for(int i=0;i<pointers.Count;i++) {
                uint item=pointers[i];
                if(item==0) { if(firstGap<0) firstGap=i; baseGap=true; continue; }
                if(!seen.Add(item)) return InventoryReject("Duplicate inventory base pointer at slot "+i);
                if(!PlausibleInventoryEntry(item)) return InventoryReject("Invalid nonzero inventory base entry at slot "+i+" pointer=0x"+item.ToString("X8"));
                if(firstGap>=0) suffix=true;
            }
            for(int i=AmmoSlots;i<=48;i++) {
                uint next;
                if(!Read32(inventory+0x44UL+(ulong)i*4,out next)) {
                    if(pointers.Count>32||suffix||baseGap) return InventoryReject("Sparse/extended inventory slot unreadable: "+i);
                    break;
                }
                if(next==0) {
                    if(KnownInventoryTail(pointers)) {
                        // Re-read the terminator: a concurrent insertion must not validate.
                        uint again;
                        if(!Read32(inventory+0x44UL+(ulong)i*4,out again)||again!=0)
                            return InventoryReject("Inventory tail terminator changed at slot "+i);
                        return true;
                    }
                    if(firstGap<0) firstGap=pointers.Count;
                    if(i==48) break;
                    pointers.Add(0);
                    continue;
                }
                if(i==48||!seen.Add(next)||!PlausibleInventoryEntry(next)) {
                    // Never silently downgrade a sparse base or accept an invalid suffix.
                    if(suffix||firstGap<0||baseGap) return InventoryReject("Invalid, duplicate or out-of-bound inventory suffix at slot "+i+" pointer=0x"+next.ToString("X8"));
                    break;
                }
                extendedNonzero=true;
                if(firstGap>=0) suffix=true;
                pointers.Add(next);
            }
            // A sparse base with no additional objects can retain only its original
            // bounded positions; any extended sparse suffix requires exact tail proof.
            if(baseGap) {
                if(extendedNonzero) return InventoryReject("Sparse inventory suffix lacks exact trailing consumables and zero terminator; first gap="+firstGap);
                pointers.RemoveRange(AmmoSlots,pointers.Count-AmmoSlots);
                return true;
            }
            if(suffix) return InventoryReject("Sparse inventory suffix lacks corroborated tail; first gap="+firstGap);
            if(firstGap>=0) pointers.RemoveRange(firstGap,pointers.Count-firstGap);
            if(pointers.Count>32) return InventoryReject("Extended inventory lacks corroborated tail; positions="+pointers.Count);
            return true;
        }
        bool AnyAmmo(ulong inventory,ulong moneyBase) {
            uint anchor;
            if(!Read32(inventory+0x40,out anchor)||anchor!=moneyBase) return false;
            for(int i=0;i<AmmoSlots;i++) {
                uint item;
                uint leaf,q;
                if(Read32(inventory+0x44UL+(ulong)i*4,out item)&&IsAmmo(item,out leaf)&&Read32((ulong)item+0x54,out q)&&q<=10000) return true;
            }
            // Only inspect the guarded extension on a positively identified inventory.
            uint vt,kind; List<uint> slots;
            if(VerifiedBuild=="27327739" && Read32(inventory,out vt) && vt==module+0x111B824UL &&
               InventoryHeaderIdentity(inventory,moneyBase,out vt,out kind)==1 && InventoryWindow(inventory,out slots))
                for(int i=0;i<slots.Count;i++) if(WeaponAnchor(slots[i])) return true;
            return false;
        }
        bool WeaponAnchor(uint item) {
            uint leaf,q;
            if(!AddressOK(item)) return false;
            return (IsAmmo(item,out leaf)||AmmoProgression.WeaponExtra(ExtraAmmoIndex(item)))
                && Read32((ulong)item+0x54,out q)&&q<=10000;
        }
        // Updated build only: historical confirmed inventory headers match
        // module+0x111B824 (vtable) and +0x28=0x3F7 (header identifier).
        // This is an additional positive identity check, not an item-kind exception.
        // 1 = expected header; 0 = stable unrelated header; -1 = ambiguous/unreadable.
        int InventoryHeaderIdentity(ulong inventory, ulong anchor, out uint vtable, out uint kind) {
            vtable=0; kind=0;
            if(!AddressOK(inventory)||module==0||module+0x111B824UL>UInt32.MaxValue) return -1;
            uint owner, ownerAgain, vtAgain, kindAgain;
            if(!Read32(inventory,out vtable)||!Read32(inventory+0x28,out kind)
                ||!Read32(inventory+0x40,out owner)||owner!=anchor
                ||!Read32(inventory,out vtAgain)||!Read32(inventory+0x28,out kindAgain)
                ||!Read32(inventory+0x40,out ownerAgain)||ownerAgain!=owner
                ||vtable!=vtAgain||kind!=kindAgain) return -1;
            bool vtMatches=(ulong)vtable==module+0x111B824UL;
            bool kindMatches=kind==0x3F7;
            if(vtMatches&&kindMatches) return 1;
            if(!vtMatches&&!kindMatches) return 0;
            return -1;
        }
        bool incompleteGroup;
        public string LastInventoryValidation { get; private set; }
        bool InventoryReject(string reason) { LastInventoryValidation=reason; return false; }
        public bool AmmoSnapshot(ulong inventory,out AmmoState state) {
            incompleteGroup=false; LastInventoryValidation=""; state=null; ulong cash; int balance; uint anchor;
            if(!Snapshot(out cash,out balance)||cash<0xAF0) return InventoryReject("Player money pointers invalid");
            if(!AddressOK(inventory)) return InventoryReject("Inventory address invalid: 0x"+inventory.ToString("X8"));
            if(!Read32(inventory+0x40,out anchor)) return InventoryReject("Inventory player reference unreadable");
            if(anchor!=cash-0xAF0) return InventoryReject("Inventory player reference changed: 0x"+anchor.ToString("X8"));
            if(VerifiedBuild=="27327739") {
                uint vt,headerKind;
                if(InventoryHeaderIdentity(inventory,cash-0xAF0,out vt,out headerKind)!=1)
                    return InventoryReject("Inventory header identity not confirmed: vtable=0x"+vt.ToString("X8")+", kind=0x"+headerKind.ToString("X8"));
            }
            var s=new AmmoState { MoneyAddress=cash,Inventory=inventory };
            List<uint> pointers;
            if(!InventoryWindow(inventory,out pointers)) return false;
            s.Slots=pointers.Count; s.SlotKeys=pointers.ToArray();
            bool seenTool=false;
            for(int i=0;i<pointers.Count;i++) {
                uint item=pointers[i],leaf,q,kind;
                if(item==0) continue; // empty slots never authorize an item or write
                if(IsAutoHackTool(item)) {
                    if(seenTool) return InventoryReject("Duplicate Auto-Hack Tool at slot "+i);
                    if(!Read32((ulong)item+0x28,out kind)||kind!=2075) return InventoryReject("Tool item-kind mismatch at slot "+i);
                    if(!Read32((ulong)item+0x54,out q)) return InventoryReject("Tool quantity unreadable at slot "+i);
                    if(q>10000) return InventoryReject("Tool quantity out of range: "+q);
                    seenTool=true;
                    if(q>0) { s.Tool=(ulong)item+0x54; s.ToolQty=(int)q; }
                    continue;
                }
                int extra=ExtraAmmoIndex(item);
                if(extra>=0) {
                    if(!Read32((ulong)item+0x28,out kind)||kind!=2075||!Read32((ulong)item+0x54,out q)||q>10000||s.Extra[extra]!=0)
                        return InventoryReject("Registry item invalid or duplicate: "+RestorationRegistry.Names[extra]+" slot "+i);
                    s.Extra[extra]=(ulong)item+0x54; s.ExtraQty[extra]=(int)q;
                    continue;
                }
                if(!IsAmmo(item,out leaf)) continue;
                // Exact verified leaf IDs only. Machine gun and shotgun support are restricted to the tested build.
                if(leaf!=0x4E97 && leaf!=0x4E96 && !((leaf==18740 || leaf==18741 || leaf==18743 || leaf==18745) && VerifiedBuild=="27327739")) continue;
                if(!Read32((ulong)item+0x28,out kind)) return InventoryReject("Ammo item-kind unreadable: slot "+i+", class "+leaf);
                if(kind!=2075) return InventoryReject("Ammo item-kind mismatch: slot "+i+", class "+leaf+", expected 2075, observed "+kind);
                if(!Read32((ulong)item+0x54,out q)) return InventoryReject("Ammo quantity unreadable: slot "+i+", class "+leaf);
                if(leaf==0x4E97) { if(s.Standard!=0||q>48) return InventoryReject("Duplicate or out-of-range Standard: slot "+i+", class "+leaf+", quantity "+q+", prior address 0x"+s.Standard.ToString("X8")); s.Standard=(ulong)item+0x54; s.StandardQty=(int)q; }
                else if(leaf==0x4E96) { if(s.Piercing!=0||q>10000) return InventoryReject("Duplicate or out-of-range Piercing: slot "+i+", class "+leaf+", quantity "+q+", prior address 0x"+s.Piercing.ToString("X8")); s.Piercing=(ulong)item+0x54; s.PiercingQty=(int)q; }
                else if(leaf==18740) { if(s.Machine!=0||q>10000) return InventoryReject("Duplicate or out-of-range Machine: slot "+i+", class "+leaf+", quantity "+q+", prior address 0x"+s.Machine.ToString("X8")); s.Machine=(ulong)item+0x54; s.MachineQty=(int)q; }
                else if(leaf==18741) { if(s.MachineAnti!=0||q>10000) return InventoryReject("Duplicate or out-of-range MachineAnti: slot "+i+", class "+leaf+", quantity "+q+", prior address 0x"+s.MachineAnti.ToString("X8")); s.MachineAnti=(ulong)item+0x54; s.MachineAntiQty=(int)q; }
                else if(leaf==18743) { if(s.Buck!=0||q>10000) return InventoryReject("Duplicate or out-of-range Buck: slot "+i+", class "+leaf+", quantity "+q+", prior address 0x"+s.Buck.ToString("X8")); s.Buck=(ulong)item+0x54; s.BuckQty=(int)q; }
                else if(leaf==18745) { if(s.Electric!=0||q>10000) return InventoryReject("Duplicate or out-of-range Electric: slot "+i+", class "+leaf+", quantity "+q+", prior address 0x"+s.Electric.ToString("X8")); s.Electric=(ulong)item+0x54; s.ElectricQty=(int)q; }
            }
            if(s.Machine!=0 && (s.Machine==s.Standard||s.Machine==s.Piercing)) return InventoryReject("Duplicate ammunition or tool quantity address");
            if(s.MachineAnti!=0 && (s.MachineAnti==s.Standard||s.MachineAnti==s.Piercing||s.MachineAnti==s.Machine)) return InventoryReject("Duplicate ammunition or tool quantity address");
            ulong[] quantities=SupportedAddresses(s);
            for(int i=0;i<quantities.Length;i++) for(int j=i+1;j<quantities.Length;j++) if(quantities[i]!=0 && quantities[i]==quantities[j]) return InventoryReject("Duplicate ammunition or tool quantity address");
            ulong check; int unused;
            if(!Snapshot(out check,out unused)||check!=cash) return InventoryReject("Player changed during inventory snapshot");
            uint ownerAgain;
            if(!Read32(inventory+0x40,out ownerAgain)||ownerAgain!=anchor) return InventoryReject("Inventory owner changed during snapshot");
            for(int i=0;i<pointers.Count;i++) { uint current; if(!Read32(inventory+0x44UL+(ulong)i*4,out current)||current!=pointers[i]) return InventoryReject("Slot map changed during snapshot"); }
            if(VerifiedBuild=="27327739") {
                if(pointers.Count>32||pointers.Contains(0)) {
                    List<uint> confirmed;
                    if(!InventoryWindow(inventory,out confirmed)) return false;
                    if(confirmed.Count!=pointers.Count) return InventoryReject("Sparse or extended window changed during snapshot: "+pointers.Count+" -> "+confirmed.Count);
                    for(int i=0;i<pointers.Count;i++) if(confirmed[i]!=pointers[i]) return InventoryReject("Sparse or extended slot map changed during snapshot");
                }
                uint vt,headerKind;
                if(InventoryHeaderIdentity(inventory,cash-0xAF0,out vt,out headerKind)!=1)
                    return InventoryReject("Inventory header changed during snapshot");
            }
            if(VerifiedBuild=="27327739" ? AmmoProgression.Groups(s,0)==0 : (s.Standard==0||s.Piercing==0)) {
                incompleteGroup=true;
                return InventoryReject("No supported weapon group found");
            }
            state=s; return true;
        }
        // Compare supported item identities, not counts or slot order. A partial alias
        // is safe to exclude only when every supported address is shared by a strict superset.
        static ulong[] SupportedAddresses(AmmoState s) {
            var addresses=new List<ulong> { s.Standard,s.Piercing,s.Machine,s.MachineAnti,s.Buck,s.Electric,s.Tool };
            addresses.AddRange(s.Extra); return addresses.ToArray();
        }
        internal static bool Overlap(AmmoState a,AmmoState b) {
            if(a==null||b==null||a.Inventory!=b.Inventory||a.MoneyAddress!=b.MoneyAddress) return false;
            ulong[] old=SupportedAddresses(a), current=SupportedAddresses(b);
            for(int i=0;i<old.Length;i++)
                if((i<6||AmmoProgression.WeaponExtra(i-7))&&old[i]!=0&&old[i]==current[i]) return true;
            return false;
        }
        static bool StrictlyContains(AmmoState full,AmmoState partial) {
            if(full.MoneyAddress!=partial.MoneyAddress) return false;
            ulong[] a=SupportedAddresses(full), b=SupportedAddresses(partial);
            bool extra=false;
            for(int i=0;i<a.Length;i++) {
                if(b[i]!=0 && b[i]!=a[i]) return false;
                if(b[i]==0 && a[i]!=0) extra=true;
            }
            return extra;
        }
        static bool SameDiscovery(AmmoState a,AmmoState b) {
            return a.Same(b) && a.Slots==b.Slots && a.Tool==b.Tool && a.StandardQty==b.StandardQty && a.PiercingQty==b.PiercingQty
                && a.MachineQty==b.MachineQty && a.MachineAntiQty==b.MachineAntiQty
                && a.BuckQty==b.BuckQty && a.ElectricQty==b.ElectricQty && a.ToolQty==b.ToolQty && a.SameExtraCounts(b);
        }
        static string CandidateDetails(AmmoState s) {
            var names=new List<string>{"Standard","Piercing","Machine","MachineAnti","Buck","Electric","Tool"}; names.AddRange(RestorationRegistry.Names);
            ulong[] addresses=SupportedAddresses(s);
            string details="0x"+s.Inventory.ToString("X8")+" | validated window "+s.Slots;
            for(int i=0;i<addresses.Length;i++) if(addresses[i]!=0) details+=" | "+names[i]+"=0x"+addresses[i].ToString("X8");
            return details;
        }
        public AmmoState FindAmmo() {
            ulong cash; int balance;
            if(!Snapshot(out cash,out balance)||cash<0xAF0) throw new InvalidOperationException("Money pointers are not valid. Load your test save first.");
            ulong anchor=cash-0xAF0;
            InventoryLog.Add("Scan start | PID "+process.Id+" | build "+VerifiedBuild+" | player 0x"+anchor.ToString("X8")+" | base slots "+AmmoSlots+" | bounded structural extension (updated build only)");
            IntPtr scanner=OpenProcess(Query|0x400|Read,false,process.Id);
            if(scanner==IntPtr.Zero) throw new InvalidOperationException("Unable to query game memory (Windows error "+Marshal.GetLastWin32Error()+").");
            try {
                ulong cursor=0x10000, limit=0x100000000UL;
                var candidates=new List<ulong>();
                byte[] buffer=new byte[1024*1024]; byte[] pattern=BitConverter.GetBytes((uint)anchor);
                int infoSize=Marshal.SizeOf(typeof(RegionInfo)); int skipped=0, references=0;
                if(infoSize!=48) throw new InvalidOperationException("Unexpected memory-query layout.");
                while(cursor<limit && Connected) {
                    RegionInfo region; UIntPtr got=VirtualQueryEx(scanner,new IntPtr((long)cursor),out region,new UIntPtr((uint)infoSize));
                    if(got.ToUInt64()==0) { if(Marshal.GetLastWin32Error()==87 && cursor>=0x7FFF0000UL) break; throw new InvalidOperationException("Memory query failed."); }
                    if(got.ToUInt64()!=(ulong)infoSize) throw new InvalidOperationException("Incomplete memory query.");
                    ulong start=unchecked((ulong)region.BaseAddress.ToInt64()), size=region.RegionSize.ToUInt64();
                    if(size==0||start>cursor||size>UInt64.MaxValue-start||start+size<=cursor) throw new InvalidOperationException("Invalid memory region.");
                    ulong end=Math.Min(limit,start+size); uint protect=region.Protect&0xFF;
                    if(region.State==0x1000 && (region.Protect&0x100)==0 && (protect==4||protect==8||protect==0x40||protect==0x80)) {
                        for(ulong pos=cursor;pos<end;) {
                            int length=(int)Math.Min((ulong)buffer.Length,end-pos); UIntPtr n;
                            bool ok=ReadProcessMemory(scanner,new IntPtr((long)pos),buffer,new UIntPtr((uint)length),out n);
                            if(!ok||n.ToUInt64()!=(ulong)length) { int error=Marshal.GetLastWin32Error(); skipped++; if(skipped<=12) InventoryLog.Add("Unreadable block 0x"+pos.ToString("X8")+" length "+length+" read "+n.ToUInt64()+" Windows error "+error); pos+=(ulong)length; continue; }
                            for(int i=0;i+3<length;i+=4) {
                                if(buffer[i]!=pattern[0]||buffer[i+1]!=pattern[1]||buffer[i+2]!=pattern[2]||buffer[i+3]!=pattern[3]) continue;
                                references++; ulong inventory=pos+(ulong)i-0x40;
                                if(!AnyAmmo(inventory,anchor)) continue;
                                if(candidates.Contains(inventory)) continue;
                                candidates.Add(inventory);
                                InventoryLog.Add("Ammo-anchored candidate 0x"+inventory.ToString("X8"));
                                if(candidates.Count>128) throw new InvalidOperationException("Excessive inventory candidates. All writes blocked.");
                            }
                            pos+=(ulong)length;
                        }
                    }
                    cursor=end;
                }
                InventoryLog.Add("Scan summary: references "+references+", unreadable blocks "+skipped+", candidates "+candidates.Count);
                if(skipped!=0) throw new InvalidOperationException("Memory scan incomplete ("+skipped+" unreadable blocks). Pause in game and retry.");
                if(!Connected) throw new InvalidOperationException("Game disconnected during inventory scan.");
                if(candidates.Count==0) throw new NoAmmoAnchorException();
                var validated=new List<AmmoState>();
                var excludedHeaders=new Dictionary<ulong,uint[]>();
                if(VerifiedBuild=="27327739")
                    InventoryLog.Add("Header identity gate | module=0x"+module.ToString("X8")+" | expected vtable=0x"+(module+0x111B824UL).ToString("X8")+" | kind=0x000003F7");
                foreach(ulong candidate in candidates) {
                    if(VerifiedBuild=="27327739") {
                        uint vt,headerKind;
                        int identity=InventoryHeaderIdentity(candidate,anchor,out vt,out headerKind);
                        InventoryLog.Add("Candidate header 0x"+candidate.ToString("X8")+" | vtable=0x"+vt.ToString("X8")+" | kind=0x"+headerKind.ToString("X8")+" | identity="+identity);
                        if(identity==0) {
                            excludedHeaders.Add(candidate,new uint[]{vt,headerKind});
                            InventoryLog.Add("Excluded nonmatching header 0x"+candidate.ToString("X8")+" (both fields differ; no writes)");
                            continue;
                        }
                        if(identity!=1) throw new InvalidOperationException("Inventory header ambiguous, unreadable or changing. Pause and retry; all writes blocked.");
                    }
                    AmmoState snapshot;
                    if(!AmmoSnapshot(candidate,out snapshot)) {
                        ulong currentCash; int currentBalance;
                        if(incompleteGroup && Snapshot(out currentCash,out currentBalance) &&
                           LighthousePolicy.WaitForGroup(VerifiedBuild,candidates.Count,incompleteGroup,cash,currentCash)) {
                            InventoryLog.Add("INVENTORY INCOMPLETE | verified owner and header | no supported weapon group | no inventory binding");
                            throw new NoAmmoAnchorException("Waiting for a supported weapon group");
                        }
                        InventoryLog.Add("Rejected candidate 0x"+candidate.ToString("X8")+": "+LastInventoryValidation);
                        // A rejected preliminary candidate could still represent a changing or unreadable
                        // inventory. Do not silently discard it to manufacture uniqueness.
                        throw new InvalidOperationException("Inventory candidate rejected: "+LastInventoryValidation+". Pause and retry; all writes blocked.");
                    }
                    if(snapshot.MoneyAddress!=cash) throw new InvalidOperationException("Player changed during inventory validation.");
                    validated.Add(snapshot);
                    InventoryLog.Add("Fully validated candidate "+CandidateDetails(snapshot));
                }
                if(validated.Count==0) throw new InvalidOperationException("No positively identified inventory passed validation. All writes blocked.");
                AmmoState selected=null;
                foreach(AmmoState candidate in validated) {
                    bool dominates=true;
                    foreach(AmmoState other in validated) {
                        if(candidate.Inventory==other.Inventory) continue;
                        if(!StrictlyContains(candidate,other)) { dominates=false; break; }
                    }
                    if(!dominates) continue;
                    if(selected!=null) throw new InvalidOperationException("Inventory selection is ambiguous. All writes blocked.");
                    selected=candidate;
                }
                if(selected==null) throw new InvalidOperationException("Multiple incompatible or identical inventory candidates. All writes blocked.");
                // Repeat every snapshot; a changing alias or changing quantity requires a fresh scan.
                foreach(AmmoState candidate in validated) {
                    AmmoState fresh;
                    if(!AmmoSnapshot(candidate.Inventory,out fresh)||!SameDiscovery(candidate,fresh))
                        throw new InvalidOperationException("Inventory changed during candidate comparison. Pause and retry.");
                    if(candidate.Inventory==selected.Inventory) continue;
                    InventoryLog.Add("Partial alias excluded: "+CandidateDetails(candidate));
                }
                foreach(var excluded in excludedHeaders) {
                    uint vt,headerKind;
                    if(InventoryHeaderIdentity(excluded.Key,anchor,out vt,out headerKind)!=0
                        ||vt!=excluded.Value[0]||headerKind!=excluded.Value[1])
                        throw new InvalidOperationException("Excluded candidate changed during comparison. Pause and retry; all writes blocked.");
                }
                AmmoState state;
                if(!AmmoSnapshot(selected.Inventory,out state)||!SameDiscovery(selected,state)||state.MoneyAddress!=cash)
                    throw new InvalidOperationException("Selected inventory changed before validation. Pause and retry.");
                InventoryLog.Add("Selected unique inventory 0x"+state.Inventory.ToString("X8")+" | excluded aliases "+(validated.Count-1)+" | excluded nonmatching headers "+excludedHeaders.Count+" | pistol "+state.StandardQty+"/"+state.PiercingQty+" | machine "+state.MachineQty+"/"+state.MachineAntiQty+"/"+state.ExtraQty[RestorationRegistry.MachineAP]+" | shotgun "+state.BuckQty+"/"+state.ElectricQty+"/"+state.ExtraQty[RestorationRegistry.ExplodingBuck]+" | tools "+state.ToolQty+" | pistol anti "+state.ExtraQty[0]+" | launcher "+state.ExtraQty[1]+"/"+state.ExtraQty[2]+"/"+state.ExtraQty[3]+" | film "+state.ExtraQty[RestorationRegistry.Film]+" | window "+state.Slots);
                return state;
            } finally { CloseHandle(scanner); }
        }

        // Discovery-only observations. Never supply addresses to the operational writer.
        public int DiscoveryProcessId { get { return Connected ? process.Id : 0; } }
        internal sealed class DiscoverySample {
            public string[] Slots=new string[48], Shape=new string[48];
            public string Header, Tail;
            public int UnknownAmmo, OtherObjects, LastNonzero=-1;
            public string Pheromone;
        }
        static string DHex(uint value) { return "0x"+value.ToString("X8"); }
        string DField(ulong address) { uint v; return Read32(address,out v)?DHex(v):"?"; }
        static string KnownAmmoName(uint leaf) {
            switch(leaf) {
                case 20119: return "Pistol Standard";
                case 20118: return "Pistol Armor-Piercing";
                case 18740: return "Machine Gun Standard";
                case 18741: return "Machine Gun Anti-Personnel";
                case 18743: return "Shotgun 00 Buck";
                case 18745: return "Shotgun Electric Buck";
                default: return null;
            }
        }
        public bool ObserveInventory(AmmoState seed,out DiscoverySample sample,out string reason) {
            sample=null; reason="";
            if(VerifiedBuild!="27327739"||seed==null) { reason="Unsupported build or no selected inventory"; return false; }
            AmmoState before;
            if(!AmmoSnapshot(seed.Inventory,out before)||before.MoneyAddress!=seed.MoneyAddress) {
                reason="Inventory/player validation failed: "+LastInventoryValidation; return false;
            }
            // Require at least one original, exact supported ammo address as an anchor.
            // This is continuity evidence, not proof of the allocation boundary.
            if(!Overlap(seed,before)) { reason="No original supported ammo address remains; rescan needed"; return false; }
            ulong inv=seed.Inventory;
            var result=new DiscoverySample();
            var raw=new string[48];
            var header=new List<string>();
            for(int off=-0x20;off<=0x40;off+=4) {
                ulong addr=(ulong)((long)inv+off);
                header.Add((off<0?"-0x":"+0x")+Math.Abs(off).ToString("X")+"="+DField(addr));
            }
            result.Header=String.Join(" ",header.ToArray());
            var tail=new List<string>();
            for(int off=0xC4;off<=0x100;off+=4) tail.Add("+0x"+off.ToString("X")+"="+DField(inv+(ulong)off));
            result.Tail=String.Join(" ",tail.ToArray());
            for(int i=0;i<48;i++) {
                ulong slot=inv+0x44UL+(ulong)i*4;
                uint item,kind,cls,leaf,parent,ancestor,aid,asize,aindex,q;
                string prefix="slot="+i+" offset=+0x"+(0x44+i*4).ToString("X")+" zone="+(i<before.Slots?"operational-window":"EXPLORATORY");
                raw[i]=DField(slot);
                string detail=prefix+" raw="+raw[i];
                if(raw[i]!="?"&&raw[i]!="0x00000000") result.LastNonzero=i;
                bool readable=Read32(slot,out item);
                if((readable?DHex(item):"?")!=raw[i]) { reason="Slot changed during probe; retry"; return false; }
                if(!readable||!AddressOK(item)) {
                    result.Shape[i]=detail; result.Slots[i]=detail; continue;
                }
                if(!Read32((ulong)item+0x28,out kind)||!Read32((ulong)item+0x50,out cls)||!AddressOK(cls)
                    ||!Read32((ulong)cls+0x28,out leaf)||!Read32((ulong)cls+0x40,out parent)||!AddressOK(parent)
                    ||!Read32((ulong)parent+0x40,out ancestor)||!AddressOK(ancestor)
                    ||!Read32((ulong)ancestor+0x28,out aid)||!Read32((ulong)ancestor+0x60,out asize)||!Read32((ulong)ancestor+4,out aindex)) {
                    result.Shape[i]=detail+" incomplete-object-metadata"; result.Slots[i]=result.Shape[i]; continue;
                }
                detail+=" kind="+kind+" class="+leaf+" classPtr="+DHex(cls)+" parent="+DHex(parent)+" ancestorPtr="+DHex(ancestor)+" ancestor="+aid+","+asize+","+aindex;
                bool ammoSignature=kind==2075&&aid==1969&&asize==204&&aindex==630;
                bool observedFamily=kind==2075&&((aid==2119&&asize==244&&aindex==781)||(aid==20105&&asize==276&&aindex==15975));
                string name=ammoSignature?KnownAmmoName(leaf):null;
                bool hasQ=Read32((ulong)item+0x54,out q);
                string observed=kind==2075?DiscoveryRegistry.Find(leaf,aid,asize,aindex):null;
                string category;
                int approved=kind==2075?ExtraAmmoIndex(item):-1;
                if(kind==2075&&aid==1968&&asize==124&&aindex==629) {
                    string craftKey,baseName,nameDetail;
                    CraftNameIdentity(item,out craftKey,out baseName,out nameDetail);
                    detail+=" engineName="+nameDetail;
                }
                if(approved>=0&&RestorationRegistry.Crossbow(approved)) detail+=" engineName="+DiscoveryClassIdentity(item,cls,parent,ancestor);
                if(approved>=0&&hasQ&&q<=10000&&i<before.Slots&&before.Extra[approved]==(ulong)item+0x54) category=(RestorationRegistry.Quest(approved)?"QUEST_READ_ONLY ":RestorationRegistry.Craft(approved)?"REGISTERED_CRAFT ":approved==RestorationRegistry.Film?"REGISTERED_OTHER ":"REGISTERED_AMMO ")+RestorationRegistry.Names[approved];
                else if(approved>=0&&hasQ&&q<=10000) category="OBSERVED_READ_ONLY "+RestorationRegistry.Names[approved];
                else if(name!=null&&hasQ&&q<=10000) category="KNOWN_AMMO "+name;
                else if(kind==2075&&RestorationRegistry.Match(leaf,aid,asize,aindex)>=0) {
                    int known=RestorationRegistry.Match(leaf,aid,asize,aindex);
                    category="KNOWN_SIGNATURE_PENDING "+RestorationRegistry.Names[known]+" (read-only)";
                    detail+=" engineName="+DiscoveryClassIdentity(item,cls,parent,ancestor);
                }
                else if(observed!=null&&hasQ&&q<=10000) { category=observed; result.UnknownAmmo++; }
                else if((ammoSignature||observedFamily)&&hasQ&&q<=10000) { category="NEW_AMMO_CANDIDATE"; result.UnknownAmmo++; }
                else if(ammoSignature||observedFamily||observed!=null) category="AMMO_SIGNATURE_QUANTITY_UNVERIFIED";
                else if(kind==2075&&leaf==4138&&aid==1987&&asize==124&&aindex==648) category="KNOWN_OTHER First Aid Kit";
                else if(kind==2075&&leaf==18418&&aid==1987&&asize==124&&aindex==648) category="KNOWN_OTHER EVE Hypo";
                else if(kind==2075&&leaf==1979&&aid==1023&&asize==124&&aindex==611) category="KNOWN_OTHER Auto-Hack Tool";
                else {
                    // Diagnostic-only identity labels; never add to the restoration registry.
                    string readOnlyName=kind==2075?DiscoveryClassIdentity(item,cls,parent,ancestor):"name-unverified";
                    if(kind==2075&&aid==2122&&asize==124&&aindex==784&&readOnlyName=="MiraclePlantRestorative#0/HydroponicsQuestItems#0/QuestItem#0") category="QUEST_READ_ONLY Lazarus Vector";
                    else if(kind==2075&&aid==2122&&asize==124&&aindex==784&&readOnlyName=="GathererPheremoneSample#0/ScienceQuestCollectableItems#0/QuestItem#0")
                        category="QUEST_READ_ONLY Big Daddy Pheromone";
                    else if(kind==2075&&aid==2122&&asize==124&&aindex==784&&readOnlyName.EndsWith("/QuestItem#0",StringComparison.Ordinal))
                        category="QUEST_CANDIDATE_READ_ONLY";
                    else if(kind==2075&&leaf==1996&&aid==1987&&asize==124&&aindex==648&&readOnlyName=="CeilingCrawlerOrgan#0/MedHypoBase#0/Hypo#0") category="KNOWN_OTHER Spider Splicer Organ (read-only)";
                    else { category="UNCLASSIFIED_OBJECT"; result.OtherObjects++; }
                    if(category!="UNCLASSIFIED_OBJECT") detail+=" engineName="+readOnlyName;
                }
                if(kind==2075&&aid!=1968&&(category=="UNCLASSIFIED_OBJECT"||category=="NEW_AMMO_CANDIDATE"||category.StartsWith("OBSERVED_AMMO",StringComparison.Ordinal)))
                    detail+=" engineName="+DiscoveryClassIdentity(item,cls,parent,ancestor);
                if(i<before.Slots&&category=="QUEST_READ_ONLY Big Daddy Pheromone"&&hasQ&&q<=10000)
                    result.Pheromone=result.Pheromone==null?q.ToString():"ambiguous";
                result.Shape[i]=detail+" category="+category;
                result.Slots[i]=result.Shape[i]+" rawQuantity="+(hasQ?q.ToString():"?")+" quantityAddress="+"0x"+((ulong)item+0x54).ToString("X8");
            }
            // Reject samples if the owner or known item map moved during the read.
            AmmoState after;
            if(!AmmoSnapshot(inv,out after)||!before.Same(after)||before.Slots!=after.Slots||before.Tool!=after.Tool||before.Extra[RestorationRegistry.Film]!=after.Extra[RestorationRegistry.Film]) { reason="Inventory changed during probe; retry"; return false; }
            for(int i=0;i<48;i++) if(DField(inv+0x44UL+(ulong)i*4)!=raw[i]) { reason="Slot map changed during probe; retry"; return false; }
            sample=result; return true;
        }
        // Capture the immediate readback before the slower inventory identity scan.
        // A small discrepancy is not proof of successful restoration: retry on
        // later polls at most twice without an exact observed target.
        readonly Dictionary<ulong,int> ammoVerificationRetries=new Dictionary<ulong,int>();
        public void ResetAmmoVerification() { ammoVerificationRetries.Clear(); }
        internal static int ClassifyAmmoReadback(int floor,uint immediate,int later,int priorRetries) {
            if(floor<=0||floor>10000||immediate==0||immediate>10000||later<=0||later>10000) return -1;
            if(immediate==(uint)floor||later==floor) return 1;
            if(immediate>=(uint)floor&&later>=floor) return 2;
            if(immediate<=(uint)floor&&later<=floor&&floor-(int)immediate<=3&&floor-later<=3&&priorRetries<2) return 0;
            return -1;
        }
        bool VerifyAmmoWrite(AmmoState expected,ulong address,int floor,string name,Func<AmmoState,int> quantity,Func<AmmoState,ulong> identity=null) {
            uint immediate; AmmoState after;
            if(!Read32(address,out immediate)||!AmmoSnapshot(expected.Inventory,out after)||!expected.Same(after)||(identity!=null&&identity(after)!=address)) {
                ammoVerificationRetries.Remove(address);
                InventoryLog.Add("Ammo verification failed: "+name+" identity or immediate read unavailable"); return false;
            }
            int later=quantity(after), prior;
            ammoVerificationRetries.TryGetValue(address,out prior);
            int result=ClassifyAmmoReadback(floor,immediate,later,prior);
            string detail=name+" target="+floor+" immediate="+immediate+" snapshot="+later;
            if(result==0) {
                ammoVerificationRetries[address]=prior+1;
                InventoryLog.Add("Ammo verification deferred (possible consumption; not verified): "+detail+" retry="+(prior+1)+"/2");
                return true;
            }
            ammoVerificationRetries.Remove(address);
            InventoryLog.Add((result==1?"Ammo restoration verified: ":result==2?"Ammo target already met: ":"Ammo verification FAILED: ")+detail);
            return result>0;
        }
        public bool RestoreAmmo(AmmoState expected,bool standard,int floor) {
            if(expected==null||(standard?expected.Standard:expected.Piercing)==0||floor<=0||(standard&&floor>48)||floor>10000) return false;
            AmmoState s;
            if(!AmmoSnapshot(expected.Inventory,out s)||!expected.Same(s)) return false;
            int value=standard?s.StandardQty:s.PiercingQty;
            int old=standard?expected.StandardQty:expected.PiercingQty;
            if(value!=old) { if(value<=0) return false; InventoryLog.Add("Ammo restore deferred: pistol quantity changed before write"); return true; }
            if(value>=floor) return true;
            // Do not resurrect removed/empty item objects. Disarm if the item is exhausted.
            if(value==0) return false;
            ulong address=standard?s.Standard:s.Piercing;
            IntPtr writer=OpenProcess(Query|Write|Operation,false,process.Id);
            if(writer==IntPtr.Zero) return false;
            try {
                if(!AmmoSnapshot(expected.Inventory,out s)||!expected.Same(s)) return false;
                int latest=standard?s.StandardQty:s.PiercingQty;
                if(latest!=value) { if(latest<=0) return false; InventoryLog.Add("Ammo restore deferred: pistol quantity changed before write"); return true; }
                UIntPtr count;
                if(!WriteProcessMemory(writer,new IntPtr((long)address),BitConverter.GetBytes(floor),new UIntPtr(4),out count)||count.ToUInt64()!=4) return false;
                return VerifyAmmoWrite(expected,address,floor,standard?"Pistol Standard":"Pistol Armor-Piercing",a=>standard?a.StandardQty:a.PiercingQty);
            } finally { CloseHandle(writer); }
        }
        public bool RestoreMachineAmmo(AmmoState expected,bool anti,int floor) {
            if(VerifiedBuild!="27327739"||expected==null||floor<=0||floor>10000) return false;
            ulong address=anti?expected.MachineAnti:expected.Machine;
            int value=anti?expected.MachineAntiQty:expected.MachineQty;
            if(address==0||value<=0) return false;
            AmmoState s;
            if(!AmmoSnapshot(expected.Inventory,out s)||!expected.Same(s)) return false;
            int observed=anti?s.MachineAntiQty:s.MachineQty;
            if(observed!=value) { if(observed<=0) return false; InventoryLog.Add("Ammo restore deferred: Machine Gun quantity changed before write"); return true; }
            if(value>=floor) return true;
            IntPtr writer=OpenProcess(Query|Write|Operation,false,process.Id);
            if(writer==IntPtr.Zero) return false;
            try {
                if(!AmmoSnapshot(expected.Inventory,out s)||!expected.Same(s)) return false;
                int latest=anti?s.MachineAntiQty:s.MachineQty;
                if(latest!=value) { if(latest<=0) return false; InventoryLog.Add("Ammo restore deferred: Machine Gun quantity changed before write"); return true; }
                UIntPtr count;
                if(!WriteProcessMemory(writer,new IntPtr((long)address),BitConverter.GetBytes(floor),new UIntPtr(4),out count)||count.ToUInt64()!=4) return false;
                return VerifyAmmoWrite(expected,address,floor,anti?"Machine Gun Anti-Personnel":"Machine Gun Standard",a=>anti?a.MachineAntiQty:a.MachineQty);
            } finally { CloseHandle(writer); }
        }
        public bool RestoreShotgunAmmo(AmmoState expected,bool electric,int floor) {
            if(VerifiedBuild!="27327739"||expected==null||floor<=0||floor>10000) return false;
            ulong address=electric?expected.Electric:expected.Buck;
            int value=electric?expected.ElectricQty:expected.BuckQty;
            if(address==0||value<=0) return false;
            AmmoState s;
            if(!AmmoSnapshot(expected.Inventory,out s)||!expected.Same(s)) return false;
            int observed=electric?s.ElectricQty:s.BuckQty;
            if(observed!=value) { if(observed<=0) return false; InventoryLog.Add("Ammo restore deferred: Shotgun quantity changed before write"); return true; }
            if(value>=floor) return true;
            IntPtr writer=OpenProcess(Query|Write|Operation,false,process.Id);
            if(writer==IntPtr.Zero) return false;
            try {
                if(!AmmoSnapshot(expected.Inventory,out s)||!expected.Same(s)) return false;
                int latest=electric?s.ElectricQty:s.BuckQty;
                if(latest!=value) { if(latest<=0) return false; InventoryLog.Add("Ammo restore deferred: Shotgun quantity changed before write"); return true; }
                UIntPtr count;
                if(!WriteProcessMemory(writer,new IntPtr((long)address),BitConverter.GetBytes(floor),new UIntPtr(4),out count)||count.ToUInt64()!=4) return false;
                return VerifyAmmoWrite(expected,address,floor,electric?"Shotgun Electric Buck":"Shotgun 00 Buck",a=>electric?a.ElectricQty:a.BuckQty);
            } finally { CloseHandle(writer); }
        }
        bool RegistryRestoreReject(int index,string reason) {
            if(RestorationRegistry.Craft(index)) InventoryLog.Add("CRAFT RESTORE REJECTED | "+RestorationRegistry.Names[index]+" | "+reason);
            return false;
        }
        public bool RestoreRegisteredAmmo(AmmoState expected,int index,int floor) {
            if(VerifiedBuild!="27327739"||expected==null||index<0||index>=RestorationRegistry.Count||RestorationRegistry.Quest(index)||floor<2||floor>10000) return false;
            ulong address=expected.Extra[index]; int value=expected.ExtraQty[index];
            if(address==0||value<=0) return RegistryRestoreReject(index,"missing address or non-positive quantity");
            AmmoState s;
            if(!AmmoSnapshot(expected.Inventory,out s)||!expected.Same(s)||s.Extra[index]!=address) return RegistryRestoreReject(index,"snapshot or binding changed: "+LastInventoryValidation);
            int observed=s.ExtraQty[index];
            if(observed<=0) return RegistryRestoreReject(index,"non-positive quantity before opening write handle");
            if(observed!=value) { InventoryLog.Add("Registry restore deferred: "+RestorationRegistry.Names[index]+" quantity changed"); return true; }
            if(value>=floor) return true;
            IntPtr writer=OpenProcess(Query|Write|Operation,false,process.Id);
            if(writer==IntPtr.Zero) return RegistryRestoreReject(index,"write handle unavailable");
            try {
                if(!AmmoSnapshot(expected.Inventory,out s)||!expected.Same(s)||s.Extra[index]!=address) return RegistryRestoreReject(index,"snapshot or binding changed: "+LastInventoryValidation);
                int latest=s.ExtraQty[index];
                if(latest<=0) return RegistryRestoreReject(index,"non-positive quantity immediately before write");
                if(latest!=value) { InventoryLog.Add("Registry restore deferred: "+RestorationRegistry.Names[index]+" quantity changed"); return true; }
                UIntPtr count;
                if(!WriteProcessMemory(writer,new IntPtr((long)address),BitConverter.GetBytes(floor),new UIntPtr(4),out count)||count.ToUInt64()!=4) return RegistryRestoreReject(index,"write API or byte count failed");
                if(index!=RestorationRegistry.Film&&!RestorationRegistry.Craft(index)) return VerifyAmmoWrite(expected,address,floor,RestorationRegistry.Names[index],a=>a.ExtraQty[index],a=>a.Extra[index]);
                bool verified=AmmoSnapshot(expected.Inventory,out s)&&expected.Same(s)&&s.Extra[index]==address&&s.ExtraQty[index]==floor;
                InventoryLog.Add("Registry restoration "+(verified?"verified":"FAILED")+": "+RestorationRegistry.Names[index]+" "+value+" -> "+floor);
                return verified;
            } finally { CloseHandle(writer); }
        }
        public bool RestoreTool(AmmoState expected,int floor) {
            if(VerifiedBuild!="27327739"||expected==null||expected.Tool==0||expected.ToolQty<=0||floor<2||floor>10000) return false;
            AmmoState s;
            if(!AmmoSnapshot(expected.Inventory,out s)||!expected.SameTool(s)||s.ToolQty!=expected.ToolQty) return false;
            if(s.ToolQty>=floor) return true;
            ulong address=s.Tool; int value=s.ToolQty;
            IntPtr writer=OpenProcess(Query|Write|Operation,false,process.Id);
            if(writer==IntPtr.Zero) return false;
            try {
                if(!AmmoSnapshot(expected.Inventory,out s)||!expected.SameTool(s)||s.ToolQty!=value) return false;
                UIntPtr count;
                if(!WriteProcessMemory(writer,new IntPtr((long)address),BitConverter.GetBytes(floor),new UIntPtr(4),out count)||count.ToUInt64()!=4) return false;
                return AmmoSnapshot(expected.Inventory,out s)&&expected.SameTool(s)&&s.ToolQty==floor;
            } finally { CloseHandle(writer); }
        }

        // Verified on build 27327739 only. Research writes target pending BaseScore,
        // never CurrentScore, thresholds, reward flags, or executable code.
        internal static readonly string[] ResearchNames={"Thuggish Splicer","Leadhead Splicer","Nitro Splicer","Spider Splicer","Houdini Splicer","Bouncer","Rosie","Security Bot","Little Sister","Turret","Security Camera"};
        internal static readonly uint[] ResearchMax={1750,1750,1750,1750,1750,2000,2000,1750,2000,1750,1750};
        internal sealed class ResearchState {
            public ulong Money,Player,Tracks,Levels,Pending;
            public int Pid,Index=-1;
            public uint Count,Capacity,Base,Bonus,Resistance1,Resistance2,PhotoLabel,PhotoNumber;
            public bool SkipPhoto;
            public readonly uint[] Scores=new uint[11], Keys=new uint[11];
            public bool SameOwner(ResearchState b) { if(b==null||Pid!=b.Pid||Money!=b.Money||Player!=b.Player||Tracks!=b.Tracks||Levels!=b.Levels) return false; for(int i=0;i<11;i++) if(Keys[i]!=b.Keys[i]) return false; return true; }
            public bool SameScores(ResearchState b) { for(int i=0;i<11;i++) if(Scores[i]!=b.Scores[i]) return false; return true; }
            public bool SamePhoto(ResearchState b) { return SameOwner(b)&&Count==b.Count&&Capacity==b.Capacity&&Pending==b.Pending&&Index==b.Index&&Base==b.Base&&Bonus==b.Bonus&&Resistance1==b.Resistance1&&Resistance2==b.Resistance2; }
            public int Target { get { return Index<0?0:(int)ResearchMax[Index]-(int)Scores[Index]-(int)Bonus; } }
            public uint Maximum { get { return Index<0?0:ResearchMax[Index]; } }
        }
        bool ResearchRead(ulong a,int size,out byte[] data) {
            data=new byte[size]; UIntPtr n;
            return size>0&&AddressOK(a)&&a+(ulong)size<=0x100000000UL&&Connected&&ReadProcessMemory(handle,new IntPtr((long)a),data,new UIntPtr((uint)size),out n)&&n.ToUInt64()==(ulong)size;
        }
        static uint RWord(byte[] b,int at) { return BitConverter.ToUInt32(b,at); }
        static bool ROverlap(ulong a,ulong size,ulong b,ulong other) { return a<b+other&&b<a+size; }
        // Numeric FName IDs can be session/level dependent. Bind each key to the
        // exact expected FriendlyName, then verify all 55 thresholds by that key.
        // Keep the observed order and fixed record strides; no guessed offsets.
        static bool ResearchArrayCapacity(uint count,uint cap,uint required) {
            return count==required&&cap>=count&&cap<=256;
        }
        bool ValidateResearchArrays(ulong player,ulong trackPtr,ulong levelPtr,uint[] keys,uint[] scores,out string why) {
            why="Research array addresses invalid";
            if(!AddressOK(trackPtr)||!AddressOK(levelPtr)||ROverlap(trackPtr,440,levelPtr,2640)
                ||ROverlap(trackPtr,440,player,0xE44)||ROverlap(levelPtr,2640,player,0xE44)) return false;
            byte[] tracks,levels,repeat;
            why="Research track array unreadable";
            if(!ResearchRead(trackPtr,440,out tracks)) return false;
            var seenKeys=new HashSet<uint>();
            for(int i=0;i<11;i++) {
                int q=i*40;
                uint key=RWord(tracks,q), len=RWord(tracks,q+12), cap=RWord(tracks,q+16);
                ulong namePtr=RWord(tracks,q+8);
                scores[i]=RWord(tracks,q+28);
                why="Track "+i+" fields mismatch | key="+key+" number="+RWord(tracks,q+4)+" nameLen="+len+" nameCap="+cap+" max="+RWord(tracks,q+32)+" score="+scores[i]+" flag="+RWord(tracks,q+36);
                if(key==0||RWord(tracks,q+4)!=0||!seenKeys.Add(key)||RWord(tracks,q+32)!=ResearchMax[i]
                    ||scores[i]>100000||RWord(tracks,q+36)>1||len!=(uint)(ResearchNames[i].Length+1)||cap<len||cap>256) return false;
                byte[] name;
                why="Track "+i+" FriendlyName unreadable";
                if(!ResearchRead(namePtr,(int)len*2,out name)) return false;
                string actual=System.Text.Encoding.Unicode.GetString(name);
                why="Track "+i+" FriendlyName mismatch; expected "+ResearchNames[i]+" | observed="+actual.TrimEnd('\0').Replace("\r"," ").Replace("\n"," ");
                if(actual!=ResearchNames[i]+"\0") return false;
                keys[i]=key;
            }
            why="Research level array unreadable";
            if(!ResearchRead(levelPtr,2640,out levels)) return false;
            bool[,] seen=new bool[11,5];
            for(int j=0;j<55;j++) {
                int q=j*48,i=Array.IndexOf(keys,RWord(levels,q)); uint l=RWord(levels,q+8);
                why="Level record "+j+" identity mismatch | key="+RWord(levels,q)+" number="+RWord(levels,q+4)+" level="+l;
                if(i<0||RWord(levels,q+4)!=0||l<1||l>5||seen[i,(int)l-1]) return false;
                why="Level threshold mismatch | "+ResearchNames[i]+" level="+l+" threshold="+RWord(levels,q+12);
                if(RWord(levels,q+12)!=ResearchProgressPolicy.Threshold(ResearchMax[i],(int)l)) return false;
                seen[i,(int)l-1]=true;
            }
            why="Research track records changed during validation";
            if(!ResearchRead(trackPtr,440,out repeat)) return false;
            for(int j=0;j<440;j++) if(tracks[j]!=repeat[j]) return false;
            why="Verified live research keys"; return true;
        }
        string lastResearchEvidenceFailure;
        bool ResearchEvidenceFailed(ulong player,string why) {
            string detail="Research evidence rejected | player=0x"+player.ToString("X8")+" | "+why;
            if(detail!=lastResearchEvidenceFailure) { lastResearchEvidenceFailure=detail; InventoryLog.Add(detail); }
            return false;
        }
        // Independent read-only evidence: no Snapshot call (avoids recursion).
        bool LittleSisterResearchEvidence(ulong player,out uint score) {
            score=0;
            if(VerifiedBuild!="27327739"||!AddressOK(player)||!Connected) return false;
            byte[] headers,repeat;
            if(!ResearchRead(player+0xE08UL,0x3C,out headers)) return ResearchEvidenceFailed(player,"Array headers unreadable");
            ulong levelPtr=RWord(headers,0), trackPtr=RWord(headers,0x30);
            if(!ResearchArrayCapacity(RWord(headers,4),RWord(headers,8),55)||!ResearchArrayCapacity(RWord(headers,0x34),RWord(headers,0x38),11))
                return ResearchEvidenceFailed(player,"Header counts | levels="+RWord(headers,4)+"/"+RWord(headers,8)+" tracks="+RWord(headers,0x34)+"/"+RWord(headers,0x38));
            uint[] keys=new uint[11],scores=new uint[11]; string why;
            if(!ValidateResearchArrays(player,trackPtr,levelPtr,keys,scores,out why)) return ResearchEvidenceFailed(player,why);
            uint sister=scores[8];
            if(sister<25||sister>2000) return ResearchEvidenceFailed(player,"Little Sister score="+sister);
            if(!ResearchRead(player+0xE08UL,0x3C,out repeat)) return ResearchEvidenceFailed(player,"Header recheck unreadable");
            int[] offsets={0,4,8,0x30,0x34,0x38};
            foreach(int o in offsets) if(RWord(headers,o)!=RWord(repeat,o)) return ResearchEvidenceFailed(player,"Header changed during recheck");
            uint recheck;
            if(!Read32(trackPtr+(ulong)(8*40+28),out recheck)||recheck!=sister) return ResearchEvidenceFailed(player,"Little Sister score changed during recheck");
            score=sister; lastResearchEvidenceFailure=null; return true;
        }
        // Separate read-only display path. Never inspects pending photos or authorizes a write.
        public bool ResearchProgressSnapshot(ulong expectedMoney,out ResearchState s,out string why) {
            s=null; why="Research records supported on verified build 27327739 only.";
            if(VerifiedBuild!="27327739"||!Connected) return false;
            ulong money; int balance;
            why="Loaded player is not stable.";
            if(!Snapshot(out money,out balance)||money!=expectedMoney) return false;
            var r=new ResearchState { Money=money, Player=money-0xAF0UL, Pid=process.Id };
            byte[] headers,repeat;
            why="Research array headers unavailable.";
            if(!ResearchRead(r.Player+0xE08UL,0x3C,out headers)) return false;
            r.Levels=RWord(headers,0); r.Tracks=RWord(headers,0x30);
            if(!ResearchArrayCapacity(RWord(headers,4),RWord(headers,8),55)||!ResearchArrayCapacity(RWord(headers,0x34),RWord(headers,0x38),11)) return false;
            if(!ValidateResearchArrays(r.Player,r.Tracks,r.Levels,r.Keys,r.Scores,out why)) return false;
            why="Research headers changed during read.";
            if(!ResearchRead(r.Player+0xE08UL,0x3C,out repeat)) return false;
            foreach(int o in new int[]{0,4,8,0x30,0x34,0x38}) if(RWord(headers,o)!=RWord(repeat,o)) return false;
            ulong again; int unused;
            why="Loaded player changed during read.";
            if(!Snapshot(out again,out unused)||again!=money||!Connected||process.Id!=r.Pid) return false;
            // Confirm every displayed score once more after the final player resolution.
            byte[] finalTracks;
            why="Research points changed during read.";
            if(!ResearchRead(r.Tracks,440,out finalTracks)) return false;
            for(int i=0;i<11;i++) if(RWord(finalTracks,i*40)!=r.Keys[i]||RWord(finalTracks,i*40+28)!=r.Scores[i]||RWord(finalTracks,i*40+32)!=ResearchMax[i]) return false;
            why="Research headers changed during final score recheck.";
            if(!ResearchRead(r.Player+0xE08UL,0x3C,out repeat)) return false;
            foreach(int o in new int[]{0,4,8,0x30,0x34,0x38}) if(RWord(headers,o)!=RWord(repeat,o)) return false;
            s=r; why="Verified"; return true;
        }
        public bool ResearchSnapshot(out ResearchState s,out string why) {
            s=null; why="Unsupported build or player";
            ulong money; int balance;
            if(VerifiedBuild!="27327739"||!Snapshot(out money,out balance)) return false;
            var r=new ResearchState { Money=money, Player=money-0xAF0UL, Pid=process.Id };
            byte[] headers,photo,repeat;
            why="Research array headers invalid";
            if(!ResearchRead(r.Player+0xDF0,0x54,out headers)) return false;
            r.Pending=RWord(headers,0); r.Count=RWord(headers,4); r.Capacity=RWord(headers,8);
            r.Levels=RWord(headers,0x18); r.Tracks=RWord(headers,0x48);
            if(!ResearchArrayCapacity(RWord(headers,0x4C),RWord(headers,0x50),11)||!ResearchArrayCapacity(RWord(headers,0x1C),RWord(headers,0x20),55)||r.Count>r.Capacity||r.Capacity>11) return false;
            if(!ValidateResearchArrays(r.Player,r.Tracks,r.Levels,r.Keys,r.Scores,out why)) return false;
            if(r.Count==1) {
                why="Pending photo identity or score mismatch";
                if(!AddressOK(r.Pending)||ROverlap(r.Pending,24,r.Tracks,440)||ROverlap(r.Pending,24,r.Levels,2640)||ROverlap(r.Pending,24,r.Player,0xE44)||!ResearchRead(r.Pending,24,out photo)) return false;
                r.PhotoLabel=RWord(photo,0); r.PhotoNumber=RWord(photo,4);
                r.Index=Array.IndexOf(r.Keys,r.PhotoLabel); r.Resistance1=RWord(photo,8); r.Resistance2=RWord(photo,12); r.Base=RWord(photo,16); r.Bonus=RWord(photo,20);
                if(r.Index<0||r.PhotoNumber!=0||r.Base==0||r.Base>2000||r.Bonus>2000) {
                    // Quest/other photos can share the queue. Do not assume their purpose or boost them.
                    // A stable readable 24-byte record may be skipped; damaged structure still fails closed.
                    byte[] checkPhoto;
                    if(!ResearchRead(r.Pending,24,out checkPhoto)) return false;
                    for(int j=0;j<24;j++) if(photo[j]!=checkPhoto[j]) return false;
                    r.SkipPhoto=true; r.Index=-1;
                }
            }
            why="Research headers changed during read";
            if(!ResearchRead(r.Player+0xDF0,0x54,out repeat)) return false;
            int[] offsets={0,4,8,0x18,0x1C,0x20,0x48,0x4C,0x50};
            foreach(int o in offsets) if(RWord(headers,o)!=RWord(repeat,o)) return false;
            ulong again; int unused;
            if(!Snapshot(out again,out unused)||again!=money||process.Id!=r.Pid) return false;
            s=r; why="Verified"; return true;
        }
        public bool BoostResearch(ResearchState expected,out string why) {
            why="Research write blocked";
            if(expected==null||expected.SkipPhoto||expected.Count!=1||expected.Index<0||expected.Target<1||expected.Target>2000||expected.Target<=(int)expected.Base||VerifiedBuild!="27327739"||!Connected) return false;
            ResearchState fresh;
            if(!ResearchSnapshot(out fresh,out why)||!expected.SamePhoto(fresh)||!expected.SameScores(fresh)) { why="Pending photo or research changed before write"; return false; }
            IntPtr writer=OpenProcess(Query|Write|Operation,false,process.Id);
            if(writer==IntPtr.Zero) { why="Write handle unavailable"; return false; }
            try {
                InventoryLog.Add("Research BEFORE | PID="+expected.Pid+" | player=0x"+expected.Player.ToString("X8")+" | "+ResearchNames[expected.Index]+" | points="+expected.Scores[expected.Index]+" | natural="+expected.Base+" | bonus="+expected.Bonus+" | target="+expected.Target+" | address=0x"+(expected.Pending+16).ToString("X8"));
                byte[] h,photo;
                why="Pending photo changed at final guard";
                if(!ResearchRead(expected.Player+0xDF0,12,out h)||RWord(h,0)!=expected.Pending||RWord(h,4)!=1||RWord(h,8)!=expected.Capacity||!ResearchRead(expected.Pending,24,out photo)||RWord(photo,0)!=expected.Keys[expected.Index]||RWord(photo,4)!=0||RWord(photo,8)!=expected.Resistance1||RWord(photo,12)!=expected.Resistance2||RWord(photo,16)!=expected.Base||RWord(photo,20)!=expected.Bonus) return false;
                uint points, key, number;
                if(!Read32(expected.Tracks+(ulong)(expected.Index*40),out key)||key!=expected.Keys[expected.Index]||!Read32(expected.Tracks+(ulong)(expected.Index*40+4),out number)||number!=0) return false;
                if(!Read32(expected.Tracks+(ulong)(expected.Index*40+28),out points)||points!=expected.Scores[expected.Index]) return false;
                // Recheck header just before write. No suspension/atomic transaction;
                // the game can still consume a photo between validation and write.
                if(!ResearchRead(expected.Player+0xDF0,12,out h)||RWord(h,0)!=expected.Pending||RWord(h,4)!=1||RWord(h,8)!=expected.Capacity) return false;
                UIntPtr count;
                ulong address=expected.Pending+16;
                if(!WriteProcessMemory(writer,new IntPtr((long)address),BitConverter.GetBytes(expected.Target),new UIntPtr(4),out count)||count.ToUInt64()!=4) { why="Research write failed; no retry"; return false; }
                // Avoid reading freed pending data if the header no longer matches.
                uint observed;
                bool same=ResearchRead(expected.Player+0xDF0,12,out h)&&RWord(h,0)==expected.Pending&&RWord(h,4)==1;
                if(same&&Read32(address,out observed)&&observed==(uint)expected.Target) { why="Pending BaseScore readback verified"; InventoryLog.Add("Research WRITE verified | "+why); return true; }
                // Native consumption may win the race. Verify final result on next tick,
                // never retry a write with uncertain outcome.
                if(!same) { why="Photo changed during readback; awaiting native result"; InventoryLog.Add("Research WRITE API success | "+why); return true; }
                why="Pending score readback not verified; no retry"; return false;
            } finally { CloseHandle(writer); }
        }
        // Reference records for the standalone, read-only capture tools.
        sealed class HackProfile {
            public readonly string Name; public readonly float[] Original; public readonly uint Pieces, Alarms, Shorts;
            public bool Same(HackProfile p) {
                if(p==null||Name!=p.Name||Pieces!=p.Pieces||Alarms!=p.Alarms||Shorts!=p.Shorts) return false;
                for(int i=0;i<4;i++) if(Original[i]!=p.Original[i]) return false;
                return true;
            }
            public HackProfile(string name,float init,float slow,float normal,float fast,uint pieces,uint alarms,uint shorts) {
                Name=name; Original=new float[]{init,slow,normal,fast}; Pieces=pieces; Alarms=alarms; Shorts=shorts;
            }
        }
        static readonly HackProfile[] HackProfiles={
            // 30 identical observations with a 36-piece board, no alarms or shorts.
            new HackProfile("TurretDeck#2",9f,14f,7f,3.5f,36,0,0),
            // Steam 27327739. Seven matching TurretDeck#3 samples. Live identity and both scans still required.
            new HackProfile("TurretDeck#3",8f,12f,6f,3f,36,0,3),
            new HackProfile("HealthStationDeck#5",7f,10f,5f,2.5f,36,3,5),
            new HackProfile("SecurityCameraDeck#5",6.25f,8.5f,4.25f,2.215f,36,4,4),
            new HackProfile("CraftingStationDeck#5",4.75f,5.5f,2.75f,1.375f,25,1,3),
            // Steam 27327739, six identical observations in two runs. Resolve live identity each sweep.
            new HackProfile("VendingStationDeck#2",7.5f,11f,5.5f,2.75f,36,0,0),
            new HackProfile("VendingStationDeck#5",5.25f,6.5f,3.25f,1.625f,36,5,7),
            new HackProfile("VendingStationDeck#6",4.75f,5.5f,2.75f,1.375f,36,5,8),
            new HackProfile("SecurityCrateDeck#4",4.5f,5f,2.5f,1.25f,25,4,2),
            new HackProfile("SecurityCrateDeck#5",4f,4f,2f,1f,25,6,3),
            new HackProfile("SecurityCrateDeck#6",3.75f,3.5f,1.75f,0.875f,25,7,2)
        };
        static HackProfile RegisteredHackProfile(string name) {
            foreach(HackProfile profile in HackProfiles) if(profile.Name==name) return profile;
            return null;
        }
        static readonly string[] FlowFamilies={"VendingStationDeck","HealthStationDeck","TurretDeck","SecurityCameraDeck","KeypadDeck","CraftingStationDeck","SecurityCrateDeck","SecurityBotDeck"};
        static readonly string[] FlowLabels={"Vending station","Health station","Turret","Security camera","Keypad","U-Invent","Security crate","Security bot"};
        static int MachineIndex(string family) {
            if(String.IsNullOrEmpty(family)) return -1;
            for(int i=0;i<FlowFamilies.Length;i++) {
                string key=FlowFamilies[i];
                if(family==key||(key!="KeypadDeck"&&family==key+"7Plus")) return i;
            }
            return -1;
        }
        internal static int ProfileIndex(string name) {
            if(String.IsNullOrEmpty(name)) return -1;
            int sep=name.IndexOf('#');
            if(sep<=0||sep==name.Length-1||name.Length-sep>8) return -1;
            for(int i=sep+1;i<name.Length;i++) if(name[i]<'0'||name[i]>'9') return -1;
            return MachineIndex(name.Substring(0,sep));
        }
        static bool Tutorial(string name) { return name=="FirstBotHack#0"; }
        static bool HackFamily(string family) { return MachineIndex(family)>=0; }
        // The common unscaled pattern in the captured machine settings. A uniform
        // prior multiplier changes the two-second offset and cannot pass this test.
        // The tolerance covers single-precision addition. Live comparisons stay exact.
        static bool StandardMachineTiming(float init,float slow,float normal,float fast) {
            return normal>=0.5f&&normal<=10f&&Math.Abs(init-(normal+2f))<=0.00001f
                &&slow==2f*normal&&fast==0.5f*normal;
        }
        internal static string DelayReport(float init,float slow,float normal,float fast,uint pieces,uint alarms,uint shorts) {
            var reasons=new List<string>();
            if(!(init>=3.75f&&init<=7f)) reasons.Add("init");
            if(!(slow>=3.5f&&slow<=10f)) reasons.Add("slow");
            if(!(normal>=1.75f&&normal<=5f)) reasons.Add("normal");
            if(!(fast>=0.875f&&fast<=2.5f)) reasons.Add("fast");
            if(!(init>=normal&&slow>=normal&&fast<=normal)) reasons.Add("order");
            return "init="+StatNumber(init)+" slow="+StatNumber(slow)+" normal="+StatNumber(normal)+" fast="+StatNumber(fast)
                +" pieces="+pieces+" alarms="+alarms+" shorts="+shorts
                +" | outside="+(reasons.Count==0?"none":String.Join(",",reasons.ToArray()));
        }
        string DeviceSample(ulong address,uint cls,string expectedName) {
            uint vt,cl,token,id,pieces,checkpoints,alarms,shorts,hand,flags; string name,family;
            float trade,init,slow,normal,fast;
            if(!AddressOK(address)||address>0xFFFFFF30UL||!Read32(address,out vt)||vt!=module+0x10F7FFCUL
               ||!Read32(address+0x30,out cl)||cl!=cls||!ReadObjectEngineName((uint)address,out name,out family)
               ||name!=expectedName||Tutorial(name)||!Read32(address+4,out token)||!Read32(address+0x28,out id)
               ||!ReadSingle(address+0x54,out init)||!ReadSingle(address+0x58,out slow)
               ||!ReadSingle(address+0x5C,out normal)||!ReadSingle(address+0x60,out fast)
               ||!ReadSingle(address+0x64,out trade)||!Read32(address+0x68,out pieces)
               ||!Read32(address+0x6C,out checkpoints)||!Read32(address+0x88,out alarms)
               ||!Read32(address+0x94,out shorts)||!Read32(address+0xC0,out hand)||!Read32(address+0xC4,out flags)) return null;
            HackProfile expected=RegisteredHackProfile(name);
            bool exact=expected!=null&&expected.Same(new HackProfile(name,init,slow,normal,fast,pieces,alarms,shorts));
            return name+" @0x"+address.ToString("X8")+" | token="+token+" id="+id+" | "+DelayReport(init,slow,normal,fast,pieces,alarms,shorts)
                +" | standardTiming="+StandardMachineTiming(init,slow,normal,fast)+" | registeredTimingAndLayout="+exact+" | trade="+StatNumber(trade)+" checkpoints="+checkpoints+" hand="+hand+" flags="+flags;
        }
        internal sealed class FlowRow {
            internal readonly string Device,Profile,State,Factor,Detail;
            internal FlowRow(string device,string profile,string state,string factor,string detail) {
                Device=device; Profile=profile; State=state; Factor=factor; Detail=detail;
            }
        }
        internal string FlowSummary { get; private set; }
        internal int FlowRevision { get; private set; }
        internal int SoundRevision { get; private set; }
        internal string SoundProfiles { get; private set; }
        internal bool SoundWarning { get; private set; }
        internal static void LogSound(string detail) { HackLog("MACHINE SOUND | "+detail); }
        public bool HackingEnabled { get; private set; }
        public bool HackingSuspended { get; private set; }
        public int HackingFactor { get { return hackFactor; } }
        public bool HackingRequested { get { return HackingEnabled||HackingSuspended; } }
        public string HackingStatus { get; private set; }
        internal static volatile RecordingSession Recording;
        static void HackLog(string message) {
            try { var rec=Recording; if(rec!=null) rec.Hack(message); } catch(Exception) {}
            InventoryLog.Add("HACKING | "+message);
            try { File.AppendAllText(Path.Combine(AppDomain.CurrentDomain.BaseDirectory,"Hacking_Diagnostic.txt"),DateTime.Now.ToString("yyyy-MM-dd HH:mm:ss.fff")+" | "+message+Environment.NewLine); } catch { }
        }
        internal void MarkFlow(string message) {
            if(HackingEnabled&&!String.IsNullOrWhiteSpace(message))
                HackLog("USER NOTE | "+message.Replace("\r"," ").Replace("\n"," "));
        }
        bool HackClass(out uint cls) {
            cls=0; byte[] sig; string identity,unused;
            if(!Connected||VerifiedBuild!="27327739"||!ResearchRead(module+0x1DC3C4UL,8,out sig)) return false;
            // Native instruction begins two bytes into this aligned read.
            byte[] expected={0xD9,0x41,0x54,0xDD,0x1C,0x24};
            for(int i=0;i<6;i++) if(sig[i+2]!=expected[i]) return false;
            return Read32(module+0x1866530UL,out cls)&&AddressOK(cls)&&ReadObjectEngineName(cls,out identity,out unused)&&identity=="HackInfo#0";
        }
        // Isolated read-only worker. It owns its own handle and never accesses Game
        // instance state, UI controls, mutable binding journals, or write helpers.
        sealed class HackScanWorker {
            public readonly int Pid, Factor;
            public readonly ulong Module, Player;
            public readonly uint Class;
            readonly IntPtr reader;
            readonly ulong vtableRva;
            public volatile bool Cancelled, Done;
            public readonly List<ulong> Addresses=new List<ulong>();
            // Observation only. Times refer to the original block, not the later
            // UI validation. At most one timestamp pair per bounded raw hit.
            internal struct BlockWindow { internal long Start,End; }
            internal readonly Dictionary<ulong,BlockWindow> ReadWindows=new Dictionary<ulong,BlockWindow>();
            public int Incomplete, Blocks;
            public ulong Bytes;
            public string Error;
            public long ElapsedMs, FinishedAt;
            public readonly FlowPolicy.Mode Pace;
            public long StartedAt, QueryTicks, ReadTicks, MatchTicks, PauseTicks;
            public int Pauses, Queries;
            public string Timing() {
                return "mode="+Pace+" | queries="+Queries+" | query ms="+FlowPolicy.Millis(QueryTicks)
                    +" | read ms="+FlowPolicy.Millis(ReadTicks)+" | match ms="+FlowPolicy.Millis(MatchTicks)
                    +" | pauses="+Pauses+" | pause ms="+FlowPolicy.Millis(PauseTicks);
            }
            public HackScanWorker(IntPtr reader,int pid,ulong mod,ulong player,uint cls,int factor,ulong vtable=0x10F7FFCUL,FlowPolicy.Mode pace=FlowPolicy.Mode.Legacy) {
                Pace=pace;
                this.reader=reader; Pid=pid; Module=mod; Player=player; Class=cls; Factor=factor; vtableRva=vtable;
            }
            public void Run() {
                Stopwatch watch=Stopwatch.StartNew();
                try {
                    int infoSize=Marshal.SizeOf(typeof(RegionInfo));
                    StartedAt=Stopwatch.GetTimestamp();
                    bool accelerated=Pace!=FlowPolicy.Mode.Legacy;
                    long sliceStart=StartedAt;
                    int sliceMs=FlowPolicy.SliceMs(Pace,0);
                    if(infoSize!=48) { Error="Unexpected memory query layout"; return; }
                    const int capacity=4*1024*1024;
                    byte[] buffer=accelerated?null:new byte[capacity], check=new byte[4];
                    uint[] words=new uint[1024*1024];
                    ulong cursor=0x10000, regionEnd=0, limit=0x100000000UL;
                    uint vt=(uint)(Module+vtableRva);
                    while(cursor<limit&&!Cancelled) {
                        if(watch.ElapsedMilliseconds>20000) { Error="Read-only sweep exceeded 20-second budget"; return; }
                        if(cursor>=regionEnd) {
                            long queryStart=Stopwatch.GetTimestamp();
                            RegionInfo region; UIntPtr got=VirtualQueryEx(reader,new IntPtr((long)cursor),out region,new UIntPtr((uint)infoSize));
                            int queryError=got.ToUInt64()==0?Marshal.GetLastWin32Error():0;
                            QueryTicks+=Stopwatch.GetTimestamp()-queryStart; Queries++;
                            if(got.ToUInt64()==0&&queryError==87&&cursor>=0x7FFF0000UL) break;
                            ulong start=unchecked((ulong)region.BaseAddress.ToInt64()), size=region.RegionSize.ToUInt64();
                            if(got.ToUInt64()!=(ulong)infoSize||size==0||start>cursor||size>UInt64.MaxValue-start||start+size<=cursor) { Error="Memory query failed"; return; }
                            regionEnd=Math.Min(limit,start+size);
                            if(region.State!=0x1000||(region.Protect&0x100)!=0||(region.Protect&0xFF)!=4) { cursor=regionEnd; continue; }
                        }
                        int len=(int)Math.Min((ulong)capacity,regionEnd-cursor); UIntPtr n;
                        Blocks++; Bytes+=(ulong)len;
                        long readStart=Stopwatch.GetTimestamp();
                        bool ok;
                        if(accelerated) {
                            if(len<=0||(len&3)!=0||len>words.Length*4) { Error="Invalid word read length"; return; }
                            ok=ReadProcessWords(reader,new IntPtr((long)cursor),words,new UIntPtr((uint)len),out n);
                        } else {
                            ok=ReadProcessMemory(reader,new IntPtr((long)cursor),buffer,new UIntPtr((uint)len),out n);
                        }
                        long matchStart=Stopwatch.GetTimestamp();
                        ReadTicks+=matchStart-readStart;
                        if(!ok||n.ToUInt64()!=(ulong)len) Incomplete++;
                        else {
                            int count=len/4;
                            if(!accelerated) Buffer.BlockCopy(buffer,0,words,0,count*4);
                            for(int offset=0;offset<count;offset+=0x4000) {
                                if(Cancelled) return;
                                int end=Math.Min(count,offset+0x4000);
                                for(int i=offset;i<end;i++) {
                                    if(accelerated) {
                                        i=FlowPolicy.FindWord(words,i,end,vt);
                                        if(i==end) break;
                                    } else if(words[i]!=vt) continue;
                                    ulong a=cursor+4UL*(uint)i;
                                    if(!AddressOK(a)||a>0xFFFFFF30UL) continue;
                                    // Fast class filter from the same block; boundary hits use a separate read.
                                    uint c;
                                    if(i+12<count) c=words[i+12];
                                    else {
                                        if(!ReadProcessMemory(reader,new IntPtr((long)(a+0x30UL)),check,new UIntPtr(4),out n)||n.ToUInt64()!=4) { Incomplete++; continue; }
                                        c=BitConverter.ToUInt32(check,0);
                                    }
                                    if(Class!=0&&c!=Class) continue;
                                    if(Addresses.Count>=128) { Error="Excessive raw deck candidates"; return; }
                                    Addresses.Add(a);
                                    if(accelerated) ReadWindows[a]=new BlockWindow { Start=readStart,End=matchStart };
                                }
                            }
                        }
                        cursor+=(ulong)len;
                        long done=Stopwatch.GetTimestamp();
                        MatchTicks+=done-matchStart;
                        if(Cancelled) return;
                        // Security and the stand-alone capture tools retain the original every-eight-block pause.
                        if(accelerated?FlowPolicy.Millis(done-sliceStart)>=sliceMs:(Blocks&7)==0) {
                            System.Threading.Thread.Sleep(1);
                            long resumed=Stopwatch.GetTimestamp();
                            PauseTicks+=resumed-done; Pauses++;
                            sliceMs=FlowPolicy.SliceMs(Pace,(int)FlowPolicy.Millis(resumed-done));
                            sliceStart=resumed;
                        }
                    }
                } catch(Exception ex) { Error=ex.GetType().Name+": "+ex.Message; }
                finally {
                    CloseHandle(reader); ElapsedMs=watch.ElapsedMilliseconds;
                    FinishedAt=Stopwatch.GetTimestamp();
                    Done=true; // volatile publication, after all result data and handle cleanup
                }
            }
        }

        // Security alpha: change the player-specific base duration only. Native code
        // calculates expiry and performs cleanup; NPC duration fields are read-only.
        sealed class SecurityBinding {
            public ulong Address, Module; public int Pid;
            public uint Class, Token, NameId, Number, Level;
            public string Name;
        }
        sealed class SecurityState {
            public uint Flags, Active, Target, Source, Last, Count;
            public float Now, Primary, Secondary, Base, Duration, Npc1, Npc2;
        }
        static readonly uint[] SecurityRvas={0x1DC3C6,0x33DCA1,0x33DCB2,0x33DCC9,0x33DDD1,0x33DF9C,0x33DDEC,0x33DFB9,0x33CF41,0x33D04B,0x33DC37,0x33DC75,0x33DF72,0x33DDC1,0x33E470};
        static readonly string[] SecurityHex={"D94154DD1C24","F30F108724080000","D986C4000000","D986C0000000","D886B8000000","D886B8000000","D95660D95E64","D95660D95E64","D94660D980FC050000DBF1DDD9","6A006A008BCEE8FA130000","D986BC000000","F30F1186B8000000","E809FCFFFF","E8BAFDFFFF","8B575C8BC283E0FE89475C"};
        HackScanWorker securityWorker;
        SecurityBinding securityBinding;
        ulong securityCash;
        int securityBlockedPid;
        DateTime securityNextScan, securityDeadline;
        public bool SecurityEnabled { get; private set; }
        public string SecurityStatus { get; private set; }
        static void SecurityLog(string s) {
            string line=DateTime.Now.ToString("yyyy-MM-dd HH:mm:ss.fff")+" | "+s+Environment.NewLine;
            try { File.AppendAllText(Path.Combine(AppDomain.CurrentDomain.BaseDirectory,"Security_Diagnostic.txt"),line); }
            catch { InventoryLog.Add("SECURITY | "+s); }
        }
        bool SecuritySignatures() {
            if(!Connected||VerifiedBuild!="27327739") return false;
            for(int i=0;i<SecurityRvas.Length;i++) {
                byte[] b=new byte[SecurityHex[i].Length/2]; UIntPtr n; if(!ReadProcessMemory(handle,new IntPtr((long)(module+SecurityRvas[i])),b,new UIntPtr((uint)b.Length),out n)||n.ToUInt64()!=(ulong)b.Length||BitConverter.ToString(b).Replace("-","")!=SecurityHex[i]) return false;
            }
            return true;
        }
        bool SecurityIdentity(ulong address,out SecurityBinding b) {
            b=null; uint vt,cl,token,id,num,level; string name,family,cn,unused;
            if(!Connected||VerifiedBuild!="27327739"||!AddressOK(address)||address>0xFFFFFF00UL||!Read32(address,out vt)||vt!=module+0x11482A0UL
                ||!Read32(address+0x30,out cl)||!ReadObjectEngineName(cl,out cn,out unused)||cn!="SecurityManager#0"
                ||!ReadObjectEngineName((uint)address,out name,out family)||family!="SecurityManager"
                ||!Read32(address+4,out token)||token==0||!Read32(address+0x28,out id)||!Read32(address+0x2C,out num)
                ||!Read32(address+0x40,out level)||!AddressOK((ulong)level+0x5FC)) return false;
            b=new SecurityBinding { Address=address,Module=module,Pid=process.Id,Class=cl,Token=token,NameId=id,Number=num,Level=level,Name=name }; return true;
        }
        bool SecuritySame(SecurityBinding b) {
            SecurityBinding n;
            return b!=null&&Connected&&process.Id==b.Pid&&module==b.Module&&SecurityIdentity(b.Address,out n)&&n.Class==b.Class&&n.Token==b.Token&&n.NameId==b.NameId&&n.Number==b.Number&&n.Level==b.Level&&n.Name==b.Name;
        }
        bool SecurityPlayer(ulong cash) {
            ulong a; int balance; uint cls; string name,family,cn,unused;
            return Snapshot(out a,out balance)&&a==cash&&cash>=0x10AF0UL&&Read32(cash-0xAF0+0x30,out cls)&&ReadObjectEngineName(cls,out cn,out unused)&&cn=="ShockPlayer#0"
                &&ReadObjectEngineName((uint)(cash-0xAF0),out name,out family)&&family=="ShockPlayer";
        }
        bool SecurityRead(SecurityBinding b,out SecurityState s) {
            s=null; byte[] raw; float now;
            if(!SecuritySame(b)||!ResearchRead(b.Address,0xCC,out raw)||!ReadSingle((ulong)b.Level+0x5FC,out now)||!SecuritySame(b)) return false;
            var x=new SecurityState { Now=now, Flags=RWord(raw,0x54),Active=RWord(raw,0x5C),Target=RWord(raw,0x68),Source=RWord(raw,0x6C),Last=RWord(raw,0x98),Count=RWord(raw,0xA0),
                Primary=BitConverter.ToSingle(raw,0x60),Secondary=BitConverter.ToSingle(raw,0x64),Duration=BitConverter.ToSingle(raw,0xB8),Base=BitConverter.ToSingle(raw,0xBC),Npc1=BitConverter.ToSingle(raw,0xC0),Npc2=BitConverter.ToSingle(raw,0xC4) };
            if(!Finite(x.Primary)||!Finite(x.Secondary)||!Finite(x.Duration)||!Finite(x.Base)||!Finite(x.Npc1)||!Finite(x.Npc2)||x.Now<=1||x.Now>=1e7f||x.Active>1||x.Count>128) return false;
            s=x; return true;
        }
        bool SecurityProfile(SecurityState s) { return (s.Flags==3||s.Flags==7)&&s.Npc1==60f&&s.Npc2==60f&&(s.Duration==0f||s.Duration==45f||s.Duration==60f); }
        bool SecurityIdle(SecurityState s) { return s.Active==0&&s.Target==0&&s.Source==0&&s.Last==0&&s.Count==0; }
        bool SecurityPlayerAlarm(SecurityState s) {
            if(s.Active!=1||s.Flags!=7||s.Target!=securityCash-0xAF0||s.Last!=s.Target||s.Source==0) return false;
            if(s.Source==s.Target) return true; // hacking / self-source
            uint cls; string name,family;
            return Read32((ulong)s.Source+0x30,out cls)&&ReadObjectEngineName(cls,out name,out family)&&family.StartsWith("Spawned",StringComparison.Ordinal)&&family.EndsWith("SecurityCamera",StringComparison.Ordinal);
        }
        bool SecurityWriteBase(SecurityBinding b,float before,float after) {
            float v; if(!SecuritySignatures()||!SecuritySame(b)||!ReadSingle(b.Address+0xBC,out v)||v!=before) return false;
            IntPtr writer=OpenProcess(Query|Write|Operation,false,b.Pid); if(writer==IntPtr.Zero) return false;
            try {
                if(!SecuritySame(b)||!ReadSingle(b.Address+0xBC,out v)||v!=before) return false;
                UIntPtr n; bool ok=WriteProcessMemory(writer,new IntPtr((long)(b.Address+0xBC)),BitConverter.GetBytes(after),new UIntPtr(4),out n)&&n.ToUInt64()==4;
                return ok&&SecuritySame(b)&&ReadSingle(b.Address+0xBC,out v)&&v==after;
            } finally { CloseHandle(writer); }
        }
        bool SecurityExpire(SecurityBinding b,SecurityState original) {
            // Never restore an expired deadline: doing so could revive a completed event.
            SecurityState s; if(!SecuritySignatures()||!SecurityPlayer(securityCash)||!SecurityRead(b,out s)||s.Base!=2f||!SecurityProfile(s)||!SecurityPlayerAlarm(s)||s.Target!=original.Target||s.Source!=original.Source||s.Primary!=original.Primary||s.Secondary!=original.Secondary||s.Primary<=s.Now||s.Primary-s.Now>60f) return false;
            IntPtr writer=OpenProcess(Query|Write|Operation,false,b.Pid); if(writer==IntPtr.Zero) return false;
            try {
                SecurityState check; if(!SecurityPlayer(securityCash)||!SecurityRead(b,out check)||!SecurityProfile(check)||check.Base!=2f||!SecurityPlayerAlarm(check)||check.Target!=s.Target||check.Source!=s.Source||check.Primary!=s.Primary||check.Secondary!=s.Secondary||check.Primary<=check.Now) return false;
                float expiry=check.Now-0.25f; UIntPtr n;
                bool ok=WriteProcessMemory(writer,new IntPtr((long)(b.Address+0x60)),BitConverter.GetBytes(expiry),new UIntPtr(4),out n)&&n.ToUInt64()==4;
                SecurityState post; bool verified=ok&&SecurityRead(b,out post)&&(post.Primary==expiry||SecurityIdle(post));
                SecurityLog((verified?"EXPIRY VERIFIED":"EXPIRY UNVERIFIED")+" | target=0x"+check.Target.ToString("X8")+" | old="+check.Primary.ToString("R")+" | new="+expiry.ToString("R")); return verified;
            } finally { CloseHandle(writer); }
        }
        void SecurityCancelScan() { if(securityWorker!=null) { securityWorker.Cancelled=true; if(securityWorker.Done) securityWorker=null; } }
        public bool StopSecurity(string reason) {
            bool was=SecurityEnabled||securityBinding!=null; SecurityEnabled=false; SecurityCancelScan(); bool clean=true;
            SecurityBinding b=securityBinding; securityBinding=null;
            if(b!=null) {
                float current;
                if(!Connected) clean=true; // process ended; no live memory to restore
                else if(!SecuritySignatures()||!SecuritySame(b)||!ReadSingle(b.Address+0xBC,out current)) clean=false;
                else if(current==60f) clean=true;
                else if(current==2f) clean=SecurityWriteBase(b,2f,60f);
                else clean=false;
                if(!clean) securityBlockedPid=b.Pid;
                SecurityLog((clean?"RESTORE VERIFIED OR PROCESS EXITED":"RESTORE UNVERIFIED")+" | manager=0x"+b.Address.ToString("X8"));
            }
            SecurityStatus=clean?"OFF; "+reason+". Normal base restored or no write made.":"OFF; cleanup unverified. Restart BioShock before rearming.";
            if(was) SecurityLog("OFF | "+reason+" | cleanup="+clean); return clean;
        }
        public bool StartSecurity(ulong cash) {
            if(SecurityEnabled||!Connected||process.Id==securityBlockedPid||!SecuritySignatures()||!SecurityPlayer(cash)) return false;
            securityCash=cash; securityNextScan=DateTime.MinValue; securityDeadline=DateTime.UtcNow.AddSeconds(90); SecurityEnabled=true;
            SecurityStatus="Discovering SecurityManager (read-only); wait for READY."; SecurityLog("ON REQUEST | PID="+process.Id+" | player=0x"+(cash-0xAF0).ToString("X8")); return true;
        }
        public void TickSecurity(ulong cash) {
            if(!SecurityEnabled) return;
            if(cash!=securityCash||!SecurityPlayer(cash)||!SecuritySignatures()) { StopSecurity("Player/build validation lost"); return; }
            if(securityBinding!=null) {
                SecurityState s;
                if(!SecurityRead(securityBinding,out s)||s.Base!=2f) { StopSecurity("Manager identity or base changed"); return; }
                // Unknown native states remain untouched; do not cancel NPC or scripted alarms.
                if(!SecurityProfile(s)) { StopSecurity("Unverified security profile"); return; }
                if(SecurityPlayerAlarm(s)&&s.Primary>s.Now&&s.Primary-s.Now<=60f) {
                    if(!SecurityExpire(securityBinding,s)) { StopSecurity("Active cancellation not verified; no further writes"); return; }
                }
                SecurityStatus="READY | Player alarms suppressed; friendly alarms retained."; return;
            }
            if(DateTime.UtcNow>=securityDeadline) { StopSecurity("Discovery timeout"); return; }
            if(securityWorker!=null) {
                HackScanWorker w=securityWorker;
                if(!w.Done) return;
                securityWorker=null;
                if(w.Cancelled||w.Pid!=process.Id||w.Module!=module||w.Player!=cash||(Stopwatch.GetTimestamp()-w.FinishedAt)*1000.0/Stopwatch.Frequency>3000) return;
                securityNextScan=DateTime.UtcNow.AddSeconds(2);
                SecurityLog("SCAN | candidates="+w.Addresses.Count+" | incomplete="+w.Incomplete+" | ms="+w.ElapsedMs+" | error="+(w.Error??"none"));
                if(w.Error!=null||w.Incomplete!=0) return;
                var candidates=new List<SecurityBinding>();
                foreach(ulong address in w.Addresses) { uint vt; if(!Read32(address,out vt)||vt!=module+0x11482A0UL) { SecurityLog("SCAN STALE | no writes"); return; } SecurityBinding b; if(SecurityIdentity(address,out b)) candidates.Add(b); }
                if(candidates.Count!=1) { SecurityStatus="Waiting for unique SecurityManager; no writes."; return; }
                SecurityBinding selected=candidates[0]; SecurityState s;
                if(!SecurityRead(selected,out s)||!SecurityProfile(s)||s.Base!=60f||(!SecurityIdle(s)&&s.Active!=1)) { SecurityStatus="Waiting for verified security baseline; no writes."; return; }
                if(!SecurityPlayer(cash)||!SecuritySignatures()) { StopSecurity("Context changed before arm"); return; }
                securityBinding=selected; // journal before write, including uncertain writes
                if(!SecurityWriteBase(selected,60f,2f)) { StopSecurity("Base write not verified"); return; }
                SecurityLog("BASE WRITE VERIFIED | manager=0x"+selected.Address.ToString("X8")+" | 60 -> 2 | NPC durations untouched");
                SecurityStatus="READY | Player alarms suppressed; friendly alarms retained."; return;
            }
            if(DateTime.UtcNow<securityNextScan) return;
            // Avoid two full scans competing for resources. Security gets first chance
            // on each normal UI tick; hacking will yield while this worker runs.
            IntPtr reader=OpenProcess(Query|0x400|Read,false,process.Id);
            if(reader==IntPtr.Zero) { StopSecurity("Scanner handle unavailable"); return; }
            try {
                var w=new HackScanWorker(reader,process.Id,module,cash,0,0,0x11482A0UL);
                var thread=new System.Threading.Thread(w.Run); thread.IsBackground=true; thread.Priority=System.Threading.ThreadPriority.BelowNormal;
                securityWorker=w; thread.Start();
            } catch(Exception ex) { securityWorker=null; CloseHandle(reader); StopSecurity("Scanner start failed: "+ex.Message); }
        }

        public void Dispose() { if(SecurityEnabled||securityBinding!=null) StopSecurity("dispose"); else SecurityCancelScan(); if(HackingRequested||applied!=null) StopHacking("dispose"); ResetAmmoVerification(); if(handle!=IntPtr.Zero) CloseHandle(handle); handle=IntPtr.Zero; if(process!=null) process.Dispose(); process=null; module=0; VerifiedBuild=null; PlayerResolution=null; lastResolutionLog=null; lastStatProfileLog=null; lastStatProfileTime=DateTime.MinValue; lastResearchEvidenceFailure=null; }
    }
    // Additional checks for already validated snapshots after opt-in recovery only.
    internal sealed class PavilionCheck {
        internal enum Result { Reject, Wait, Verified }
        int pid, samples;
        ulong player, field;
        DateTime deadline;
        float candidate, purchase;
        internal void Clear() { pid=0; player=field=0; samples=0; deadline=DateTime.MinValue; }
        internal void Start(int process,ulong owner,ulong address,DateTime now) {
            Clear(); pid=process; player=owner; field=address; deadline=now.AddSeconds(30);
        }
        internal void ResetSamples() { samples=0; }
        internal Result Read(bool health,bool consent,int process,ulong owner,ulong address,
                             float oldCap,float oldBonus,float cap,float bonus,DateTime now) {
            float basis=health?200f:35f, step=health?35f:6f, research=health?40f:10f;
            float oldExtra=oldCap-basis-oldBonus, extra=cap-basis-bonus;
            if(!consent||pid<=0||pid!=process||player==0||owner!=player||field==0||address!=field||
               now>=deadline||now<deadline.AddSeconds(-30)||!(cap>oldCap)||!(oldBonus>=0f)||
               !(bonus>=oldBonus&&bonus<=8*step)||oldBonus%step!=0||bonus%step!=0||
               (oldExtra!=0&&oldExtra!=research)||(extra!=0&&extra!=research)||extra<oldExtra) {
                Clear(); return Result.Reject;
            }
            if(candidate!=cap||purchase!=bonus) { candidate=cap; purchase=bonus; samples=0; }
            if(++samples<3) return Result.Wait;
            ResetSamples(); return Result.Verified;
        }
    }
    internal static class AmmoProgression {
        // Six groups of three, in the same order as the inventory rows.
        internal static readonly int[] Keys={25,26,0, 27,28,4, 29,30,16, 1,2,3, 6,7,17, 22,23,24};
        internal static bool WeaponExtra(int key) {
            return key>=0 && key<RestorationRegistry.Count && Array.IndexOf(Keys,key)>=0;
        }
        internal static int Types(Game.AmmoState s,int minimum) {
            if(s==null) return 0;
            int mask=0;
            for(int j=0;j<Keys.Length;j++) {
                int k=Keys[j]; ulong addr; int n;
                switch(k-RestorationRegistry.Count) {
                    case 0: addr=s.Standard; n=s.StandardQty; break;
                    case 1: addr=s.Piercing; n=s.PiercingQty; break;
                    case 2: addr=s.Machine; n=s.MachineQty; break;
                    case 3: addr=s.MachineAnti; n=s.MachineAntiQty; break;
                    case 4: addr=s.Buck; n=s.BuckQty; break;
                    case 5: addr=s.Electric; n=s.ElectricQty; break;
                    default: addr=s.Extra[k]; n=s.ExtraQty[k]; break;
                }
                if(addr!=0 && n>=minimum && n<=(j==0?48:10000)) mask|=1<<j;
            }
            return mask;
        }
        internal static int Groups(Game.AmmoState s,int minimum) {
            int types=Types(s,minimum), mask=0;
            for(int i=0;i<6;i++) if((types&(7<<(3*i)))!=0) mask|=1<<i;
            return mask;
        }
        internal static string Name(int j) {
            switch(j) {
                case 0: return "Pistol Standard";
                case 1: return "Pistol Armor-Piercing";
                case 3: return "Machine Gun Standard";
                case 4: return "Machine Gun Anti-Personnel";
                case 6: return "Shotgun 00 Buck";
                case 7: return "Shotgun Electric Buck";
                default: return RestorationRegistry.Names[Keys[j]];
            }
        }
        internal static int Joining(bool enabled,int current,Game.AmmoState s) {
            return enabled ? Groups(s,1)&~current : 0;
        }
        internal static bool CanFollow(Game.AmmoState a,Game.AmmoState b) {
            return a!=null && b!=null && a.Inventory==b.Inventory && a.MoneyAddress==b.MoneyAddress
                && (a.Tool==0 || a.Tool==b.Tool)
                && (a.Extra[RestorationRegistry.Film]==0 || a.Extra[RestorationRegistry.Film]==b.Extra[RestorationRegistry.Film]);
        }
    }
    internal sealed class BoltCandidate {
        ulong address;
        int quantity;
        public bool Blocked;
        public void Reset() { address=0; quantity=0; Blocked=false; }
        public bool Ready(ulong next,int count) {
            if(Blocked) return false;
            if(next==0||count<2||count>10000) { Reset(); return false; }
            if(address==next&&quantity==count) { Reset(); return true; }
            address=next; quantity=count; return false;
        }
    }
    // Only XInputGetState is used. No button is sent, consumed or remapped.
    internal static class XboxInput {
        [StructLayout(LayoutKind.Sequential)]
        internal struct State {
            public uint Packet;
            public ushort Buttons;
            public byte LeftTrigger,RightTrigger;
            public short LX,LY,RX,RY;
        }
        [DllImport("xinput1_4.dll",EntryPoint="XInputGetState",ExactSpelling=true)]
        [DefaultDllImportSearchPaths(DllImportSearchPath.System32)]
        static extern uint Read14(uint slot,out State state);
        [DllImport("xinput9_1_0.dll",EntryPoint="XInputGetState",ExactSpelling=true)]
        [DefaultDllImportSearchPaths(DllImportSearchPath.System32)]
        static extern uint Read91(uint slot,out State state);
        [DllImport("user32.dll")]
        static extern IntPtr GetForegroundWindow();
        [DllImport("user32.dll")]
        static extern uint GetWindowThreadProcessId(IntPtr window,out uint pid);
        internal static bool GameInFront(int gamePid) {
            if(gamePid<=0) return false;
            try {
                uint pid;
                IntPtr window=GetForegroundWindow();
                return window!=IntPtr.Zero&&GetWindowThreadProcessId(window,out pid)!=0&&pid==(uint)gamePid;
            } catch(Exception) { return false; }
        }
        static volatile bool legacy;
        internal static bool TryState(int slot,out State state) {
            state=new State();
            if(slot<0||slot>=4) return false;
            try {
                if(!legacy) {
                    try { return Read14((uint)slot,out state)==0; }
                    catch(DllNotFoundException) { legacy=true; }
                    catch(EntryPointNotFoundException) { legacy=true; }
                }
                return Read91((uint)slot,out state)==0;
            } catch(Exception) { return false; }
        }
    }

    // Small mono PCM signals. Play asynchronously, independent of the Windows event sound scheme.
    internal static class MachineChime {
        internal static byte[] Wave(bool warning) {
            int pulses=warning?1:2, tone=warning?6600:3300;
            const int rate=22050,gap=1650;
            int samples=tone*pulses+gap*(pulses-1);
            using(var buffer=new MemoryStream())
            using(var w=new BinaryWriter(buffer)) {
                w.Write(0x46464952); w.Write(36+samples*2); w.Write(0x45564157);
                w.Write(0x20746D66); w.Write(16); w.Write((short)1); w.Write((short)1);
                w.Write(rate); w.Write(rate*2); w.Write((short)2); w.Write((short)16);
                w.Write(0x61746164); w.Write(samples*2);
                for(int i=0;i<samples;i++) {
                    int pos=i%(tone+gap);
                    double envelope=Math.Max(0,Math.Min(1,Math.Min(pos,tone-1-pos)/220.0));
                    double hz=warning?330:660+220*(i/(tone+gap));
                    w.Write((short)(8600*envelope*Math.Sin(2*Math.PI*pos*hz/rate)));
                }
                w.Flush();
                return buffer.ToArray();
            }
        }
    }

    internal sealed partial class TrainerForm : Form {
        static readonly Color Bg=Color.FromArgb(15,16,19), PanelColor=Color.FromArgb(31,32,39),
            Accent=Color.FromArgb(224,255,57), Muted=Color.FromArgb(182,184,195), White=Color.FromArgb(247,247,249),
            Good=Accent, Gold=Color.FromArgb(238,197,130), Edge=Color.FromArgb(66,67,75);

        static System.Drawing.Drawing2D.GraphicsPath RoundBox(Rectangle r,int radius) {
            var path=new System.Drawing.Drawing2D.GraphicsPath();
            int d=Math.Min(radius*2,Math.Min(r.Width,r.Height));
            path.AddArc(r.Left,r.Top,d,d,180,90);
            path.AddArc(r.Right-d,r.Top,d,d,270,90);
            path.AddArc(r.Right-d,r.Bottom-d,d,d,0,90);
            path.AddArc(r.Left,r.Bottom-d,d,d,90,90);
            path.CloseFigure();
            return path;
        }
        readonly Game game=new Game(); readonly Timer timer=new Timer();
        CheckBox machineSound;
        System.Media.SoundPlayer readyPlayer,warningPlayer;
        MemoryStream readyAudio,warningAudio;
        int noticesSeen;
        bool audioClosed;
        void DisposeTimingAudio() {
            audioClosed=true;
            if(readyPlayer!=null) readyPlayer.Dispose();
            if(warningPlayer!=null) warningPlayer.Dispose();
            if(readyAudio!=null) readyAudio.Dispose();
            if(warningAudio!=null) warningAudio.Dispose();
        }
        // The two explicit tests are also available before connecting to the game.
        // Play returning does not prove the audio device was audible.
        void MachineSound(bool warning,bool preview,string profiles) {
            if(audioClosed) return;
            string kind=(preview?"TEST ":"")+(warning?"WARNING":"READY")+" | "+profiles+" | ";
            if(!preview&&((!warning&&!game.HackingEnabled)||machineSound==null||!machineSound.Checked)) {
                Game.LogSound(kind+"MUTED"); return;
            }
            try {
                if(warning) {
                    if(warningPlayer==null) {
                        warningAudio=new MemoryStream(MachineChime.Wave(true),false);
                        warningPlayer=new System.Media.SoundPlayer(warningAudio);
                    }
                    warningPlayer.Play();
                } else {
                    if(readyPlayer==null) {
                        readyAudio=new MemoryStream(MachineChime.Wave(false),false);
                        readyPlayer=new System.Media.SoundPlayer(readyAudio);
                    }
                    readyPlayer.Play();
                }
            } catch(Exception ex) {
                Game.LogSound(kind+"FAILED | "+ex.GetType().Name);
                if(preview) ShowError("Sound preview failed","Windows could not play the test sound. Check the playback device and volume mixer.");
                return;
            }
            Game.LogSound(kind+"REQUESTED");
        }
        void PlayTimingNotice() {
            if(audioClosed) return;
            if(noticesSeen==game.SoundRevision) return;
            noticesSeen=game.SoundRevision;
            MachineSound(game.SoundWarning,false,game.SoundProfiles);
        }
        Label state, money, addressText, note, ammoStatus, ammoValues; Button connect, apply, toggle, scanAmmo, ammoToggle; NumericUpDown target;
        Game.AmmoState ammo; bool ammoArmed, machineArmed, shotgunArmed; int standardFloor, piercingFloor, machineFloor, machineAntiFloor, buckFloor, electricFloor;
        Label machineValues, machineStatus; Button machineToggle;
        Label launcherValues, launcherStatus; Button launcherToggle;
        Button crossbowToggle; Label crossbowValues,crossbowStatus; bool crossbowArmed;
        Button hackingToggle; Label hackingStatus; ComboBox hackingFactor;
        DataGridView flowGrid; Label flowSummary;
        int shownFlowRevision=-1;
        Button allAmmoToggle,securityToggle; Label allAmmoStatus,securityStatus;
        Button chemicalToggle, craftToggle; Label chemicalValues, chemicalStatus, craftValues, craftStatus;
        bool chemicalArmed, craftArmed; readonly ulong[] supplementalAddresses=new ulong[RestorationRegistry.Count];
        // Per-item recovery only. Never bypass shared inventory or write-time validation.
        const int CraftRetryLimit=4, CraftStableRequired=2, CraftWriteFailureLimit=3;
        readonly int[] craftRetryTicks=new int[RestorationRegistry.Count], craftStableTicks=new int[RestorationRegistry.Count], craftWriteFailures=new int[RestorationRegistry.Count];
        readonly bool[] craftBlocked=new bool[RestorationRegistry.Count];
        bool launcherArmed; readonly int[] registryFloors=new int[RestorationRegistry.Count];
        Button researchToggle; Label researchStatus; bool researchArmed, researchIdle; Game.ResearchState researchOwner, researchAwait;
        Label researchProgressStatus;
        Button researchRefresh;
        readonly Label[] progressPoints=new Label[11], progressLevels=new Label[11], progressStates=new Label[11];
        readonly ResearchMeter[] progressMeters=new ResearchMeter[11];
        Game.ResearchState progressLast;
        DateTime progressNext=DateTime.MinValue;
        string progressMessage;
        Label filmValues, filmStatus; Button filmToggle; bool filmArmed; ulong filmAddress;
        Label shotgunValues, shotgunStatus; Button shotgunToggle;
        Label toolValues, toolStatus; Button toolToggle;
        bool toolArmed; int toolFloor; ulong toolAddress;
        Label eveValues, eveStatus; Button eveToggle;
        readonly PavilionCheck eveWindow=new PavilionCheck();
        Game.EveState eveArmedState; bool eveArmed; int eveDeferrals;
        Label healthValues, healthStatus; Button healthToggle;
        readonly PavilionCheck healthWindow=new PavilionCheck();
        Game.HealthState healthArmedState; bool healthArmed; int healthDeferrals;
        Label adamValues, adamStatus; Button adamApply, adamToggle; NumericUpDown adamTarget;
        Game.AdamState adamArmedState; bool adamArmed; int adamFloor,adamDeferrals;
        ulong lastAddress, armedAddress; int stable; bool armed;

        // Session-only opt-in. Keep intent, never stale addresses or old inventory floors.
        [Flags] enum ResumeMode { None=0, Money=1, Adam=2, Health=4, Eve=8, Pistol=16, Machine=32, Shotgun=64, Launcher=128, Tool=256, Film=512, Research=1024, Chemical=2048, Craft=4096, Crossbow=8192, Security=16384, Hacking=32768, FollowAmmo=65536, NoReload=131072 }
        sealed class InventoryJob {
            internal readonly int Pid;
            internal readonly ulong PlayerCash;
            internal Game.AmmoState Found;
            internal string Error;
            internal string WaitReason;
            internal DateTime Finished;
            internal volatile bool Done;
            internal InventoryJob(int pid,ulong cash) { Pid=pid; PlayerCash=cash; }
            internal void Run() {
                try {
                    using(var reader=new Game()) {
                        reader.Attach();
                        ulong cash; int balance;
                        if(reader.DiscoveryProcessId!=Pid||reader.VerifiedBuild!="27327739"||!reader.Snapshot(out cash,out balance)||cash!=PlayerCash)
                            throw new InvalidOperationException("Scan owner changed");
                        Found=reader.FindAmmo();
                    }
                } catch(NoAmmoAnchorException wait) { WaitReason=wait.Message; }
                catch(Exception ex) { Error=ex.Message; }
                finally { Finished=DateTime.UtcNow; Done=true; }
            }
        }
        InventoryJob outstanding;
        sealed class InventoryWait {
            internal InventoryJob Job;
            internal ResumeMode Modes;
            internal int Pid, Empty, Failures;
            internal ulong Cash;
            internal DateTime Due;
        }
        InventoryWait pendingInventory;
        const ResumeMode InventoryModes=ResumeMode.NoReload|WeaponModes|ResumeMode.FollowAmmo|ResumeMode.Tool|ResumeMode.Film|ResumeMode.Craft;
        void StopWait(string why) {
            if(pendingInventory==null) return;
            pendingInventory=null;
            scanAmmo.Text="Find Inventory";
            if(why=="manual stop") note.Text="Inventory search stopped. Player controls unchanged.";
            InventoryLog.Add("INVENTORY WATCH STOP | "+why);
            if(ammo==null) allAmmoStatus.Text="Inventory search stopped. Use Find Inventory to restart.";
        }
        void Watch(ResumeMode modes,bool empty) {
            if(!game.Connected||game.VerifiedBuild!="27327739"||lastAddress==0||ammo!=null) return;
            StopWait("replaced");
            pendingInventory=new InventoryWait { Pid=game.DiscoveryProcessId, Cash=lastAddress,
                Modes=LighthousePolicy.KeepInventoryIntent(RecoveryEnabled,empty,false)?modes&InventoryModes:ResumeMode.None, Empty=empty?1:0, Due=DateTime.UtcNow.AddSeconds(empty?5:0) };
            scanAmmo.Text="Stop Search"; scanAmmo.Enabled=true;
            allAmmoStatus.Text=empty?"Waiting for supported ammunition. Inventory controls are off.":"Checking inventory in background.";
            InventoryLog.Add("INVENTORY WATCH | PID="+pendingInventory.Pid+" | cash="+lastAddress+" | pending="+pendingInventory.Modes);
        }
        void PollInventory() {
            InventoryWait w=pendingInventory;
            if(w==null) return;
            if(ammo!=null||!game.Connected||game.DiscoveryProcessId!=w.Pid||lastAddress!=w.Cash||recovery!=null) { StopWait("owner changed"); return; }
            if(stable<3||DateTime.UtcNow<w.Due) return;
            try {
                if(w.Job==null) {
                    if(outstanding!=null&&!outstanding.Done) return;
                    var job=new InventoryJob(w.Pid,w.Cash);
                    var worker=new System.Threading.Thread(job.Run);
                    worker.IsBackground=true; worker.Priority=System.Threading.ThreadPriority.BelowNormal;
                    worker.Start(); outstanding=job; w.Job=job;
                    allAmmoStatus.Text="Checking for ammunition in background. Player controls remain available.";
                    return;
                }
                if(!w.Job.Done) return;
                InventoryJob finished=w.Job; w.Job=null;
                if(finished.Error!=null) throw new InvalidOperationException(finished.Error);
                if(!LighthousePolicy.MayBind(w==pendingInventory,game.Connected,game.DiscoveryProcessId,finished.Pid,lastAddress,finished.PlayerCash,(DateTime.UtcNow-finished.Finished).TotalSeconds))
                    throw new InvalidOperationException("Stale scan");
                if(finished.WaitReason!=null) {
                    w.Modes=ResumeMode.None; w.Failures=0; w.Empty++;
                    int seconds=LighthousePolicy.Delay(w.Empty);
                    w.Due=DateTime.UtcNow.AddSeconds(seconds);
                    allAmmoStatus.Text=finished.WaitReason+". Next read-only scan in "+seconds+" seconds.";
                    InventoryLog.Add("INVENTORY WAIT | "+finished.WaitReason+" | next seconds="+seconds+" | inventory intent cleared");
                    return;
                }
                Game.AmmoState found=finished.Found,fresh,last;
                if(found==null||found.MoneyAddress!=lastAddress||!game.AmmoSnapshot(found.Inventory,out fresh)||!SameMap(found,fresh)||!SameRecoveryInventory(found,fresh))
                    throw new InvalidOperationException("Inventory changed after scan");
                if(!game.AmmoSnapshot(found.Inventory,out last)||!SameMap(fresh,last)||!SameRecoveryInventory(fresh,last)
                    ||!LighthousePolicy.MayBind(w==pendingInventory,game.Connected,game.DiscoveryProcessId,finished.Pid,lastAddress,last.MoneyAddress,(DateTime.UtcNow-finished.Finished).TotalSeconds))
                    throw new InvalidOperationException("Inventory changed before binding");
                ResumeMode resume=LighthousePolicy.KeepInventoryIntent(RecoveryEnabled,w.Empty>0,false)?w.Modes:ResumeMode.None;
                StopWait("validated");
                RecoverInventoryModes(last,resume);
                DisplayAllAmmo(last);
                recoveryStatus.Text="Inventory ready. Verify counts before enabling any remaining features.";
                note.Text="Inventory found. Verify quantities in Inventory before enabling remaining features.";
                InventoryLog.Add("INVENTORY READY | slots="+last.Slots+" | resumed="+(ActiveModes()&InventoryModes)+" | requested="+resume);
            } catch(Exception ex) {
                if(pendingInventory!=w) { ClearAmmo(); InventoryLog.Add("INVENTORY BIND ERROR | "+ex.Message); return; }
                w.Job=null; w.Failures++; w.Due=DateTime.UtcNow.AddSeconds(5);
                InventoryLog.Add("INVENTORY WATCH RETRY | "+w.Failures+" | "+ex.Message);
                allAmmoStatus.Text="Inventory unavailable. Retry "+w.Failures+"/6. Player controls remain available.";
                if(w.Failures>=6) { StopWait("six validation errors"); recoveryStatus.Text="Inventory scan failed. Check log and use Find Inventory."; }
            }
        }
        sealed class RecoveryRequest {
            internal bool HadProgress;
            public ResumeMode Modes;
            public int Pid, MoneyTarget, AdamTarget, HackingFactor, Attempts, StableSamples;
            public bool NeedInventory;
            public ulong Candidate;
            public int TimingWaits;
            public DateTime Deadline, NextAttempt;
        }
        RecoveryRequest recovery;
        CheckBox autoRecovery;
        Label recoveryStatus;
        bool RecoveryEnabled { get { return autoRecovery!=null && autoRecovery.Checked && game.Connected && game.VerifiedBuild=="27327739"; } }
        ResumeMode ActiveModes() {
            ResumeMode m=ResumeMode.None;
            if(armed) m|=ResumeMode.Money; if(adamArmed) m|=ResumeMode.Adam;
            if(healthArmed) m|=ResumeMode.Health; if(eveArmed) m|=ResumeMode.Eve;
            if(followAmmo) m|=ResumeMode.FollowAmmo;
            if(reloadArmed) m|=ResumeMode.NoReload;
            if(ammoArmed) m|=ResumeMode.Pistol; if(machineArmed) m|=ResumeMode.Machine;
            if(shotgunArmed) m|=ResumeMode.Shotgun; if(launcherArmed) m|=ResumeMode.Launcher;
            if(toolArmed) m|=ResumeMode.Tool; if(filmArmed) m|=ResumeMode.Film;
            if(chemicalArmed) m|=ResumeMode.Chemical; if(craftArmed) m|=ResumeMode.Craft; if(crossbowArmed) m|=ResumeMode.Crossbow;
            // A boosted photo whose native result has not been verified is never replayed.
            if(researchArmed && researchAwait==null) m|=ResumeMode.Research;
            if(game.SecurityEnabled) m|=ResumeMode.Security;
            if(game.HackingEnabled) m|=ResumeMode.Hacking;
            return m;
        }
        bool HasMode(ResumeMode m,ResumeMode flag) { return (m&flag)!=0; }
        void RecoveryLockControls() {
            scanAmmo.Enabled=false; apply.Enabled=false; toggle.Enabled=false; target.Enabled=false;
            allAmmoToggle.Enabled=false; securityToggle.Enabled=false;
            hackingToggle.Enabled=game.HackingSuspended; hackingFactor.Enabled=false;
            adamApply.Enabled=false; adamToggle.Enabled=false; adamTarget.Enabled=false;
            researchToggle.Enabled=false; healthToggle.Enabled=false; eveToggle.Enabled=false;
            ammoToggle.Enabled=false; machineToggle.Enabled=false; shotgunToggle.Enabled=false;
            launcherToggle.Enabled=false; toolToggle.Enabled=false; filmToggle.Enabled=false; chemicalToggle.Enabled=false; craftToggle.Enabled=false; crossbowToggle.Enabled=false;
        }
        void CancelRecovery(string reason) {
            StopWait(reason);
            if(recovery==null) return;
            recovery=null;
            if(autoRecovery.Checked) autoRecovery.Checked=false;
            InventoryLog.Add("RECOVERY CANCEL | "+reason+" | no automatic writes resumed");
            recoveryStatus.Text="Recovery stopped: "+reason+". Re-enable manually.";
            Disarm(); ClearAmmo(); ResetSnapshot();
        }
        bool BeginRecovery(string reason) {
            if(!RecoveryEnabled) return false;
            if(recovery!=null) return true;
            if(lastAddress==0&&ammo==null) return false;
            ResumeMode modes=ActiveModes();
            if(HasMode(modes,ResumeMode.Security)&&!game.StopSecurity("transition recovery")) modes&=~ResumeMode.Security;
            DisplaySecurity();
            bool need=pendingInventory!=null||ammo!=null||discoveryOn||(modes&(ResumeMode.Pistol|ResumeMode.Machine|ResumeMode.Shotgun|ResumeMode.Launcher|ResumeMode.Tool|ResumeMode.Film|ResumeMode.Chemical|ResumeMode.Craft|ResumeMode.Crossbow))!=0;
            if(modes==ResumeMode.None&&!need) return false;
            int hackingIntent=game.HackingFactor;
            if(HasMode(modes,ResumeMode.Hacking)) game.SuspendHacking(reason);
            if(researchAwait!=null) InventoryLog.Add("RECOVERY | research not retained: previous native result unverified | track="+Game.ResearchNames[researchAwait.Index]+" | original points="+researchAwait.Scores[researchAwait.Index]+" | expected maximum="+researchAwait.Maximum+" | boosted pending score="+researchAwait.Target+" | no automatic replay");
            recovery=new RecoveryRequest { HadProgress=progressLast!=null&&LighthousePolicy.HasProgress(progressLast.Scores), Modes=modes, Pid=game.DiscoveryProcessId, MoneyTarget=(int)target.Value, AdamTarget=adamFloor, HackingFactor=hackingIntent, NeedInventory=need,
                Deadline=DateTime.UtcNow.AddSeconds(120), NextAttempt=DateTime.UtcNow.AddSeconds(3) };
            InventoryLog.Add("RECOVERY BEGIN | "+reason+" | PID="+recovery.Pid+" | previous intent="+modes+" | inventory="+need);
            Disarm(); ClearAmmo(); ResetSnapshot(); RecoveryLockControls();
            recoveryStatus.Text="Suspended: waiting for stable loaded player. All writes blocked.";
            return true;
        }
        static bool SameRecoveryInventory(Game.AmmoState a,Game.AmmoState b) {
            return a!=null&&b!=null&&a.Same(b)&&a.Slots==b.Slots&&a.Tool==b.Tool&&a.Extra[RestorationRegistry.Film]==b.Extra[RestorationRegistry.Film]
                &&a.StandardQty==b.StandardQty&&a.PiercingQty==b.PiercingQty&&a.MachineQty==b.MachineQty&&a.MachineAntiQty==b.MachineAntiQty
                &&a.BuckQty==b.BuckQty&&a.ElectricQty==b.ElectricQty&&a.ToolQty==b.ToolQty&&a.SameExtraCounts(b);
        }
        void SetRecoveredButton(Button button,Label label,string title) {
            button.Text=title+": ON"; button.BackColor=Accent; button.Enabled=true;
            label.Text="Recovered automatically; fresh validated target.";
        }
        void RecoverInventoryModes(Game.AmmoState s,ResumeMode modes,bool isRecovery=true) {
            if(s==null) return;
            ammo=s;
            if(isRecovery&&HasMode(modes,ResumeMode.NoReload)) SetReload(true,"Rechecking equipped weapon after recovery.");
            followAmmo=HasMode(modes,ResumeMode.FollowAmmo);
            if(HasMode(modes,ResumeMode.Pistol)&&s.HasPistol) {
                standardFloor=s.StandardQty>=2?s.StandardQty:0; piercingFloor=s.PiercingQty>=2?s.PiercingQty:0; registryFloors[0]=s.ExtraQty[0]>=2?s.ExtraQty[0]:0;
                ammoArmed=true; SetRecoveredButton(ammoToggle,ammoStatus,"Unlimited Pistol Ammo");
            }
            if(HasMode(modes,ResumeMode.Machine)&&(s.MachineQty>0||s.MachineAntiQty>0||s.ExtraQty[RestorationRegistry.MachineAP]>=2)) {
                machineFloor=s.MachineQty>=2?s.MachineQty:0; machineAntiFloor=s.MachineAntiQty>=2?s.MachineAntiQty:0; registryFloors[RestorationRegistry.MachineAP]=s.ExtraQty[RestorationRegistry.MachineAP]>=2?s.ExtraQty[RestorationRegistry.MachineAP]:0;
                machineArmed=true; SetRecoveredButton(machineToggle,machineStatus,"Unlimited Machine Gun Ammo");
            }
            if(HasMode(modes,ResumeMode.Shotgun)&&(s.BuckQty>0||s.ElectricQty>0||s.ExtraQty[RestorationRegistry.ExplodingBuck]>=2)) {
                buckFloor=s.BuckQty>=2?s.BuckQty:0; electricFloor=s.ElectricQty>=2?s.ElectricQty:0; CaptureExplodingBuck(s); shotgunArmed=true; SetRecoveredButton(shotgunToggle,shotgunStatus,"Unlimited Shotgun Ammo");
            }
            if(HasMode(modes,ResumeMode.Launcher)&&(s.ExtraQty[1]>=2||s.ExtraQty[2]>=2||s.ExtraQty[3]>=2)) {
                for(int i=1;i<4;i++) registryFloors[i]=s.ExtraQty[i]>=2?s.ExtraQty[i]:0;
                launcherArmed=true; SetRecoveredButton(launcherToggle,launcherStatus,"Unlimited Grenade Launcher Ammo");
            }
            if(HasMode(modes,ResumeMode.Tool)&&s.Tool!=0&&s.ToolQty>0) {
                toolAddress=s.Tool; toolFloor=Math.Max(2,s.ToolQty); toolArmed=true; SetRecoveredButton(toolToggle,toolStatus,"Unlimited Auto-Hack Tools");
            }
            if(HasMode(modes,ResumeMode.Film)&&s.Extra[RestorationRegistry.Film]!=0&&s.ExtraQty[RestorationRegistry.Film]>=2) {
                filmAddress=s.Extra[RestorationRegistry.Film]; registryFloors[RestorationRegistry.Film]=s.ExtraQty[RestorationRegistry.Film]; filmArmed=true;
                SetRecoveredButton(filmToggle,filmStatus,"Unlimited Camera Film");
            }
            if(HasMode(modes,ResumeMode.Chemical)&&EligibleSupplement(s,false)) ArmSupplement(s,false,isRecovery);
            if(HasMode(modes,ResumeMode.Crossbow)&&EligibleCrossbow(s)) ArmCrossbow(s,isRecovery);
            if(HasMode(modes,ResumeMode.Craft)&&EligibleSupplement(s,true)) ArmSupplement(s,true,true);
            else if(HasMode(modes,ResumeMode.Craft)) InventoryLog.Add("CRAFT RECOVERY NOT RESUMED | no verified ordinary crafting names in new inventory");
            FollowPickups(s);
            DisplayAmmo(s); if(isRecovery) DiscoveryAnchor(s);
            InventoryLog.Add((isRecovery?"RECOVERY":"MASTER AMMO")+" inventory targets | pistol="+standardFloor+"/"+piercingFloor+"/"+registryFloors[0]+" | machine="+machineFloor+"/"+machineAntiFloor+"/"+registryFloors[RestorationRegistry.MachineAP]+" | shotgun="+buckFloor+"/"+electricFloor+"/"+registryFloors[RestorationRegistry.ExplodingBuck]+" | launcher="+registryFloors[1]+"/"+registryFloors[2]+"/"+registryFloors[3]+" | film="+registryFloors[RestorationRegistry.Film]+" | tools="+toolFloor);
        }
        void TickRecovery() {
            RecoveryRequest r=recovery;
            if(r==null) return;
            if(!RecoveryEnabled||game.DiscoveryProcessId!=r.Pid) { CancelRecovery("connection or consent changed"); return; }
            DateTime now=DateTime.UtcNow;
            if(now>=r.Deadline||r.Attempts>=6) { CancelRecovery("retry limit reached"); return; }
            ulong a; int v;
            bool hacking=HasMode(r.Modes,ResumeMode.Hacking);
            if(!game.Snapshot(out a,out v)) {
                r.Candidate=0; r.StableSamples=0; r.TimingWaits=0;
                if(hacking) game.ObserveHackingRecovery(r.Pid,0,0);
                recoveryStatus.Text="Loading / player unavailable. Writes suspended."; return;
            }
            if(a!=r.Candidate) { r.Candidate=a; r.StableSamples=1; r.TimingWaits=0; }
            else if(r.StableSamples<Game.RecoverySamples) r.StableSamples++;
            bool timingReady=!hacking||game.ObserveHackingRecovery(r.Pid,a,r.StableSamples);
            addressText.Text="Recovering player: 0x"+a.ToString("X8");
            recoveryStatus.Text="Validating loaded player ("+r.StableSamples+"/"+Game.RecoverySamples+"). Writes suspended.";
            if(r.StableSamples<Game.RecoverySamples) return;
            // Allow late initialization of the two rates without holding up
            // unrelated toggles indefinitely. This phase only reads the game.
            if(!timingReady&&r.TimingWaits++<8) {
                recoveryStatus.Text="Checking hacking speed on the loaded player. Writes suspended."; return;
            }
            if(now<r.NextAttempt) return;
            r.Attempts++; r.NextAttempt=now.AddSeconds(5);
            InventoryLog.Add("PLAYER RECOVERY ATTEMPT | "+r.Attempts+"/6 | stable samples="+r.StableSamples);
            Game.HealthState h=null; Game.EveState e=null; Game.AdamState d=null; Game.ResearchState research=null;
            string why="";
            try {
                if(r.HadProgress) {
                    Game.ResearchState first,second;
                    if(!game.ResearchProgressSnapshot(a,out first,out why)||!game.ResearchProgressSnapshot(a,out second,out why)
                        ||!first.SameOwner(second)||!first.SameScores(second)) throw new InvalidOperationException("Research identity not stable");
                    if(LighthousePolicy.ResetLikely(true,second.Scores)) {
                        InventoryLog.Add("POSSIBLE NEW GAME | prior research now zero | discarded all pending modes");
                        if(HasMode(r.Modes,ResumeMode.Hacking)) game.StopHacking("possible new game");
                        r.Modes=ResumeMode.None; r.NeedInventory=true;
                        note.Text="Possible new game. Previous toggles cleared. Verify this character and re-enable manually.";
                    }
                }
                if(HasMode(r.Modes,ResumeMode.Health)&&(!game.HealthSnapshot(out h)||h.MoneyAddress!=a)) h=null;
                if(HasMode(r.Modes,ResumeMode.Eve)&&(!game.EveSnapshot(out e)||e.MoneyAddress!=a)) e=null;
                if(HasMode(r.Modes,ResumeMode.Adam)) {
                    string adamIssue;
                    if(game.ReadAdam(out d,out adamIssue)!=Game.AdamResult.Verified||d.MoneyAddress!=a) {
                        InventoryLog.Add("RECOVERY ADAM NOT RESUMED | "+(adamIssue??"player changed")); d=null;
                    }
                }
                if(HasMode(r.Modes,ResumeMode.Research)&&(!game.ResearchSnapshot(out research,out why)||research.Money!=a||research.Count!=0)) research=null;
                ulong check; int balance;
                if(!RecoveryEnabled||game.DiscoveryProcessId!=r.Pid||!game.Snapshot(out check,out balance)||check!=a) throw new InvalidOperationException("Player changed during recovery");
                if(DateTime.UtcNow>=r.Deadline) { CancelRecovery("recovery deadline elapsed"); return; }
                // Resource ticks resume later. Hacking rechecks the stable player before applying timing.
                lastAddress=a; stable=3;
                target.Enabled=true; adamTarget.Enabled=true;
                if(HasMode(r.Modes,ResumeMode.Money)&&r.MoneyTarget>0&&r.MoneyTarget<=500) {
                    target.Value=r.MoneyTarget; armed=true; armedAddress=a; target.Enabled=false;
                    SetRecoveredButton(toggle,note,"Unlimited Money");
                }
                if(h!=null) { healthWindow.Start(r.Pid,a,h.Address,DateTime.UtcNow); healthArmedState=h; healthArmed=true; SetRecoveredButton(healthToggle,healthStatus,"Unlimited Health"); InventoryLog.Add("HEALTH ON | recovery | capacity="+h.Capacity); }
                if(e!=null) { eveWindow.Start(r.Pid,a,e.Address,DateTime.UtcNow); eveArmedState=e; eveArmed=true; SetRecoveredButton(eveToggle,eveStatus,"Unlimited EVE"); InventoryLog.Add("EVE ON | recovery | capacity="+e.Capacity); }
                if(d!=null&&r.AdamTarget>0&&r.AdamTarget<=3360) {
                    InventoryLog.Add("ADAM ON | recovery | current="+d.Current+" | target="+r.AdamTarget);
                    adamDeferrals=0; adamTarget.Value=r.AdamTarget; adamArmedState=d; adamFloor=r.AdamTarget; adamArmed=true; adamTarget.Enabled=false; SetRecoveredButton(adamToggle,adamStatus,"Unlimited ADAM");
                }
                if(HasMode(r.Modes,ResumeMode.Research)&&research==null) InventoryLog.Add("RECOVERY research not resumed | "+why+" | requires empty photo queue and valid arrays");
                if(research!=null) { researchOwner=research; researchAwait=null; researchIdle=true; researchArmed=true; SetRecoveredButton(researchToggle,researchStatus,"Instant Maximum Research"); }

                if(HasMode(r.Modes,ResumeMode.Security)) game.StartSecurity(a);
                if(HasMode(r.Modes,ResumeMode.Hacking)&&!game.ResumeHacking(r.HackingFactor,a)) {
                    game.StopHacking("transition resume validation failed");
                    InventoryLog.Add("RECOVERY hacking not resumed | "+game.HackingStatus);
                }
                DisplayHacking(); DisplaySecurity();
                ResumeMode resumed=ActiveModes();
                recovery=null; DisplayHacking(); DisplayAllAmmo(null);
                InventoryLog.Add("PLAYER RECOVERY COMPLETE | PID="+r.Pid+" | cash=0x"+a.ToString("X8")+" | resumed="+resumed+" | not resumed="+((r.Modes&~InventoryModes)&~resumed)+" | inventory requested="+r.NeedInventory);
                recoveryStatus.Text="Player ready. Resumed: "+resumed+"."+(r.NeedInventory?" Inventory checked separately.":"");
                if(r.NeedInventory) Watch(r.Modes,false);
                scanAmmo.Enabled=true; toggle.Enabled=true; apply.Enabled=!armed; researchToggle.Enabled=true;
            } catch(Exception ex) {
                recovery=r;
                // Suspend a completed timing change before retrying the remaining recovery work.
                if(HasMode(r.Modes,ResumeMode.Hacking)&&game.HackingEnabled) game.SuspendHacking("recovery retry");
                Disarm(); ClearAmmo(); ResetSnapshot(); RecoveryLockControls();
                r.Candidate=0; r.StableSamples=0; r.TimingWaits=0; r.NextAttempt=DateTime.UtcNow.AddSeconds(5);
                InventoryLog.Add("RECOVERY RETRY | "+ex.Message);
                recoveryStatus.Text="Recovery attempt failed: "+ex.Message+". Writes suspended.";
                if(r.Attempts>=6) CancelRecovery("six unsuccessful attempts");
            }
        }

        // Read-only monitor state is separate from all operational inventory addresses.
        bool discoveryOn;
        Game.AmmoState discoverySeed;
        Game.DiscoverySample discoveryPrevious;
        DateTime discoveryNext=DateTime.MinValue;
        int discoveryFailures;
        string discoveryLastMode;
        Label discoveryStatus;
        Button discoveryToggle;
        TextBox discoveryNote;
        readonly string discoveryPath=Path.Combine(AppDomain.CurrentDomain.BaseDirectory,"Discovery_Diagnostic.txt");
        void DiscoveryLog(string message) {
            File.AppendAllText(discoveryPath,DateTime.Now.ToString("yyyy-MM-dd HH:mm:ss.fff")+" | "+message+Environment.NewLine);
        }
        void DiscoveryStopOnError(Exception ex) {
            discoveryOn=false; discoverySeed=null; discoveryPrevious=null;
            discoveryToggle.Text="Discovery: OFF"; discoveryToggle.BackColor=Bg;
            discoveryStatus.Text="Discovery stopped: "+ex.Message;
        }
        void DiscoveryReset(string why) {
            if(discoverySeed!=null && discoveryOn) {
                try { DiscoveryLog("ANCHOR CLEARED | "+why); } catch(Exception ex) { DiscoveryStopOnError(ex); }
            }
            discoverySeed=null; discoveryPrevious=null; discoveryFailures=0; discoveryLastMode=null;
            if(discoveryOn) discoveryStatus.Text="Waiting for a fresh Find Inventory scan.";
        }
        void DiscoveryAnchor(Game.AmmoState selected) {
            if(!discoveryOn) return;
            try {
                DiscoveryReset("fresh selection");
                if(!discoveryOn) return;
                discoverySeed=selected; discoveryNext=DateTime.MinValue;
                DiscoveryLog("ANCHOR | PID "+game.DiscoveryProcessId+" | build "+game.VerifiedBuild+" | player=0x"+(selected.MoneyAddress-0xAF0).ToString("X8")+" | inventory=0x"+selected.Inventory.ToString("X8"));
                discoveryStatus.Text="Inventory selected. Collecting baseline...";
            } catch(Exception ex) { DiscoveryStopOnError(ex); }
        }
        void ToggleDiscovery() {
            try {
                if(discoveryOn) {
                    DiscoveryLog("MONITOR OFF"); discoveryOn=false; DiscoveryReset("manual stop");
                    discoveryToggle.Text="Discovery: OFF"; discoveryToggle.BackColor=Bg;
                    discoveryStatus.Text="Off. Existing trainer modifications are unchanged."; return;
                }
                if(!game.Connected||game.VerifiedBuild!="27327739") { note.Text=discoveryStatus.Text="Connect to verified build 27327739 first."; return; }
            DiscoveryLog("MONITOR ON | "+Program.VersionLabel+" | 14 base slots; guarded sparse/extended window up to 48; 48 discovery probes; compiled exact craft names; compiled ammo registry");
                discoveryOn=true; discoveryToggle.Text="Discovery: ON"; discoveryToggle.BackColor=Accent;
                discoveryStatus.Text="Waiting for Find Inventory; pause game for scan.";
                if(ammo!=null) DiscoveryAnchor(ammo);
            } catch(Exception ex) { DiscoveryStopOnError(ex); }
        }
        void MarkDiscovery() {
            if(!discoveryOn&&!game.HackingEnabled) { note.Text="Enable Discovery or Slow Flow before logging a note."; return; }
            if(String.IsNullOrWhiteSpace(discoveryNote.Text)) { note.Text="Enter a note first."; return; }
            if(game.HackingEnabled) {
                game.MarkFlow(discoveryNote.Text);
                if(!discoveryOn) { discoveryNote.Clear(); note.Text="Slow Flow note logged."; return; }
            }
            try {
                DiscoveryLog("USER NOTE | "+discoveryNote.Text.Replace("\r"," ").Replace("\n"," "));
                if(discoveryPrevious!=null) {
                    var context=new List<string>();
                    foreach(string row in discoveryPrevious.Slots) if(row!=null&&(row.Contains("category=QUEST_")||row.Contains("category=UNCLASSIFIED_OBJECT")||row.Contains("category=KNOWN_SIGNATURE_PENDING"))) context.Add(row);
                    DiscoveryLog("NOTE CONTEXT | previous verified sample | quest or unresolved rows="+context.Count+Environment.NewLine+String.Join(Environment.NewLine,context.ToArray()));
                }
                discoveryNote.Clear(); discoveryNext=DateTime.MinValue; note.Text=game.HackingEnabled?"Discovery and Slow Flow note logged.":"Discovery note logged.";
            } catch(Exception ex) { DiscoveryStopOnError(ex); }
        }
        void TickDiscovery() {
            if(!discoveryOn||ammo==null||mapTicks!=0||stable<3||DateTime.UtcNow<discoveryNext) return;
            if(discoverySeed==null||!Game.Overlap(discoverySeed,ammo)) {
                Game.AmmoState confirmed;
                discoveryNext=DateTime.UtcNow.AddSeconds(1);
                if(ammo.MoneyAddress!=lastAddress||!game.AmmoSnapshot(ammo.Inventory,out confirmed)||!SameMap(ammo,confirmed)) return;
                DiscoveryAnchor(confirmed);
                if(!discoveryOn||discoverySeed==null) return;
            }
            discoveryNext=DateTime.UtcNow.AddSeconds(1);
            try {
                Game.DiscoverySample sample; string reason;
                if(!game.ObserveInventory(discoverySeed,out sample,out reason)) {
                    discoveryFailures++;
                    if(discoveryFailures==1) DiscoveryLog("SAMPLE SKIPPED | "+reason);
                    discoveryStatus.Text="Sample skipped: "+reason;
                    if(discoveryFailures>=3) DiscoveryReset("three consecutive invalid samples");
                    return;
                }
                discoveryFailures=0;
                string mode="inventory toggles="+(ammoArmed||machineArmed||shotgunArmed||launcherArmed||toolArmed||filmArmed||chemicalArmed||craftArmed||crossbowArmed?"ON (quantity changes may be trainer-influenced)":"OFF");
                if(mode!=discoveryLastMode) { DiscoveryLog("MODE | "+mode); discoveryLastMode=mode; }
                bool baseline=discoveryPrevious==null, structural=baseline;
                for(int i=0;i<48;i++) if(baseline||sample.Shape[i]!=discoveryPrevious.Shape[i]) { structural=true; break; }
                var lines=new List<string>();
                for(int i=0;i<48;i++) if(baseline||sample.Slots[i]!=discoveryPrevious.Slots[i]) lines.Add((baseline?"BASELINE | ":"CHANGE | ")+sample.Slots[i]+(!baseline?" | previous: "+discoveryPrevious.Slots[i]:""));
                if(structural) {
                    DiscoveryLog("STRUCTURE | last nonzero probe="+sample.LastNonzero+" (not a verified count) | unknown ammo candidates="+sample.UnknownAmmo+" | unclassified objects="+sample.OtherObjects+" | "+mode);
                    DiscoveryLog("HEADER | "+sample.Header);
                    DiscoveryLog("TAIL | "+sample.Tail);
                }
                if(lines.Count>0) DiscoveryLog(String.Join(Environment.NewLine,lines.ToArray()));
                discoveryPrevious=sample;
                discoveryStatus.Text="Monitoring (read-only) | Unknown ammo candidates: "+sample.UnknownAmmo+" | Other unclassified: "+sample.OtherObjects+"\nLast nonzero probe: "+sample.LastNonzero+" (not an inventory count)."+(sample.Pheromone==null?"":"   |   Big Daddy Pheromone: "+sample.Pheromone);
            } catch(Exception ex) { DiscoveryStopOnError(ex); }
        }
        void StartUpdates() {
            timer.Interval=250; timer.Tick+=delegate {
                TimedTick();
                UpdateRecording();
                if(recovery!=null) addressText.Text="Recovery: "+(recoveryStatus.Text.Length>48?recoveryStatus.Text.Substring(0,45)+"...":recoveryStatus.Text);
                else if(pendingInventory!=null) addressText.Text=pendingInventory.Job!=null?"Player ready | scanning inventory":"Player ready | waiting for supported inventory";
                else if(mapTicks>0) addressText.Text="Inventory paused | checking slots "+mapTicks+"/8";
            }; timer.Start();
            FormClosed+=delegate { StopRecording("trainer closed"); timer.Stop(); DisposeTimingAudio(); ClearSecurity("trainer closed"); ClearHacking("trainer closed"); ClearResearch("Trainer closed."); DiscoveryReset("trainer closed"); Disarm(); ClearAmmo(); ClearEve(); ClearHealth(); ClearAdam(); game.Dispose(); };
        }
        sealed class ResearchMeter : Control {
            int percent=-1;
            public int Percent { get { return percent; } set { if(percent!=value) { percent=value; Invalidate(); } } }
            public ResearchMeter() { DoubleBuffered=true; TabStop=false; BackColor=PanelColor; }
            protected override void OnPaint(PaintEventArgs e) {
                base.OnPaint(e);
                int w=Math.Max(0,ClientSize.Width-4), h=8, y=(ClientSize.Height-h)/2;
                using(var bg=new SolidBrush(Edge)) e.Graphics.FillRectangle(bg,2,y,w,h);
                if(percent>=0) using(var fill=new SolidBrush(percent==100?Good:Gold)) e.Graphics.FillRectangle(fill,2,y,w*percent/100,h);
            }
        }
        Label ProgressCell(TableLayoutPanel table,int col,int row,string text,Color color,bool bold) {
            var l=new Label { Dock=DockStyle.Fill,AutoSize=false,Text=text,ForeColor=color,TextAlign=ContentAlignment.MiddleLeft,Margin=new Padding(5,0,5,0),Font=new Font("Segoe UI",10,bold?FontStyle.Bold:FontStyle.Regular) };
            table.Controls.Add(l,col,row); return l;
        }
        void BuildResearchProgress(Fold row) {
            researchRefresh=Action(row.Body,"Refresh progress",154,delegate { UpdateResearchProgress(true); });
            researchRefresh.Enabled=false;
            researchProgressStatus=Detail(row,"Waiting for a verified loaded player.");
            var table=new TableLayoutPanel { Height=336,ColumnCount=5,RowCount=12,BackColor=PanelColor,Margin=new Padding(0) };
            row.Body.Controls.Add(table);
            foreach(float width in new float[]{27,20,11,21,21}) table.ColumnStyles.Add(new ColumnStyle(SizeType.Percent,width));
            for(int i=0;i<12;i++) table.RowStyles.Add(new RowStyle(SizeType.Absolute,28));

            string[] headers={"Subject","Points","Level","Progress","Status"};
            for(int i=0;i<5;i++) ProgressCell(table,i,0,headers[i],Muted,true);
            for(int i=0;i<11;i++) {
                ProgressCell(table,0,i+1,Game.ResearchNames[i],White,false);
                progressPoints[i]=ProgressCell(table,1,i+1,"— / "+Game.ResearchMax[i],Muted,false);
                progressLevels[i]=ProgressCell(table,2,i+1,"— / 5",Muted,false);
                progressMeters[i]=new ResearchMeter { Dock=DockStyle.Fill,Margin=new Padding(5,0,5,0) }; table.Controls.Add(progressMeters[i],3,i+1);
                progressStates[i]=ProgressCell(table,4,i+1,"Unavailable",Muted,false);
            }
        }
        void ClearResearchProgress(string message) {
            if(researchProgressStatus==null) return;
            researchRefresh.Enabled=false;
            if(progressLast!=null||progressMessage!=message) {
                if(progressLast!=null) InventoryLog.Add("RESEARCH PROGRESS UNAVAILABLE | "+message);
                for(int i=0;i<11;i++) {
                    progressPoints[i].Text="— / "+Game.ResearchMax[i]; progressPoints[i].ForeColor=Muted;
                    progressLevels[i].Text="— / 5"; progressLevels[i].ForeColor=Muted;
                    progressStates[i].Text="Unavailable"; progressStates[i].ForeColor=Muted; progressMeters[i].Percent=-1;
                }
                researchProgressStatus.Text=message;
            }
            progressLast=null; progressMessage=message;
        }
        void UpdateResearchProgress(bool manual) {
            if(recovery!=null||stable<3||!game.Connected||game.VerifiedBuild!="27327739") {
                ClearResearchProgress(game.Connected&&game.VerifiedBuild!="27327739"?"Read-only research records are supported on build 27327739 only.":"Waiting for a verified loaded player.");
                progressNext=DateTime.MinValue; return;
            }
            researchRefresh.Enabled=true;
            if(!manual&&DateTime.UtcNow<progressNext) return;
            progressNext=DateTime.UtcNow.AddSeconds(2);
            try {
                Game.ResearchState sample; string why;
                if(!game.ResearchProgressSnapshot(lastAddress,out sample,out why)) {
                    ClearResearchProgress("Research unavailable: "+why); researchRefresh.Enabled=true; return;
                }
                if(progressLast!=null&&LighthousePolicy.ResetLikely(LighthousePolicy.HasProgress(progressLast.Scores),sample.Scores)) {
                    Game.ResearchState repeat;
                    if(game.ResearchProgressSnapshot(lastAddress,out repeat,out why)&&sample.SameOwner(repeat)&&sample.SameScores(repeat)) {
                        InventoryLog.Add("POSSIBLE NEW GAME | same session research reset | clearing active modes");
                        bool watchAgain=pendingInventory!=null||ammo!=null;
                        Disarm(); ClearAmmo(); ClearEve(); ClearHealth(); ClearAdam(); ClearSecurity("research reset"); ClearHacking("research reset");
                        ClearResearch("Research reset. Verify the loaded character."); DiscoveryReset("research reset");
                        note.Text="Possible new game. Verify this character and re-enable features manually.";
                        if(watchAgain) Watch(ResumeMode.None,true);
                    } else { progressNext=DateTime.MinValue; return; }
                }
                bool changed=progressLast==null||!progressLast.SameOwner(sample)||!progressLast.SameScores(sample);
                int completed=0, above=0;
                for(int i=0;i<11;i++) {
                    uint score=sample.Scores[i], maximum=Game.ResearchMax[i];
                    if(score==maximum) completed++; else if(score>maximum) above++;
                    if(!changed) continue;
                    progressPoints[i].Text=score.ToString()+" / "+maximum; progressPoints[i].ForeColor=White;
                    progressLevels[i].Text=ResearchProgressPolicy.Level(score,maximum)+" / 5"; progressLevels[i].ForeColor=White;
                    progressMeters[i].Percent=ResearchProgressPolicy.Percent(score,maximum);
                    progressStates[i].Text=ResearchProgressPolicy.Status(score,maximum);
                    progressStates[i].ForeColor=score==maximum?Good:score>maximum?Gold:Muted;
                }
                researchProgressStatus.Text=completed+" / 11 complete"+(above>0?"  |  "+above+" above expected cap":"")+"  •  Verified "+DateTime.Now.ToString("HH:mm:ss")+"  •  Updates every 2 seconds";
                if(changed||manual) {
                    var lines=new List<string>();
                    lines.Add("RESEARCH PROGRESS | PID="+sample.Pid+" | player=0x"+sample.Player.ToString("X8")+" | complete="+completed+"/11 | "+(manual?"manual":"automatic"));
                    for(int i=0;i<11;i++) lines.Add("RESEARCH PROGRESS | "+Game.ResearchNames[i]+" | "+sample.Scores[i]+"/"+Game.ResearchMax[i]+" | level="+ResearchProgressPolicy.Level(sample.Scores[i],Game.ResearchMax[i])+" | "+ResearchProgressPolicy.Status(sample.Scores[i],Game.ResearchMax[i]));
                    InventoryLog.Add(String.Join(Environment.NewLine,lines.ToArray()));
                }
                progressLast=sample; progressMessage=null;
            } catch(Exception ex) {
                ClearResearchProgress("Research unavailable: read failed."); researchRefresh.Enabled=true;
                InventoryLog.Add("RESEARCH PROGRESS READ FAILED | "+ex.Message);
            }
        }
        void LogUserToggle(string label,Func<bool> isOn,Action change) {
            InventoryLog.Add("USER TOGGLE REQUEST | "+label+" | before="+(isOn()?"ON":"OFF"));
            try { change(); } finally { InventoryLog.Add("USER TOGGLE RESULT | "+label+" | after="+(isOn()?"ON":"OFF")); }
        }
        void Disarm() { armed=false; armedAddress=0; toggle.Text="Unlimited Money: OFF"; toggle.BackColor=Bg; target.Enabled=true; }
        void ResetSnapshot() { ClearResearchProgress("Waiting for a verified loaded player."); progressNext=DateTime.MinValue; ClearSecurity("player reset or disconnect"); if(securityToggle!=null) securityToggle.Enabled=false; if(recovery==null||!HasMode(recovery.Modes,ResumeMode.Hacking)) ClearHacking("player reset or disconnect"); else DisplayHacking(); if(hackingToggle!=null) hackingToggle.Enabled=false; ClearResearch("Player unavailable; research OFF."); researchToggle.Enabled=false; DiscoveryReset("player reset or disconnect"); ClearEve(); ClearHealth(); ClearAdam(); lastAddress=0; stable=0; money.Text="Current money: —"; addressText.Text="Pointer address: —"; apply.Enabled=false; toggle.Enabled=false; }
        void Attach() { StopRecording("refresh"); CancelRecovery("manual connect/refresh"); autoRecovery.Checked=false; Disarm(); ClearAmmo(); ResetSnapshot(); try { game.Attach(); state.Text="Connected — build "+game.VerifiedBuild+" SHA256 verified"; state.ForeColor=Good; note.Text="Load a test save. Confirm the displayed balance matches the pause menu."; } catch(Exception ex) { if(discoveryOn) ToggleDiscovery(); state.Text="Connection unavailable"; state.ForeColor=Muted; note.Text=ex.Message; } }
        long perfPrevious, perfWindow; int perfTicks, perfOver250, perfGapOver500;
        double perfTotal, perfMax, perfMaxGap; bool perfMode;
        void TimedTick() {
            long start=Stopwatch.GetTimestamp(); bool mode=game.HackingEnabled;
            if(!game.Connected) { perfPrevious=0; perfWindow=0; perfTicks=0; perfTotal=perfMax=perfMaxGap=0; perfOver250=perfGapOver500=0; Tick(); return; }
            if(perfWindow==0||perfMode!=mode) {
                perfWindow=start; perfPrevious=0; perfTicks=0; perfTotal=perfMax=perfMaxGap=0;
                perfOver250=perfGapOver500=0; perfMode=mode;
            }
            if(perfPrevious!=0) {
                double gap=(start-perfPrevious)*1000.0/Stopwatch.Frequency;
                perfMaxGap=Math.Max(perfMaxGap,gap); if(gap>500) perfGapOver500++;
            }
            perfPrevious=start;
            try { Tick(); }
            finally {
                double ms=(Stopwatch.GetTimestamp()-start)*1000.0/Stopwatch.Frequency;
                perfTicks++; perfTotal+=ms; perfMax=Math.Max(perfMax,ms); if(ms>250) perfOver250++;
                if((start-perfWindow)*1000.0/Stopwatch.Frequency>=10000) {
                    string line=DateTime.Now.ToString("yyyy-MM-dd HH:mm:ss.fff")+" | SlowFlow="+(perfMode?"ON":"OFF")+" | ticks="+perfTicks+" | mean tick ms="+(perfTotal/perfTicks).ToString("F1")+" | max tick ms="+perfMax.ToString("F1")+" | ticks >250 ms="+perfOver250+" | max start gap ms="+perfMaxGap.ToString("F1")+" | gaps >500 ms="+perfGapOver500+Environment.NewLine;
                    try { File.AppendAllText(Path.Combine(AppDomain.CurrentDomain.BaseDirectory,"Performance_Diagnostic.txt"),line); } catch { }
                    perfWindow=0;
                }
            }
        }
        int mapTicks;
        Game.AmmoState mapSample;
        internal static bool ScanCurrent(int expectedPid,int actualPid,ulong expectedCash,ulong actualCash,double ageSeconds) {
            return expectedPid>0&&actualPid==expectedPid&&expectedCash!=0&&actualCash==expectedCash&&ageSeconds>=0&&ageSeconds<=3;
        }
        internal static bool TemporaryMap(string why) {
            return why=="Slot map changed during snapshot"||why=="Sparse or extended slot map changed during snapshot"
                ||(why!=null&&why.StartsWith("Sparse or extended window changed during snapshot:",StringComparison.Ordinal));
        }
        void HoldInventory(string reason) {
            if(mapTicks==0) InventoryLog.Add("INVENTORY HOLD | "+reason);
            mapTicks++; mapSample=null;
            foreach(var item in weaponChecks) if(!item.Blocked) item.Reset();
            foreach(var item in boltChecks) if(!item.Blocked) item.Reset();
            reloadToggle.Enabled=reloadArmed; lastMagazine=null; scanAmmo.Enabled=false; allAmmoToggle.Enabled=AnyWeaponAmmo();
            toolToggle.Enabled=toolArmed; filmToggle.Enabled=filmArmed; craftToggle.Enabled=craftArmed;
            allAmmoStatus.Text="Inventory writes paused for slot validation.";
            recoveryStatus.Text="Checking inventory only ("+mapTicks+"/8). Player features remain active.";
        }
        bool RestartEmptyInventory() {
            if(game.VerifiedBuild!="27327739" || game.LastInventoryValidation!="No supported weapon group found") return false;
            ulong live; int balance;
            if(ammo==null || !game.Snapshot(out live,out balance) || live!=lastAddress || live!=ammo.MoneyAddress) return false;
            ClearAmmo();
            Watch(ResumeMode.None,true);
            note.Text="No verified ammo records left. Searching again. Verify counts before enabling.";
            return true;
        }
        bool InventoryReady() {
            if(ammo==null||(!RecoveryEnabled&&mapTicks==0)) return true;
            if(mapTicks>=8) {
                if(!BeginRecovery("inventory recheck limit")) { ClearAmmo(); recoveryStatus.Text="Unstable inventory. Run Find Inventory."; }
                return false;
            }
            Game.AmmoState probe;
            if(!game.AmmoSnapshot(ammo.Inventory,out probe)) {
                if(RestartEmptyInventory()) return false;
                string reason=game.LastInventoryValidation;
                if(TemporaryMap(reason)) { HoldInventory(reason); return false; }
                if(!BeginRecovery("inventory map invalidated: "+reason)) ClearAmmo();
                return false;
            }
            if(!AmmoProgression.CanFollow(ammo,probe)||probe.MoneyAddress!=lastAddress) {
                if(!BeginRecovery("inventory owner or tool/film binding changed")) ClearAmmo();
                return false;
            }
            if(mapTicks==0&&SameOwnerAndAnchors(ammo,probe)&&ammo.SameOrAdded(probe)) return true;
            ForgetChangedWeaponTargets(ammo,probe);
            if(!SameMap(mapSample,probe)) {
                HoldInventory("slot or weapon identity changed"); mapSample=probe; return false;
            }
            ammo=probe;
            mapTicks=0; mapSample=null;
            if(discoveryOn) DiscoveryAnchor(probe);
            InventoryLog.Add("INVENTORY RESUMED | two matching snapshots | player features retained");
            recoveryStatus.Text="Inventory revalidated. Player features were retained.";
            return true;
        }
        internal static bool SameMap(Game.AmmoState old,Game.AmmoState next) {
            if(!SameOwnerAndAnchors(old,next)||!old.Same(next)||old.Slots!=next.Slots||old.SlotKeys==null||next.SlotKeys==null||old.SlotKeys.Length!=old.Slots||next.SlotKeys.Length!=next.Slots) return false;
            for(int i=0;i<old.Slots;i++) if(old.SlotKeys[i]!=next.SlotKeys[i]) return false;
            for(int i=0;i<old.Extra.Length;i++) if(old.Extra[i]!=next.Extra[i]) return false;
            return true;
        }
        static bool SameOwnerAndAnchors(Game.AmmoState old,Game.AmmoState next) {
            return old!=null&&next!=null&&old.MoneyAddress==next.MoneyAddress&&old.Inventory==next.Inventory
                &&old.Tool==next.Tool&&old.Extra[RestorationRegistry.Film]==next.Extra[RestorationRegistry.Film];
        }
        void Tick() {
            try {
                if(!game.Connected) { if(discoveryOn) ToggleDiscovery(); CancelRecovery("game disconnected"); autoRecovery.Checked=false; if(ammo!=null) InventoryLog.Add("Inventory cleared: game disconnected"); if(armed) note.Text="Game disconnected. Unlimited Money switched off."; Disarm(); ClearAmmo(); ResetSnapshot(); if(state.Text.StartsWith("Connected")){ state.Text="Disconnected — reconnect after restart"; state.ForeColor=Muted; game.Dispose(); } return; }
                if(recovery!=null) { TickRecovery(); return; }
                ulong a; int v;
                if(!game.Snapshot(out a,out v)) { if(BeginRecovery("player validation lost")) return; if(ammo!=null) InventoryLog.Add("Inventory cleared: player pointers invalid or money outside range"); if(armed) note.Text="Pointers invalid, disagree, or balance outside alpha range. Unlimited Money switched off."; Disarm(); ClearAmmo(); ResetSnapshot(); addressText.Text="Player blocked: "+game.PlayerResolution; return; }
                if(a!=lastAddress) { if(lastAddress!=0&&BeginRecovery("player address changed")) return; ClearSecurity("player address changed"); ClearHacking("player address changed"); ClearResearch("Player changed; research OFF."); ClearResearchProgress("Player changed; waiting for validation."); progressNext=DateTime.MinValue; DiscoveryReset("player address changed"); Disarm(); ClearAmmo(); ClearEve(); ClearHealth(); ClearAdam(); note.Text="Player address changed. Verify resources before enabling."; lastAddress=a; stable=1; } else if(stable<3) stable++;
                scanAmmo.Enabled=stable>=3;
                addressText.Text="Paths "+game.PlayerResolution+": 0x"+a.ToString("X8"); money.Text="Current money: $"+v; apply.Enabled=stable>=3&&!armed; toggle.Enabled=stable>=3;
                researchToggle.Enabled=stable>=3&&game.VerifiedBuild=="27327739";
                bool inventoryReady=InventoryReady();
                if(recovery!=null) return;
                securityToggle.Enabled=stable>=3&&game.VerifiedBuild=="27327739";
                if(game.SecurityEnabled) { game.TickSecurity(a); DisplaySecurity(); }
                hackingToggle.Enabled=stable>=3&&game.VerifiedBuild=="27327739";
                if(game.HackingEnabled) {
                    game.TickHacking(a,RecoverDuringTimingCheck); DisplayHacking();
                    if(recovery!=null) return;
                }
                UpdateResearchProgress(false);
                TickResearch();
                if(pendingInventory!=null) PollInventory();
                else if(inventoryReady) { TickDiscovery(); TickAmmo(); }
                if(recovery!=null) return;
                TickEve();
                TickHealth();
                TickAdam();
                if(armed && a!=armedAddress) { Disarm(); note.Text="Address changed. Unlimited Money switched off."; return; }
                if(armed && v<(int)target.Value) { if(!game.Set(a,v,(int)target.Value)) { Disarm(); note.Text="Write or read-back check failed. Unlimited Money switched off."; } }
            } catch(Exception ex) { InventoryLog.Add("Polling exception: "+ex.Message); CancelRecovery("polling exception"); Disarm(); ClearAmmo(); ResetSnapshot(); note.Text="Stopped: "+ex.Message; }
        }

        Button HiddenButton(Control parent) { var b=new Button { Visible=false, TabStop=false }; parent.Controls.Add(b); return b; }
        Label HiddenLabel(Control parent) { var l=new Label { Visible=false }; parent.Controls.Add(l); return l; }
        const ResumeMode WeaponModes=ResumeMode.Pistol|ResumeMode.Machine|ResumeMode.Shotgun|ResumeMode.Launcher|ResumeMode.Chemical|ResumeMode.Crossbow;
        bool followAmmo;
        int previousTypes;
        bool AnyWeaponAmmo() { return followAmmo||ammoArmed||machineArmed||shotgunArmed||launcherArmed||chemicalArmed||crossbowArmed; }
        int WeaponGroups() { return (ammoArmed?1:0)+(machineArmed?1:0)+(shotgunArmed?1:0)+(launcherArmed?1:0)+(chemicalArmed?1:0)+(crossbowArmed?1:0); }
        static bool AnyWeaponEligible(Game.AmmoState s) { return AmmoProgression.Groups(s,1)!=0; }
        void FollowPickups(Game.AmmoState s) {
            int current=(ammoArmed?1:0)|(machineArmed?2:0)|(shotgunArmed?4:0)|(launcherArmed?8:0)|(chemicalArmed?16:0)|(crossbowArmed?32:0);
            int add=AmmoProgression.Joining(followAmmo,current,s);
            if(add==0) return;
            // Enable observation only. Each new stack still has to pass its own stable read checks.
            if((add&1)!=0) ammoArmed=true;
            if((add&2)!=0) machineArmed=true;
            if((add&4)!=0) shotgunArmed=true;
            if((add&8)!=0) launcherArmed=true;
            if((add&16)!=0) chemicalArmed=true;
            if((add&32)!=0) crossbowArmed=true;
            string[] names={"Pistol","Machine Gun","Shotgun","Grenade Launcher","Chemical Thrower","Crossbow"};
            for(int i=0;i<6;i++) if((add&(1<<i))!=0) InventoryLog.Add("AMMO GROUP DETECTED | "+names[i]+" | watching individual quantities");
        }
        void DisplayAllAmmo(Game.AmmoState s) {
            if(allAmmoToggle==null) return;
            int types=0;
            if(ammoArmed) types+=(standardFloor>0?1:0)+(piercingFloor>0?1:0)+(registryFloors[0]>0?1:0);
            if(machineArmed) types+=(machineFloor>0?1:0)+(machineAntiFloor>0?1:0)+(registryFloors[RestorationRegistry.MachineAP]>0?1:0);
            if(shotgunArmed) types+=(buckFloor>0?1:0)+(electricFloor>0?1:0)+(registryFloors[RestorationRegistry.ExplodingBuck]>0?1:0);
            if(launcherArmed) for(int i=1;i<4;i++) if(registryFloors[i]>0) types++;
            if(chemicalArmed) foreach(int i in ChemicalItems) if(registryFloors[i]>0) types++;
            if(crossbowArmed) foreach(int i in CrossbowItems) if(registryFloors[i]>0) types++;
            bool enabled=recovery==null&&(AnyWeaponAmmo()||(mapTicks==0&&AnyWeaponEligible(s)));
            string title="Unlimited Ammo: "+(!AnyWeaponAmmo()?"OFF":types==18?"ON":"PARTIAL ("+types+"/18)");
            string status=s==null?"Find Inventory before enabling.":!AnyWeaponAmmo()?"Enable once to follow new ammo pickups.":types+"/18 replenishing. New pickups join automatically at 2+ rounds. Keep at least one round.";
            if(AnyWeaponAmmo()) {
                foreach(var item in weaponChecks) if(item.Blocked) status="A restore failed verification. Check the log and toggle ammo OFF/ON.";
                foreach(var item in boltChecks) if(item.Blocked) status="A bolt restore failed verification. Check the log and toggle ammo OFF/ON.";
            }
            Color buttonColor=AnyWeaponAmmo()?Accent:Bg;
            if(allAmmoToggle.Enabled!=enabled) allAmmoToggle.Enabled=enabled;
            if(allAmmoToggle.Text!=title) allAmmoToggle.Text=title;
            if(allAmmoToggle.BackColor!=buttonColor) allAmmoToggle.BackColor=buttonColor;
            if(allAmmoStatus.Text!=status) allAmmoStatus.Text=status;
            int present=AmmoProgression.Groups(s,1);
            string[] labels={"Pistol","Machine Gun","Shotgun","Launcher","Chemical","Crossbow"};
            Label[] values={ammoValues,machineValues,shotgunValues,launcherValues,chemicalValues,crossbowValues};
            bool[] flags={ammoArmed,machineArmed,shotgunArmed,launcherArmed,chemicalArmed,crossbowArmed};
            // Compose complete rows directly from the snapshot, not from mutable label text.
            string[] counts=s==null?new string[] {
                "Standard: —    AP: —    Anti-Personnel: —",
                "Standard: —    Anti-Personnel: —    AP: —",
                "00 Buck: —    Electric Buck: —    Exploding Buck: —",
                "Frag: —    Proximity: —    Heat-Seeking: —",
                "Napalm: —    Liquid Nitrogen: —\nElectrified Gel: —",
                "Steel-Tip: —    Incendiary: —    Trap: —"
            }:new string[] {
                "Standard: "+(s.Standard==0?"—":s.StandardQty.ToString())+"    AP: "+(s.Piercing==0?"—":s.PiercingQty.ToString())+"    Anti-Personnel: "+ExtraText(s,0),
                "Standard: "+(s.Machine==0?"—":s.MachineQty.ToString())+"    Anti-Personnel: "+(s.MachineAnti==0?"—":s.MachineAntiQty.ToString())+"    AP: "+ExtraText(s,RestorationRegistry.MachineAP),
                "00 Buck: "+(s.Buck==0?"—":s.BuckQty.ToString())+"    Electric Buck: "+(s.Electric==0?"—":s.ElectricQty.ToString())+"    Exploding Buck: "+ExtraText(s,RestorationRegistry.ExplodingBuck),
                "Frag: "+ExtraText(s,1)+"    Proximity: "+ExtraText(s,2)+"    Heat-Seeking: "+ExtraText(s,3),
                "Napalm: "+ExtraText(s,6)+"    Liquid Nitrogen: "+ExtraText(s,7)+"\nElectrified Gel: "+ExtraText(s,RestorationRegistry.ElectricGel),
                "Steel-Tip: "+ExtraText(s,RestorationRegistry.SteelBolt)+"    Incendiary: "+ExtraText(s,RestorationRegistry.IncendiaryBolt)+"    Trap: "+ExtraText(s,RestorationRegistry.TrapBolt)
            };
            for(int i=0;i<values.Length;i++) if(values[i]!=null) {
                bool partialGroup=flags[i]&&(i==0?(standardFloor==0||piercingFloor==0||registryFloors[0]==0):
                    i==1?(machineFloor==0||machineAntiFloor==0||registryFloors[4]==0):
                    i==2?(buckFloor==0||electricFloor==0||registryFloors[16]==0):
                    i==3?(registryFloors[1]==0||registryFloors[2]==0||registryFloors[3]==0):
                    i==4?(registryFloors[6]==0||registryFloors[7]==0||registryFloors[17]==0):
                    (registryFloors[22]==0||registryFloors[23]==0||registryFloors[24]==0));
                string text=labels[i]+(flags[i]&&(present&(1<<i))==0?" WAITING":partialGroup?" PARTIAL":flags[i]?" ON":" OFF")+" | "+counts[i];
                Color color=flags[i]?Good:White;
                if(values[i].Text!=text) values[i].Text=text;
                if(values[i].ForeColor!=color) values[i].ForeColor=color;
            }
        }
        void ToggleAllAmmo() {
            ResetWeaponChecks();
            if(AnyWeaponAmmo()) {
                followAmmo=false;
                for(int i=0;i<4;i++) DisarmWeapon(i,"Master OFF");
                DisarmSupplement(false,"Master OFF"); DisarmCrossbow("Master OFF"); DisplayAllAmmo(ammo); return;
            }
            if(mapTicks>0||recovery!=null||stable<3||ammo==null) return;
            Game.AmmoState s,check; if(!game.AmmoSnapshot(ammo.Inventory,out s)||!ammo.Same(s)||!AnyWeaponEligible(s)) return;
            timer.Stop();
            try {
                DisplayAmmo(s);
                ulong cash; int balance;
                if(!game.Snapshot(out cash,out balance)||cash!=lastAddress||!game.AmmoSnapshot(s.Inventory,out check)||!SameMap(s,check)||!SameRecoveryInventory(s,check)) { ClearAmmo(); return; }
                // Reuse the existing group capture rules, without resetting unrelated toggles.
                RecoverInventoryModes(check,WeaponModes|ResumeMode.FollowAmmo,false);
                InventoryLog.Add("MASTER AMMO ON | groups="+WeaponGroups()+"/6");
            } finally { DisplayAllAmmo(ammo); timer.Start(); }
        }
        void DisplaySecurity() {
            if(securityToggle==null) return;
            securityToggle.Text="Disable Security Alarms: "+(game.SecurityEnabled?"ON":"OFF"); securityToggle.BackColor=game.SecurityEnabled?Accent:Bg;
            if(!String.IsNullOrEmpty(game.SecurityStatus)) securityStatus.Text=game.SecurityStatus;
        }
        void ClearSecurity(string reason) { if(game.SecurityEnabled) game.StopSecurity(reason); DisplaySecurity(); }
        void ToggleSecurity() {
            if(game.SecurityEnabled) { ClearSecurity("manual OFF"); return; }
            if(recovery!=null||stable<3||!game.Connected||game.VerifiedBuild!="27327739") return;
            timer.Stop();
            try {
                if(!game.StartSecurity(lastAddress)) { securityStatus.Text="Could not arm: player/build validation or prior cleanup failed. Check log; restart if needed."; return; }
                DisplaySecurity();
            } finally { timer.Start(); }
        }

        void BuildFlowGrid(Fold row) {
            flowSummary=Detail(row,"");
            flowGrid=new DataGridView {
                Height=92,
                BackgroundColor=PanelColor,
                GridColor=Edge,BorderStyle=BorderStyle.None,CellBorderStyle=DataGridViewCellBorderStyle.SingleHorizontal,ShowCellToolTips=false,
                ReadOnly=true,RowHeadersVisible=false,AllowUserToAddRows=false,AllowUserToDeleteRows=false,
                AllowUserToOrderColumns=false,AllowUserToResizeRows=false,AllowUserToResizeColumns=false,
                AutoSizeColumnsMode=DataGridViewAutoSizeColumnsMode.Fill,EnableHeadersVisualStyles=false,
                ColumnHeadersHeightSizeMode=DataGridViewColumnHeadersHeightSizeMode.DisableResizing,ColumnHeadersHeight=28,
                ColumnHeadersBorderStyle=DataGridViewHeaderBorderStyle.None,SelectionMode=DataGridViewSelectionMode.FullRowSelect,
                MultiSelect=false,Font=new Font("Segoe UI",9),AccessibleName="Player timing verification"
            };
            flowGrid.DefaultCellStyle=new DataGridViewCellStyle { BackColor=PanelColor,ForeColor=White,
                SelectionBackColor=PanelColor,SelectionForeColor=White,Padding=new Padding(6,0,2,0) };
            flowGrid.ColumnHeadersDefaultCellStyle=new DataGridViewCellStyle { BackColor=Bg,ForeColor=Muted,
                SelectionBackColor=Bg,SelectionForeColor=Muted,Padding=new Padding(6,0,2,0) };
            flowGrid.RowTemplate.Height=28;
            string[] headings={"Applies to","Original speed","Status","Delay","Current speed"};
            int[] weights={23,21,19,14,23};
            for(int i=0;i<headings.Length;i++) {
                flowGrid.Columns.Add(new DataGridViewTextBoxColumn { HeaderText=headings[i],Name="flow"+i,
                    FillWeight=weights[i],SortMode=DataGridViewColumnSortMode.NotSortable });
            }
            row.Body.Controls.Add(flowGrid);
            Detail(row,"Lower speed values give you more time. Already open puzzles keep their timing.");
            DisplayFlowGrid();
        }
        void DisplayFlowGrid() {
            if(flowGrid==null) return;
            string summary=game.FlowActivity+"   /   "+(game.FlowSummary??"Enable before opening the hack menu.");
            if(flowSummary.Text!=summary) flowSummary.Text=summary;
            if(shownFlowRevision==game.FlowRevision) return;
            var data=game.FlowRows();
            flowGrid.SuspendLayout();
            try {
                while(flowGrid.Rows.Count>data.Count) flowGrid.Rows.RemoveAt(flowGrid.Rows.Count-1);
                for(int i=0;i<data.Count;i++) {
                    Game.FlowRow row=data[i];
                    if(i==flowGrid.Rows.Count) flowGrid.Rows.Add();
                    var cells=flowGrid.Rows[i].Cells;
                    string[] values={row.Device,row.Profile,row.State,row.Factor,row.Detail};
                    for(int j=0;j<values.Length;j++) if(!String.Equals(cells[j].Value as string,values[j],StringComparison.Ordinal)) cells[j].Value=values[j];
                    Color c=row.State=="READY"?Good:(row.State=="HELD"||row.State=="SUSPENDED")?Gold:Muted;
                    if(cells[2].Style.ForeColor!=c) { cells[2].Style.ForeColor=c; cells[2].Style.SelectionForeColor=c; }
                }
                flowGrid.ClearSelection();
                shownFlowRevision=game.FlowRevision;
            } finally { flowGrid.ResumeLayout(); }
        }
        bool RecoverDuringTimingCheck() {
            if(!RecoveryEnabled) return false;
            ulong check; int value;
            return (!game.Snapshot(out check,out value)||check!=lastAddress)&&BeginRecovery("player changed during hacking check");
        }
        void DisplayHacking() {
            if(hackingToggle==null) return;
            PlayTimingNotice(); DisplayFlowGrid();
            string title="Unlimited Hacking Time: "+(game.HackingSuspended?"SUSPENDED":game.HackingEnabled?"ON":"OFF");
            Color color=game.HackingRequested?Accent:Bg;
            if(hackingToggle.Text!=title) hackingToggle.Text=title;
            if(hackingToggle.BackColor!=color) hackingToggle.BackColor=color;
            hackingFactor.Enabled=recovery==null&&!game.HackingRequested;
            if(!String.IsNullOrEmpty(game.HackingStatus)&&hackingStatus.Text!=game.HackingStatus) hackingStatus.Text=game.HackingStatus;
            hackingStatus.ForeColor=game.HackingEnabled?Good:game.HackingSuspended||game.FlowActivity=="Check timing"?Gold:Muted;
        }
        void ClearHacking(string reason) {
            if(game.HackingRequested||game.SavedTimingPending) game.StopHacking(reason);
            ShowTimingReview(false);
            DisplayHacking();
        }
        void ShowTimingReview(bool show) {
            if(useSavedTiming==null) return;
            var row=rows["time"];
            if(!show) {
                if(useSavedTiming.Visible) layoutPending=true;
                useSavedTiming.Visible=false;
                return;
            }
            useSavedTiming.Visible=true;
            if(!row.Head.Open) row.Head.PerformClick();
            else ArrangePage();
            Reveal(row.Top,row.Body.Top+row.Top+useSavedTiming.Bottom+6);
        }
        void DismissTimingReview() {
            if(!game.SavedTimingPending) return;
            game.DismissSavedTiming();
            ShowTimingReview(false);
            DisplayHacking();
        }
        void UseSavedTiming() {
            if(!game.SavedTimingPending) return;
            if(recovery!=null||stable<3||!game.Connected||game.VerifiedBuild!="27327739"||hackingFactor.SelectedIndex!=1) {
                DismissTimingReview();
            } else {
                LogUserToggle("Saved 20x timing",delegate{return game.HackingRequested;},delegate {game.UseSavedTiming(lastAddress);});
                ShowTimingReview(false);
                DisplayHacking();
            }
            RefreshRows();
        }
        void ToggleHacking() {
            if(game.HackingRequested) {
                if(recovery!=null) { recovery.Modes&=~ResumeMode.Hacking; InventoryLog.Add("RECOVERY HACKING INTENT CANCELLED | manual OFF"); }
                ClearHacking("manual toggle OFF");
                if(recovery!=null) hackingToggle.Enabled=false;
                return;
            }
            if(recovery!=null||stable<3||!game.Connected||game.VerifiedBuild!="27327739") return;
            int factor=hackingFactor.SelectedIndex==0?5:hackingFactor.SelectedIndex==1?20:100;
            timer.Stop();
            try {
                game.StartHacking(factor,lastAddress);
                DisplayHacking();
                ShowTimingReview(game.SavedTimingPending);
            } finally { timer.Start(); }
        }

        void ClearResearch(string why) {
            if(researchArmed) InventoryLog.Add("Research OFF | "+why);
            researchArmed=false; researchIdle=false; researchOwner=null; researchAwait=null;
            researchToggle.Text="Instant Maximum Research: OFF"; researchToggle.BackColor=Bg; researchStatus.Text=why;
        }
        void ToggleResearch() {
            if(researchArmed) { ClearResearch("Research OFF. Previously boosted pending photos may still be processed."); return; }
            Game.ResearchState s; string why="Player not stable";
            if(stable<3||!game.ResearchSnapshot(out s,out why)||s.Money!=lastAddress||s.Count!=0) { ClearResearch("Enable with no pending photo on verified build: "+why); return; }
            Game.ResearchState check;
            if(!game.ResearchSnapshot(out check,out why)||!s.SameOwner(check)||!s.SameScores(check)||check.Count!=0) { ClearResearch("Research state changed during validation."); return; }
            researchArmed=true; researchIdle=true; researchOwner=check; researchAwait=null;
            researchToggle.Text="Instant Maximum Research: ON"; researchToggle.BackColor=Accent;
            researchStatus.Text="Ready: take a valid photo. Keep grade screen visible briefly.";
            InventoryLog.Add("Research ON | PID="+check.Pid+" | validated eleven tracks and 55 thresholds");
        }
        void TickResearch() {
            if(!researchArmed) return;
            Game.ResearchState s; string why;
            if(!game.ResearchSnapshot(out s,out why)||!researchOwner.SameOwner(s)||s.Money!=lastAddress) { ClearResearch("Research validation lost; OFF. "+why); return; }
            if(researchAwait!=null) {
                var prior=researchAwait;
                if(s.Count!=0) {
                    if(s.Count!=1||s.Pending!=prior.Pending||s.Index!=prior.Index||s.Base!=(uint)prior.Target||s.Bonus!=prior.Bonus) ClearResearch("Pending photo changed unexpectedly; OFF, no retry.");
                    return;
                }
                bool ok=s.Scores[prior.Index]==prior.Maximum;
                for(int i=0;i<11;i++) {
                    if(i!=prior.Index&&s.Scores[i]!=prior.Scores[i]) ok=false;
                    InventoryLog.Add("Research RESULT | "+Game.ResearchNames[i]+" | "+prior.Scores[i]+" -> "+s.Scores[i]);
                }
                if(!ok) { ClearResearch("Native result differs from expected; OFF. Check diagnostic."); return; }
                researchStatus.Text=Game.ResearchNames[prior.Index]+" maximum confirmed. Ready for next photo.";
                researchAwait=null; researchIdle=true; return;
            }
            if(s.Count==0) { researchIdle=true; return; }
            if(!researchIdle) return;
            researchIdle=false;
            if(s.Count!=1) { InventoryLog.Add("Research skipped | multiple pending photos"); researchStatus.Text="Multiple pending photos skipped; waiting for empty queue."; return; }
            if(s.SkipPhoto) { InventoryLog.Add("Research SKIPPED | unsupported/non-research pending photo | label="+s.PhotoLabel+" number="+s.PhotoNumber+" base="+s.Base+" bonus="+s.Bonus+" | no write"); researchStatus.Text="Unrecognized/non-research photo left untouched; waiting for empty queue."; return; }
            if(s.Target<=0||s.Target<=(int)s.Base) { researchStatus.Text="No boost required; waiting for next photo."; return; }
            if(!game.BoostResearch(s,out why)) { ClearResearch(why); return; }
            researchAwait=s;
            researchStatus.Text=Game.ResearchNames[s.Index]+": score boosted; awaiting native processing.";
        }
        void ClearAdam(string reason="player reset, disconnect or transition") {
            if(adamArmed) InventoryLog.Add("ADAM OFF | "+reason+" | target="+adamFloor);
            adamDeferrals=0;
            adamArmed=false; adamArmedState=null; adamFloor=0;
            if(adamToggle!=null) { adamToggle.Text="Unlimited ADAM: OFF"; adamToggle.BackColor=Bg; adamToggle.Enabled=false; }
            if(adamApply!=null) adamApply.Enabled=false;
            if(adamTarget!=null) adamTarget.Enabled=true;
            if(adamValues!=null) adamValues.Text="Current ADAM: —";
            if(adamStatus!=null) adamStatus.Text="Load a test save; verify ADAM before enabling.";
        }
        void DisplayAdam(Game.AdamState s) {
            adamValues.Text="Current ADAM: "+s.Current;
            adamApply.Enabled=!adamArmed; adamToggle.Enabled=true;
            if(adamStatus.Text=="Waiting for a stable player."||adamStatus.Text=="Waiting for a verified ADAM balance.")
                adamStatus.Text="ADAM verified. Check the pause menu before enabling.";
        }
        void ApplyAdam(bool unlimited) {
            if(unlimited&&adamArmed) { ClearAdam("manual toggle OFF"); adamStatus.Text="ADAM restoration OFF; existing balance unchanged."; return; }
            if(adamArmed) return;
            int amount=(int)adamTarget.Value;
            if(unlimited&&amount==0) { adamStatus.Text="Choose an ADAM target greater than zero."; return; }
            Game.AdamState s, check;
            if(stable<3||!game.AdamSnapshot(out s)||s.MoneyAddress!=lastAddress) { ClearAdam(); adamStatus.Text="ADAM not verified; no writes allowed."; return; }
            timer.Stop();
            try {
                if(!game.AdamSnapshot(out check)||!s.Same(check)||s.Current!=check.Current||check.MoneyAddress!=lastAddress) { ClearAdam(); adamStatus.Text="ADAM changed during validation. Try again."; return; }
                if(!unlimited||check.Current<amount) {
                    string why; Game.AdamState written;
                    if(game.SetAdam(check,amount,unlimited,out written,out why)!=Game.AdamResult.Verified) {
                        InventoryLog.Add("ADAM INITIAL SET FAILED | "+why+" | target="+amount);
                        ClearAdam(); adamStatus.Text="ADAM write or read-back unverified. OFF."; return;
                    }
                    check=written;
                    InventoryLog.Add("ADAM INITIAL SET VERIFIED | readback="+check.Current+" | target="+amount);
                }
                if(unlimited) {
                    adamDeferrals=0; adamArmed=true; adamArmedState=check; adamFloor=amount; adamTarget.Enabled=false;
                    InventoryLog.Add("ADAM ON | manual | current="+check.Current+" | target="+adamFloor);
                    adamToggle.Text="Unlimited ADAM: ON"; adamToggle.BackColor=Accent;
                    adamStatus.Text="Maintains target "+adamFloor+"; higher balances untouched. OFF before manual save loads; transition recovery optional.";
                } else adamStatus.Text="Set ADAM applied and read-back verified. Confirm in game.";
                DisplayAdam(check);
            } finally { timer.Start(); }
        }
        void AdamTrouble(Game.AdamResult result,string why) {
            if(result==Game.AdamResult.Recheck) {
                if(LighthousePolicy.Retry(++adamDeferrals)) {
                    InventoryLog.Add("ADAM RECHECK | "+adamDeferrals+"/3 | "+why+" | target="+adamFloor);
                    adamStatus.Text="ADAM verification pending. Rechecking next tick ("+adamDeferrals+"/3).";
                    return;
                }
                why="four consecutive checks failed, "+why;
            }
            ClearAdam(why);
            adamStatus.Text="ADAM OFF. "+why+". See Inventory_Diagnostic.txt.";
        }
        void TickAdam() {
            if(stable<3) { ClearAdam("player unstable"); adamStatus.Text="Waiting for a stable player."; return; }
            Game.AdamState s; string why;
            Game.AdamResult result=game.ReadAdam(out s,out why);
            if(result!=Game.AdamResult.Verified||s.MoneyAddress!=lastAddress) {
                if(result==Game.AdamResult.Verified) { result=Game.AdamResult.Stop; why="player address changed"; }
                if(adamArmed) AdamTrouble(result,why);
                else {
                    ClearAdam(); adamStatus.Text=game.VerifiedBuild!="27327739"?"ADAM requires build 27327739.":"Waiting for a verified ADAM balance.";
                }
                return;
            }
            DisplayAdam(s);
            if(!adamArmed) return;
            if(adamArmedState==null||!adamArmedState.Same(s)) { AdamTrouble(Game.AdamResult.Stop,"ADAM address changed"); return; }
            if(s.Current<adamFloor) {
                Game.AdamState after;
                InventoryLog.Add("ADAM RESTORE ATTEMPT | observed="+s.Current+" | target="+adamFloor);
                result=game.SetAdam(s,adamFloor,true,out after,out why);
                if(result!=Game.AdamResult.Verified) { AdamTrouble(result,why); return; }
                DisplayAdam(after);
                InventoryLog.Add("ADAM RESTORE VERIFIED | readback="+after.Current+" | target="+adamFloor);
            }
            if(adamDeferrals>0) {
                InventoryLog.Add("ADAM RECHECK RESOLVED | target="+adamFloor+" | checks="+adamDeferrals);
                adamStatus.Text="ADAM active. Maintaining at least "+adamFloor+".";
                adamDeferrals=0;
            }
        }
        void ClearEve(string reason="player reset, disconnect or transition") {
            if(eveArmed) InventoryLog.Add("EVE OFF | "+reason);
            eveWindow.Clear(); eveArmed=false; eveArmedState=null; eveDeferrals=0;
            if(eveToggle!=null) { eveToggle.Text="Unlimited EVE: OFF"; eveToggle.BackColor=Bg; eveToggle.Enabled=false; }
            if(eveValues!=null) eveValues.Text="Current EVE: — / —";
            if(eveStatus!=null) eveStatus.Text="Load a test save; verify EVE before enabling.";
        }
        void DisplayEve(Game.EveState s) {
            eveValues.Text="Current EVE: "+s.Current.ToString("0.##")+" / "+s.Capacity.ToString("0.##");
        }
        void ToggleEve() {
            if(eveArmed) { ClearEve("manual toggle OFF"); eveStatus.Text="EVE restoration OFF; existing EVE unchanged."; return; }
            Game.EveState s, check;
            if(stable<3||!game.EveSnapshot(out s)||s.MoneyAddress!=lastAddress) { ClearEve(); eveStatus.Text="EVE fields not verified; no writes allowed."; return; }
            // Recheck the same player and EVE values before arming.
            timer.Stop();
            try {
                if(!game.EveSnapshot(out check)||!s.Same(check)||s.Current!=check.Current) { ClearEve(); eveStatus.Text="EVE changed during validation. Try again."; return; }
                eveArmed=true; eveArmedState=check; eveToggle.Text="Unlimited EVE: ON"; eveToggle.BackColor=Accent; eveStatus.Text="Restores current EVE to validated capacity. OFF before manual save loads.";
            } finally { timer.Start(); }
        }
        void TickEve() {
            Game.EveState s;
            if(stable<3||!game.EveSnapshot(out s)||s.MoneyAddress!=lastAddress) {
                bool wasArmed=eveArmed; ClearEve("live player/stat snapshot rejected or unstable");
                eveStatus.Text=game.VerifiedBuild!="27327739"?"EVE alpha is validated only on build 27327739.":(wasArmed?"EVE invalid or changed. OFF; verify before re-enabling.":"Waiting for valid EVE fields."); return;
            }
            DisplayEve(s); eveToggle.Enabled=true;
            if(eveStatus.Text=="Waiting for valid EVE fields.") eveStatus.Text="EVE verified. Check the HUD before enabling.";
            if(!eveArmed) return;
            if(eveArmedState.Same(s)||eveArmedState.Upgrade(s)) eveWindow.ResetSamples();
            else if(s.Capacity>eveArmedState.Capacity && eveArmedState.MoneyAddress==s.MoneyAddress && eveArmedState.Address==s.Address) {
                PavilionCheck.Result decision=eveWindow.Read(false,RecoveryEnabled,game.DiscoveryProcessId,
                    s.MoneyAddress,s.Address,eveArmedState.Capacity,eveArmedState.Bonus,s.Capacity,s.Bonus,DateTime.UtcNow);
                if(decision==PavilionCheck.Result.Wait) {
                    eveStatus.Text="Checking delayed capacity increase. Restoration paused."; return;
                }
                if(decision==PavilionCheck.Result.Verified) {
                    InventoryLog.Add("EVE DELAYED UPGRADE VERIFIED | "+eveArmedState.Capacity+" -> "+s.Capacity+" | three stable samples | no write this tick");
                    eveArmedState=s; eveDeferrals=0;
                    eveStatus.Text="Verified upgraded capacity "+s.Capacity+". Restoration resumes next tick."; return;
                }
            } else eveWindow.ResetSamples();
            if(!eveArmedState.Same(s)&&eveArmedState.Upgrade(s)) {
                Game.EveState verified;
                if(game.EveSnapshot(out verified)&&s.Same(verified)) {
                    InventoryLog.Add("EVE UPGRADE VERIFIED | "+eveArmedState.Capacity+" -> "+s.Capacity+" | same player, new bonus | no write this tick");
                    eveArmedState=verified; eveDeferrals=0; DisplayEve(verified);
                    eveStatus.Text="Upgrade verified. Restoration remains active at "+verified.Capacity+"."; return;
                }
            }
            if(!eveArmedState.Same(s)) { ClearEve("address or capacity changed"); DisplayEve(s); eveStatus.Text="EVE address or capacity changed. OFF; verify and re-enable."; return; }
            if(s.Current<s.Capacity) {
                Game.EveState after;
                bool deferred;
                if(!game.RestoreEve(s,out deferred)||!game.EveSnapshot(out after)||!s.Same(after)) { ClearEve("write or read-back not verified"); eveStatus.Text="EVE write or read-back not verified. OFF."; return; }
                DisplayEve(after);
                if(deferred) {
                    if(!LighthousePolicy.Retry(++eveDeferrals)) { ClearEve("four consecutive current-value deferrals"); eveStatus.Text="Repeated current-value changes. OFF; verify and re-enable."; return; }
                    eveStatus.Text="Value changed during restoration. Rechecking next tick."; return;
                }
                eveStatus.Text="Restoration active; read-back verified.";
            }
            eveDeferrals=0;
        }
        void ClearHealth(string reason="player reset, disconnect or transition") {
            if(healthArmed) InventoryLog.Add("HEALTH OFF | "+reason);
            healthWindow.Clear(); healthArmed=false; healthArmedState=null; healthDeferrals=0;
            if(healthToggle!=null) { healthToggle.Text="Unlimited Health: OFF"; healthToggle.BackColor=Bg; healthToggle.Enabled=false; }
            if(healthValues!=null) healthValues.Text="Current Health: — / —";
            if(healthStatus!=null) healthStatus.Text="Dynamic capacity (including validated research modifiers). Verify before enabling.";
        }
        void DisplayHealth(Game.HealthState s) {
            healthValues.Text="Current Health: "+s.Current.ToString("0.##")+" / "+s.Capacity.ToString("0.##");
        }
        void ToggleHealth() {
            if(healthArmed) { ClearHealth("manual toggle OFF"); healthStatus.Text="Health restoration OFF; existing health unchanged."; return; }
            Game.HealthState s, check;
            if(stable<3||!game.HealthSnapshot(out s)||s.MoneyAddress!=lastAddress) { ClearHealth(); healthStatus.Text="Health fields not verified; no writes allowed."; return; }
            timer.Stop();
            try {
                if(!game.HealthSnapshot(out check)||!s.Same(check)||s.Current!=check.Current) { ClearHealth(); healthStatus.Text="Health changed during validation. Try again."; return; }
                InventoryLog.Add("HEALTH ON | manual | current="+check.Current.ToString("R")+" | capacity="+check.Capacity);
                healthDeferrals=0; healthArmed=true; healthArmedState=check; healthToggle.Text="Unlimited Health: ON"; healthToggle.BackColor=Accent; healthStatus.Text="Restores current health to "+check.Capacity.ToString("0.##")+". OFF before manual save loads.";
            } finally { timer.Start(); }
        }
        void TickHealth() {
            Game.HealthState s;
            if(stable<3||!game.HealthSnapshot(out s)||s.MoneyAddress!=lastAddress) {
                bool wasArmed=healthArmed; ClearHealth("live player/stat snapshot rejected or unstable");
                healthStatus.Text=game.VerifiedBuild!="27327739"?"Health alpha is validated only on build 27327739.":(wasArmed?"Health invalid or changed. OFF; verify before re-enabling.":"Waiting for living player and validated capacity."); return;
            }
            DisplayHealth(s); healthToggle.Enabled=true;
            if(healthStatus.Text=="Waiting for living player and validated capacity.") healthStatus.Text="Living player and health capacity verified.";
            if(!healthArmed) return;
            if(healthArmedState.Same(s)||healthArmedState.Upgrade(s)) healthWindow.ResetSamples();
            else if(s.Capacity>healthArmedState.Capacity && healthArmedState.MoneyAddress==s.MoneyAddress && healthArmedState.Address==s.Address) {
                PavilionCheck.Result decision=healthWindow.Read(true,RecoveryEnabled,game.DiscoveryProcessId,
                    s.MoneyAddress,s.Address,healthArmedState.Capacity,healthArmedState.Bonus,s.Capacity,s.Bonus,DateTime.UtcNow);
                if(decision==PavilionCheck.Result.Wait) {
                    healthStatus.Text="Checking delayed capacity increase. Restoration paused."; return;
                }
                if(decision==PavilionCheck.Result.Verified) {
                    InventoryLog.Add("HEALTH DELAYED UPGRADE VERIFIED | "+healthArmedState.Capacity+" -> "+s.Capacity+" | three stable samples | no write this tick");
                    healthArmedState=s; healthDeferrals=0;
                    healthStatus.Text="Verified upgraded capacity "+s.Capacity+". Restoration resumes next tick."; return;
                }
            } else healthWindow.ResetSamples();
            if(!healthArmedState.Same(s)&&healthArmedState.Upgrade(s)) {
                Game.HealthState verified;
                if(game.HealthSnapshot(out verified)&&s.Same(verified)) {
                    InventoryLog.Add("HEALTH UPGRADE VERIFIED | "+healthArmedState.Capacity+" -> "+s.Capacity+" | same player, new bonus | no write this tick");
                    healthArmedState=verified; healthDeferrals=0; DisplayHealth(verified);
                    healthStatus.Text="Upgrade verified. Restoration remains active at "+verified.Capacity+"."; return;
                }
            }
            if(!healthArmedState.Same(s)) {
                Game.HealthState confirm;
                if(healthArmedState.ReturnedToFull(s)&&game.HealthSnapshot(out confirm)&&s.Same(confirm)) {
                    InventoryLog.Add("HEALTH FULL CAP | "+healthArmedState.Capacity+" -> 450 | verified twice | no health write this tick");
                    healthArmedState=confirm; healthDeferrals=0; DisplayHealth(confirm);
                    healthStatus.Text="Full maximum verified. Restoration will follow the 450 HP limit."; return;
                }
                if(healthArmedState.NextDrain(s)&&game.HealthSnapshot(out confirm)&&s.Same(confirm)) {
                    InventoryLog.Add("HEALTH REDUCED CAP | "+healthArmedState.Capacity+" -> "+confirm.Capacity+" | verified twice | no health write this tick");
                    healthArmedState=confirm; healthDeferrals=0; DisplayHealth(confirm);
                    healthStatus.Text="Reduced maximum verified. Health restoration will follow the new limit."; return;
                }
                ClearHealth("address or capacity changed"); DisplayHealth(s); healthStatus.Text="Health address or capacity changed. OFF; verify and re-enable."; return;
            }
            if(s.Current<s.Capacity) {
                Game.HealthState after;
                bool deferred;
                if(!game.RestoreHealth(s,out deferred)) { ClearHealth("restore failed, see preceding health entry"); healthStatus.Text="Health restoration failed. OFF. See Inventory_Diagnostic.txt."; return; }
                if(!game.HealthSnapshot(out after)||!s.Same(after)) { ClearHealth("final player or health check failed"); healthStatus.Text="Health verification failed. OFF."; return; }
                DisplayHealth(after);
                if(after.Current<after.Capacity) {
                    if(!deferred) InventoryLog.Add("HEALTH CHANGED AFTER RESTORE | now="+after.Current.ToString("R")+" | target="+after.Capacity);
                    if(!LighthousePolicy.Retry(++healthDeferrals)) { ClearHealth("four consecutive unconfirmed restorations"); healthStatus.Text="Health restoration could not be verified. OFF. Check the inventory log."; return; }
                    InventoryLog.Add("HEALTH RECHECK | "+healthDeferrals+"/3 | now="+after.Current.ToString("R")+" | target="+after.Capacity);
                    healthStatus.Text="Health verification pending. Rechecking next tick ("+healthDeferrals+"/3)."; return;
                }
                healthStatus.Text="Restoration active. Full health verified.";
            }
            if(healthDeferrals>0) {
                InventoryLog.Add("HEALTH RECHECK RESOLVED | capacity="+s.Capacity+" | checks="+healthDeferrals);
                healthStatus.Text="Restoration active. Full health verified.";
            }
            healthDeferrals=0;
        }
        void DisarmTool(string message) {
            if(toolArmed) InventoryLog.Add("Auto-Hack Tools disarmed: "+message);
            toolArmed=false; toolFloor=0; toolAddress=0;
            if(toolToggle!=null) { toolToggle.Text="Unlimited Auto-Hack Tools: OFF"; toolToggle.BackColor=Bg; }
            if(toolStatus!=null) toolStatus.Text=message;
        }
        void DisarmFilm(string message) {
            if(filmArmed) InventoryLog.Add("Camera Film disarmed: "+message);
            filmArmed=false; filmAddress=0; registryFloors[RestorationRegistry.Film]=0;
            if(filmToggle!=null) { filmToggle.Text="Unlimited Camera Film: OFF"; filmToggle.BackColor=Bg; }
            if(filmStatus!=null) filmStatus.Text=message;
        }
        void ClearAmmo() {
            if(discoverySeed!=null) DiscoveryReset("inventory cleared");
            if(reloadToggle!=null) SetReload(false,ReloadHelp);
            previousTypes=0; followAmmo=false;
            StopWait("inventory reset");
            mapTicks=0; mapSample=null; ResetWeaponChecks();
            game.ResetAmmoVerification();
            DisarmCrossbow("Find Inventory before enabling.");
            if(crossbowToggle!=null) crossbowToggle.Enabled=false;
            DisarmSupplement(false,"Find Inventory before enabling."); DisarmSupplement(true,"Find Inventory before enabling.");
            if(chemicalToggle!=null) chemicalToggle.Enabled=false; if(craftToggle!=null) craftToggle.Enabled=false;
            if(craftValues!=null) craftValues.Text="Find Inventory to display materials.";
            DisarmFilm("Pause game before using Find Inventory.");
            if(filmValues!=null) filmValues.Text="Camera Film: —";
            if(filmToggle!=null) filmToggle.Enabled=false;
            DisarmTool("Pause game before using Find Inventory.");
            if(toolValues!=null) toolValues.Text="Auto-Hack Tools: —";
            if(toolToggle!=null) toolToggle.Enabled=false;
            ammoArmed=false; machineArmed=false; shotgunArmed=false; launcherArmed=false; Array.Clear(registryFloors,0,registryFloors.Length); ammo=null; standardFloor=0; piercingFloor=0; machineFloor=0; machineAntiFloor=0; buckFloor=0; electricFloor=0;
            if(machineToggle!=null) { machineToggle.Text="Unlimited Machine Gun Ammo: OFF"; machineToggle.BackColor=Bg; machineToggle.Enabled=false; }
            if(machineStatus!=null) machineStatus.Text="Pause game before using Find Inventory above.";
            if(shotgunToggle!=null) { shotgunToggle.Text="Unlimited Shotgun Ammo: OFF"; shotgunToggle.BackColor=Bg; shotgunToggle.Enabled=false; }
            if(shotgunStatus!=null) shotgunStatus.Text="Pause game before using Find Inventory above.";
            if(ammoToggle!=null) { ammoToggle.Text="Unlimited Pistol Ammo: OFF"; ammoToggle.BackColor=Bg; ammoToggle.Enabled=false; }
            if(launcherToggle!=null) { launcherToggle.Text="Unlimited Grenade Launcher Ammo: OFF"; launcherToggle.BackColor=Bg; launcherToggle.Enabled=false; }
            if(launcherStatus!=null) launcherStatus.Text="Pause game before using Find Inventory above.";
            if(scanAmmo!=null) scanAmmo.Enabled=false;
            if(ammoStatus!=null) ammoStatus.Text="Load a test save; pause the game before finding inventory.";
            DisplayAllAmmo(null);
        }
        void DisplayAmmo(Game.AmmoState s,bool renderWeapons=true) {
            chemicalToggle.Enabled=chemicalArmed||EligibleSupplement(s,false);
            crossbowToggle.Enabled=crossbowArmed||EligibleCrossbow(s);
            craftValues.Text="Steel Screw: "+ExtraText(s,8)+"    Battery: "+ExtraText(s,9)+"    Empty Hypo: "+ExtraText(s,10)+"\nKerosene: "+ExtraText(s,11)+"    Glue: "+ExtraText(s,12)+"    Shell Casing: "+ExtraText(s,13)+"\nRubber Hose: "+ExtraText(s,14)+"    Alcohol: "+ExtraText(s,RestorationRegistry.Alcohol)+"    Brass Tube: "+ExtraText(s,RestorationRegistry.BrassTube)+"\nQuest items (read-only): Chlorophyll "+ExtraText(s,15)+"    Enzyme "+ExtraText(s,RestorationRegistry.QuestEnzyme)+"\nDistilled Water: "+ExtraText(s,RestorationRegistry.QuestWater)+"\nValidated scan window: "+s.Slots+" / 48 (guarded)";
            craftToggle.Enabled=craftArmed||EligibleSupplement(s,true);
            if(!game.HasCraftNames) craftStatus.Text="Crafting names unavailable for this build. Unknown items stay read-only.";
            else if(!EligibleSupplement(s,true)&&!craftArmed) craftStatus.Text="No verified ordinary crafting materials in inventory. Craft OFF.";
            launcherToggle.Enabled=launcherArmed||s.ExtraQty[1]>=2||s.ExtraQty[2]>=2||s.ExtraQty[3]>=2;
            filmValues.Text="Camera Film: "+ExtraText(s,RestorationRegistry.Film)+(filmArmed?"    Target: "+registryFloors[RestorationRegistry.Film]:"");
            filmToggle.Enabled=filmArmed||s.ExtraQty[RestorationRegistry.Film]>=2;
            toolValues.Text="Auto-Hack Tools: "+(s.Tool==0?"not found":s.ToolQty.ToString())+(toolArmed?"    Target: "+toolFloor:"");
            toolToggle.Enabled=toolArmed || (s.Tool!=0 && s.ToolQty>0);
            ammoToggle.Enabled=ammoArmed || s.HasPistol;
            machineToggle.Enabled=machineArmed || (s.Machine!=0 && s.MachineQty>0) || (s.MachineAnti!=0 && s.MachineAntiQty>0) || s.ExtraQty[RestorationRegistry.MachineAP]>=2;
            shotgunToggle.Enabled=shotgunArmed || (s.Buck!=0 && s.BuckQty>0) || (s.Electric!=0 && s.ElectricQty>0) || s.ExtraQty[RestorationRegistry.ExplodingBuck]>=2;
            if(renderWeapons) {
                int live=AmmoProgression.Types(s,1), pickups=live&~previousTypes;
                for(int j=0;j<18;j++) if((pickups&(1<<j))!=0)
                    InventoryLog.Add("AMMO DETECTED | "+AmmoProgression.Name(j)+" | follow="+followAmmo);
                previousTypes=live;
                DisplayAllAmmo(s);
            }
        }
        static string ExtraText(Game.AmmoState s,int i) { return s.Extra[i]==0?"—":s.ExtraQty[i].ToString(); }
        bool RevalidateAfterAmmoScan() {
            ulong address; int balance;
            if(!game.Snapshot(out address,out balance)||address!=lastAddress||(armed&&address!=armedAddress)) return false;
            if(eveArmed) { Game.EveState e; if(!game.EveSnapshot(out e)||!eveArmedState.Same(e)) return false; }
            if(healthArmed) { Game.HealthState h; if(!game.HealthSnapshot(out h)||!healthArmedState.Same(h)) return false; }
            if(adamArmed) { Game.AdamState d; if(!game.AdamSnapshot(out d)||!adamArmedState.Same(d)) return false; }
            return true;
        }
        bool CanRetainInventory(Game.AmmoState previous,Game.AmmoState found) {
            if(previous==null||found==null||!previous.SameOrAdded(found)) return false;
            if(ammoArmed&&((standardFloor>0&&found.StandardQty<=0)||(piercingFloor>0&&found.PiercingQty<=0))) return false;
            if(machineArmed&&((machineFloor>0&&found.MachineQty<=0)||(machineAntiFloor>0&&found.MachineAntiQty<=0))) return false;
            if(shotgunArmed&&((buckFloor>0&&found.BuckQty<=0)||(electricFloor>0&&found.ElectricQty<=0))) return false;
            for(int i=0;i<registryFloors.Length;i++) if(registryFloors[i]>0&&(found.ExtraQty[i]<=0||((RestorationRegistry.Chemical(i)||RestorationRegistry.Craft(i)||RestorationRegistry.Crossbow(i))&&found.Extra[i]!=supplementalAddresses[i]))) return false;
            if(toolArmed&&(found.Tool!=toolAddress||found.Tool==0||found.ToolQty<=0)) return false;
            if(filmArmed&&(found.Extra[RestorationRegistry.Film]!=filmAddress||filmAddress==0||found.ExtraQty[RestorationRegistry.Film]<=0)) return false;
            return true;
        }
        void FindAmmo() {
            if(!game.Connected||stable<3) return;
            if(outstanding!=null&&!outstanding.Done) { note.Text="Previous read-only scan finishing. Try again in a moment."; return; }
            bool keep=reloadArmed||ammoArmed||machineArmed||shotgunArmed||launcherArmed||toolArmed||filmArmed||chemicalArmed||craftArmed||crossbowArmed;
            Game.AmmoState previous=ammo;
            timer.Stop();
            try {
                DiscoveryReset("inventory rescan"); if(!keep) ClearAmmo(); UseWaitCursor=true;
                allAmmoStatus.Text="Scanning game memory (read-only)..."; allAmmoStatus.Refresh();
                if(!RevalidateAfterAmmoScan()) throw new InvalidOperationException("Player validation failed before scan.");
                Game.AmmoState found=game.FindAmmo();
                if(!RevalidateAfterAmmoScan()||found.MoneyAddress!=lastAddress) throw new InvalidOperationException("Player validation failed after scan.");
                if(game.HasCraftNames) InventoryLog.Add("CRAFT IDENTITY | compiled exact names; live class and ancestry validation; no session approval required");
                Game.AmmoState postScan;
                if(!RevalidateAfterAmmoScan()||!game.AmmoSnapshot(found.Inventory,out postScan)||!found.SameExtraCounts(postScan)||!found.Same(postScan)||found.Slots!=postScan.Slots||found.Tool!=postScan.Tool)
                    throw new InvalidOperationException("Inventory changed during post-scan validation. Pause and rescan.");
                found=postScan;
                bool retained=keep&&CanRetainInventory(previous,found);
                if(keep&&!retained) {
                    InventoryLog.Add("Rescan: armed inventory map or positive quantity changed; inventory toggles OFF");
                    ClearAmmo();
                } else if(retained) InventoryLog.Add("Rescan: same validated inventory and active items; original toggles and targets retained");
                ammo=found; DisplayAmmo(ammo); DiscoveryAnchor(found);
                ammoStatus.Text=ammo.HasPistol?"Unique candidate found. Verify all available pistol counts before enabling.":"Waiting for pistol ammunition.";
                machineStatus.Text=(ammo.Machine!=0||ammo.MachineAnti!=0||ammo.Extra[RestorationRegistry.MachineAP]!=0)?"Machine Gun ammo found. Verify each total before enabling.":"Supported Machine Gun ammo unavailable.";
                shotgunStatus.Text=(ammo.Buck!=0||ammo.Electric!=0||ammo.Extra[RestorationRegistry.ExplodingBuck]!=0)?"Shotgun ammo found. Verify each total before enabling.":"Supported Shotgun ammo unavailable.";
                launcherStatus.Text="Verify launcher totals; types with at least two rounds can be captured.";
                filmStatus.Text=ammo.ExtraQty[RestorationRegistry.Film]>=2?"Verify Film count before enabling.":"Acquire at least two Film before enabling.";
                toolStatus.Text=ammo.Tool!=0?"Auto-Hack Tools found. Confirm count before enabling.":"No validated Auto-Hack Tool entry. Acquire one first.";
                if(retained) {
                    if(ammoArmed) ammoStatus.Text="Rescan verified; original pistol target remains active.";
                    if(machineArmed) machineStatus.Text="Rescan verified; original Machine Gun targets remain active.";
                    if(shotgunArmed) shotgunStatus.Text="Rescan verified; original Shotgun targets remain active.";
                    if(launcherArmed) launcherStatus.Text="Rescan verified; original launcher targets remain active.";
                    if(toolArmed) toolStatus.Text="Rescan verified; original Auto-Hack Tool target remains active.";
                    if(filmArmed) filmStatus.Text="Rescan verified; original Film target remains active.";
                }
            } catch(NoAmmoAnchorException wait) {
                ClearAmmo();
                ulong liveCash; int liveBalance;
                if(!game.Snapshot(out liveCash,out liveBalance)||liveCash!=lastAddress) {
                    Disarm(); ResetSnapshot(); note.Text="Player changed during scan. Verify the loaded character.";
                } else if(game.VerifiedBuild=="27327739") {
                    Watch(ResumeMode.None,true);
                    note.Text=wait.Message+". Search will retry automatically. Stop Search cancels it.";
                } else note.Text="No supported ammo yet. Use Find Inventory later.";
            } catch(Exception ex) { Disarm(); ClearAmmo(); ResetSnapshot(); ammoStatus.Text=ex.Message; note.Text="Inventory scan failed. All modifications OFF; verify game state.";
                InventoryLog.Add("Scan failure: "+ex.Message);
                ShowError("Inventory discovery failed",ex.Message+"\n\nAll modifications OFF. Diagnostic log (if writable):\n"+InventoryLog.LogPath);
            }
            finally { UseWaitCursor=false; if(pendingInventory==null) DisplayAllAmmo(ammo); timer.Start(); }
        }
        void ToggleAmmo() {
            if(ammoArmed) { ammoArmed=false; registryFloors[0]=0; ammoToggle.Text="Unlimited Pistol Ammo: OFF"; ammoToggle.BackColor=Bg; ammoStatus.Text="Ammo restoration OFF; existing quantities unchanged."; return; }
            Game.AmmoState s,check;
            if(stable<3||ammo==null||!game.AmmoSnapshot(ammo.Inventory,out s)||!ammo.Same(s)||!s.HasPistol) { ClearAmmo(); ammoStatus.Text="Acquire any verified pistol ammunition. Find Inventory again."; return; }
            timer.Stop();
            try {
                if(ammo==null||!ammo.Same(s)||!game.AmmoSnapshot(s.Inventory,out check)||!s.Same(check)||s.StandardQty!=check.StandardQty||s.PiercingQty!=check.PiercingQty||s.ExtraQty[0]!=check.ExtraQty[0]) { ClearAmmo(); ammoStatus.Text="Inventory changed. Find Inventory again."; return; }
                ammo=check; standardFloor=check.StandardQty>=2?check.StandardQty:0; piercingFloor=check.PiercingQty>=2?check.PiercingQty:0; registryFloors[0]=check.ExtraQty[0]>=2?check.ExtraQty[0]:0;
                ammoArmed=true; ammoToggle.Text="Unlimited Pistol Ammo: ON"; ammoToggle.BackColor=Accent; ammoStatus.Text="Watching acquired pistol types, anti-personnel "+(registryFloors[0]>0?"target "+registryFloors[0]:"not armed (need 2+)")+". OFF before manual save loads; transition recovery optional.";
                InventoryLog.Add("Pistol targets captured: "+standardFloor+"/"+piercingFloor+"/"+registryFloors[0]);
            } finally { timer.Start(); }
        }
        void ToggleLauncher() {
            if(launcherArmed) { launcherArmed=false; for(int i=1;i<4;i++) registryFloors[i]=0; launcherToggle.Text="Unlimited Grenade Launcher Ammo: OFF"; launcherToggle.BackColor=Bg; launcherStatus.Text="Launcher restoration OFF; quantities unchanged."; return; }
            Game.AmmoState s,check;
            if(stable<3||ammo==null||!game.AmmoSnapshot(ammo.Inventory,out s)||!ammo.Same(s)) { ClearAmmo(); launcherStatus.Text="Inventory invalid. Find Inventory again."; return; }
            if(s.ExtraQty[1]<2&&s.ExtraQty[2]<2&&s.ExtraQty[3]<2) { launcherStatus.Text="Acquire at least two of a launcher ammunition type first."; return; }
            timer.Stop();
            try {
                if(!game.AmmoSnapshot(s.Inventory,out check)||!s.SameExtraCounts(check)||!s.Same(check)) { ClearAmmo(); launcherStatus.Text="Inventory changed. Find Inventory again."; return; }
                ammo=check; for(int i=1;i<4;i++) registryFloors[i]=check.ExtraQty[i]>=2?check.ExtraQty[i]:0;
                launcherArmed=true; launcherToggle.Text="Unlimited Grenade Launcher Ammo: ON"; launcherToggle.BackColor=Accent;
                launcherStatus.Text="Captured targets (0 = not armed): Frag "+registryFloors[1]+", Proximity "+registryFloors[2]+", Heat-Seeking "+registryFloors[3]+". OFF before manual save loads; transition recovery optional.";
                InventoryLog.Add("Launcher targets captured: "+registryFloors[1]+"/"+registryFloors[2]+"/"+registryFloors[3]);
            } finally { timer.Start(); }
        }
        void ToggleMachine() {
            if(machineArmed) { machineArmed=false; machineFloor=0; machineAntiFloor=0; registryFloors[RestorationRegistry.MachineAP]=0; machineToggle.Text="Unlimited Machine Gun Ammo: OFF"; machineToggle.BackColor=Bg; machineStatus.Text="Machine Gun restoration OFF; existing quantities unchanged."; return; }
            Game.AmmoState s, check;
            if(stable<3||ammo==null||!game.AmmoSnapshot(ammo.Inventory,out s)||!ammo.Same(s)||(s.MachineQty<=0&&s.MachineAntiQty<=0&&s.ExtraQty[RestorationRegistry.MachineAP]<2)) { ClearAmmo(); machineStatus.Text="Machine Gun items invalid or missing. Find Inventory again."; return; }
            timer.Stop();
            try {
                if(!game.AmmoSnapshot(s.Inventory,out check)||!s.Same(check)||s.MachineQty!=check.MachineQty||s.MachineAntiQty!=check.MachineAntiQty||s.ExtraQty[RestorationRegistry.MachineAP]!=check.ExtraQty[RestorationRegistry.MachineAP]) { ClearAmmo(); machineStatus.Text="Inventory changed during validation. Find Inventory again."; return; }
                ammo=check; machineFloor=check.MachineQty>=2?check.MachineQty:0; machineAntiFloor=check.MachineAntiQty>=2?check.MachineAntiQty:0; registryFloors[RestorationRegistry.MachineAP]=check.ExtraQty[RestorationRegistry.MachineAP]>=2?check.ExtraQty[RestorationRegistry.MachineAP]:0; machineArmed=true; machineToggle.Text="Unlimited Machine Gun Ammo: ON"; machineToggle.BackColor=Accent; machineStatus.Text="Restores captured Standard, Anti-Personnel and Armor-Piercing rounds. Reload normally; OFF before manual save loads; transition recovery optional.";
                InventoryLog.Add("Machine Gun targets captured: "+machineFloor+"/"+machineAntiFloor+"/"+registryFloors[RestorationRegistry.MachineAP]);
            } finally { timer.Start(); }
        }
        void CaptureExplodingBuck(Game.AmmoState s) {
            int i=RestorationRegistry.ExplodingBuck;
            if(registryFloors[i]==0&&s.Extra[i]!=0&&s.ExtraQty[i]>=2) {
                registryFloors[i]=s.ExtraQty[i];
                InventoryLog.Add("Exploding Buck target captured: "+registryFloors[i]);
            }
        }
        void ToggleShotgun() {
            if(shotgunArmed) { shotgunArmed=false; buckFloor=0; electricFloor=0; registryFloors[RestorationRegistry.ExplodingBuck]=0; shotgunToggle.Text="Unlimited Shotgun Ammo: OFF"; shotgunToggle.BackColor=Bg; shotgunStatus.Text="Shotgun restoration OFF; existing quantities unchanged."; return; }
            Game.AmmoState s, check;
            if(stable<3||ammo==null||!game.AmmoSnapshot(ammo.Inventory,out s)||!ammo.Same(s)||(s.BuckQty<=0&&s.ElectricQty<=0&&s.ExtraQty[RestorationRegistry.ExplodingBuck]<2)) { ClearAmmo(); shotgunStatus.Text="Shotgun items invalid or missing. Find Inventory again."; return; }
            timer.Stop();
            try {
                if(!game.AmmoSnapshot(s.Inventory,out check)||!s.Same(check)||s.BuckQty!=check.BuckQty||s.ElectricQty!=check.ElectricQty||s.ExtraQty[RestorationRegistry.ExplodingBuck]!=check.ExtraQty[RestorationRegistry.ExplodingBuck]) { ClearAmmo(); shotgunStatus.Text="Inventory changed during validation. Find Inventory again."; return; }
                ammo=check; buckFloor=check.BuckQty>=2?check.BuckQty:0; electricFloor=check.ElectricQty>=2?check.ElectricQty:0; CaptureExplodingBuck(check); shotgunArmed=true; shotgunToggle.Text="Unlimited Shotgun Ammo: ON"; shotgunToggle.BackColor=Accent; shotgunStatus.Text="Restores captured 00 Buck, Electric Buck and eligible Exploding Buck rounds. Reload normally; OFF before manual save loads; transition recovery optional.";
            } finally { timer.Start(); }
        }
        void ToggleTool() {
            if(toolArmed) { DisarmTool("Tool restoration OFF; existing tools unchanged."); return; }
            Game.AmmoState s, check;
            if(stable<3||ammo==null||!game.AmmoSnapshot(ammo.Inventory,out s)||!ammo.Same(s)||s.Tool==0||s.ToolQty<=0) { DisarmTool("Tool entry unavailable. Acquire a tool and find inventory again."); return; }
            timer.Stop();
            try {
                int floor=Math.Max(2,s.ToolQty);
                if(!game.AmmoSnapshot(s.Inventory,out check)||!s.SameTool(check)||s.ToolQty!=check.ToolQty) { DisarmTool("Inventory changed during validation. Find Inventory again."); return; }
                if(check.ToolQty<floor && !game.RestoreTool(check,floor)) { DisarmTool("Initial tool write not verified. OFF; check inventory."); return; }
                Game.AmmoState after;
                if(!game.AmmoSnapshot(check.Inventory,out after)||!check.SameTool(after)||after.ToolQty<floor) { DisarmTool("Tool validation failed after activation. OFF."); return; }
                ammo=after; toolAddress=after.Tool; toolFloor=Math.Max(floor,after.ToolQty); toolArmed=true; toolToggle.Text="Unlimited Auto-Hack Tools: ON"; toolToggle.BackColor=Accent; toolStatus.Text="Maintains at least two tools. Wait for replenishment between hacks; OFF before manual save loads; transition recovery optional."; DisplayAmmo(after);
            } finally { timer.Start(); }
        }
        void ToggleFilm() {
            if(filmArmed) { DisarmFilm("Film restoration OFF; existing quantities unchanged."); return; }
            int i=RestorationRegistry.Film;
            Game.AmmoState s,check;
            if(stable<3||ammo==null||!game.AmmoSnapshot(ammo.Inventory,out s)||!ammo.Same(s)||s.Extra[i]==0||s.ExtraQty[i]<2) { DisarmFilm("Acquire two Film and find inventory again."); return; }
            timer.Stop();
            try {
                if(!game.AmmoSnapshot(s.Inventory,out check)||!s.Same(check)||s.Extra[i]!=check.Extra[i]||s.ExtraQty[i]!=check.ExtraQty[i]) { DisarmFilm("Film identity or quantity changed; retry."); return; }
                ammo=check; filmAddress=check.Extra[i]; registryFloors[i]=check.ExtraQty[i]; filmArmed=true;
                filmToggle.Text="Unlimited Camera Film: ON"; filmToggle.BackColor=Accent;
                filmStatus.Text="High-water replenishment active. Wait between photos; OFF before manual save loads; transition recovery optional.";
                InventoryLog.Add("Camera Film target captured: "+registryFloors[i]); DisplayAmmo(check);
            } finally { timer.Start(); }
        }
        static readonly int[] CrossbowItems={RestorationRegistry.SteelBolt,RestorationRegistry.IncendiaryBolt,RestorationRegistry.TrapBolt};
        static bool EligibleCrossbow(Game.AmmoState s) {
            if(s==null) return false;
            foreach(int i in CrossbowItems) if(s.Extra[i]!=0&&s.ExtraQty[i]>=2) return true;
            return false;
        }
        readonly BoltCandidate[] boltChecks={new BoltCandidate(),new BoltCandidate(),new BoltCandidate()};
        BoltCandidate BoltCheck(int i) { return boltChecks[i-RestorationRegistry.SteelBolt]; }
        void PauseBolt(int i,Game.AmmoState s,bool failed) {
            string reason=failed?"restore unverified, toggle OFF/ON":s.Extra[i]==0?"missing":s.ExtraQty[i]<=0?"non-positive count":"address changed";
            InventoryLog.Add("BOLT PAUSED | "+RestorationRegistry.Names[i]+" | "+reason+" | old=0x"+supplementalAddresses[i].ToString("X8")+" | observed=0x"+s.Extra[i].ToString("X8")+" | count="+s.ExtraQty[i]);
            registryFloors[i]=0; supplementalAddresses[i]=0;
            BoltCheck(i).Reset(); BoltCheck(i).Blocked=failed;
        }
        void DisarmCrossbow(string reason) {
            foreach(var check in boltChecks) check.Reset();
            if(crossbowArmed) InventoryLog.Add("Unlimited Crossbow Ammo disarmed: "+reason);
            crossbowArmed=false;
            foreach(int i in CrossbowItems) { registryFloors[i]=0; supplementalAddresses[i]=0; }
            if(crossbowToggle!=null) { crossbowToggle.Text="Unlimited Crossbow Ammo: OFF"; crossbowToggle.BackColor=Bg; }
            if(crossbowStatus!=null) crossbowStatus.Text=reason;
        }
        void CaptureCrossbow(Game.AmmoState s) {
            foreach(int i in CrossbowItems) {
                if(registryFloors[i]!=0||s.Extra[i]==0||s.ExtraQty[i]<2) continue;
                supplementalAddresses[i]=s.Extra[i]; registryFloors[i]=s.ExtraQty[i];
                InventoryLog.Add("Crossbow target captured: "+RestorationRegistry.Names[i]+" observed="+s.ExtraQty[i]+" address=0x"+s.Extra[i].ToString("X8"));
            }
        }
        void ArmCrossbow(Game.AmmoState s,bool recovered) {
            foreach(var check in boltChecks) check.Reset();
            CaptureCrossbow(s); crossbowArmed=true;
            crossbowToggle.Text="Unlimited Crossbow Ammo: ON"; crossbowToggle.BackColor=Accent; crossbowToggle.Enabled=true;
            crossbowStatus.Text=(recovered?"Recovered; ":"")+"High-water bolt replenishment; keep counts above zero.";
        }
        void ToggleCrossbow() {
            if(crossbowArmed) { DisarmCrossbow("OFF; existing counts unchanged."); return; }
            if(recovery!=null||stable<3||ammo==null) return;
            Game.AmmoState s,check;
            if(!game.AmmoSnapshot(ammo.Inventory,out s)||!ammo.Same(s)||!EligibleCrossbow(s)) return;
            timer.Stop();
            try {
                if(!game.AmmoSnapshot(s.Inventory,out check)||!s.Same(check)||!s.SameExtraCounts(check)) { DisarmCrossbow("Inventory changed during validation; retry."); return; }
                ammo=check; ArmCrossbow(check,false); DisplayAmmo(check);
            } finally { timer.Start(); }
        }
        bool TickCrossbow(ref Game.AmmoState s) {
            if(!crossbowArmed) return true;
            foreach(int i in CrossbowItems) {
                if(registryFloors[i]>0&&(s.Extra[i]!=supplementalAddresses[i]||s.ExtraQty[i]<=0)) PauseBolt(i,s,false);
                if(registryFloors[i]==0) {
                    if(BoltCheck(i).Ready(s.Extra[i],s.ExtraQty[i])) {
                        supplementalAddresses[i]=s.Extra[i]; registryFloors[i]=s.ExtraQty[i];
                        InventoryLog.Add("BOLT REBOUND | "+RestorationRegistry.Names[i]+" | fresh count="+s.ExtraQty[i]+" | address=0x"+s.Extra[i].ToString("X8"));
                    }
                    continue;
                }
                RaiseFloor(ref registryFloors[i],s.ExtraQty[i],RestorationRegistry.Names[i]);
                if(s.ExtraQty[i]>=registryFloors[i]) continue;
                bool ok=game.RestoreRegisteredAmmo(s,i,registryFloors[i]); Game.AmmoState updated;
                if(!game.AmmoSnapshot(s.Inventory,out updated)||!s.Same(updated)||s.Tool!=updated.Tool||s.Extra[RestorationRegistry.Film]!=updated.Extra[RestorationRegistry.Film]) {
                    string why=String.IsNullOrEmpty(game.LastInventoryValidation)?"shared inventory changed":game.LastInventoryValidation;
                    if(BeginRecovery("crossbow shared inventory: "+why)) return false;
                    ClearAmmo(); ammoStatus.Text="Shared inventory changed; all inventory toggles OFF."; return false;
                }
                s=updated;
                if(!ok||s.Extra[i]!=supplementalAddresses[i]||s.ExtraQty[i]<=0) PauseBolt(i,s,!ok);
            }
            return true;
        }
        static readonly int[] CraftItems={8,9,10,11,12,13,14,RestorationRegistry.Alcohol,RestorationRegistry.BrassTube};
        static readonly int[] ChemicalItems={6,7,RestorationRegistry.ElectricGel};
        static int[] SupplementItems(bool craft) { return craft?CraftItems:ChemicalItems; }
        static string SupplementTitle(bool craft) { return craft?"Unlimited Crafting Materials":"Unlimited Chemical Thrower Ammo"; }
        static bool EligibleSupplement(Game.AmmoState s,bool craft) {
            if(s==null) return false;
            foreach(int i in SupplementItems(craft)) if(s.Extra[i]!=0&&s.ExtraQty[i]>=(craft?1:2)) return true;
            return false;
        }
        void DisarmSupplement(bool craft,string reason) {
            if(craft?craftArmed:chemicalArmed) InventoryLog.Add(SupplementTitle(craft)+" disarmed: "+reason);
            if(craft) craftArmed=false; else chemicalArmed=false;
            foreach(int i in SupplementItems(craft)) { registryFloors[i]=0; supplementalAddresses[i]=0;
                if(craft) { craftRetryTicks[i]=0; craftStableTicks[i]=0; craftWriteFailures[i]=0; craftBlocked[i]=false; }
            }
            Button b=craft?craftToggle:chemicalToggle; Label l=craft?craftStatus:chemicalStatus;
            if(b!=null) { b.Text=SupplementTitle(craft)+": OFF"; b.BackColor=Bg; }
            if(l!=null) l.Text=reason;
        }
        void CaptureSupplement(Game.AmmoState s,bool craft) {
            foreach(int i in SupplementItems(craft)) {
                if((craft&&(craftBlocked[i]||craftRetryTicks[i]>0))||registryFloors[i]!=0||s.Extra[i]==0||s.ExtraQty[i]<(craft?1:2)) continue;
                supplementalAddresses[i]=s.Extra[i]; registryFloors[i]=craft?Math.Max(10,s.ExtraQty[i]):s.ExtraQty[i];
                InventoryLog.Add("Supplemental target captured: "+RestorationRegistry.Names[i]+" observed="+s.ExtraQty[i]+" target="+registryFloors[i]+" address=0x"+s.Extra[i].ToString("X8"));
            }
        }
        void ArmSupplement(Game.AmmoState s,bool craft,bool recovered) {
            CaptureSupplement(s,craft);
            if(craft) craftArmed=true; else chemicalArmed=true;
            Button b=craft?craftToggle:chemicalToggle; Label l=craft?craftStatus:chemicalStatus;
            b.Text=SupplementTitle(craft)+": ON"; b.BackColor=Accent; b.Enabled=true;
            l.Text=(recovered?"Recovered; ":"")+(craft?"Owned positive counts replenished to at least 10; no quest writes.":"High-water fuel replenishment; keep fuel above zero.");
        }
        void ToggleSupplement(bool craft) {
            if(craft?craftArmed:chemicalArmed) { DisarmSupplement(craft,"OFF; existing counts unchanged."); return; }
            if(recovery!=null||stable<3||ammo==null) return;
            Game.AmmoState s,check;
            if(!game.AmmoSnapshot(ammo.Inventory,out s)||!ammo.Same(s)||!EligibleSupplement(s,craft)) return;
            timer.Stop();
            try {
                if(!game.AmmoSnapshot(s.Inventory,out check)||!s.Same(check)||!s.SameExtraCounts(check)) { DisarmSupplement(craft,"Inventory changed during validation; retry."); return; }
                ammo=check; ArmSupplement(check,craft,false); DisplayAmmo(check);
            } finally { timer.Start(); }
        }
        string CraftEvidence(Game.AmmoState s,int i) {
            return " | expected=0x"+supplementalAddresses[i].ToString("X8")+" | observed=0x"+s.Extra[i].ToString("X8")+" | qty="+s.ExtraQty[i]+" | floor="+registryFloors[i];
        }
        void BlockCraftItem(Game.AmmoState s,int i,string why) {
            InventoryLog.Add("CRAFT ITEM BLOCKED | "+RestorationRegistry.Names[i]+" | "+why+CraftEvidence(s,i)+" | manual OFF/ON or fresh transition validation required");
            craftBlocked[i]=true; craftRetryTicks[i]=0; craftStableTicks[i]=0; registryFloors[i]=0; supplementalAddresses[i]=0;
        }
        void HoldCraftItem(Game.AmmoState s,int i,string why,bool failedWrite) {
            if(s.Extra[i]!=0&&s.ExtraQty[i]<=0) { BlockCraftItem(s,i,"zero quantity observed; no resurrection"); return; }
            if(failedWrite&&++craftWriteFailures[i]>=CraftWriteFailureLimit) { BlockCraftItem(s,i,"repeated unverified restoration"); return; }
            craftRetryTicks[i]=1; craftStableTicks[i]=0;
            InventoryLog.Add("CRAFT ITEM HOLD | "+RestorationRegistry.Names[i]+" | "+why+CraftEvidence(s,i)+" | no writes to held item");
        }
        bool CraftBindingValid(Game.AmmoState s,int i) {
            return s.Extra[i]!=0&&s.Extra[i]==supplementalAddresses[i]&&s.ExtraQty[i]>0;
        }
        bool TickCraft(ref Game.AmmoState s) {
            if(!craftArmed) return true;
            CaptureSupplement(s,true);
            foreach(int i in CraftItems) {
                if(craftBlocked[i]||registryFloors[i]<=0) continue;
                if(s.Extra[i]!=0&&s.ExtraQty[i]<=0) { BlockCraftItem(s,i,"zero quantity observed; no resurrection"); continue; }
                if(craftRetryTicks[i]>0) {
                    craftRetryTicks[i]++;
                    if(CraftBindingValid(s,i)) craftStableTicks[i]++; else craftStableTicks[i]=0;
                    InventoryLog.Add("CRAFT ITEM RECHECK | "+RestorationRegistry.Names[i]+" | attempt="+craftRetryTicks[i]+"/"+CraftRetryLimit+" | stable="+craftStableTicks[i]+"/"+CraftStableRequired+CraftEvidence(s,i));
                    if(craftStableTicks[i]>=CraftStableRequired) {
                        craftRetryTicks[i]=0; craftStableTicks[i]=0;
                        InventoryLog.Add("CRAFT ITEM REVALIDATED | "+RestorationRegistry.Names[i]+CraftEvidence(s,i)+" | restoration eligible next tick");
                    } else if(craftRetryTicks[i]>=CraftRetryLimit) BlockCraftItem(s,i,"binding not revalidated within limit");
                    continue; // Never write on the same tick that releases a hold.
                }
                if(!CraftBindingValid(s,i)) { HoldCraftItem(s,i,"binding missing or changed",false); continue; }
                RaiseFloor(ref registryFloors[i],s.ExtraQty[i],RestorationRegistry.Names[i]);
                if(s.ExtraQty[i]>=registryFloors[i]) { craftWriteFailures[i]=0; continue; }
                bool ok=game.RestoreRegisteredAmmo(s,i,registryFloors[i]); Game.AmmoState updated;
                if(!game.AmmoSnapshot(s.Inventory,out updated)||!s.Same(updated)||s.Tool!=updated.Tool||s.Extra[RestorationRegistry.Film]!=updated.Extra[RestorationRegistry.Film]) {
                    string why=String.IsNullOrEmpty(game.LastInventoryValidation)?"shared binding changed":game.LastInventoryValidation;
                    InventoryLog.Add("CRAFT SHARED VALIDATION LOST | "+why+" | suspend all inventory writes");
                    if(BeginRecovery("craft shared inventory: "+why)) return false;
                    ClearAmmo(); ammoStatus.Text="Shared inventory changed; all inventory toggles OFF."; return false;
                }
                s=updated;
                if(!ok||!CraftBindingValid(s,i)) HoldCraftItem(s,i,ok?"binding changed after restoration check":"restoration not verified",!ok);
                else if(s.ExtraQty[i]>=registryFloors[i]) craftWriteFailures[i]=0;
            }
            int active=0, pending=0, blocked=0; var problem=new List<string>();
            foreach(int i in CraftItems) {
                if(craftBlocked[i]) { blocked++; problem.Add(RestorationRegistry.Names[i]+" OFF"); }
                else if(craftRetryTicks[i]>0) { pending++; problem.Add(RestorationRegistry.Names[i]+" retry"); }
                else if(registryFloors[i]>0) active++;
            }
            craftStatus.Text="Active "+active+"/9 | retry "+pending+" | isolated "+blocked+". No quest writes."+(problem.Count>0?" "+String.Join(", ",problem.ToArray())+". Toggle OFF/ON to rearm isolated items.":"");
            return true;
        }
        bool TickSupplement(ref Game.AmmoState s,bool craft) {
            if(craft) return TickCraft(ref s);
            if(!chemicalArmed) return true;
            foreach(int i in ChemicalItems) {
                if(registryFloors[i]>0&&s.Extra[i]!=supplementalAddresses[i]) {
                    registryFloors[i]=0; supplementalAddresses[i]=0;
                    InventoryLog.Add("AMMO PAUSED | "+RestorationRegistry.Names[i]+" | binding changed");
                }
                if(NeedAmmo(i,s.Extra[i],s.ExtraQty[i],ref registryFloors[i],RestorationRegistry.Names[i])) {
                    if(!FinishWeaponAttempt(ref s,game.RestoreRegisteredAmmo(s,i,registryFloors[i]),i,ref registryFloors[i],RestorationRegistry.Names[i]+" restore unverified")) return false;
                    if(s.Extra[i]!=supplementalAddresses[i]||s.ExtraQty[i]<=0) registryFloors[i]=0;
                }
                supplementalAddresses[i]=registryFloors[i]>0?s.Extra[i]:0;
            }
            return true;
        }
        void RaiseFloor(ref int floor,int observed,string label) {
            if(floor>0&&observed>floor) { InventoryLog.Add("High-water target raised: "+label+" "+floor+" -> "+observed); floor=observed; }
        }
        void DisarmWeapon(int group,string reason) {
            string message=reason+"; this weapon OFF. Other inventory toggles retained if valid.";
            if(group==0) {
                ammoArmed=false; standardFloor=0; piercingFloor=0; registryFloors[0]=0;
                ammoToggle.Text="Unlimited Pistol Ammo: OFF"; ammoToggle.BackColor=Bg; ammoStatus.Text=message;
            } else if(group==1) {
                machineArmed=false; machineFloor=0; machineAntiFloor=0; registryFloors[RestorationRegistry.MachineAP]=0;
                machineToggle.Text="Unlimited Machine Gun Ammo: OFF"; machineToggle.BackColor=Bg; machineStatus.Text=message;
            } else if(group==2) {
                shotgunArmed=false; buckFloor=0; electricFloor=0; registryFloors[RestorationRegistry.ExplodingBuck]=0;
                shotgunToggle.Text="Unlimited Shotgun Ammo: OFF"; shotgunToggle.BackColor=Bg; shotgunStatus.Text=message;
            } else {
                launcherArmed=false; for(int i=1;i<4;i++) registryFloors[i]=0;
                launcherToggle.Text="Unlimited Grenade Launcher Ammo: OFF"; launcherToggle.BackColor=Bg; launcherStatus.Text=message;
            }
            InventoryLog.Add("Weapon-only disarm: group="+group+" | "+reason);
        }
        readonly BoltCandidate[] weaponChecks=NewWeaponChecks();
        static BoltCandidate[] NewWeaponChecks() {
            var items=new BoltCandidate[RestorationRegistry.Count+6];
            for(int i=0;i<items.Length;i++) items[i]=new BoltCandidate();
            return items;
        }
        void ResetWeaponChecks() { foreach(var item in weaponChecks) item.Reset(); }
        void ForgetChangedWeaponTargets(Game.AmmoState old,Game.AmmoState next) {
            if(old.Standard!=next.Standard) standardFloor=0;
            if(old.Piercing!=next.Piercing) piercingFloor=0;
            if(old.Machine!=next.Machine) machineFloor=0;
            if(old.MachineAnti!=next.MachineAnti) machineAntiFloor=0;
            if(old.Buck!=next.Buck) buckFloor=0;
            if(old.Electric!=next.Electric) electricFloor=0;
            foreach(int i in LimitedAmmo) if(old.Extra[i]!=next.Extra[i]) registryFloors[i]=0;
            foreach(int i in ChemicalItems) if(old.Extra[i]!=next.Extra[i]) { registryFloors[i]=0; supplementalAddresses[i]=0; }
            foreach(int i in CrossbowItems) if(old.Extra[i]!=next.Extra[i]) { registryFloors[i]=0; supplementalAddresses[i]=0; }
        }
        static readonly int[] LimitedAmmo={0,1,2,3,RestorationRegistry.MachineAP,RestorationRegistry.ExplodingBuck};
        bool NeedAmmo(int key,ulong address,int qty,ref int floor,string label) {
            var check=weaponChecks[key];
            if(address==0||qty<=0) {
                if(floor>0) InventoryLog.Add("AMMO PAUSED | "+label+" | missing or depleted");
                floor=0; check.Ready(0,0); return false;
            }
            if(floor==0) {
                if(check.Ready(address,qty)) {
                    floor=qty;
                    InventoryLog.Add("AMMO REBOUND | "+label+" | fresh count="+qty);
                }
                return false;
            }
            RaiseFloor(ref floor,qty,label);
            return qty<floor;
        }
        bool FinishWeaponAttempt(ref Game.AmmoState s,bool result,int key,ref int floor,string reason) {
            Game.AmmoState updated;
            if(!game.AmmoSnapshot(s.Inventory,out updated)||!s.Same(updated)||!SameOwnerAndAnchors(s,updated)) {
                InventoryLog.Add("Shared inventory identity failed after weapon attempt: "+game.LastInventoryValidation);
                ClearAmmo(); ammoStatus.Text="Inventory changed. All inventory toggles OFF; find inventory again."; return false;
            }
            s=updated;
            if(!result) {
                floor=0; weaponChecks[key].Blocked=true;
                InventoryLog.Add("AMMO BLOCKED | "+reason+" | OFF/ON required");
            }
            return true;
        }
        void TickAmmo() {
            if(ammo==null) return;
            Game.AmmoState s;
            if(!game.AmmoSnapshot(ammo.Inventory,out s)||!SameOwnerAndAnchors(ammo,s)||!ammo.SameOrAdded(s)) {
                if(s==null&&RestartEmptyInventory()) return;
                if(game.VerifiedBuild=="27327739"&&(TemporaryMap(game.LastInventoryValidation)||(AmmoProgression.CanFollow(ammo,s)&&s.MoneyAddress==lastAddress))) { HoldInventory("slot or weapon identity changed"); return; }
                string reason=String.IsNullOrEmpty(game.LastInventoryValidation)?"Inventory or supported ammo addresses changed":game.LastInventoryValidation;
                InventoryLog.Add("Post-scan inventory invalidated: "+reason); if(BeginRecovery(reason)) return; ClearAmmo(); ammoStatus.Text="Inventory invalidated: "+reason+". Find Inventory again."; return;
            }
            if(!ammo.Same(s)) InventoryLog.Add("Supported ammo acquired; prior addresses preserved");
            if(s.Slots>=30&&ammo.Slots<30) InventoryLog.Add("Inventory approaching legacy 32-slot boundary; extension requires exact known trailing consumables and zero terminator");
            if(s.Slots>32&&ammo.Slots<=32) InventoryLog.Add("GUARDED EXTENSION | "+s.Slots+" positions; exact tail corroborated; allocation size unproven");
            if(s.Slots!=ammo.Slots) InventoryLog.Add("Adaptive inventory window: "+ammo.Slots+" -> "+s.Slots+"; existing item identities verified");
            DisplayAmmo(s,false);
            FollowPickups(s);
            if(ammoArmed&&NeedAmmo(RestorationRegistry.Count+0,s.Standard,s.StandardQty,ref standardFloor,"Pistol Standard")
                &&!FinishWeaponAttempt(ref s,game.RestoreAmmo(s,true,standardFloor),RestorationRegistry.Count+0,ref standardFloor,"Pistol Standard restore unverified")) return;
            if(ammoArmed&&NeedAmmo(RestorationRegistry.Count+1,s.Piercing,s.PiercingQty,ref piercingFloor,"Pistol AP")
                &&!FinishWeaponAttempt(ref s,game.RestoreAmmo(s,false,piercingFloor),RestorationRegistry.Count+1,ref piercingFloor,"Pistol AP restore unverified")) return;
            if(machineArmed&&NeedAmmo(RestorationRegistry.Count+2,s.Machine,s.MachineQty,ref machineFloor,"Machine Gun Standard")
                &&!FinishWeaponAttempt(ref s,game.RestoreMachineAmmo(s,false,machineFloor),RestorationRegistry.Count+2,ref machineFloor,"Machine Gun Standard restore unverified")) return;
            if(machineArmed&&NeedAmmo(RestorationRegistry.Count+3,s.MachineAnti,s.MachineAntiQty,ref machineAntiFloor,"Machine Gun Anti-Personnel")
                &&!FinishWeaponAttempt(ref s,game.RestoreMachineAmmo(s,true,machineAntiFloor),RestorationRegistry.Count+3,ref machineAntiFloor,"Machine Gun Anti-Personnel restore unverified")) return;
            if(shotgunArmed&&NeedAmmo(RestorationRegistry.Count+4,s.Buck,s.BuckQty,ref buckFloor,"Shotgun 00 Buck")
                &&!FinishWeaponAttempt(ref s,game.RestoreShotgunAmmo(s,false,buckFloor),RestorationRegistry.Count+4,ref buckFloor,"Shotgun 00 Buck restore unverified")) return;
            if(shotgunArmed&&NeedAmmo(RestorationRegistry.Count+5,s.Electric,s.ElectricQty,ref electricFloor,"Shotgun Electric Buck")
                &&!FinishWeaponAttempt(ref s,game.RestoreShotgunAmmo(s,true,electricFloor),RestorationRegistry.Count+5,ref electricFloor,"Shotgun Electric Buck restore unverified")) return;
            foreach(int i in LimitedAmmo) {
                bool active=i==0?ammoArmed:i==RestorationRegistry.MachineAP?machineArmed:i==RestorationRegistry.ExplodingBuck?shotgunArmed:launcherArmed;
                if(active&&NeedAmmo(i,s.Extra[i],s.ExtraQty[i],ref registryFloors[i],RestorationRegistry.Names[i])
                    &&!FinishWeaponAttempt(ref s,game.RestoreRegisteredAmmo(s,i,registryFloors[i]),i,ref registryFloors[i],RestorationRegistry.Names[i]+" restore unverified")) return;
            }
            if(toolArmed) {
                if(s.Tool==0||s.Tool!=toolAddress||s.ToolQty<=0) { DisarmTool("Tool removed or moved. OFF; acquire a tool and find inventory again."); }
                else {
                    toolFloor=Math.Max(toolFloor,s.ToolQty);
                    if(s.ToolQty<toolFloor) {
                        Game.AmmoState updated;
                        if(!game.RestoreTool(s,toolFloor)||!game.AmmoSnapshot(s.Inventory,out updated)||!s.SameTool(updated)) {
                            DisarmTool("Tool write not verified. OFF; check inventory.");
                        } else s=updated;
                    }
                }
            }
            if(filmArmed) {
                int i=RestorationRegistry.Film;
                if(s.Extra[i]!=filmAddress||filmAddress==0||s.ExtraQty[i]<=0) DisarmFilm("Film exhausted or moved. Acquire Film and re-enable.");
                else {
                    RaiseFloor(ref registryFloors[i],s.ExtraQty[i],"Camera Film");
                    if(s.ExtraQty[i]<registryFloors[i]) {
                        Game.AmmoState updated;
                        if(!game.RestoreRegisteredAmmo(s,i,registryFloors[i])||!game.AmmoSnapshot(s.Inventory,out updated)||!s.Same(updated)||updated.Extra[i]!=filmAddress) DisarmFilm("Film restoration not verified. OFF; check inventory.");
                        else s=updated;
                    }
                }
            }
            if(!TickSupplement(ref s,false)||!TickCrossbow(ref s)||!TickSupplement(ref s,true)) return;
            DisplayAmmo(s); ammo=s;
            TickMagazine(s);
        }
        bool TryCurrentBalance(out ulong a,out int v) {
            a=0; v=0;
            return stable>=3&&game.Snapshot(out a,out v)&&a==lastAddress;
        }
        void Apply() { ulong a; int v; if(!TryCurrentBalance(out a,out v)) { note.Text="No change made. Check the current game balance."; return; } int amount=(int)target.Value; note.Text=game.Set(a,v,amount)?"Set Money applied and read-back verified. Confirm in game.":"Write not verified or address changed. Recheck in-game balance."; }
        void Toggle() {
            if(armed) { Disarm(); note.Text="Unlimited Money switched off. Existing money is unchanged."; return; }
            if(target.Value==0) { note.Text="Choose a money target greater than zero."; return; }
            ulong a; int v; if(!TryCurrentBalance(out a,out v)) { note.Text="Unlimited Money remains off."; return; }
            ulong check; int value; if(!game.Snapshot(out check,out value)||check!=a||value!=v) { note.Text="Balance or address changed. Try again."; return; }
            armed=true; armedAddress=a; target.Enabled=false; toggle.Text="Unlimited Money: ON"; toggle.BackColor=Accent; note.Text="Replenishment active. Switch OFF before manual save loads; transition recovery optional.";
        }
    }
}
