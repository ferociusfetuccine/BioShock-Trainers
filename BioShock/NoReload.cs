using System;
using System.Windows.Forms;

namespace LegacyTrainer {
    // Total ammo includes the rounds already in the gun. Only move rounds from
    // reserve into an existing magazine. Never fabricate rounds or change capacity.
    internal sealed class Magazine {
        internal uint Gun, GunClass, Serial, Hands, AmmoClass, Capacity, Loaded, Total;
        internal ulong Cash, Inventory, Quantity;
        internal int Pid, Group;
        internal string Name, Round;
        internal static readonly string[] Guns={"Pistol","MachineGun","Shotgun","GrenadeLauncher","ChemicalThrower","Crossbow"};
        internal static readonly string[] Titles={"Pistol","Machine gun","Shotgun","Grenade launcher","Chemical thrower","Crossbow"};
        static readonly uint[] MaxCapacity={24,160,16,24,400,48};
        internal static int Family(string name) {
            for(int i=0;i<Guns.Length;i++) if(String.Equals(name,Guns[i],StringComparison.OrdinalIgnoreCase)) return i;
            return -1;
        }
        internal bool ValidCounts() {
            return Group>=0&&Group<Guns.Length&&Capacity>1&&Capacity<=MaxCapacity[Group]&&
                Loaded<=Capacity&&Loaded<=Total&&Total<=10000;
        }
        internal uint Target {
            get { return !ValidCounts()||Loaded==0?0:Math.Min(Capacity,Total); }
        }
        internal bool SameGun(Magazine other) {
            return other!=null&&Pid==other.Pid&&Cash==other.Cash&&Inventory==other.Inventory&&
                Gun==other.Gun&&GunClass==other.GunClass&&Serial==other.Serial&&Hands==other.Hands&&
                Group==other.Group&&AmmoClass==other.AmmoClass&&Quantity==other.Quantity&&Capacity==other.Capacity;
        }
        internal bool SameSample(Magazine other) {
            return SameGun(other)&&Loaded==other.Loaded&&Total==other.Total;
        }
        internal string Display { get {return Titles[Group]+"  "+Loaded+" / "+Capacity;} }
        internal string Detail { get {return Round+"  •  "+Loaded+" loaded  •  "+(Total-Loaded)+" in reserve  •  "+Total+" total";} }
        internal static ulong RoundAddress(Game.AmmoState s,int index) {
            switch(index) {
                case 0:return s.Standard;
                case 1:return s.Piercing;
                case 3:return s.Machine;
                case 4:return s.MachineAnti;
                case 6:return s.Buck;
                case 7:return s.Electric;
                default:return s.Extra[AmmoProgression.Keys[index]];
            }
        }
    }
    internal sealed partial class Game {
        // Steam 27327739. The equipped item and the selected weapon must agree.
        // During a reload or ammo change the two ammo class references diverge.
        bool Equipped(ulong p,Magazine m) {
            uint a,b,c,d,hands,owner,gunClass,serial,active,loaded,cap;
            ulong w=m.Gun;
            return Read32(p+0x75C,out a)&&a==w&&Read32(p+0xE50,out b)&&b==w
                &&Read32(w+0x30,out gunClass)&&gunClass==m.GunClass&&Read32(w+0x2C,out serial)&&serial==m.Serial
                &&Read32(p+0x724,out hands)&&hands==m.Hands&&Read32(w+0x450,out c)&&c==hands
                &&Read32(w+0x454,out owner)&&owner==p
                &&Read32(w+0x4E8,out active)&&active==m.AmmoClass&&Read32(w+0x4EC,out d)&&d==active
                &&Read32(w+0x604,out cap)&&cap==m.Capacity&&Read32(w+0x4F4,out loaded)&&loaded==m.Loaded;
        }
        internal Magazine ReadMagazine(AmmoState s) {
            if(s==null||VerifiedBuild!="27327739"||s.MoneyAddress<0x10AF0||!Connected)return null;
            ulong p=s.MoneyAddress-0xAF0;
            uint gun,hands,cls,serial,active,cap,loaded,array,n,space;
            string title,family,className,junk;
            if(!Read32(p+0x75C,out gun)||!AddressOK(gun)||!AddressOK((ulong)gun+0x604)
                ||!Read32(p+0x724,out hands)||!AddressOK(hands)
                ||!Read32((ulong)gun+0x30,out cls)||!Read32((ulong)gun+0x2C,out serial)
                ||!ReadObjectEngineName(gun,out title,out family)||!ReadObjectEngineName(cls,out className,out junk)
                ||className!=family+"#0")return null;
            int group=Magazine.Family(family);
            if(group<0||!Read32((ulong)gun+0x4D8,out array)||!AddressOK(array)
                ||!Read32((ulong)gun+0x4DC,out n)||n!=3||!Read32((ulong)gun+0x4E0,out space)||space<n||space>16
                ||!Read32((ulong)gun+0x4E8,out active)||!AddressOK(active)
                ||!Read32((ulong)gun+0x604,out cap)||!Read32((ulong)gun+0x4F4,out loaded))return null;
            int matches=0;
            for(uint j=0;j<3;j++) {
                uint choice;
                if(!Read32((ulong)array+4*j,out choice))return null;
                if(choice==active)matches++;
            }
            if(matches!=1)return null;
            // Only accept the selected class if it matches a verified consumable
            // from this weapon family in the current inventory snapshot.
            Magazine result=null;
            for(int i=3*group;i<3*group+3;i++) {
                ulong qty=Magazine.RoundAddress(s,i);
                uint itemClass,total;
                if(qty==0||!Read32(qty-4,out itemClass)||itemClass!=active)continue;
                if(result!=null||!Read32(qty,out total))return null;
                result=new Magazine { Pid=process.Id,Cash=s.MoneyAddress,Inventory=s.Inventory,Gun=gun,GunClass=cls,
                    Hands=hands,Serial=serial,Group=group,Name=title,Round=AmmoProgression.Name(i),Quantity=qty,
                    AmmoClass=active,Capacity=cap,Loaded=loaded,Total=total };
            }
            if(result==null||!result.ValidCounts()||!Equipped(p,result))return null;
            return result;
        }
        internal enum FillResult { Wait, Done, Failed }
        internal FillResult TopUp(AmmoState previous,Magazine expected) {
            if(expected==null||expected.Target<=expected.Loaded||previous==null||
                expected.Cash!=previous.MoneyAddress||expected.Inventory!=previous.Inventory||
                VerifiedBuild!="27327739"||!Connected||process.Id!=expected.Pid)return FillResult.Wait;
            AmmoState latest;
            if(!SecurityPlayer(expected.Cash)||!AmmoSnapshot(previous.Inventory,out latest)||!previous.Same(latest)
                ||!expected.SameSample(ReadMagazine(latest)))return FillResult.Wait;
            IntPtr writer=OpenProcess(Write|Operation,false,expected.Pid);
            if(writer==IntPtr.Zero)return FillResult.Failed;
            try {
                uint total,active;
                if(!Connected||!Read32(expected.Quantity-4,out active)||active!=expected.AmmoClass||
                    !Read32(expected.Quantity,out total)||total!=expected.Total||!Equipped(expected.Cash-0xAF0,expected))return FillResult.Wait;
                UIntPtr written;
                if(!WriteProcessMemory(writer,new IntPtr((long)expected.Gun+0x4F4),BitConverter.GetBytes(expected.Target),
                    (UIntPtr)4,out written)||written.ToUInt64()!=4)return FillResult.Failed;
            } finally { CloseHandle(writer); }
            var after=ReadMagazine(latest);
            if(!expected.SameGun(after))return FillResult.Wait;
            if(after.Loaded==expected.Target) return FillResult.Done;
            // A second shot can land between the transfer and the read-back.
            if(after.Total<expected.Total&&after.Loaded<expected.Target&&
                expected.Target-after.Loaded==expected.Total-after.Total)return FillResult.Wait;
            return FillResult.Failed;
        }
    }
    internal sealed partial class TrainerForm {
        bool reloadArmed;
        Button reloadToggle;
        Label reloadStatus,reloadValues;
        Magazine lastMagazine;
        const string ReloadHelp="Pause and use Find Inventory, then equip a loaded firearm.";
        void BuildNoReload() {
            var row=AddRow("reload","No Reload");
            reloadToggle=Power(row,delegate {LogUserToggle("No Reload",delegate{return reloadArmed;},ToggleReload);});
            reloadValues=Detail(row,"Magazine unavailable",true);
            reloadStatus=Detail(row,ReloadHelp);
            Detail(row,"Keeps the equipped magazine topped up from reserve. Enable Unlimited Ammo separately to keep your total. Switching ammo can still trigger the normal animation.");
            var search=Action(row.Body,"Find Inventory",145,delegate {scanAmmo.PerformClick();});
            search.Enabled=scanAmmo.Enabled;
            scanAmmo.EnabledChanged+=delegate {search.Enabled=scanAmmo.Enabled;};
            scanAmmo.TextChanged+=delegate {search.Text=scanAmmo.Text;};
        }
        void SetReload(bool on,string reason) {
            if(reloadArmed!=on) InventoryLog.Add("NO RELOAD "+(on?"ON":"OFF")+" | "+reason);
            reloadArmed=on;lastMagazine=null;
            reloadToggle.Text="No Reload: "+(on?"ON":"OFF");
            reloadToggle.BackColor=on?Accent:Bg;
            reloadStatus.Text=reason;
            if(!on) {
                reloadToggle.Enabled=false;
                reloadValues.Text="Magazine unavailable";
                rows["reload"].Head.ShowValue("—");
            }
        }
        void ToggleReload() {
            if(reloadArmed) {SetReload(false,"Off. Normal magazine use resumed.");return;}
            if(ammo==null||lastMagazine==null||recovery!=null||mapTicks!=0||stable<3||pendingInventory!=null)return;
            var m=lastMagazine;
            timer.Stop();
            try {
                Game.AmmoState live;
                if(!game.AmmoSnapshot(ammo.Inventory,out live)||!ammo.Same(live)||!m.SameSample(game.ReadMagazine(live))) {
                    reloadStatus.Text="Weapon or ammo changed. Verify the new counts and try again.";return;
                }
                SetReload(true,"Watching the equipped magazine.");
                lastMagazine=m;
            } finally { timer.Start(); }
        }
        void TickMagazine(Game.AmmoState s) {
            if(reloadToggle==null)return;
            var m=game.ReadMagazine(s);
            bool stableWeapon=m!=null&&m.SameGun(lastMagazine);
            if(reloadArmed&&m!=null&&!stableWeapon)
                InventoryLog.Add("NO RELOAD | equipped "+m.Name+" | "+m.Detail);
            lastMagazine=m;
            reloadToggle.Enabled=reloadArmed||(stableWeapon&&m.Loaded>0&&stable>=3&&mapTicks==0&&recovery==null&&pendingInventory==null);
            reloadValues.Text=m==null?"Magazine unavailable":m.Detail;
            rows["reload"].Head.ShowValue(m==null?(reloadArmed?"Waiting":"—"):m.Display);
            if(m==null||!stableWeapon||m.Loaded==0) {
                reloadStatus.Text=m==null?"Waiting for an equipped firearm and matching ammo.":m.Loaded==0?"Empty magazine. Reload once to resume.":"Checking equipped weapon.";
                return;
            }
            if(!reloadArmed) {
                if(!reloadStatus.Text.StartsWith("Verification failed"))reloadStatus.Text="Ready. Verify your magazine and reserve counts before enabling.";
                return;
            }
            reloadStatus.Text=m.Total<=m.Loaded?"No reserve left. Pick up more ammo.":"Active. Drawing from reserve as you fire.";
            if(m.Target<=m.Loaded)return;
            var result=game.TopUp(s,m);
            if(result==Game.FillResult.Wait) {lastMagazine=null;return;}
            if(result==Game.FillResult.Failed) {
                SetReload(false,"Verification failed. No Reload switched off. Check inventory and verify the current weapon.");
                return;
            }
            InventoryLog.Add("NO RELOAD | verified "+m.Name+" | "+m.Round+" | magazine "+m.Loaded+" -> "+m.Target+" | total "+m.Total);
            m.Loaded=m.Target;
            reloadValues.Text=m.Detail;rows["reload"].Head.ShowValue(m.Display);
        }
    }
}
