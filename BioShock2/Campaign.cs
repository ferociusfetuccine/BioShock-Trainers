using System;
using System.Collections.Generic;
using System.Runtime.InteropServices;
using Microsoft.Win32.SafeHandles;

enum Feature { Health, Eve, Adam, Money, Ammo }

// Identity includes the level, controller, actor, object index and inventory.
// An address that is reused after loading must not inherit a refill target.
struct Owner {
    public long Level, Controller, Player, Index, Inventory;
}

sealed class Field {
    public const int MoneyLimit=9999, AmmoLimit=10000;
    // Large integer supplies are observations, never writable targets. Keep
    // their exact quantity separate from the bounded refill calculation.
    public readonly long ExcessCount, WalletCapacity;
    public long Count {get{return ExcessCount!=0?ExcessCount:(long)Value;}}
    public string Amount {get{return ExcessCount!=0?ExcessCount.ToString():Value.ToString("0.###",System.Globalization.CultureInfo.InvariantCulture);}}
    public readonly Feature Kind;
    public readonly long Address, ItemClass, ItemIndex;
    public readonly string Name;
    public readonly float Minimum;
    public float Value;
    // One-based position in the weapon's own ammo list. Used for reporting only.
    public readonly int AmmoSlot;
    public string Label {
        get {return AmmoSlot>0 && Name!="Drill fuel" ? Name+" / ammo "+AmmoSlot : Name;}
    }

    public Field(Feature kind, string name, long address, float value, float minimum,
                 long itemClass=0, long itemIndex=0, int ammoSlot=0, long excessCount=0, long walletCapacity=0) {
        Kind=kind; Name=name; Address=address; Value=value; Minimum=minimum;
        ItemClass=itemClass; ItemIndex=itemIndex; AmmoSlot=ammoSlot;
        ExcessCount=excessCount; WalletCapacity=walletCapacity;
        if(!Valid(value) || !Valid(minimum)) throw new InvalidOperationException("Unexpected "+name+" reading.");
    }
    public bool Valid(float x) {
        switch(Kind) {
            case Feature.Health: return x>0 && x<=100000;
            case Feature.Eve: return x>=0 && x<=10000;
            case Feature.Money: return x>=0 && x<=MoneyLimit && x==(int)x;
            case Feature.Adam: return x>=0 && x<=99999 && x==(int)x;
            case Feature.Ammo: return x>=0 && x<=AmmoLimit && x==(int)x;
            default: return false;
        }
    }
    bool SameSlot(Field f) {
        return f!=null && f.Kind==Kind && f.Address==Address && f.ItemClass==ItemClass &&
            f.ItemIndex==ItemIndex && f.Name==Name;
    }
    public bool Same(Field f) {return SameSlot(f) && f.Minimum==Minimum && f.WalletCapacity==WalletCapacity;}
    public bool UpgradedTo(Field f) {
        return (Kind==Feature.Health || Kind==Feature.Eve) && SameSlot(f) && f.Minimum>Minimum;
    }
}

sealed class PlayerCheckFailure : InvalidOperationException {
    public readonly PlayerReadings Readings;
    public PlayerCheckFailure(PlayerReadings r,string reason):base(reason){Readings=r;}
}

// Parse integer capacities before converting anything to float. A wallet
// failure never creates a writable Money field or substitutes a guessed cap.
sealed class PlayerReadings {
    public float Health,MaxHealth,Eve,MaxEve;
    public long Wallet,Cash,Adam;
    public string MoneyIssue {
        get {
            if(Wallet<=0 || Wallet>Int32.MaxValue)return "Wallet capacity is unsupported.";
            if(Cash<0 || Cash>Wallet)return "Balance is outside the wallet limit.";
            return null;
        }
    }
    public bool Extended {get{return MoneyIssue==null && Wallet>Field.MoneyLimit;}}
    public void AddTo(Snapshot s,long player){
        if(!(Health>0 && Health<=100000))throw new PlayerCheckFailure(this,
            Health==0?"Waiting for a living player":"Invalid health reading");
        if(!(MaxHealth>=1 && MaxHealth<=5000))throw new PlayerCheckFailure(this,"Invalid health capacity");
        if(!(MaxEve>=1 && MaxEve<=2000))throw new PlayerCheckFailure(this,"Invalid EVE capacity");
        if(!(Eve>=0 && Eve<=10000))throw new PlayerCheckFailure(this,"Invalid EVE reading");
        if(Adam<0 || Adam>99999)throw new PlayerCheckFailure(this,"Invalid ADAM reading");
        s.PlayerData=this;
        s.Fields.Add(new Field(Feature.Health,"Health",player+0x5dc,Health,MaxHealth));
        s.Fields.Add(new Field(Feature.Eve,"EVE",player+0xcc0,Eve,MaxEve));
        s.Fields.Add(new Field(Feature.Adam,"ADAM",player+0xcbc,Adam,500));
        if(MoneyIssue==null)
            s.Fields.Add(new Field(Feature.Money,"Money",player+0xcb4,
                Math.Min(Cash,Field.MoneyLimit),Math.Min(Wallet,Field.MoneyLimit),
                excessCount:Cash>Field.MoneyLimit?Cash:0,walletCapacity:Wallet));
    }
}

