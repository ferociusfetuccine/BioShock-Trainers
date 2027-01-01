// Offline only. Synthetic bytes run through the release player / inventory
// decoders, transaction guards, session and diagnostics. No live process.
using System;
using System.IO;
using System.Linq;

sealed class ModFixture : ICampaign, ILayoutGuard, IMagazineSource {
    const int P=0x10000, Inv=0x11000, List=0x12000, W=0x13000, Types=0x14000, A=0x15000, Stack=0x16000;
    readonly byte[] bytes=new byte[0x18000];
    public bool Extended {get;set;}
    public int Confirmations,Releases,Writes,Transfers;
    public bool Loading;
    public Action AtConfirmation,AtReadback;
    public void ConfirmLayout(){Confirmations++;if(AtConfirmation!=null)AtConfirmation();}
    public void ReleaseLayout(){Releases++;}
    public void Put(int at,long x){BitConverter.GetBytes((uint)x).CopyTo(bytes,at);}
    public void Real(int offset,float n){BitConverter.GetBytes(n).CopyTo(bytes,P+offset);}
    public void Wallet(long cap,long balance){Put(P+0xcb8,cap);Put(P+0xcb4,balance);}
    public void Ammo(long n){Put(Stack+0x54,n);}
    public void Clip(int n){Put(W+0x510,n);}
    public void Adam(long n){Put(P+0xcbc,n);}
    long Word(long a){return BitConverter.ToUInt32(bytes,(int)a);}
    byte[] Read(long a,int n){var data=new byte[n];Buffer.BlockCopy(bytes,(int)a,data,0,n);return data;}
    public ModFixture(bool drill=false){
        Real(0x5dc,200);Real(0x71c,200);Real(0xcc0,100);Real(0xcc4,100);Wallet(600,15);
        Put(P+0x70c,List);Put(P+0x710,1);Put(P+0x714,1);Put(P+0x704,W);Put(List,W);
        Put(W,drill?0x11de7fe8:0x11de8484);Put(W+4,23);Put(W+0x47c,P);
        Put(W+0x4f4,Types);Put(W+0x4f8,drill?1:3);Put(W+0x4fc,3);
        for(int i=0;i<3;i++){Put(Types+i*4,A+16*i);Put(A+16*i,0x11e9e118);}
        Put(W+0x504,A);Put(W+0x508,A);Clip(12);Put(W+0x628,12);
        Put(Inv+0x44,Stack);Put(Inv+0x44+480,120);Put(Inv+0x44+484,1);
        Put(Stack,0x11e11cd0);Put(Stack+4,12);Put(Stack+0x50,A);Ammo(25);
    }
    public Snapshot Sample(){
        if(Loading)throw new InvalidOperationException("loading");
        var s=new Snapshot{Owner=new Owner{Player=P,Level=1,Index=7,Inventory=Inv}};
        var b=Read(P,0xcc8);
        Game.ReadPlayer(s,b,P);
        Game.ReadInventory(s,b,0,Word,Read);
        return s;
    }
    public ChangeResult Change(Snapshot s,Field f,float target){
        return Game.ApplyChange(s,f,target,Sample,
            x=>x.Kind==Feature.Health || x.Kind==Feature.Eve ? BitConverter.ToSingle(bytes,(int)x.Address):Word(x.Address),
            (x,data)=>{
                if(x.Kind==Feature.Money && (x.Address!=P+0xcb4 || target>9999 || target>Word(P+0xcb8)))throw new Exception("wallet guard");
                if(x.Kind==Feature.Ammo && (x.Address!=Stack+0x54 || target>10000))throw new Exception("ammo guard");
                data.CopyTo(bytes,(int)x.Address);Writes++;
                if(AtReadback!=null)AtReadback();return true;
            });
    }
    public bool TopUp(Snapshot s,int target){
        return Magazine.Transfer(s,target,Sample,(a,n)=>{Transfers++;Clip(n);return true;});
    }
}

