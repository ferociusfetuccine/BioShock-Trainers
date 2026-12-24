using System;

// A recording is separate from the five continuously refilled resources.
// Require an idle baseline and allow at most one request per new film.
sealed class ResearchControl {
    readonly GameplayLog log;
    public ResearchControl(GameplayLog journal){log=journal;}
    public ResearchFrame Current {get;private set;}
    public bool Enabled {get;private set;}
    public bool Waiting {get;private set;}
    public int Confirmed {get;private set;}
    public string Note="Collect the research camera first.";
    ResearchFrame film;
    int initial,goal;
    bool attempted,submitted;
    string error;
    public bool CanEnable {get{return Current!=null && !Current.Filming && Current.Available;}}
    public void Toggle(bool on){
        if(on && !CanEnable)return;
        if(!on && Waiting){Waiting=false;log.Write("CANCEL","Accelerated Research");}
        if(Enabled==on)return;
        Enabled=on;
        if(on)Confirmed=0;
        log.Write("SWITCH","Accelerated Research "+(on?"on":"off"));
        if(Current!=null && !Current.Filming)IdleNote();
    }
    void IdleNote(){
        Note=Current.Available?(Enabled?"Ready. Film a subject and earn points.":"Aim for one level per scored recording."):
            Array.TrueForAll(Current.Ranks,r=>r==4)?"All research complete.":"Game has a pending research request.";
    }
    void ClearFilm(){film=null;attempted=submitted=false;goal=0;}
    public void Reset(bool resume){
        bool keep=resume && (Waiting || Enabled) && !submitted;
        if(submitted)log.Write("RESEARCH UNVERIFIED","Campaign changed before result. No replay.");
        if(keep && !Waiting)log.Write("WAIT","Accelerated Research | waiting for an idle camera");
        if(!keep)Toggle(false);
        Enabled=false;Waiting=keep;
        ClearFilm();Current=null;error=null;Confirmed=0;
        Note=Waiting?"Waiting for an idle camera. Switch off to cancel.":"Collect the research camera first.";
    }
    public void LogCurrent(){
        log.Write("RESEARCH MODE",Enabled?"on":Waiting?"waiting":"off");
        if(Current!=null)for(int i=0;i<9;i++)log.Write("RESEARCH BASELINE",Current.Progress(i));
    }
    void Finish(ResearchFrame r){
        int i=film.Index;
        string result=r.Progress(i)+" | started at "+initial;
        if(submitted){
            if(r.Requests[i]==0 && r.Ranks[i]>=goal){
                Confirmed++;log.Write("RESEARCH RESULT",result+" | level "+goal+" confirmed");
            }else{
                log.Write("RESEARCH UNVERIFIED",result+" | request not confirmed. No replay.");
                Toggle(false);
            }
        }else log.Write("FILM END",result+" | no trainer request");
        ClearFilm();
    }
    public void Poll(IResearchSource source,Snapshot s){
        if(source==null)return;
        try{
            var r=source.ReadResearch(s);
            if(r==null || !r.SameOwner(Current)){
                if(Current!=null){
                    if(submitted)log.Write("RESEARCH UNVERIFIED","Camera changed before result. No replay.");
                    Toggle(false);ClearFilm();
                }
                Current=r;
                if(r==null){
                    Note=Waiting?"Waiting for a camera. Switch off to cancel.":"Collect the research camera first.";
                    return;
                }
                if(log.Recording)LogCurrent();
            }
            if(error!=null){log.Write("RESEARCH READY","Camera validated");error=null;}
            var previous=Current;Current=r;
            if(log.Recording)for(int i=0;i<9;i++){
                if(previous.Ranks[i]!=r.Ranks[i] || previous.Scores[i]!=r.Scores[i])
                    log.Write("RESEARCH PROGRESS",r.Progress(i));
            }
            if(film!=null && !film.SameFilm(r))Finish(r);
            if(!r.Filming){
                if(Waiting && CanEnable){Waiting=false;Toggle(true);log.Write("AUTO RESUME","Accelerated Research");}
                if(!r.Available && Enabled)Toggle(false);
                IdleNote();return;
            }
            int index=r.Index;
            string name=ResearchFrame.Names[index];
            if(film==null){
                film=r;initial=previous.Scores[index];
                goal=previous.Ranks[index]+1;
                attempted=!Enabled || previous.Filming || goal>4 || !previous.Available;
                log.Write("FILM START",name+" | baseline "+initial+" | level "+previous.Ranks[index]+"/4");
            }
            if(!attempted && Enabled && r.Points>0 && r.Scores[index]>initial){
                attempted=true;
                if(r.Eligible(goal)){
                    submitted=source.RequestLevel(r,goal);
                    log.Write(submitted?"RESEARCH REQUEST":"RESEARCH SKIP",name+" | level "+goal+
                        (submitted?" | request read back, awaiting game result":" | session changed"));
                }else log.Write("RESEARCH SKIP",name+" | already advanced, complete or game request present");
            }
            Note=name+" · "+r.Scores[index]+" pts"+(submitted?" · Level "+goal+" requested":" · Filming");
        }catch(Exception ex){
            // An unreadable or uncertain camera must never stop other switches.
            if(error!=ex.Message)log.Write("RESEARCH UNVERIFIED",ex.Message);
            error=ex.Message;Toggle(false);ClearFilm();Current=null;
            Note="Research on hold. "+error;
        }
    }
}