sealed class Snapshot {
    public PlayerReadings PlayerData;
    public bool MoneyUnavailable {get{return PlayerData!=null && PlayerData.MoneyIssue!=null;}}
    public long InvalidAmmoCount;
    public bool HighAmmo {get{return Fields.Exists(f=>f.Kind==Feature.Ammo && f.ExcessCount!=0);}}
    public int AmmoCount {get{return Fields.Count-(MoneyUnavailable?3:4);}}
    public Owner Owner;
    public readonly List<Field> Fields=new List<Field>();
    public readonly HashSet<string> OwnedWeapons=new HashSet<string>();
    public int OtherWeapons;
    public long Camera;
    public string SelectedWeapon;
    public Field Equipped;
    public int Magazine;
    public long Gun,GunTable,GunIndex;
    public int ClipSize;
    public string AmmoMessage;
    public string DeferredAmmo;
    public bool AmmoUnavailable;
    public bool SelectionPending;
    public bool AmmoReady {
        get {return !AmmoUnavailable && Fields.Exists(f=>f.Kind==Feature.Ammo && f.Value>0);}
    }
    public Field Find(long address) {return Fields.Find(x=>x.Address==address);}
    public Field Get(Feature kind) {return Fields.Find(x=>x.Kind==kind);}
}

// A changed value before a write is different from a failed readback.
// The default struct is deliberately a mismatch, never a successful refill.
enum ChangeStatus { Mismatch, Verified, EveBeforeWrite, EveAfterReadback }
struct ChangeResult {
    public readonly ChangeStatus Status;
    public readonly string Stage;
    public readonly float Observed;
    public readonly float? Immediate;
    public bool Verified {get{return Status==ChangeStatus.Verified;}}
    public ChangeResult(ChangeStatus status,string stage,float observed,float? immediate=null){
        Status=status;Stage=stage;Observed=observed;Immediate=immediate;
    }
    public static ChangeResult Checked(bool ok,float observed){
        return new ChangeResult(ok?ChangeStatus.Verified:ChangeStatus.Mismatch,"verification",observed);
    }
}

interface ICampaign {
    Snapshot Sample();
    ChangeResult Change(Snapshot expected, Field field, float target);
}

// Only for a lost campaign detected before an attempted write. A failure once
// a write has started must stop the session, including any automatic resume.
sealed class CampaignChangingException : InvalidOperationException {
    public readonly PlayerCheckFailure Failure;
    public CampaignChangingException(string reason,PlayerCheckFailure failure=null):base(reason){Failure=failure;}
}

