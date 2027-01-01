using System;

// Match one equipped gun and ammo type at a time. Session choices can
// survive a load, but the previous weapon and its target cannot.
sealed class ReloadControl {
    readonly GameplayLog log;
    Snapshot prior;
    string reason,error;
    public bool Enabled {get;private set;}
    public bool Waiting {get;private set;}
    public bool Paused {get{return Enabled && reason!=null;}}
    public int Verified {get;private set;}
    public int Capacity {get;private set;}
    public string Note {get;private set;}
    public string Amount {get;private set;}
    public ReloadControl(GameplayLog journal){log=journal;Clear();}
    void Clear(){
        prior=null;Capacity=0;reason=null;error=null;
        Amount="—";Note="Tops up the equipped gun from reserve.";
    }
    public void Toggle(bool on){
        if(!on && Waiting){Waiting=false;log.Write("CANCEL","No Reload");Clear();}
        if(Enabled==on)return;
        Enabled=on;error=null;
        if(on)Verified=0;
        log.Write("SWITCH","No Reload "+(on?"on":"off"));
    }
    public void Reset(bool resume){
        bool keep=resume && (Waiting || Enabled);
        if(keep && !Waiting)log.Write("WAIT","No Reload | old magazine discarded");
        if(!keep)Toggle(false);
        Enabled=false;Waiting=keep;Verified=0;Clear();
    }
    public void LogCurrent(){
        log.Write("NO RELOAD MODE",Waiting?"waiting":Enabled?"on":"off");
        if(prior!=null && reason!=null)log.Write("MAGAZINE WAIT",reason);
        else if(prior!=null)log.MagazineState(prior,Capacity);
    }
    static string Unavailable(Snapshot s,int limit){
        if(s.AmmoUnavailable)return "Waiting for a valid inventory.";
        if(s.SelectedWeapon=="Drill")return "Drill uses fuel. Equip a firearm.";
        if(s.SelectedWeapon=="Hack tool")return "Single-shot Hack Tool. Reload normally.";
        if(s.SelectedWeapon==null)return "Equip a firearm with a magazine.";
        if(s.Equipped==null || s.SelectionPending)return "Waiting for loaded ammunition.";
        if(limit==0)return "Waiting for a supported magazine.";
        if(s.Magazine<0 || s.Magazine>limit || s.Magazine>s.Equipped.Count)
            return "Unusual loaded count. Reload or switch ammo.";
        if(s.Magazine==0)return "Magazine empty. Reload once.";
        return null;
    }
    public void Poll(IMagazineSource source,Snapshot s){
        if(Waiting){
            Waiting=false;Toggle(true);log.Write("AUTO RESUME","No Reload | checking equipped weapon");
        }
        int limit=Magazine.Limit(s);
        bool same=Magazine.Same(prior,s);
        string why=Unavailable(s,limit);
        if(why==null && !same)why="Checking equipped ammunition.";
        if(!same)Capacity=s.ClipSize;
        // A capacity upgrade may be applied by the game at reload time.
        // Only follow an increased size actually seen for this selection.
        if(limit>0 && s.Magazine<=limit && s.Magazine<=s.Equipped.Count)
            Capacity=Math.Max(Capacity,s.Magazine);
        if(why!=null){
            if(reason!=why && why!="Checking equipped ammunition.")log.Write("MAGAZINE WAIT",why);
            reason=why;Note=error??why;Amount="—";prior=s;return;
        }
        if(log.Recording && (reason!=null || prior.Magazine!=s.Magazine ||
            prior.Equipped.Count!=s.Equipped.Count))log.MagazineState(s,Capacity);
        reason=null;prior=s;
        int target=Math.Min(Capacity,(int)s.Equipped.Count);
        if(Enabled && Magazine.Eligible(s,target)){
            try{
                if(source==null)throw new InvalidOperationException("Magazine access unavailable.");
                if(source.TopUp(s,target)){
                    log.MagazineRefill(s,target);
                    Verified++;s.Magazine=target;
                }else{
                    log.Write("MAGAZINE DEFER",s.Equipped.Label+" | changed during check");
                    prior=null;reason="Checking equipped ammunition.";
                }
            }catch(InvalidOperationException ex){
                // A magazine failure never authorizes another attempt after a load.
                log.Write("MAGAZINE UNVERIFIED",s.Equipped.Label+" | "+ex.Message);
                Toggle(false);error="No Reload stopped. "+ex.Message;
            }
        }
        Amount=s.Magazine+" / "+Capacity;
        Note=error??reason??(s.Equipped.Label+" · "+(s.Equipped.Count-s.Magazine).ToString("N0")+" in reserve");
    }
}
