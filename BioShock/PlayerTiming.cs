using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Globalization;
using System.Runtime.InteropServices;

namespace LegacyTrainer {
    internal sealed partial class Game {
        // ShockPlayer in build 27327739. The native setup function takes a copy
        // of HackInfo and uses these two divisors before SetHackingParameters.
        // The delay for a tile is nativeSeconds / (effect * rate) + bonus.
        // Neither the machine's template nor the running puzzle is a write target.
        const ulong CashOffset=0xAF0UL, RateOffset=0x990UL;
        struct Rates {
            internal readonly float Flow, Initial;
            internal Rates(float flow,float initial) { Flow=flow; Initial=initial; }
            internal bool Same(Rates other) { return Flow==other.Flow&&Initial==other.Initial; }
            internal bool OriginalRange {
                // The output range (0.005..0.4) never overlaps the accepted input.
                get { return Flow>=0.5f&&Flow<=2f&&Initial>=0.5f&&Initial<=2f; }
            }
            internal bool Scale(int factor,out Rates result) {
                result=new Rates();
                if(!OriginalRange||!HackRediscoveryPolicy.ValidFactor(factor)) return false;
                result=new Rates(Flow/factor,Initial/factor);
                return true;
            }
            internal byte[] Bytes() {
                var bytes=new byte[8];
                Buffer.BlockCopy(BitConverter.GetBytes(Flow),0,bytes,0,4);
                Buffer.BlockCopy(BitConverter.GetBytes(Initial),0,bytes,4,4);
                return bytes;
            }
            internal static Rates Parse(byte[] bytes) {
                return new Rates(BitConverter.ToSingle(bytes,0),BitConverter.ToSingle(bytes,4));
            }
            public override string ToString() { return "flow="+RateText(Flow)+" initial="+RateText(Initial); }
        }
        static string RateText(float n) { return n.ToString("R",CultureInfo.InvariantCulture); }

        struct TimingOwner {
            internal int Pid;
            internal ulong Module,Cash;
            internal uint Vtable,Token,Id,Number,Class;
            internal bool Same(TimingOwner other) {
                return Pid==other.Pid&&Module==other.Module&&Cash==other.Cash&&Vtable==other.Vtable
                    &&Token==other.Token&&Id==other.Id&&Number==other.Number&&Class==other.Class;
            }
        }
        sealed class TimingChange {
            internal readonly TimingOwner Owner;
            internal readonly Rates Original,Target;
            internal readonly int Factor;
            internal TimingChange(TimingOwner owner,Rates before,Rates after,int multiplier) {
                Owner=owner; Original=before; Target=after; Factor=multiplier;
            }
            internal bool Owns(Rates now) {
                // Allow a partial pair only during cleanup of our own attempted change.
                return (now.Flow==Original.Flow||now.Flow==Target.Flow)
                    &&(now.Initial==Original.Initial||now.Initial==Target.Initial);
            }
        }