sealed partial class Game : ICampaign {
    const long Engine=0x129730f0;
    const long DrillTable=0x11de7fe8;
    static readonly Dictionary<long,string> Weapons=new Dictionary<long,string>{
        {DrillTable,"Drill fuel"}, {0x11de8484,"Rivet gun"}, {0x11de6ef8,"Machine gun"},
        {0x11de9e94,"Shotgun"}, {0x11dea300,"Speargun"}, {0x11de5f2c,"Launcher"},
        {0x11de5ad8,"Hack tool"}
    };
    static void Need(bool yes, string message="Load a main campaign save and wait for the player.") {
        if(!yes) throw new InvalidOperationException(message);
    }
    long ObjectAt(long address,long table) {
        long a=U(address);
        Need(a>=65536 && (a&3)==0 && U(a)==table+Delta);
        return a;
    }
    static long Word(byte[] b,int i) { return BitConverter.ToUInt32(b,i); }
    public Snapshot Sample() {
        var s=new Snapshot();
        long engine=ObjectAt(Engine+Delta,0x11d9fc4c);
        long client=ObjectAt(engine+0x4c,0x11ebd980);
        long view=ObjectAt(U(client+0x44),0x11ebdd40);
        Need(U(client+0x40)==engine && U(client+0x48)==1 && U(client+0xcc)==view &&
            U(view+0x1c)==client);
        long controller=ObjectAt(view+0x48,0x11dcfff0);
        long level=ObjectAt(engine+0x118,0x11da6cc8);
        long player=ObjectAt(controller+0x478,0x11dd1bc0);
        Need(U(controller+0x5b8)==view && U(controller+0x110)==level && U(level+0x5c)==engine);
        var b=Read(player,0xcc8);
        Need(Word(b,0)==0x11dd1bc0+Delta && Word(b,0x478)==controller && Word(b,0x110)==level);
        long info=ObjectAt(player+0x10c,0x11d66260);
        Need(U(info+0x78c)==controller && U(controller+0x10c)==info);
        long manager=ObjectAt(player+0x9f0,0x11e0b020);
        long inv=ObjectAt(manager+0x44,0x11e0c804);
        Need(U(manager+0x40)==player && U(inv+0x40)==player);
        s.Owner=new Owner{Level=level, Controller=controller, Player=player, Index=Word(b,4), Inventory=inv};

        ReadPlayer(s,b,player);
        ReadInventory(s,b,Delta,U,Read);
        Need(U(view+0x48)==controller && U(controller+0x478)==player && U(player+4)==s.Owner.Index &&
            U(engine+0x118)==level && U(manager+0x44)==inv);
        return s;
    }

    internal static void ReadPlayer(Snapshot s,byte[] b,long player){
        var readings=new PlayerReadings{
            Health=BitConverter.ToSingle(b,0x5dc), MaxHealth=BitConverter.ToSingle(b,0x71c),
            Eve=BitConverter.ToSingle(b,0xcc0), MaxEve=BitConverter.ToSingle(b,0xcc4),
            Cash=Word(b,0xcb4), Wallet=Word(b,0xcb8), Adam=Word(b,0xcbc)
        };
        readings.AddTo(s,player);
    }

    // Keep a rejected inventory separate from the four player resources. The same
    // decoder runs against read-only fixture data in the campaign regression tests.
    internal static void ReadInventory(Snapshot s,byte[] player,long delta,
        Func<long,long> word,Func<long,int,byte[]> read) {
        try { ReadAmmo(s,player,delta,word,read); }
        catch(InvalidOperationException ex) {
            s.Fields.RemoveAll(f=>f.Kind==Feature.Ammo);
            s.OwnedWeapons.Clear();s.OtherWeapons=0;s.SelectedWeapon=null;
            s.Equipped=null;s.Magazine=0;s.DeferredAmmo=null;
            s.AmmoUnavailable=true;
            s.AmmoMessage=ex.Message;
        }
        // Keep optional magazine reads independent of the inventory refills.
        if(s.Equipped!=null && s.Gun!=0 && !s.AmmoUnavailable){
            try {
                s.GunIndex=word(s.Gun+4);
                s.ClipSize=(int)word(s.Gun+0x628);
            } catch(InvalidOperationException) {s.ClipSize=0;}
        }
    }

