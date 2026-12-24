using System;
using System.Collections.Generic;

// Poll and toggle on the same thread. All off never competes with a background writer.
sealed class Session : IDisposable {
    public readonly bool[] Active=new bool[5];
    // Only the switch choices survive a detected load. Holds never cross it.
    public readonly bool[] Pending=new bool[5];
    public bool ResumeAfterLoads {get;private set;}
    public bool Waiting {get{return Reload.Waiting || Research.Waiting || Array.IndexOf(Pending,true)>=0;}}
    internal const int ResumeSamples=12;
    public readonly int[] Refills=new int[5];
    public Snapshot Current {get;private set;}
    public string Status="Waiting for BioShock 2";
    public string Detail="Start Legacy Edition in Steam and load a campaign.";
    public readonly GameplayLog Journal=new GameplayLog();
    public readonly ResearchControl Research;
    public readonly ReloadControl Reload;
    public Session(){Research=new ResearchControl(Journal);Reload=new ReloadControl(Journal);}
    public bool Connected { get {return Current!=null;} }
    public const string Instance=@"Local\Rapture.BioShock2HD.27329463";
    sealed class Hold {
        public Field Source;
        public float Floor;
        public int Misses;
    }
    readonly Dictionary<long,Hold> targets=new Dictionary<long,Hold>();
    Game game;
    DateTime nextAttempt;
    int stable;
    Snapshot checking;
    bool ammoPaused;
    public bool AmmoPaused {get{return ammoPaused;}}
    Owner candidate;

