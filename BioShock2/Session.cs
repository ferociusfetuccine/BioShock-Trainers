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
    public string Status="Looking for BioShock 2";
    public string Detail="Start Legacy Edition and load the main campaign.";
    public readonly Diagnostics Report;
    public readonly GameplayLog Journal=new GameplayLog();
    public readonly ResearchControl Research;
    public readonly ReloadControl Reload;
    public Session(Diagnostics report=null){
        Report=report??new Diagnostics();
        Research=new ResearchControl(Journal);Reload=new ReloadControl(Journal);
    }
    public bool Connected { get {return Current!=null;} }
    public const string Instance=@"Local\Rapture.BioShock2HD.27329463";
    sealed class Hold {
        public Field Source;
        public float Floor;
        public int Misses;
    }
    readonly Dictionary<long,Hold> targets=new Dictionary<long,Hold>();
    Game game;
    ILayoutGuard confirmed;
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
        LogConnection();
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
            if(kind==Feature.Eve)Journal.EndEveRetry("switched off");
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
        if(!Connected || Active[k] || (kind==Feature.Ammo && !Current.AmmoReady) ||
           (kind==Feature.Money && Current.MoneyUnavailable))return;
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
        if(confirmed!=null){confirmed.ReleaseLayout();confirmed=null;}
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
    void LogConnection(){
        Journal.Write("CONNECTION",Report.State+" | "+Report.Evidence+
            (Report.Resources==null?"":" | "+Report.Resources));
    }
    void ShowProblem(){
        Status=Diagnostics.Title(Report.Step);
        Detail=Report.Advice;
    }
    public void Tick() {
        if(DateTime.UtcNow<nextAttempt)return;
        int prior=Report.Revision;
        try {
            if(game!=null && game.Process.HasExited){
                Disconnect("Game exited");
                Report.BeginProbe();Report.Update(ConnectionStep.Exited);
            }
            if(game==null)game=Game.Attach(true,Report);
            if(game==null) {
                ShowProblem();
                nextAttempt=DateTime.UtcNow.AddSeconds(1);
                return;
            }
            Poll(game);
        } catch(Exception e) {
            Disconnect("Connection lost");
            Report.Failed(e);
            ShowProblem();
            nextAttempt=DateTime.UtcNow.AddSeconds(
                Report.Step==ConnectionStep.Unrecognized || Report.Step==ConnectionStep.Publisher?10:2);
        } finally {
            if(Journal.Recording){
                if(prior!=Report.Revision)LogConnection();
                Journal.State(Status);
                Journal.Flush();
            }
        }
    }
    void OnHold(string reason,bool loading,PlayerCheckFailure failure=null,Snapshot rejected=null){
        Journal.Boundary(reason);
        Reset(loading);
        Report.RecordPlayer(rejected,failure);
        Report.Update(!loading?ConnectionStep.Stopped:Waiting?ConnectionStep.Resuming:
            reason=="Game data unavailable."?ConnectionStep.DataUnavailable:
            failure!=null?ConnectionStep.Player:ConnectionStep.Loading);
        Status=Report.State;
        Detail=loading?Report.Advice:reason;
        if(rejected!=null && rejected.InvalidAmmoCount!=0)Detail="Unsupported ammo quantity. Copy diagnostics.";
        nextAttempt=DateTime.UtcNow.AddMilliseconds(500);
    }
    static bool SamePlayerFields(Snapshot prior,Snapshot now){
        if(prior.MoneyUnavailable!=now.MoneyUnavailable ||
           (prior.PlayerData!=null && (now.PlayerData==null || prior.PlayerData.Wallet!=now.PlayerData.Wallet)))return false;
        for(int i=0;i<(now.MoneyUnavailable?3:4);i++)if(!prior.Fields[i].Same(now.Fields[i]))return false;
        return true;
    }
    void Refill(ICampaign link,Snapshot s,Field f,Hold h){
        Field source=f;
        var result=link.Change(s,source,h.Floor);
        if(f.Kind==Feature.Eve && result.Status==ChangeStatus.EveBeforeWrite){
            // No write took place. Allow ONE fresh attempt, with a full sample,
            // the original owner and capacity, and all normal guards repeated.
            Journal.EveRetry(source,h.Floor,result,"resample now");
            Snapshot fresh;
            try{fresh=link.Sample();}
            catch(InvalidOperationException ex){throw new CampaignChangingException(ex.Message,ex as PlayerCheckFailure);}
            if(!fresh.Owner.Equals(s.Owner))throw new CampaignChangingException("Resource owner changed during EVE retry.");
            source=fresh.Find(f.Address);
            if(f.UpgradedTo(source)){
                Journal.EndEveRetry("capacity changed");
                return; // next poll rebases the target
            }
            if(!f.Same(source))throw new InvalidOperationException("EVE changed during retry.");
            if(source.Value>result.Observed){
                Journal.Write("EVE RECHECK","EVE rose to "+GameplayLog.Number(source.Value)+" | recheck next sample");
                return;
            }
            result=link.Change(fresh,source,h.Floor);
        }
        if(f.Kind==Feature.Eve && (result.Status==ChangeStatus.EveBeforeWrite ||
                                   result.Status==ChangeStatus.EveAfterReadback)){
            // Continuous drain neither consumes nor clears a genuine miss.
            // Never make a second write in the same poll.
            Journal.EveRetry(source,h.Floor,result,"next sample");
            return;
        }
        if(!result.Verified){
            Journal.Unverified(source,h.Floor,result,++h.Misses);
            if(h.Misses>=3)throw new InvalidOperationException("Repeated verification mismatch. Refills stopped.");
            return;
        }
        Journal.Refill(source,h.Floor);
        f.Value=h.Floor;h.Misses=0;Refills[(int)f.Kind]++;
    }
    internal void Poll(ICampaign link) {
        try {
            Snapshot s;
            try {s=link.Sample();}
            catch(InvalidOperationException e){OnHold(e.Message,true,e as PlayerCheckFailure);return;}
            Report.RecordPlayer(s);
            if(!candidate.Equals(s.Owner)) {
                Journal.Boundary("Level, player or inventory owner changed");
                Reset(true); candidate=s.Owner;
            }
            if(!Connected){
                var guard=link as ILayoutGuard;
                bool extended=guard!=null && guard.Extended;
                if(extended && s.AmmoUnavailable){
                    OnHold("Game data unavailable.",true,null,s);
                    return;
                }
                // A loading player can have provisional capacities. Require
                // consecutive matches before constructing any new refill targets.
                bool strict=Waiting || extended;
                if(checking!=null && !SamePlayerFields(checking,s))stable=0;
                checking=s;
                if(++stable<(strict?ResumeSamples:3)){
                    Report.Update(Waiting?ConnectionStep.Resuming:ConnectionStep.Checking);
                    Status=Report.State;
                    Detail=Waiting?"Refills paused while the new player is checked.":"Waiting for a stable player and inventory.";
                    return;
                }
                if(extended){
                    try{guard.ConfirmLayout();}
                    catch(ConnectionFailure){throw;}
                    catch(UnauthorizedAccessException){throw new ConnectionFailure(ConnectionStep.Denied);}
                    catch(System.IO.IOException){throw new ConnectionFailure(ConnectionStep.FileUnreadable);}
                    catch(Exception){throw new ConnectionFailure(ConnectionStep.Unavailable);}
                    confirmed=guard;
                    // File verification may take time. Discard a stale sample
                    // before any resume or control can use it.
                    try{s=link.Sample();}
                    catch(InvalidOperationException e){OnHold(e.Message,true,e as PlayerCheckFailure);return;}
                    if(!s.Owner.Equals(candidate) || s.AmmoUnavailable || !SamePlayerFields(checking,s)){
                        OnHold("Game data unavailable.",true,null,s);
                        return;
                    }
                    Report.RecordPlayer(s);
                }
                checking=null;
            }
            Current=s;
            Report.Update(ConnectionStep.Connected);
            Status=Report.State;
            Journal.State(Status);
            Journal.Observe(s);
            Research.Poll(link as IResearchSource,s);
            if(s.MoneyUnavailable && (Active[3] || Pending[3])){
                Journal.Write("MONEY OFF",s.PlayerData.MoneyIssue);
                Toggle(Feature.Money,false);
            }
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
            if(s.MoneyUnavailable)Detail="Money off. "+s.PlayerData.MoneyIssue+" Other controls checked separately.";
            // Never carry a refill target to a new stack, even at a reused address.
            foreach(var pair in new List<KeyValuePair<long,Hold>>(targets)) {
                var f=s.Find(pair.Key);
                var prior=pair.Value.Source;
                if(prior.Kind==Feature.Ammo && s.AmmoUnavailable)targets.Remove(pair.Key);
                else if(prior.UpgradedTo(f)) {
                    // Rebase on the upgrade. Never restore an obsolete over-cap
                    // balance that the game reset when applying the purchase.
                    if(f.Kind==Feature.Eve)Journal.EndEveRetry("capacity changed");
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
                if(f.ExcessCount!=0 || f.Value>=h.Floor) {
                    if(f.Kind==Feature.Eve)Journal.EndEveRetry("target already reached");
                    h.Misses=0;
                    continue;
                }
                Refill(link,s,f,h);
            }
            // Inventory refills run first. Only their verified totals may be used.
            Reload.Poll(link as IMagazineSource,s);
        } catch(ConnectionFailure) {throw;}
        catch(CampaignChangingException ex) {OnHold(ex.Message,true,ex.Failure);}
        catch(Exception ex) {OnHold(ex.Message,false);}
    }
}