    // Resolve allowed classes from the player's own weapon definitions. A stack
    // vtable alone also matches supplies, quest items and the research camera.
    static void ReadAmmo(Snapshot s,byte[] player,long Delta,Func<long,long> U,Func<long,int,byte[]> Read) {
        var valid=new Dictionary<long,Tuple<string,int>>();
        var definitions=new HashSet<long>();
        long count=Word(player,0x710), capacity=Word(player,0x714);
        // The game can reserve much more space after travelling. Only the
        // bounded active count determines how much memory will be read.
        Need(count>0 && count<=64 && capacity>=count && capacity<=Int32.MaxValue/4,
            "Weapon list incomplete ("+count+" of "+capacity+").");
        byte[] list=Read(Word(player,0x70c),(int)count*4);
        long equipped=Word(player,0x704),selected=0;
        var deferred=new List<string>();
        for(int j=0;j<list.Length;j+=4) {
            long w=Word(list,j);
            string name;
            if(w==0)continue;
            long table=U(w)-Delta;
            if(!Weapons.TryGetValue(table,out name)){
                if(table==0x11de67bc && U(w+0x47c)==s.Owner.Player)s.Camera=w;
                s.OtherWeapons++;continue;
            }
            Need(U(w+0x47c)==s.Owner.Player,name+" owner mismatch.");
            long secondary=U(w+0xb8);
            // Newly collected weapons can have a null secondary reference.
            // A conflicting owner still invalidates the whole sample.
            Need(secondary==0 || secondary==s.Owner.Player,name+" secondary reference mismatch.");
            string weapon=name=="Drill fuel"?"Drill":name;
            s.OwnedWeapons.Add(weapon);
            if(w==equipped)s.SelectedWeapon=weapon;
            byte[] a=Read(w+0x4f4,0x20);
            long n=Word(a,4),reserved=Word(a,8);
            int expected=table==DrillTable?1:3;
            Need(n<=expected && reserved>=n && reserved<=Int32.MaxValue/4,name+" ammo list incomplete.");
            // All seven definitions were observed in the late campaign. Never
            // index spare entries, even when an array reserves 32 slots.
            if(n<expected || Word(a,0)==0){
                deferred.Add(weapon+" ammo list incomplete.");
                continue;
            }
            byte[] types=Read(Word(a,0),(int)n*4);
            long current=Word(a,0x10),next=Word(a,0x14);
            bool currentKnown=current==0,nextKnown=next==0;
            for(int i=0;i<types.Length;i+=4) {
                long type=Word(types,i);
                Need(U(type)==0x11e9e118+Delta && definitions.Add(type),name+" ammo class mismatch.");
                if(type==current)currentKnown=true;
                if(type==next)nextKnown=true;
                if(w==equipped && type==current && type==next) {
                    selected=type;
                    s.Gun=w;s.GunTable=table;
                    s.Magazine=(int)Word(a,0x1c);
                }
            }
            if(secondary==0 && w==equipped){
                Need(currentKnown && nextKnown,name+" selection mismatch.");
                if(selected==0){
                    s.SelectionPending=true;
                    deferred.Add(weapon+" selection incomplete.");
                    continue;
                }
            }
            // Publish a weapon's classes together, only after it validates.
            for(int i=0;i<types.Length;i+=4)
                valid.Add(Word(types,i),Tuple.Create(name,i/4+1));
        }
        long inv=s.Owner.Inventory;
        byte[] slots=Read(inv+0x44,120*4+8);
        Need(Word(slots,480)==120 && Word(slots,484)<=120,"Inventory size mismatch.");
        var seen=new HashSet<long>();
        int filled=0;
        for(int j=0;j<480;j+=4) {
            long item=Word(slots,j);
            if(item==0)continue;
            filled++;
            byte[] data=Read(item,0x58);
            Need(Word(data,0)==0x11e11cd0+Delta,"Inventory slot "+j+" is not a stack.");
            long type=Word(data,0x50);
            Tuple<string,int> definition;
            if(!valid.TryGetValue(type,out definition))continue;
            string name=definition.Item1;
            Need(seen.Add(type),"Duplicate "+name+" stack.");
            long qty=Word(data,0x54);
            if(qty>Int32.MaxValue){
                s.InvalidAmmoCount=qty;
                throw new InvalidOperationException("Unsupported "+name+" quantity.");
            }
            var field=new Field(Feature.Ammo,name,item+0x54,Math.Min(qty,Field.AmmoLimit),
                name=="Drill fuel"?100:2,type,Word(data,4),definition.Item2,qty>Field.AmmoLimit?qty:0);
            s.Fields.Add(field);
            if(type==selected) s.Equipped=field;
        }
        Need(filled==Word(slots,484),"Inventory count changed.");
        if(deferred.Count!=0){
            string reason=String.Join(" ",deferred);
            Need(valid.Count!=0,reason);
            s.AmmoMessage=s.DeferredAmmo=reason;
        } else if(!s.AmmoReady)s.AmmoMessage="Collect ammunition or drill fuel first.";
    }