        // The interface also lets offline tests exercise the same lifecycle as the UI.
        interface ITimingStore {
            void Log(string message);
            int Pid { get; }
            bool Exited { get; }
            bool Sample(ulong cash,out TimingOwner owner,out Rates rates,out string issue);
            bool Replace(TimingChange change,Rates expected,bool restoring,out bool attempted);
        }
        sealed class PlayerStore : ITimingStore {
            readonly Game game;
            internal PlayerStore(Game g) { game=g; }
            public void Log(string message) { HackLog(message); }
            public int Pid { get { return game.Connected?game.process.Id:0; } }
            public bool Exited {
                get { try { return game.process!=null&&game.process.HasExited; } catch { return false; } }
            }
            // Check the player reads, both reciprocal paths, the calling context
            // and the timing handoff. No address in the executable is written.
            static readonly uint[] Rvas={0x1DB11C,0x1DB134,0x1DB144,0x1DB150,0x1DBEEC,0x1DC34C,0x1DC3C4};
            static readonly string[] Expected={
                "D98790090000D8C9","4510D9E8D9C0DEF2D9C9","D98794090000DECBD9CA",
                "10D87510D95D10D94510D84E54D8C1D95E54","45F0E86DEAFFFF56","83C410FFB7F00A0000","2408D94154DD1C24"
            };
            bool CodeMatches() {
                if(game.VerifiedBuild!="27327739"||!game.Connected) return false;
                for(int i=0;i<Rvas.Length;i++) {
                    byte[] b;
                    if(!game.ResearchRead(game.module+Rvas[i],Expected[i].Length/2,out b)||
                       BitConverter.ToString(b).Replace("-","")!=Expected[i]) return false;
                }
                return true;
            }
            bool PlayerClass(uint cls) {
                for(int depth=0;depth<6&&AddressOK(cls);depth++) {
                    string full,name;
                    if(!game.ReadObjectEngineName(cls,out full,out name)) return false;
                    if(String.Equals(name,"ShockPlayer",StringComparison.OrdinalIgnoreCase)) return true;
                    uint parent;
                    if(!game.Read32((ulong)cls+0x40,out parent)||parent==cls) return false;
                    cls=parent;
                }
                return false;
            }
            bool Header(ulong cash,out TimingOwner owner) {
                owner=new TimingOwner();
                if(cash<CashOffset+0x10000UL||!AddressOK(cash)||!game.Connected) return false;
                byte[] b;
                if(!game.ResearchRead(cash-CashOffset,0x34,out b)) return false;
                owner=new TimingOwner { Pid=Pid,Module=game.module,Cash=cash,Vtable=RWord(b,0),
                    Token=RWord(b,4),Id=RWord(b,0x28),Number=RWord(b,0x2c),Class=RWord(b,0x30) };
                return owner.Pid>0&&AddressOK(owner.Class)&&owner.Vtable>=owner.Module&&
                       owner.Vtable<owner.Module+0x1ba0000UL&&owner.Number<=1000000;
            }
            public bool Sample(ulong cash,out TimingOwner owner,out Rates rates,out string issue) {
                owner=new TimingOwner(); rates=new Rates(); issue="Game build or timing code changed.";
                if(!CodeMatches()) return false;
                ulong active; int balance; TimingOwner second; byte[] a,b;
                issue="Player validation failed.";
                if(!game.Snapshot(out active,out balance)||active!=cash||!Header(cash,out owner)) return false;
                issue="Could not confirm the ShockPlayer class.";
                if(!PlayerClass(owner.Class)) return false;
                issue="Player or timing values changed during validation.";
                ulong start=cash-CashOffset+RateOffset;
                if(!game.ResearchRead(start,8,out a)||!game.Snapshot(out active,out balance)||active!=cash||
                   !Header(cash,out second)||!owner.Same(second)||!game.ResearchRead(start,8,out b)) return false;
                rates=Rates.Parse(a);
                if(!rates.Same(Rates.Parse(b))||!Finite(rates.Flow)||!Finite(rates.Initial)) return false;
                issue=null; return true;
            }
            public bool Replace(TimingChange change,Rates expected,bool restoring,out bool attempted) {
                attempted=false;
                Rates calculated;
                if(change==null||Pid!=change.Owner.Pid||!change.Original.Scale(change.Factor,out calculated)||
                   !calculated.Same(change.Target)||!change.Owns(expected)||
                   (restoring?expected.Same(change.Original):!expected.Same(change.Original))) return false;
                byte[] data=(restoring?change.Original:change.Target).Bytes();
                IntPtr writer=OpenProcess(Query|Write|Operation,false,change.Owner.Pid);
                if(writer==IntPtr.Zero) return false;
                try {
                    TimingOwner owner; Rates now; string issue;
                    if(!Sample(change.Owner.Cash,out owner,out now,out issue)||!owner.Same(change.Owner)||!now.Same(expected)) return false;
                    // Keep both adjacent 32-bit settings in one bounded request.
                    var at=new IntPtr((long)(owner.Cash-CashOffset+RateOffset));
                    UIntPtr count; attempted=true;
                    return WriteProcessMemory(writer,at,data,new UIntPtr(8),out count)&&count.ToUInt64()==8;
                } finally { CloseHandle(writer); }
            }
        }