    static readonly string[] names={"Health","EVE","ADAM","Money","Ammo/Fuel"};
    public void SetResume(bool enable){
        if(ResumeAfterLoads==enable)return;
        ResumeAfterLoads=enable;
        Journal.Write("RESUME AFTER LOADS",enable?"on":"off");
        if(!enable && Research.Waiting)Research.Toggle(false);
        if(!enable && Reload.Waiting)Reload.Toggle(false);
        if(!enable)for(int k=0;k<Pending.Length;k++)
            if(Pending[k])Toggle((Feature)k,false);
    }
    public void StartLog(string folder){
        if(Journal.Recording)return;
        Journal.Start(folder,Active,Current,Status);
        Research.LogCurrent();
        Reload.LogCurrent();
        Journal.Write("RESUME AFTER LOADS",ResumeAfterLoads?"on":"off");
        for(int k=0;k<Pending.Length;k++)if(Pending[k])Journal.Write("WAIT",names[k]);
        if(Current!=null)foreach(var f in Current.Fields){
            Hold h;
            if(targets.TryGetValue(f.Address,out h))Journal.Track(f,h.Floor);
        }
        Journal.Flush(true);
    }
    public void Toggle(Feature kind,bool enable) {
        int k=(int)kind;
        if(!enable) {
            if(Pending[k])Journal.Write("CANCEL",names[k]);
            Pending[k]=false;
            if(!Connected && !Waiting && Status=="Waiting to resume"){
                Status="Checking campaign";
                Detail="Waiting for a stable player and inventory.";
            }
            if(Active[k])Journal.Write("SWITCH",names[k]+" off");
            if(kind==Feature.Ammo)ammoPaused=false;
            Active[k]=false;
            foreach(long a in new List<long>(targets.Keys))
                if(targets[a].Source.Kind==kind)targets.Remove(a);
            return;
        }
        if(!Connected || Active[k] || (kind==Feature.Ammo && !Current.AmmoReady))return;
        foreach(var f in Current.Fields)
            if(f.Kind==kind && (kind!=Feature.Ammo || f.Value>0)) {
                targets[f.Address]=NewHold(f);
                Active[k]=true;
            }
        if(Active[k]) {
            if(Pending[k])Journal.Write("AUTO RESUME",names[k]+" | new targets");
            Pending[k]=false;
            Refills[k]=0;Journal.Write("SWITCH",names[k]+" on");
            if(Journal.Recording)foreach(var f in Current.Fields){
                Hold h;
                if(f.Kind==kind && targets.TryGetValue(f.Address,out h))Journal.Track(f,h.Floor);
            }
        }
    }
    static Hold NewHold(Field f) {
        return new Hold{Source=f,Floor=Math.Max(f.Minimum,f.Value)};
    }
    public void Stop() {
        SetResume(false);
        Research.Toggle(false);
        Reload.Toggle(false);
        for(int k=0;k<5;k++)Toggle((Feature)k,false);
        targets.Clear();
    }
    void Reset(bool loading=false) {
        Research.Reset(loading && ResumeAfterLoads);
        Reload.Reset(loading && ResumeAfterLoads);
        if(loading && ResumeAfterLoads){
            for(int k=0;k<Active.Length;k++){
                if(!Active[k])continue;
                Pending[k]=true;
                Active[k]=false;
                Journal.Write("WAIT",names[k]+" | old targets discarded");
            }
            targets.Clear();ammoPaused=false;
        }else Stop();
        Current=null;checking=null;stable=0;Array.Clear(Refills,0,Refills.Length);
    }
    void Disconnect(string reason) {
        Journal.Boundary(reason);
        Reset();
        if(game!=null) {game.Dispose();game=null;}
    }
    public void Dispose() {
        Disconnect("Trainer closed");
        Journal.Dispose();
    }
    public void Tick() {
        if(DateTime.UtcNow<nextAttempt)return;
        try {
            if(game!=null && game.Process.HasExited)Disconnect("Game exited");
            if(game==null)game=Game.Attach(true);
            if(game==null) {
                Status="Waiting for BioShock 2";
                Detail="Start Legacy Edition in Steam and load a campaign.";
                nextAttempt=DateTime.UtcNow.AddSeconds(1);
                return;
            }
            Poll(game);
        } catch(Exception e) {
            Disconnect("Connection lost");
            Status="Connection blocked"; Detail=e.Message;
            nextAttempt=DateTime.UtcNow.AddSeconds(2);
        } finally {
            if(Journal.Recording){
                Journal.State(Status=="Connection blocked"?Status+" | "+Detail:Status);
                Journal.Flush();
            }
        }
    }
    void OnHold(string reason,bool loading){
        Journal.Boundary(reason);
        Reset(loading);
        Status=Waiting?"Waiting to resume":"Build matched   /   On hold";
        Detail=Waiting?"Refills paused until a stable campaign is available.":reason;
        nextAttempt=DateTime.UtcNow.AddMilliseconds(500);
    }
    static bool SamePlayerFields(Snapshot prior,Snapshot now){
        for(int i=0;i<4;i++)if(!prior.Fields[i].Same(now.Fields[i]))return false;
        return true;
    }
    internal void Poll(ICampaign link) {
        try {
            Snapshot s;
            try {s=link.Sample();}
            catch(InvalidOperationException e){OnHold(e.Message,true);return;}
            if(!candidate.Equals(s.Owner)) {
                Journal.Boundary("Level, player or inventory owner changed");
                Reset(true); candidate=s.Owner;
            }
            if(!Connected){
                // A loading player can have provisional capacities. Require
                // consecutive matches before constructing any new refill targets.
                if(Waiting && checking!=null && !SamePlayerFields(checking,s))stable=0;
                checking=s;
                if(++stable<(Waiting?ResumeSamples:3)){
                    Status=Waiting?"Waiting to resume":"Checking campaign";
                    Detail=Waiting?"Refills paused while the new player is checked.":"Waiting for a stable player and inventory.";
                    return;
                }
                checking=null;
            }
            Current=s;
            Status="Connected   /   Build matched";
            Journal.State(Status);
            Journal.Observe(s);
            Research.Poll(link as IResearchSource,s);
            // Use normal enabling rules on the new snapshot. A missing supply
            // stays pending until a validated positive stack is available.
            for(int k=0;k<Pending.Length;k++)if(Pending[k])Toggle((Feature)k,true);
            Detail=s.AmmoMessage ?? (ResumeAfterLoads?"Selected controls resume in any save this session.":
                "Live campaign values. Switch off before loading another save.");
            // A scripted disarm or level transition can take minutes. Preserve
            // the user's choice, never the stale addresses or refill targets.
            if(Active[4] && s.AmmoUnavailable) {
                if(!ammoPaused)Journal.Write("PAUSE","Ammo tracking suspended. Old targets discarded.");
                ammoPaused=true;
            } else if(ammoPaused) {
                Journal.Write("RESUME","Ammo tracking resumed");
                ammoPaused=false;
            }
            if(s.AmmoUnavailable)Detail=(s.AmmoMessage??"Inventory unavailable.")+(Active[4]?" Ammo paused.":" Ammo off.");
            if(Pending[4])Detail="Ammo waiting for a valid supply of ammunition or fuel.";
            if(Active[4] && s.DeferredAmmo!=null)Detail=s.DeferredAmmo+" Waiting for that weapon.";
            else if(Active[4] && !s.AmmoUnavailable && s.Get(Feature.Ammo)==null)
                Detail="Ammo on. Waiting for a supported pickup.";
            // Never carry a refill target to a new stack, even at a reused address.
            foreach(var pair in new List<KeyValuePair<long,Hold>>(targets)) {
                var f=s.Find(pair.Key);
                var prior=pair.Value.Source;
                if(prior.Kind==Feature.Ammo && s.AmmoUnavailable)targets.Remove(pair.Key);
                else if(prior.UpgradedTo(f)) {
                    // Rebase on the upgrade. Never restore an obsolete over-cap
                    // balance that the game reset when applying the purchase.
                    targets[pair.Key]=NewHold(f);
                    Journal.Track(f,targets[pair.Key].Floor);
                } else if(!prior.Same(f)) {
                    if(prior.Kind==Feature.Ammo)targets.Remove(pair.Key);
                    else Toggle(prior.Kind,false);
                }
            }
            foreach(Field f in s.Fields) {
                int k=(int)f.Kind;
                if(!Active[k] || (f.Kind==Feature.Ammo && s.AmmoUnavailable))continue;
                Hold h;
                if(!targets.TryGetValue(f.Address,out h)) {
                    if(f.Kind!=Feature.Ammo || f.Value<=0)continue;
                    targets[f.Address]=NewHold(f);
                    Journal.Track(f,targets[f.Address].Floor);
                    continue;
                }
                if(f.Value>h.Floor)Journal.Track(f,f.Value);
                h.Floor=Math.Max(h.Floor,f.Value);
                if(f.Value>=h.Floor) {h.Misses=0;continue;}
                if(!link.Change(s,f,h.Floor)) {
                    Journal.Write("UNVERIFIED",f.Label+" | target "+GameplayLog.Number(h.Floor)+" | retry or recheck next sample");
                    if(++h.Misses>=3)throw new InvalidOperationException("Repeated verification mismatch. Refills stopped.");
                    continue;
                }
                Journal.Refill(f,h.Floor);
                f.Value=h.Floor; h.Misses=0; Refills[k]++;
            }
            // Inventory refills run first. Only their verified totals may be used.
            Reload.Poll(link as IMagazineSource,s);
        } catch(CampaignChangingException ex) {OnHold(ex.Message,true);}
        catch(Exception ex) {OnHold(ex.Message,false);}
    }
}
