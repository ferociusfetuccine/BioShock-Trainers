using System;
using System.Text;

interface IResearchSource {
    ResearchFrame ReadResearch(Snapshot player);
    bool RequestLevel(ResearchFrame expected,int level);
}

sealed class ResearchFrame {
    internal static readonly string[] Names={"Thuggish Splicer","Leadhead Splicer","Houdini Splicer",
        "Spider Splicer","Big Daddies","Big Sister","Security","Brute Splicer","Alpha Series"};
    internal static readonly int[,] Thresholds={
        {200,1500,2700,4000},{200,3750,6750,10000},{400,1360,2900,5250},
        {400,2450,5075,8400},{400,1800,3500,6000},{200,800,1400,2000},
        {200,2100,3900,8000},{350,2100,3900,8000},{200,800,1800,3000}};
    internal Owner Owner;
    internal long Camera,Manager,Tracks,Levels,Subject,Started;
    internal int Index=-1,Points;
    internal readonly long[] Keys=new long[9];
    internal readonly int[] Scores=new int[9],Ranks=new int[9],Requests=new int[9];
    internal bool Filming {get{return Index>=0;}}
    internal bool Complete {get{return Array.TrueForAll(Ranks,r=>r==4);}}
    internal bool Available {get{return Array.Exists(Ranks,r=>r<4) && !Array.Exists(Requests,r=>r!=0);}}
    internal bool SameOwner(ResearchFrame other){
        if(other==null || !Owner.Equals(other.Owner) || Camera!=other.Camera || Manager!=other.Manager ||
            Tracks!=other.Tracks || Levels!=other.Levels)return false;
        for(int i=0;i<9;i++)if(Keys[i]!=other.Keys[i])return false;
        return true;
    }
    internal bool SameFilm(ResearchFrame other){
        return Filming && SameOwner(other) && Index==other.Index && Subject==other.Subject && Started==other.Started;
    }
    internal string Progress(int i){
        return Names[i]+" | level "+Ranks[i]+"/4 | "+Scores[i]+
            (Ranks[i]==4?" complete":" / "+Thresholds[i,Ranks[i]]);
    }
    internal bool Eligible(int level){
        return Filming && Available && Points>0 && level>=1 && level<=4 &&
            Ranks[Index]+1==level && Scores[Index]<Thresholds[Index,level-1];
    }
}