class ModChecks {
    static int total;
    static void Test(bool pass,string title){
        if(!pass)throw new Exception(title);total++;
    }
    static void Poll(Session s,ModFixture f,int n=3){for(int i=0;i<n;i++)s.Poll(f);}
    static void WalletChecks(){
        foreach(long cap in new long[]{1,600,9999,10000,32767,65535,16777217,2147483647}){
            var f=new ModFixture();f.Wallet(cap,0);
            using(var s=new Session()){
                Poll(s,f);
                Test(s.Connected && !s.Active.Any(x=>x) && f.Writes==0,"connect "+cap);
                Test(s.Report.Report().Contains("Wallet capacity "+cap),"diagnose "+cap);
                s.Toggle(Feature.Money,true);s.Poll(f);
                Test(s.Active[3] && f.Writes==1 && f.Sample().Get(Feature.Money).Count==Math.Min(cap,9999),"bounded refill "+cap);
                if(cap>9999){
                    f.Wallet(cap,cap);Poll(s,f);
                    Test(f.Writes==1 && s.Current.Get(Feature.Money).Count==cap,"preserve large balance "+cap);
                    f.Wallet(cap,9998);s.Poll(f);
                    Test(f.Writes==2 && s.Refills[3]==2 && f.Sample().Get(Feature.Money).Count==9999,"spend down "+cap);
                }
            }
        }
        foreach(long cap in new long[]{0,600,2147483648,4294967295}){
            var f=new ModFixture();f.Wallet(cap,cap==600?601:15);
            using(var s=new Session()){
                Poll(s,f);s.Toggle(Feature.Money,true);
                Test(s.Connected && s.Current.Get(Feature.Money)==null && !s.Active[3] && s.Current.AmmoCount==1,"isolation");
                Test(s.Report.Report().Contains("Money off") && s.Report.Report().Contains("Max health 200 | Max EVE 100"),"specific evidence");
                foreach(var k in new[]{Feature.Health,Feature.Eve,Feature.Adam,Feature.Ammo})s.Toggle(k,true);
                f.Real(0x5dc,190);f.Real(0xcc0,85);f.Ammo(24);s.Poll(f);
                Test(s.Connected && f.Writes==4 && s.Refills[3]==0 && s.Refills[4]==1,"independent refills");
                f.Ammo(uint.MaxValue);s.Poll(f);
                Test(s.Connected && s.Current.Fields.Count==3 && s.AmmoPaused && s.Report.Report().Contains("Invalid ammo quantity 4294967295"),"three resources survive bad ammo");
                f.Ammo(20);f.Wallet(600,15);s.Poll(f);
                Test(!s.Active[3] && s.Connected && !s.AmmoPaused && !s.Report.Report().Contains("Resource checks: Max health 200 | Max EVE 100 | Wallet capacity "+cap+" | Money off"),"recovery stays off");
            }
        }
    }
    static void StackChecks(){
        foreach(bool drill in new[]{true,false})
        foreach(long number in new long[]{10000,10001,65535,16777217,2147483647}){
            var f=new ModFixture(drill);f.Ammo(number);
            using(var s=new Session()){
                Poll(s,f);Test(s.Connected && s.Current.Equipped.Count==number && s.Current.Equipped.Amount==number.ToString(),"exact count "+number);
                s.Toggle(Feature.Ammo,true);s.Reload.Toggle(true);f.Clip(11);s.Poll(f);
                Test(s.Active[4] && f.Writes==0 && f.Transfers==(drill?0:1) && f.Sample().Equipped.Count==number,"no stock mutation");
                f.Ammo(9999);s.Poll(f);
                Test(f.Writes==1 && s.Refills[4]==1 && f.Sample().Equipped.Count==10000 && !s.Current.HighAmmo,"safe stack refill");
            }
        }
        var g=new ModFixture();g.Ammo(16777217);g.Clip(10);
        var a=g.Sample();g.Ammo(16777216);
        Test(!g.TopUp(a,12) && g.Transfers==0,"exact reserve guard beyond float precision");
        g.Ammo(9997);a=g.Sample();g.Ammo(10001);
        Test(!g.Change(a,a.Equipped,10000).Verified && g.Writes==0,"pickup before write");
        g.Ammo(9997);a=g.Sample();g.AtReadback=()=>g.Ammo(10001);
        Test(!g.Change(a,a.Equipped,10000).Verified && g.Writes==1,"above-limit readback cannot verify bounded target");
        foreach(float target in new float[]{10001,float.NaN,float.PositiveInfinity,3.5f}){
            g.Ammo(9);a=g.Sample();bool rejected=false;
            try{g.Change(a,a.Equipped,target);}catch(InvalidOperationException){rejected=true;}
            Test(rejected && g.Writes==1,"invalid ammo target "+target);
        }
    }
    static void GuardChecks(){
        var bad=new ModFixture{Extended=true};bad.Ammo(uint.MaxValue);
        using(var check=new Session()){
            Poll(check,bad,16);
            Test(!check.Connected && bad.Confirmations==0 && check.Report.Report().Contains("Invalid ammo quantity 4294967295"),"extended inventory refused with evidence");
        }
        var f=new ModFixture();f.Wallet(65535,15);
        var prior=f.Sample();f.Wallet(65536,15);
        Test(!f.Change(prior,prior.Get(Feature.Money),9999).Verified && f.Writes==0,"two extended caps must not alias");
        prior=f.Sample();bool blocked=false;
        try{f.Change(prior,prior.Get(Feature.Money),10000);}catch(InvalidOperationException){blocked=true;}
        Test(blocked && f.Writes==0,"reject oversized write");
        f.Extended=true;
        using(var s=new Session()){
            Poll(s,f,11);f.Wallet(16777217,15);Poll(s,f,11);
            Test(!s.Connected && f.Confirmations==0,"changed capacity restarts extended validation");
            f.AtConfirmation=()=>f.Wallet(65535,15);s.Poll(f);
            Test(!s.Connected && f.Releases==1 && f.Writes==0,"promotion recheck");
            f.AtConfirmation=null;Poll(s,f,12);Test(s.Connected,"stable promotion");
            s.Toggle(Feature.Health,true);s.Toggle(Feature.Money,true);s.SetResume(true);
            f.Loading=true;s.Poll(f);f.Loading=false;f.Wallet(0,15);f.Real(0x5dc,45);Poll(s,f,11);
            Test(!s.Connected && f.Writes==0 && s.Pending[3],"resume waits");
            s.Poll(f);Test(s.Connected && s.Active[0] && !s.Active[3] && !s.Pending[3] && f.Writes==1,"resume isolates wallet");
            f.Wallet(600,19);s.Poll(f);s.Toggle(Feature.Money,true);f.Wallet(0,0);s.Poll(f);
            Test(!s.Active[3] && s.Active[0] && f.Writes==1,"withdraw money on invalidation");
        }
    }
    static void Reject(Action<ModFixture> change,string reason){
        var f=new ModFixture();change(f);
        using(var s=new Session()){
            Poll(s,f,14);s.Toggle(Feature.Health,true);
            Test(!s.Connected && f.Writes==0 && !s.Active.Any(x=>x) && s.Status==reason,"block "+reason);
            Test(s.Report.Report().Contains("Wallet capacity 600") && s.Report.Report().Contains(" | EVE ") && s.Report.Report().Contains(reason),"explain "+reason);
        }
    }
    static void Logs(){
        var f=new ModFixture();f.Wallet(65535,12);f.Ammo(16777217);
        var path=Path.Combine(Path.GetTempPath(),"RaptureTest-"+Guid.NewGuid().ToString("N"));
        string file=null,diag=Path.Combine(path,Diagnostics.FileName);
        try{
            using(var s=new Session()){
                s.Report.Start(path);Poll(s,f);s.StartLog(path);file=s.Journal.FileName;
                var count=s.Report.Revision;f.Real(0x5dc,198);f.Ammo(16777216);s.Poll(f);
                Test(s.Report.Revision==count,"no report churn from ordinary play");
                s.Journal.Mark();f.Wallet(0,5);s.Poll(f);
                Test(File.ReadAllText(diag)==s.Report.Report() && s.Report.Report().Contains("Balance 5"),"copy and disk");
                f.Real(0x71c,5001);s.Poll(f);
                Test(File.ReadAllText(diag).Contains("Max health 5001") && !s.Report.Report().Contains(path),"blocked report");
                f.Loading=true;s.Poll(f);Test(s.Report.Resources==null,"no stale values across load");
            }
            var report=File.ReadAllText(file);
            Test(report.Contains("[LARGE STACK]") && report.Contains("16777217 -> 16777216") &&
                report.Contains("[WALLET] Capacity 0") && report.Contains("Money off"),"log precision and wallet");
        }finally{
            if(file!=null && File.Exists(file))File.Delete(file);
            if(File.Exists(diag))File.Delete(diag);
            if(Directory.Exists(path))Directory.Delete(path,false);
        }
    }
    public static int Main(){
        try{
            WalletChecks();StackChecks();GuardChecks();Logs();
            Reject(f=>f.Real(0x5dc,0),"Waiting for a living player");
            Reject(f=>f.Real(0x5dc,float.NaN),"Invalid health reading");
            Reject(f=>f.Real(0x71c,5001),"Invalid health capacity");
            Reject(f=>f.Real(0xcc4,2001),"Invalid EVE capacity");
            Reject(f=>f.Real(0xcc0,-1),"Invalid EVE reading");
            Reject(f=>f.Adam(100000),"Invalid ADAM reading");
            Console.WriteLine("PASS "+total+" mod compatibility assertions");return 0;
        }catch(Exception ex){Console.Error.WriteLine(ex);return 1;}
    }
}