        ITimingStore timingStore;
        ITimingStore Timing { get { return timingStore??(timingStore=new PlayerStore(this)); } }
        TimingChange applied;
        // Only applied can authorize a write. History is used solely to recognize
        // a returning player's exact pair during this continuous activation.
        readonly List<TimingChange> previousTiming=new List<TimingChange>();
        const int HistoryLimit=16;
        internal const int RecoverySamples=8;
        TimingOwner observedOwner;
        Rates observedRates;
        int observedSamples;
        void ClearTimingProbe() { observedSamples=0; observedOwner=new TimingOwner(); observedRates=new Rates(); }
        static string PlayerTag(TimingOwner owner) {
            return "0x"+(owner.Cash-CashOffset).ToString("X8")+" token="+owner.Token;
        }
        // A read of inactive memory cannot tell us which player owns a new
        // puzzle. Follow the existing cross-checked player resolver instead.
        internal bool ObserveHackingRecovery(int pid,ulong cash,int stable) {
            if(!HackingSuspended||applied==null||pid!=Timing.Pid||pid!=applied.Owner.Pid||
               stable<RecoverySamples-1||cash==0) { ClearTimingProbe(); return false; }
            if(stable==RecoverySamples-1) ClearTimingProbe();
            TimingOwner owner; Rates rates; string issue;
            if(!Timing.Sample(cash,out owner,out rates,out issue)||owner.Pid!=pid||owner.Cash!=cash||
               owner.Module!=applied.Owner.Module) {
                ClearTimingProbe();
                if(stable>=RecoverySamples) Timing.Log("RESUME WAIT | "+(issue??"Player identity changed."));
                return false;
            }
            if(observedSamples==0||!observedOwner.Same(owner)||!observedRates.Same(rates)) {
                observedOwner=owner; observedRates=rates; observedSamples=1;
                return false;
            }
            observedSamples=2;
            // Valid float reads may still be zero or partially initialized.
            // Keep the pair for the final fail-closed check after the grace period.
            TimingChange known=ReturningPlayer(owner)??applied;
            bool ready=rates.Same(known.Target)||(owner.Same(applied.Owner)?rates.Same(applied.Original):rates.OriginalRange);
            if(!ready) Timing.Log("RESUME WAIT | player="+PlayerTag(owner)+" | "+rates);
            return stable>=RecoverySamples&&ready;
        }
        TimingChange ReturningPlayer(TimingOwner owner) {
            for(int i=previousTiming.Count-1;i>=0;i--)
                if(previousTiming[i].Owner.Same(owner)) return previousTiming[i];
            return null;
        }
        void RememberInactive(TimingChange prior,TimingOwner next) {
            previousTiming.RemoveAll(delegate(TimingChange t) {
                return t.Owner.Cash==next.Cash||t.Owner.Cash==prior.Owner.Cash;
            });
            if(prior.Owner.Cash==next.Cash) return;
            if(previousTiming.Count>=HistoryLimit) previousTiming.RemoveAt(0);
            previousTiming.Add(prior);
        }
        int hackFactor,hackBlockedPid;
        long resetWindow,lastRateLog;
        int resetCount;
        string timingIssue;
        internal string FlowActivity { get { return HackingSuspended?"Suspended":HackingEnabled?"Ready":timingIssue!=null?"Check timing":"Off"; } }
        internal string FlowEvidence {
            get {
                if(!HackingEnabled||applied==null) return FlowActivity+" | "+(timingIssue??"No active change");
                return "PLAYER TIMING | factor="+applied.Factor+" | original "+applied.Original+" | verified "+applied.Target;
            }
        }
        internal List<FlowRow> FlowRows() {
            var result=new List<FlowRow>();
            bool live=HackingEnabled&&applied!=null;
            string state=live?"READY":HackingSuspended?"SUSPENDED":timingIssue!=null?"HELD":"OFF";
            string mult=live?hackFactor+"x":"—";
            for(int i=0;i<2;i++) {
                bool initial=i==0;
                string before=live?RateText(initial?applied.Original.Initial:applied.Original.Flow):"—";
                string after=live?RateText(initial?applied.Target.Initial:applied.Target.Flow):"—";
                result.Add(new FlowRow(initial?"Initial delay":"Pipe flow",before,state,mult,after));
            }
            return result;
        }
        void TimingStatus(string summary,string detail,bool alert,bool warn) {
            FlowRevision++; FlowSummary=summary; HackingStatus=detail;
            if(alert) { SoundWarning=warn; SoundProfiles="Player timing "+hackFactor+"x"; SoundRevision++; }
        }
        void SignalReady(string context) {
            HackingSuspended=false; HackingEnabled=true; timingIssue=null;
            lastRateLog=Stopwatch.GetTimestamp();
            TimingStatus("Both player settings verified. Open a machine with X, then press A.",
                "READY  "+hackFactor+"x   •   Open with X and start with A. No wait between buttons. Leave enabled for the next machine.",true,false);
            Timing.Log("PLAYER READY | "+context+" | "+FlowEvidence);
        }
        bool MatchesChange(out Rates rates) {
            rates=new Rates(); TimingOwner current; string issue;
            if(applied==null) return false;
            if(!Timing.Sample(applied.Owner.Cash,out current,out rates,out issue)) { Timing.Log("PLAYER CHECK | "+issue); return false; }
            return current.Same(applied.Owner);
        }
        bool RestoreTiming() {
            if(applied==null||Timing.Exited) return true;
            Rates now;
            if(!MatchesChange(out now)) return false;
            if(now.Same(applied.Original)) return true;
            if(!applied.Owns(now)) { Timing.Log("RESTORE HELD | unexpected values | "+now); return false; }
            bool attempted;
            bool written=Timing.Replace(applied,now,true,out attempted);
            if(!MatchesChange(out now)||!now.Same(applied.Original)) return false;
            Timing.Log("RESTORE VERIFIED | "+now+" | transfer="+written);
            return true;
        }
        TimingOwner? pendingSavedTiming;
        internal bool SavedTimingPending { get { return pendingSavedTiming.HasValue; } }
        internal void DismissSavedTiming() {
            if(!SavedTimingPending) return;
            pendingSavedTiming=null;
            TimingStatus("Existing timing left unchanged.","OFF. Saved timing left unchanged. No restore scheduled.",false,false);
        }
        bool StopTiming(string reason,bool failure) {
            DismissSavedTiming();
            if(!HackingRequested&&applied==null&&!failure) return true;
            HackingEnabled=false; HackingSuspended=false;
            ClearTimingProbe(); previousTiming.Clear();
            bool clean=RestoreTiming();
            if(!clean&&applied!=null) hackBlockedPid=applied.Owner.Pid;
            applied=null;
            timingIssue=!clean?"Cleanup unverified. Restart BioShock before enabling again.":failure?reason:null;
            TimingStatus(timingIssue??"Enable before opening the hack menu.",timingIssue==null?
                "OFF. Current player timing restored or the game closed. Open puzzles keep their existing timing.":
                "OFF. "+timingIssue, timingIssue!=null,true);
            Timing.Log("OFF | "+reason+" | current player cleanup="+(clean?"complete or unnecessary":"unverified. Restart game"));
            return clean;
        }
        bool RejectTiming(string issue) { StopTiming(issue,true); return false; }
        bool ApplyTiming(TimingChange next,string reason) {
            bool attempted;
            applied=next;
            bool written=Timing.Replace(next,next.Original,false,out attempted);
            if(!attempted) applied=null;
            Rates read;
            if(!written||!attempted||!MatchesChange(out read)||!read.Same(next.Target))
                return RejectTiming("Could not verify both player settings. See Hacking_Diagnostic.txt.");
            SignalReady(reason);
            return true;
        }
        static readonly Rates SavedBaseline=new Rates(1f,1.5f);
        static bool IsSavedTiming(Rates rates) {
            Rates expected;
            return SavedBaseline.Scale(20,out expected)&&rates.Same(expected);
        }
        bool BindTiming(int factor,ulong cash,bool resuming) {
            if(!HackRediscoveryPolicy.ValidFactor(factor)||Timing.Pid<=0) return RejectTiming("Invalid multiplier or game connection.");
            if(hackBlockedPid==Timing.Pid) return RejectTiming("Restart BioShock after unverified cleanup.");
            TimingOwner owner; Rates before,target; string issue;
            if(!Timing.Sample(cash,out owner,out before,out issue)) return RejectTiming(issue);
            if(resuming) {
                TimingChange prior=applied;
                if(prior==null||observedSamples!=2||!observedOwner.Same(owner)||!observedRates.Same(before)||
                   owner.Cash!=cash||owner.Pid!=Timing.Pid||owner.Pid!=prior.Owner.Pid||owner.Module!=prior.Owner.Module)
                    return RejectTiming("Player changed during the final recovery check.");
                ClearTimingProbe();
                if(prior.Owner.Same(owner)) {
                    if(before.Same(prior.Target)) { SignalReady("resume verified"); return true; }
                    if(!before.Same(prior.Original)) return RejectTiming("Player timing changed during recovery.");
                } else {
                    ulong distance=cash>prior.Owner.Cash?cash-prior.Owner.Cash:prior.Owner.Cash-cash;
                    if(distance!=0&&distance<CashOffset+4)
                        return RejectTiming("Overlapping player records during recovery.");
                    TimingChange known=ReturningPlayer(owner);
                    Timing.Log("PLAYER TRANSITION | previous="+PlayerTag(prior.Owner)+" | current="+PlayerTag(owner)+
                        " | current "+before+" | previous player left untouched");
                    // The verified current player has replaced the active binding.
                    // Never test restoration by trying to write a previous level.
                    applied=null;
                    RememberInactive(prior,owner);
                    // Travel may copy both already-scaled values. Accept only the
                    // exact verified pair from this activation, never scale twice.
                    TimingChange source=known??prior;
                    Rates scaled;
                    if(before.Same(source.Target)&&source.Factor==factor&&source.Original.Scale(factor,out scaled)&&scaled.Same(before)) {
                        applied=new TimingChange(owner,source.Original,before,factor);
                        resetWindow=Stopwatch.GetTimestamp(); resetCount=0;
                        SignalReady(known==null?"inherited pair, no write":"returning player, no write");
                        return true;
                    }
                    if(!before.OriginalRange)
                        return RejectTiming("Unrecognized timing on the new player. No settings changed on that player.");
                }
            }
            Timing.Log("PLAYER BASELINE | "+before+" | factor="+factor);
            if(!before.Scale(factor,out target)) {
                // Exact pair recorded on this build before the Neptune's Bounty save.
                // Do not infer arbitrary baselines, divide twice or adopt on automatic resume.
                if(resuming||!IsSavedTiming(before))
                    return RejectTiming("Unrecognized player timing. No changes made. Try a save made with Slow Flow off.");
                if(factor!=20)
                    return RejectTiming("Existing 20x timing detected. Select 20x to review it before changing multipliers.");
                // Recognition alone must never schedule a write on disconnect.
                pendingSavedTiming=owner; timingIssue=null;
                TimingStatus("Existing 20x timing detected.",
                    "Saved speeds of 0.05 and 0.075 match 20x. Use them only if you saved with this trainer at 20x and no other trainer is active. Turning off or disconnecting will restore 1 and 1.5. Close this row to leave them unchanged.",false,false);
                return false;
            }
            hackFactor=factor; resetWindow=Stopwatch.GetTimestamp(); resetCount=0;
            return ApplyTiming(new TimingChange(owner,before,target,factor),resuming?"resume":"enabled");
        }
        public bool StartHacking(int factor,ulong cash) {
            if(HackingRequested||applied!=null) return false;
            DismissSavedTiming();
            return BindTiming(factor,cash,false);
        }
        internal bool UseSavedTiming(ulong cash) {
            if(!SavedTimingPending||HackingRequested||applied!=null) return false;
            TimingOwner owner=pendingSavedTiming.Value,current;
            pendingSavedTiming=null;
            Rates verified; string issue;
            if(Timing.Pid<=0||hackBlockedPid==Timing.Pid||cash!=owner.Cash||
                !Timing.Sample(cash,out current,out verified,out issue)||!current.Same(owner)||
                current.Pid!=Timing.Pid||!IsSavedTiming(verified))
                return RejectTiming("Player or timing changed during review. No changes made.");
            applied=new TimingChange(current,SavedBaseline,verified,20);
            hackFactor=20; resetWindow=Stopwatch.GetTimestamp(); resetCount=0;
            SignalReady("confirmed saved pair, no activation write");
            return true;
        }
        public bool StopHacking(string reason) { return StopTiming(reason,false); }
        public void SuspendHacking(string reason) {
            if(!HackingEnabled) return;
            ClearTimingProbe(); HackingEnabled=false; HackingSuspended=true;
            TimingStatus("Waiting for a stable player.","SUSPENDED. Waiting for player validation.",false,false);
            Timing.Log("SUSPEND | "+reason+" | player="+PlayerTag(applied.Owner));
        }
        public bool ResumeHacking(int factor,ulong cash) {
            if(!HackingSuspended||HackingEnabled||applied==null||factor!=applied.Factor||
               observedSamples!=2||observedOwner.Cash!=cash||observedOwner.Pid!=Timing.Pid) return false;
            return BindTiming(factor,cash,true);
        }
        public void TickHacking(ulong cash,Func<bool> recoverIfPlayerChanged=null) {
            if(!HackingEnabled) return;
            Rates now;
            if(applied==null||cash!=applied.Owner.Cash||!MatchesChange(out now)) {
                // A load can begin between the main timer snapshot and this check.
                if(applied!=null&&recoverIfPlayerChanged!=null&&recoverIfPlayerChanged()) return;
                RejectTiming("Could not validate the active player."); return;
            }
            long t=Stopwatch.GetTimestamp();
            if(now.Same(applied.Target)) {
                if(Recording!=null&&t-lastRateLog>=2*Stopwatch.Frequency) {
                    lastRateLog=t; RecordingSession r=Recording;
                    if(r!=null) r.Note("CHECK",FlowEvidence);
                }
                return;
            }
            if(!now.Same(applied.Original)) {
                Timing.Log("PLAYER CHANGE | unexpected "+now);
                RejectTiming("Player settings changed unexpectedly."); return;
            }
            if(t-resetWindow>=10*Stopwatch.Frequency) { resetWindow=t; resetCount=0; }
            if(++resetCount>3) { RejectTiming("BioShock repeatedly reset both settings."); return; }
            Timing.Log("PLAYER RESET | "+now);
            ApplyTiming(applied,"exact reset");
        }
    }
}