sealed partial class Game : IResearchSource {
    // Player getter, session start, level-request setter, session-end,
    // threshold calculation and request consumption for the matched build.
    void CheckResearchCode(){
        Check(0x110e20d9,"8B-45-0C-8B-89-00-0A-00-00-89-08");
        Check(0x111de89e,"89-B7-BC-00-00-00");
        Check(0x111e08f0,"85-C0-74-0B-8B-4D-08-3B-48-30-7F-03-89-48-3C");
        Check(0x111db813,"8B-B3-C8-00-00-00-C1-E6-06-03-73-44-8B-4E-3C");
        Check(0x111db83f,"8B-40-08-8B-CB-2B-46-28-6A-00-6A-00-56-50");
        Check(0x111db852,"C7-46-3C-00-00-00-00");
    }
    bool researchChecked;
    public ResearchFrame ReadResearch(Snapshot s){
        // The camera address may have been found before the inventory read failed.
        if(s.Camera==0 || s.AmmoUnavailable)return null;
        if(!researchChecked){CheckResearchCode();researchChecked=true;}
        long p=s.Owner.Player;
        long m=ObjectAt(p+0xa00,0x11e140d8);
        Need(U(m+0x40)==p && U(s.Camera)==0x11de67bc+Delta && U(s.Camera+0x47c)==p,"Camera owner changed.");
        var h=Read(m,0xd4);
        var r=new ResearchFrame{Owner=s.Owner,Camera=s.Camera,Manager=m,Tracks=Word(h,0x44),Levels=Word(h,0x50)};
        Need(Word(h,0x48)==9 && Word(h,0x4c)>=9 && Word(h,0x4c)<=256 &&
            Word(h,0x54)==36 && Word(h,0x58)>=36 && Word(h,0x58)<=256,"Research arrays unavailable.");
        byte[] tracks=Read(r.Tracks,64*9),levels=Read(r.Levels,88*36);
        for(int i=0;i<9;i++){
            int t=i*64;
            long key=Word(tracks,t),len=Word(tracks,t+12);
            Need(key!=0 && Array.IndexOf(r.Keys,key)<0 && Word(tracks,t+4)==0 &&
                len==ResearchFrame.Names[i].Length+1 && Word(tracks,t+16)>=len && Word(tracks,t+16)<=256 &&
                Word(tracks,t+0x30)==4 && Word(tracks,t+0x34)>=4 && Word(tracks,t+0x34)<=256,
                "Research category layout changed.");
            Need(Encoding.Unicode.GetString(Read(Word(tracks,t+8),(int)len*2))==ResearchFrame.Names[i]+"\0",
                "Research category name mismatch.");
            r.Keys[i]=key;
            var indices=Read(Word(tracks,t+0x2c),16);
            for(int j=0;j<4;j++){
                int at=88*(4*i+j);
                Need(Word(indices,j*4)==4*i+j && Word(levels,at)==key && Word(levels,at+4)==0 &&
                    Word(levels,at+0x40)==j+1 && Word(levels,at+8)==ResearchFrame.Thresholds[i,j],
                    "Research threshold mismatch.");
            }
            int rank=BitConverter.ToInt32(tracks,t+0x24),score=BitConverter.ToInt32(tracks,t+0x28);
            Need(rank>=0 && rank<=4 && score>=0 && score<=1000000 && Word(tracks,t+0x3c)<=4 &&
                (rank==0 || score>=ResearchFrame.Thresholds[i,rank-1]) &&
                (rank==4 || score<ResearchFrame.Thresholds[i,rank]),"Research update in progress.");
            r.Ranks[i]=rank;r.Scores[i]=score;r.Requests[i]=(int)Word(tracks,t+0x3c);
        }
        r.Subject=Word(h,0xbc);r.Started=Word(h,0xa0);
        if(r.Subject!=0){
            r.Index=BitConverter.ToInt32(h,0xc8);
            r.Points=BitConverter.ToInt32(h,0xd0);
            float start=BitConverter.ToSingle(h,0xa0);
            Need(r.Subject>=65536 && (r.Subject&3)==0 && start>0 && start<100000000 &&
                r.Index>=0 && r.Index<9 && Word(h,0xc0)==r.Keys[r.Index] && Word(h,0xc4)==0 &&
                r.Points>=0 && r.Points<=1000000,"Checking recording target.");
        }else Need(r.Started==0,"Recording is ending.");
        Need(U(p+0xa00)==m && U(m+0x40)==p && U(m+0x44)==r.Tracks && U(m+0x50)==r.Levels &&
            U(m+0xbc)==r.Subject && U(m+0xa0)==r.Started && U(p+4)==s.Owner.Index,"Research session changed.");
        return r;
    }
    public bool RequestLevel(ResearchFrame expected,int level){
        if(!expected.Eligible(level))return false;
        CheckResearchCode();
        var before=ReadResearch(Sample());
        if(!expected.SameFilm(before) || !before.Eligible(level))return false;
        int i=before.Index;
        long track=before.Tracks+64*i,m=before.Manager;
        if(U(m+0x44)!=before.Tracks || U(m+0x40)!=before.Owner.Player || U(track)!=before.Keys[i] ||
            U(track+0x24)!=level-1 || U(track+0x3c)!=0 || U(m+0xc8)!=i || U(m+0xc0)!=before.Keys[i] ||
            U(m+0xa0)!=before.Started || U(m+0xbc)!=before.Subject)return false;
        // The game computes the remaining points and queues its own award on
        // finalization. Never write scores, ranks, target actors or award data.
        IntPtr written;
        Need(WriteProcessMemory(handle,(IntPtr)(track+0x3c),BitConverter.GetBytes(level),(IntPtr)4,out written) &&
            written.ToInt64()==4,"Research request write failed.");
        var after=ReadResearch(Sample());
        Need(before.SameOwner(after) && ((before.SameFilm(after) && after.Requests[i]==level) ||
            (after.Requests[i]==0 && after.Ranks[i]>=level)),"Research readback uncertain. No retry.");
        return true;
    }
}