    [DllImport("kernel32.dll",SetLastError=true)]
    static extern bool WriteProcessMemory(SafeProcessHandle h,IntPtr addr,byte[] data,IntPtr size,out IntPtr written);

    public ChangeResult Change(Snapshot expected, Field field, float target) {
        return ApplyChange(expected,field,target,Sample,ReadValue,WriteValue);
    }
    float ReadValue(Field field){
        return field.Kind==Feature.Health || field.Kind==Feature.Eve ? F(field.Address) : U(field.Address);
    }
    bool WriteValue(Field field,byte[] bytes){
        IntPtr written;
        return WriteProcessMemory(handle,(IntPtr)field.Address,bytes,(IntPtr)4,out written) && written.ToInt64()==4;
    }
    static ChangeResult BeforeChange(Field f,float target,float value,string stage){
        // Only a strictly lower, valid EVE reading on a refill is retryable.
        // In particular an upgrade, gain, invalid number or stale owner is not drain.
        bool drain=f.Kind==Feature.Eve && target>f.Value && f.Valid(value) && value<f.Value;
        return new ChangeResult(drain?ChangeStatus.EveBeforeWrite:ChangeStatus.Mismatch,stage,value);
    }
    // Live and simulated campaigns share the entire validation and write sequence.
    internal static ChangeResult ApplyChange(Snapshot expected,Field field,float target,
            Func<Snapshot> sample,Func<Field,float> read,Func<Field,byte[],bool> write) {
        Need(field.Valid(target) && target>0 && expected.Find(field.Address)==field &&
            field.ExcessCount==0 && (field.WalletCapacity==0 || target<=field.WalletCapacity),"Invalid target.");
        Snapshot before;
        try {before=sample();}
        catch(InvalidOperationException e){throw new CampaignChangingException(e.Message,e as PlayerCheckFailure);}
        Field current=before.Find(field.Address);
        if(!before.Owner.Equals(expected.Owner))throw new CampaignChangingException("Resource owner changed.");
        // Let the next poll discover upgrades and inventory replacements.
        // Never write through an outdated snapshot, even for the same player.
        if(field.UpgradedTo(current) || ((field.Kind==Feature.Ammo || field.Kind==Feature.Money) && !field.Same(current)))
            return new ChangeResult(ChangeStatus.Mismatch,"resource changed before write",current==null?float.NaN:current.Value);
        Need(field.Same(current),"Resource changed.");
        if(current.ExcessCount!=0 || current.Value!=field.Value)return BeforeChange(field,target,current.Value,"pre-write sample");
        bool real=field.Kind==Feature.Health || field.Kind==Feature.Eve;
        byte[] bytes=real?BitConverter.GetBytes(target):BitConverter.GetBytes((int)target);
        float guard=read(field);
        if(field.Kind==Feature.Eve)Need(field.Valid(guard),"Invalid EVE before write. Refills stopped.");
        if(guard!=field.Value)return BeforeChange(field,target,guard,"final pre-write check");
        Need(write(field,bytes),"Write failed. Refills stopped.");
        // Prove the target was actually present before attributing a later drop
        // to further use. A low final reading alone cannot establish this.
        bool eve=field.Kind==Feature.Eve && target>field.Value;
        float? immediate=eve?(float?)read(field):null;
        if(eve)Need(field.Valid(immediate.Value),"Invalid EVE readback. Refills stopped.");
        Snapshot after=sample();
        Field result=after.Find(field.Address);
        Need(after.Owner.Equals(expected.Owner),"Owner changed during verification.");
        if(field.UpgradedTo(result) || (field.Kind==Feature.Ammo && !field.Same(result)))
            return new ChangeResult(ChangeStatus.Mismatch,"resource changed after write",result==null?float.NaN:result.Value,immediate);
        Need(field.Same(result),"Resource changed during verification.");
        if(result.ExcessCount==0 && result.Value==target)return ChangeResult.Checked(true,result.Value);
        if(eve && immediate==target && result.Value<target && result.Value>field.Value)
            return new ChangeResult(ChangeStatus.EveAfterReadback,"after target readback",result.Value,immediate);
        return new ChangeResult(ChangeStatus.Mismatch,"post-write verification",result.Value,immediate);
    }
}
