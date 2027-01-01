using System;

interface IMagazineSource {
    bool TopUp(Snapshot expected,int target);
}

// The stack already includes the rounds in the gun. Only change the loaded
// count, never the stack, capacity, reload state, or ammo selection.
static class Magazine {
    public static int Limit(Snapshot s){
        if(s==null || s.AmmoUnavailable || s.SelectionPending || s.Gun<65536 || (s.Gun&3)!=0 ||
            s.GunIndex==0 || s.Equipped==null || s.Equipped.Kind!=Feature.Ammo ||
            s.Equipped.Name!=s.SelectedWeapon || s.Equipped.AmmoSlot<1 || s.Equipped.AmmoSlot>3 ||
            s.Find(s.Equipped.Address)!=s.Equipped || s.Equipped.ItemClass==0)return 0;
        switch(s.GunTable){
            case 0x11de8484:return s.ClipSize==12 || s.ClipSize==18 ? 18:0; // rivet
            case 0x11de6ef8:return s.ClipSize==40 ? 40:0; // machine gun
            case 0x11de9e94:return s.ClipSize==2 || s.ClipSize==6 ? 6:0; // shotgun
            case 0x11dea300:return s.ClipSize==5 ? 5:0; // spear
            case 0x11de5f2c:return s.ClipSize==3 || s.ClipSize==5 ? 5:0; // launcher
            default:return 0; // drill, camera, single-shot Hack Tool or unknown
        }
    }
    public static bool Same(Snapshot a,Snapshot b){
        return Limit(a)>0 && Limit(b)>0 && a.Owner.Equals(b.Owner) && a.Gun==b.Gun &&
            a.GunIndex==b.GunIndex && a.GunTable==b.GunTable && a.ClipSize==b.ClipSize &&
            a.Equipped.Same(b.Equipped) && a.Equipped.AmmoSlot==b.Equipped.AmmoSlot;
    }
    public static bool Eligible(Snapshot s,int target){
        return target>0 && target<=Limit(s) && s.Magazine>0 && s.Magazine<target &&
            target<=s.Equipped.Count;
    }
    // Both the live writer and the fixture tests run this transaction.
    public static bool Transfer(Snapshot s,int target,Func<Snapshot> sample,
                                Func<Snapshot,int,bool> transfer){
        if(!Eligible(s,target))return false;
        Snapshot latest;
        try {latest=sample();}catch(InvalidOperationException){return false;}
        if(!Same(s,latest) || s.Magazine!=latest.Magazine || s.Equipped.Count!=latest.Equipped.Count ||
            !Eligible(latest,target) || !transfer(latest,target))return false;
        Snapshot after=sample();
        if(!Same(latest,after))return false;
        if(after.Magazine==target && after.Equipped.Count==latest.Equipped.Count)return true;
        // A shot or pickup can land during readback. Never replay the old target.
        if(after.Equipped.Count!=latest.Equipped.Count)return false;
        throw new InvalidOperationException("Loaded count did not verify.");
    }
}

sealed partial class Game : IMagazineSource {
    public bool TopUp(Snapshot expected,int target){
        return Magazine.Transfer(expected,target,Sample,WriteLoaded);
    }
    void CheckMagazineCode(){
        // The HUD reads the magazine from this weapon field on build 27329463.
        Check(0x110d7ea4,"DB-87-10-05-00-00-B9-01-00-00-00");
    }
    bool WriteLoaded(Snapshot s,int target){
        long w=s.Gun,p=s.Owner.Player;
        Field f=s.Equipped;
        CheckMagazineCode();
        if(U(p+4)!=s.Owner.Index || U(w)!=s.GunTable+Delta || U(w+4)!=s.GunIndex ||
            U(w+0x47c)!=p || U(w+0x628)!=s.ClipSize ||
            U(f.Address-0x50)!=f.ItemIndex || U(f.Address-4)!=f.ItemClass ||
            U(w+0x504)!=f.ItemClass || U(w+0x508)!=f.ItemClass ||
            U(p+0x704)!=w || U(f.Address)!=f.Count || U(w+0x510)!=s.Magazine)return false;
        IntPtr written;
        Need(WriteProcessMemory(handle,(IntPtr)(w+0x510),BitConverter.GetBytes(target),(IntPtr)4,out written) &&
            written.ToInt64()==4,"Magazine transfer failed.");
        return true;
    }
}
