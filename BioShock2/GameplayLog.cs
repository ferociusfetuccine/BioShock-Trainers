using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Text;

// Observes the same validated samples as the trainer. No game handle or write access.
sealed class GameplayLog : IDisposable {
    sealed class Coverage {
        public bool Tracked;
        public int Refills,Transfers;
        public bool MagazineSeen;
    }
    readonly SortedDictionary<string,Coverage> supplies=new SortedDictionary<string,Coverage>(StringComparer.Ordinal);
    readonly SortedSet<string> weapons=new SortedSet<string>(StringComparer.Ordinal);
    StreamWriter output;
    Snapshot previous, inventory;
    string status;
    int segments, marks, verified;
    int eveVerified,eveBefore,eveAfter,eveMisses,evePending;
    bool gap,dirty;
    string inventoryError;
    DateTime nextFlush;
    public bool Recording { get {return output!=null;} }
    public string FileName { get; private set; }
    public string Error { get; private set; }
    public int Marks {get {return marks;}}
    public int WeaponCount {get {return weapons.Count;}}
    public int AmmoCount {get {return supplies.Count;}}

    public static string Number(float value){return value.ToString("0.###",CultureInfo.InvariantCulture);}
    public static string Count(int n,string label){return n+" "+label+(n==1?"":"s");}
    static string Time(string format){return DateTime.Now.ToString(format,CultureInfo.InvariantCulture);}
    static string Equipped(Snapshot s) {
        return s.Equipped==null ? (s.SelectedWeapon??"No supported weapon")+" (no matched stack)"
            : s.Equipped.Label;
    }
    void Fail(Exception e) {
        // A full or read-only disk must never reset the campaign controls.
        Error="Log stopped. "+e.Message;
        var file=output;
        output=null;
        if(file!=null)try{file.Dispose();}catch(Exception){}
    }
    public void Write(string tag,string message) {
        if(!Recording)return;
        try {
            output.WriteLine(Time("HH:mm:ss.fff")+"  ["+tag+"] "+message);
            dirty=true;
        }catch(Exception e){Fail(e);}
    }
    public void Flush(bool force=false) {
        if(!Recording || !dirty || (!force && DateTime.UtcNow<nextFlush))return;
        try {output.Flush();dirty=false;nextFlush=DateTime.UtcNow.AddSeconds(1);}
        catch(Exception e){Fail(e);}
    }
    public void Start(string folder,bool[] active,Snapshot current,string currentStatus) {
        if(Recording)return;
        Error=null;FileName=null;segments=marks=verified=0;
        eveVerified=eveBefore=eveAfter=eveMisses=evePending=0;
        previous=inventory=null;status=null;gap=false;dirty=false;
        weapons.Clear();supplies.Clear();
        try {
            Directory.CreateDirectory(folder);
            string path=Path.Combine(folder,"Gameplay-"+Time("yyyyMMdd-HHmmss-fff")+"-"+Guid.NewGuid().ToString("N").Substring(0,4)+".log");
            output=new StreamWriter(new FileStream(path,FileMode.CreateNew,FileAccess.Write,FileShare.Read),new UTF8Encoding(false));
            FileName=path;
        } catch(Exception e){Fail(e);return;}
        Write("START","Rapture "+TrainerVersion.Label+" | BioShock 2 Legacy | reference build "+Game.Build+" | local "+Time("yyyy-MM-dd HH:mm:ss zzz"));
        Write("GUIDE","MAGAZINE = loaded and reserve. NO RELOAD = verified magazine transfer with unchanged total.");
        Write("GUIDE","BASELINE = already visible. NEW = first seen during continuous observation. A gain can have several causes.");
        Write("GUIDE","Ammo numbers are slots within each weapon. TRACK = target set. REFILL = verified by reading the value back.");
        Write("GUIDE","EVE RETRY = EVE fell during checks. UNVERIFIED = mismatch counted toward the three-miss stop. No plasmid is identified.");
        string[] labels={"Health","EVE","ADAM","Money","Ammo/Fuel"};
        Write("SWITCHES",String.Join(" | ",labels.Select((label,k)=>label+(active[k]?" on":" off"))));
        State(currentStatus);
        if(current!=null)Observe(current);
        Flush(true);
    }
    public void State(string message){
        if(Recording && message!=status){status=message;Write("STATE",message);}
    }
    public void Boundary(string reason){
        if(!Recording)return;
        EndEveRetry("campaign interrupted");
        if(previous!=null)Write("BREAK",reason);
        previous=inventory=null;gap=false;
    }
    public void Mark(){
        if(!Recording)return;
        string info=previous==null?"No stable campaign":previous.AmmoUnavailable?(previous.AmmoMessage??"Inventory unavailable"):
            Equipped(previous)+(previous.Equipped==null?"":" x "+previous.Equipped.Amount);
        Write("MARK","#"+(++marks)+" | "+info);
        if(previous!=null && !previous.AmmoUnavailable) {
            Write("AT MARK","Weapons | "+String.Join(", ",previous.OwnedWeapons));
            Write("AT MARK","Ammo | "+String.Join(", ",previous.Fields.Where(f=>f.Kind==Feature.Ammo)
                .Select(f=>f.Label+" x "+f.Amount)));
        }
        Flush(true);
    }
    Coverage GetSupply(string label) {
        Coverage record;
        if(!supplies.TryGetValue(label,out record)){record=new Coverage();supplies.Add(label,record);}
        return record;
    }
    public void Track(Field f,float floor) {
        if(!Recording)return;
        if(f.Kind==Feature.Ammo)GetSupply(f.Label).Tracked=true;
        Write("TRACK",f.Label+" | current "+f.Amount+" | target "+Number(floor));
    }
    static string Evidence(Field source,float target,ChangeResult result){
        return result.Stage+" | sampled "+Number(source.Value)+" | target "+Number(target)+
            (result.Immediate.HasValue?" | immediate "+Number(result.Immediate.Value):"")+
            " | observed "+(float.IsNaN(result.Observed)?"unavailable":Number(result.Observed));
    }
    public void EveRetry(Field f,float target,ChangeResult result,string next){
        if(!Recording)return;
        if(result.Status==ChangeStatus.EveBeforeWrite)eveBefore++;else eveAfter++;
        evePending++;
        Write("EVE RETRY",Evidence(f,target,result)+" | "+next);
    }
    public void EndEveRetry(string outcome){
        if(!Recording || evePending==0)return;
        Write("EVE RETRY END",outcome+" | "+Count(evePending,"retry event"));
        evePending=0;
    }
    public void Unverified(Field f,float target,ChangeResult result,int misses){
        if(!Recording)return;
        if(f.Kind==Feature.Eve)eveMisses++;
        Write("UNVERIFIED",f.Label+" | "+Evidence(f,target,result)+" | miss "+misses+"/3"+
            (misses>=3?" | stopping refills":" | recheck next sample"));
    }
    public void Refill(Field f,float target) {
        if(!Recording)return;
        verified++;
        if(f.Kind==Feature.Ammo)GetSupply(f.Label).Refills++;
        Write("REFILL",f.Label+" | "+f.Amount+" -> "+Number(target)+" verified");
        if(f.Kind==Feature.Eve){eveVerified++;EndEveRetry("refill verified");}
    }
    public void MagazineState(Snapshot s,int capacity){
        if(!Recording || s.Equipped==null)return;
        var f=s.Equipped;
        GetSupply(f.Label).MagazineSeen=true;
        Write("MAGAZINE",f.Label+" | loaded "+s.Magazine+" / "+capacity+" | reserve "+(f.Count-s.Magazine)+" | total "+f.Amount);
    }
    public void MagazineRefill(Snapshot s,int target){
        if(!Recording)return;
        var f=s.Equipped;
        var entry=GetSupply(f.Label);entry.MagazineSeen=true;entry.Transfers++;
        Write("NO RELOAD",f.Label+" | loaded "+s.Magazine+" -> "+target+" | reserve "+
            (f.Count-s.Magazine)+" -> "+(f.Count-target)+" | total "+f.Amount+" unchanged | verified");
    }
    static string First(bool baseline,bool afterGap,bool seen) {
        if(baseline)return "BASELINE";
        if(seen)return "RETURN";
        return afterGap?"AFTER GAP":"NEW";
    }
    public void Observe(Snapshot s) {
        if(!Recording)return;
        if(previous==null)Write("SEGMENT","#"+(++segments)+" | stable player");
        if(s.PlayerData!=null && (previous==null || previous.PlayerData==null ||
            previous.PlayerData.Wallet!=s.PlayerData.Wallet || previous.PlayerData.MoneyIssue!=s.PlayerData.MoneyIssue))
            Write("WALLET","Capacity "+s.PlayerData.Wallet+" | "+
                (s.MoneyUnavailable?"Money off. "+s.PlayerData.MoneyIssue:"Refill limit "+s.Get(Feature.Money).Minimum));
        if(s.HighAmmo && (previous==null || !previous.HighAmmo))
            Write("LARGE STACK","Above "+Field.AmmoLimit+" units. Higher supplies are left untouched.");
        foreach(var f in s.Fields){
            if(f.Kind==Feature.Ammo)continue;
            var before=previous==null?null:previous.Find(f.Address);
            bool capacity=f.Kind==Feature.Health || f.Kind==Feature.Eve;
            if(before==null)Write("BASELINE",f.Name+" | "+f.Amount+(capacity?" / "+Number(f.Minimum):""));
            else {
                if(capacity && before.Minimum!=f.Minimum)
                    Write("CAPACITY",f.Name+" | "+Number(before.Minimum)+" -> "+Number(f.Minimum));
                Delta(before,f);
            }
        }
        // Session updates s with verified writes after Observe. The next sample
        // compares against those values, avoiding false pickups from our refills.
        previous=s;
        if(s.AmmoUnavailable) {
            if(!gap || inventoryError!=s.AmmoMessage)
                Write("GAP",(s.AmmoMessage??"Inventory unavailable.")+" Waiting for a complete sample.");
            inventoryError=s.AmmoMessage;
            gap=true;return;
        }
        bool baseline=inventory==null;
        if(gap)Write("RESUME","Inventory available. Changes across this gap have unknown timing.");
        if(s.DeferredAmmo!=null && (baseline || gap || s.DeferredAmmo!=inventory.DeferredAmmo))
            Write("DEFER",s.DeferredAmmo+" Skipping incomplete weapon definitions.");
        else if(!baseline && inventory.DeferredAmmo!=null && s.DeferredAmmo==null)
            Write("READY","Weapon definitions available.");
        if(baseline || inventory.OtherWeapons!=s.OtherWeapons)
            Write("INVENTORY",Count(s.OwnedWeapons.Count,"supported weapon")+" | "+s.OtherWeapons+
                (s.OtherWeapons==1?" other weapon entry":" other weapon entries")+" | "+Count(s.Fields.Count(f=>f.Kind==Feature.Ammo),"stack"));
        foreach(string name in s.OwnedWeapons) {
            if(!baseline && inventory.OwnedWeapons.Contains(name))continue;
            Write(First(baseline,gap,!weapons.Add(name))+" WEAPON",name);
        }
        if(!baseline){
            foreach(string name in inventory.OwnedWeapons)
                if(!s.OwnedWeapons.Contains(name))Write("WEAPON ABSENT",name);
            foreach(var old in inventory.Fields){
                if(old.Kind!=Feature.Ammo)continue;
                var now=s.Find(old.Address);
                if(!old.Same(now) || old.AmmoSlot!=now.AmmoSlot)
                    Write("STACK ENDED",old.Label+" | last "+old.Amount);
            }
        }
        foreach(var f in s.Fields){
            if(f.Kind!=Feature.Ammo)continue;
            var old=baseline?null:inventory.Find(f.Address);
            if(!f.Same(old) || old.AmmoSlot!=f.AmmoSlot) {
                string tag=First(baseline,gap,supplies.ContainsKey(f.Label));
                GetSupply(f.Label);
                Write(tag+" AMMO",f.Label+" | "+f.Amount+(f.Value==0?" | empty":""));
            }else Delta(old,f);
        }
        if(baseline || gap || Equipped(inventory)!=Equipped(s))
            Write("EQUIPPED",Equipped(s));
        inventory=s;gap=false;
    }
    void Delta(Field old,Field f) {
        if(old.Value==f.Value && old.ExcessCount==f.ExcessCount)return;
        string tag=(f.ExcessCount>old.ExcessCount || f.Value>old.Value)?"GAIN":"DROP";
        if(gap && f.Kind==Feature.Ammo)tag="GAP "+tag;
        Write(tag,f.Label+" | "+old.Amount+" -> "+f.Amount);
    }
    public void Dispose() {
        if(!Recording)return;
        EndEveRetry("log stopped");
        Write("SUMMARY",Count(segments,"segment")+" | "+Count(weapons.Count,"weapon")+" | "+Count(supplies.Count,"ammo/fuel type")+" | "+Count(verified,"total verified refill"));
        Write("EVE SUMMARY",Count(eveVerified,"verified refill")+" | pre-write retries "+eveBefore+
            " | drops after readback "+eveAfter+" | unverified "+eveMisses);
        if(weapons.Count>0)Write("WEAPONS",String.Join(", ",weapons));
        foreach(var item in supplies)
            Write("COVERAGE",item.Key+" | "+(item.Value.Tracked?"tracked":"seen only")+" | "+Count(item.Value.Refills,"verified refill"));
        foreach(var item in supplies)if(item.Value.MagazineSeen)
            Write("MAGAZINE COVERAGE",item.Key+" | "+Count(item.Value.Transfers,"verified transfer"));
        Write("END",Time("yyyy-MM-dd HH:mm:ss zzz"));
        try {if(output!=null)output.Dispose();output=null;}
        catch(Exception e){Fail(e);}
        previous=inventory=null;
    }
}
