using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.IO;
using System.Windows.Forms;

namespace LegacyTrainer {
    internal sealed partial class TrainerForm {
        static readonly Color Tile=Color.FromArgb(50,52,62), Dim=Color.FromArgb(195,201,216);
        static readonly Font NormalFace=new Font("Segoe UI",10);
        static readonly Font SmallFace=new Font("Segoe UI",9);
        static readonly Font StrongFace=new Font("Segoe UI",11,FontStyle.Bold);
        static readonly Font TitleFace=new Font("Segoe UI Semibold",28,FontStyle.Bold);
        const TextFormatFlags Line=TextFormatFlags.VerticalCenter|TextFormatFlags.SingleLine|TextFormatFlags.NoPrefix|TextFormatFlags.NoPadding|TextFormatFlags.EndEllipsis;
        static void Ink(Graphics g,string s,Font font,Color color,int x,int y,int w,int h,bool right=false) {
            if(w>0) TextRenderer.DrawText(g,s,font,new Rectangle(x,y,w,h),color,Line|(right?TextFormatFlags.Right:0));
        }
        static void Fill(Graphics g,Color color,int x,int y,int w,int h,int radius) {
            if(w<2||h<2) return;
            using(var path=RoundBox(new Rectangle(x,y,w-1,h-1),radius))
            using(var brush=new SolidBrush(color)) g.FillPath(brush,path);
        }
        static void Chevron(Graphics g,int x,int y,bool open,Color color) {
            int d=open?-1:1;
            using(var pen=new Pen(color,1.8f)) g.DrawLines(pen,new[]{new Point(x-5,y-2*d),new Point(x,y+3*d),new Point(x+5,y-2*d)});
        }
        static void DrawSwitch(Graphics g,int x,int y,bool on,bool enabled) {
            Fill(g,on?Accent:enabled?Color.FromArgb(76,79,91):Color.FromArgb(63,65,75),x,y,51,29,14);
            using(var b=new SolidBrush(on?Bg:enabled?White:Color.FromArgb(197,201,211))) g.FillEllipse(b,x+(on?26:4),y+4,20,20);
        }
        // Symbols have a 24 px view box. Draw paths instead of depending on emoji fonts.
        static void IconMark(Graphics g,string key,int x,int y) {
            var saved=g.Save();
            g.TranslateTransform(x-12,y-12);
            using(var p=new Pen(Accent,1.8f))
            using(var b=new SolidBrush(Accent)) {
                p.LineJoin=LineJoin.Round; p.StartCap=p.EndCap=LineCap.Round;
                switch(key) {
                    case "health":
                        using(var heart=new GraphicsPath()) {
                            heart.AddBezier(12,20,9,17,1,12,5,7);
                            heart.AddBezier(5,7,7,4,10,5,12,8);
                            heart.AddBezier(12,8,14,5,17,4,19,7);
                            heart.AddBezier(19,7,23,12,15,17,12,20);
                            g.FillPath(b,heart);
                        } break;
                    case "eve": g.FillPolygon(b,new[]{new Point(14,2),new Point(5,14),new Point(11,14),new Point(9,22),new Point(19,10),new Point(13,10)}); break;
                    case "money": TextRenderer.DrawText(g,"$",StrongFace,new Rectangle(x-12,y-12,24,24),Accent,Line|TextFormatFlags.HorizontalCenter); break;
                    case "adam":
                        using(var drop=new GraphicsPath()) {
                            drop.AddBezier(12,3,10,7,5,11,6,15);
                            drop.AddBezier(6,15,7,22,17,22,18,15);
                            drop.AddBezier(18,15,19,11,14,7,12,3);
                            g.DrawPath(p,drop);g.DrawArc(p,9,11,6,6,95,70);
                        } break;
                    case "ammo":
                        for(int i=5;i<20;i+=6) { g.DrawRectangle(p,i,8,3,10); g.DrawLine(p,i+1,5,i+1,7); }
                        break;
                    case "reload":
                        g.DrawArc(p,4,4,16,16,15,295);
                        g.DrawLines(p,new[]{new Point(11,7),new Point(17,7),new Point(17,2)});
                        g.DrawRectangle(p,10,10,3,6);break;
                    case "craft":
                        g.DrawPolygon(p,new[]{new Point(12,3),new Point(20,8),new Point(20,16),new Point(12,21),new Point(4,16),new Point(4,8)});
                        g.DrawEllipse(p,9,9,6,6);break;
                    case "film": g.DrawRectangle(p,3,6,18,13);g.DrawEllipse(p,9,9,7,7);g.DrawLine(p,7,4,11,4);break;
                    case "tool": g.DrawEllipse(p,3,3,9,9);g.DrawLine(p,11,11,20,20);g.DrawLine(p,15,15,18,12);break;
                    case "research": g.DrawEllipse(p,4,4,12,12);g.DrawLine(p,15,15,20,20);g.DrawLine(p,7,10,13,10);g.DrawLine(p,10,7,10,13);break;
                    case "time": g.DrawEllipse(p,4,5,16,16);g.DrawLine(p,10,2,14,2);g.DrawLine(p,12,9,12,13);g.DrawLine(p,12,13,15,15);break;
                    case "alarm": g.DrawArc(p,6,5,12,12,180,180);g.DrawLine(p,6,11,5,17);g.DrawLine(p,18,11,19,17);g.DrawLine(p,4,17,20,17);g.DrawLine(p,11,20,13,20);g.DrawLine(p,3,21,21,3);break;
                    case "record": g.DrawEllipse(p,4,4,16,16);g.FillEllipse(b,8,8,8,8);break;
                    case "resume": g.DrawArc(p,5,5,14,14,225,285);g.DrawLine(p,4,5,4,10);g.DrawLine(p,4,10,9,10);break;
                    default: g.DrawEllipse(p,4,4,16,16);g.DrawEllipse(p,8,8,8,8);g.DrawLine(p,12,12,18,6);break;
                }
            }
            g.Restore(saved);
        }
        class Surface : Panel {
            public Surface() { DoubleBuffered=true; ResizeRedraw=true; BackColor=PanelColor; }
        }
        sealed class Page : Surface {
            public string Build="27327739";
            Image art;
            Bitmap banner;
            public Page() {
                BackColor=Bg;
                using(var stream=typeof(Page).Assembly.GetManifestResourceStream("Banner.png"))
                    if(stream!=null) using(var image=Image.FromStream(stream)) art=new Bitmap(image);
            }
            protected override void Dispose(bool disposing) {
                if(disposing) { if(art!=null) art.Dispose(); if(banner!=null) banner.Dispose(); }
                base.Dispose(disposing);
            }
            public void PaintBackdrop(Graphics g,int x,int y) {
                if(banner==null||banner.Width!=Width) {
                    if(banner!=null) banner.Dispose();
                    banner=new Bitmap(Math.Max(2,Width),228);
                    using(var bg=Graphics.FromImage(banner)) {
                        bg.Clear(Bg);
                        if(art!=null) {
                            bg.InterpolationMode=InterpolationMode.HighQualityBicubic;
                            int h=Width*art.Height/art.Width;
                            bg.DrawImage(art,0,Math.Min(0,(274-h)/3),Width,h);
                        }
                        var box=new Rectangle(0,0,Width,228);
                        using(var brush=new LinearGradientBrush(box,Color.FromArgb(188,Bg),Color.FromArgb(0,Bg),0f))
                            bg.FillRectangle(brush,box);
                        using(var shade=new LinearGradientBrush(new Rectangle(0,72,Width,156),Color.FromArgb(0,Bg),Bg,90f))
                            bg.FillRectangle(shade,0,72,Width,156);
                    }
                }
                g.Clear(Bg);g.DrawImageUnscaled(banner,-x,-y);
            }
            protected override void OnPaintBackground(PaintEventArgs e) { PaintBackdrop(e.Graphics,0,0); }
            protected override void OnPaint(PaintEventArgs e) {
                var g=e.Graphics;g.SmoothingMode=SmoothingMode.AntiAlias;
                using(var p=new Pen(Accent,1.6f)) {
                    g.DrawPolygon(p,new[]{new Point(32,32),new Point(38,26),new Point(44,32),new Point(38,38)});
                    g.DrawLine(p,36,32,40,32);
                }
                Ink(g,"L E G A C Y   T R A I N E R",NormalFace,Accent,54,18,290,28);
                Ink(g,"BioShock",TitleFace,White,30,62,380,57);
                Ink(g,"LEGACY EDITION    /    STEAM    •    "+Build+"    /    "+Program.VersionLabel,SmallFace,White,32,118,400,20);
            }
        }
        class PaintedButton : Button {
            protected bool hover;
            public PaintedButton() {
                DoubleBuffered=true; ResizeRedraw=true; FlatStyle=FlatStyle.Flat;
                FlatAppearance.BorderSize=0; Cursor=Cursors.Hand; BackColor=Bg;
                ForeColor=White; Font=NormalFace; UseMnemonic=false;
            }
            protected override void OnMouseEnter(EventArgs e) { base.OnMouseEnter(e);hover=true;Invalidate(); }
            protected override void OnMouseLeave(EventArgs e) { base.OnMouseLeave(e);hover=false;Invalidate(); }
            protected override void OnPaint(PaintEventArgs e) {
                if(Width<3||Height<3)return;
                var g=e.Graphics;g.SmoothingMode=SmoothingMode.AntiAlias;
                g.Clear(Parent.BackColor);
                PaintContent(g);
                if(Focused&&ShowFocusCues) using(var path=RoundBox(new Rectangle(1,1,Width-3,Height-3),7)) g.DrawPath(Pens.White,path);
            }
            protected virtual void PaintContent(Graphics g) {
                bool bright=Enabled&&BackColor==Accent;
                Fill(g,bright?Accent:BackColor.R>120&&Enabled?BackColor:hover&&Enabled?Edge:Tile,0,0,Width,Height,9);
                TextRenderer.DrawText(g,Text,Font,ClientRectangle,bright?Bg:Enabled?White:Muted,Line|TextFormatFlags.HorizontalCenter);
            }
        }
        sealed class ToggleButton : PaintedButton {
            protected override void PaintContent(Graphics g) {
                if(hover&&Enabled) Fill(g,Tile,0,0,Width,Height,10);
                DrawSwitch(g,(Width-50)/2,(Height-28)/2,BackColor==Accent,Enabled);
            }
        }
        sealed class OptionSwitch : CheckBox {
            public OptionSwitch() { DoubleBuffered=true; Cursor=Cursors.Hand; Height=36;AutoSize=false; }
            protected override void OnPaint(PaintEventArgs e) {
                var g=e.Graphics;g.Clear(Parent.BackColor);g.SmoothingMode=SmoothingMode.AntiAlias;
                DrawSwitch(g,Width-55,4,Checked,Enabled);
                Ink(g,Text,NormalFace,White,0,0,Width-64,Height);
                if(Focused&&ShowFocusCues) g.DrawRectangle(Pens.White,0,0,Width-1,Height-1);
            }
        }
        sealed class Disclosure : PaintedButton {
            public string Key,Value="",Hint="";
            public bool Open,Warning,Issue;
            protected override void PaintContent(Graphics g) {
                if(hover) Fill(g,Color.FromArgb(39,41,49),0,0,Width,Height,10);
                Color mark=Issue?Gold:hover||Open?Accent:Dim;
                Chevron(g,Width-15,Height/2,Open,mark);
                if(Key=="connection") {
                    using(var b=new SolidBrush(Warning?Gold:Value=="Connected"?Accent:Muted)) g.FillEllipse(b,7,14,7,7);
                    Ink(g,Text,StrongFace,Warning?Gold:Value=="Connected"?Accent:White,23,1,Width-54,30);
                    Ink(g,Hint,SmallFace,Dim,7,27,Width-40,21);
                    return;
                }
                Fill(g,Tile,5,5,39,39,10);IconMark(g,Key,24,24);
                int end=Width-35;
                int n=String.IsNullOrEmpty(Value)?0:Math.Min(153,TextRenderer.MeasureText(Value,NormalFace).Width+1);
                Ink(g,Text,StrongFace,White,58,0,end-66-n,Height);
                Ink(g,Value,NormalFace,Warning?Gold:Dim,end-n,0,n,Height,true);
                if(Issue) Ink(g,"!",StrongFace,Gold,end-n-16,0,14,Height);
            }
            public void Report(Label status) {
                var s=status.Text.ToLowerInvariant();
                bool issue=s.Contains("failed")||s.Contains("could not")||s.Contains("unverified")||
                    s.Contains("not verified")||s.Contains("blocked")||s.Contains("restart required")||
                    s.Contains("cannot ")||s.StartsWith("choose ")||s.Contains("check log");
                if(issue!=Issue) { Issue=issue; Invalidate(); }
            }
            public void ShowValue(string s,bool warning=false) {
                if(Value==s&&warning==Warning)return;
                Value=s;Warning=warning;AccessibleDescription=s;Invalidate();
            }
        }
        sealed class Fold : Surface {
            public readonly Disclosure Head;
            public readonly Surface Body=new Surface { Visible=false };
            public Control End;
            public Fold(string key,string title) {
                Head=new Disclosure { Key=key, Text=title,AccessibleName=title+" details, collapsed" };
                Width=620; Height=62;
                Controls.Add(Head);Controls.Add(Body);
            }
            public bool Connection { get {return Head.Key=="connection";} }
            protected override void OnPaintBackground(PaintEventArgs e) {
                var g=e.Graphics;
                if(Connection) ((Page)Parent).PaintBackdrop(g,Left,Top);else g.Clear(Bg);
                g.SmoothingMode=SmoothingMode.AntiAlias;
                Fill(g,PanelColor,0,0,Width,Height,14);
                if(Connection) using(var line=new Pen(Color.FromArgb(85,88,99)))
                    using(var path=RoundBox(new Rectangle(0,0,Width-1,Height-1),14)) g.DrawPath(line,path);
                if(Head.Open) using(var pen=new Pen(Tile)) g.DrawLine(pen,17,61,Width-17,61);
            }
            public int Arrange(int width) {
                int tail=End==null?0:End.Width+5;
                Head.SetBounds(10,7,width-20-tail,48);
                if(End!=null) End.Location=new Point(width-End.Width-10,(62-End.Height)/2);
                int h=Connection?66:62;
                if(Head.Open) {
                    int y=0,w=width-36;
                    Body.SuspendLayout();
                    foreach(Control c in Body.Controls) {
                        if(c is Button&&!c.Visible) continue;
                        var l=c as Label;
                        int height=c.Height;
                        if(l!=null) height=Math.Max(19,TextRenderer.MeasureText(l.Text,l.Font,new Size(w,10000),TextFormatFlags.WordBreak|TextFormatFlags.NoPrefix|TextFormatFlags.TextBoxControl).Height+4);
                        c.SetBounds(0,y,c is Button?c.Width:w,height);
                        y+=height+7;
                    }
                    Body.SetBounds(18,72,w,Math.Max(1,y)); Body.ResumeLayout();
                    h=80+y;
                }
                Size=new Size(width,h);return h;
            }
        }
        sealed class Heading : Control {
            public string Count="";
            public Heading(string title) { DoubleBuffered=true;Text=title;Height=47;BackColor=Bg; }
            protected override void OnPaint(PaintEventArgs e) {
                Ink(e.Graphics,Text,StrongFace,White,1,7,Width-135,36);
                Ink(e.Graphics,Count,SmallFace,Accent,Width-130,6,128,36,true);
            }
        }
        sealed class NavButton : PaintedButton {
            public bool Selected;
            public Control AnchorRow;
            protected override void PaintContent(Graphics g) {
                if(hover) Fill(g,PanelColor,1,2,Width-2,Height-5,8);
                TextRenderer.DrawText(g,Text,SmallFace,ClientRectangle,Selected?Accent:Dim,Line|TextFormatFlags.HorizontalCenter);
                if(Selected) Fill(g,Accent,Width/2-16,Height-4,33,4,2);
            }
        }
        sealed class Rail : Surface {
            public int Offset,Limit;
            int grab;
            public Action<int> MovePage;
            int Thumb { get {return Math.Max(36,Height*Height/Math.Max(1,Height+Limit));} }
            int Start {get { return Offset*(Height-Thumb)/Math.Max(1,Limit); }}
            public Rail() { Width=12;BackColor=Bg; Cursor=Cursors.Hand; }
            protected override void OnPaint(PaintEventArgs e) {
                if(Limit<=0)return;
                e.Graphics.SmoothingMode=SmoothingMode.AntiAlias;
                Fill(e.Graphics,Capture?Accent:Edge,3,Start,6,Thumb,3);
            }
            protected override void OnMouseDown(MouseEventArgs e) {
                grab=e.Y>=Start&&e.Y<=Start+Thumb?e.Y-Start:Thumb/2;Capture=true;OnMouseMove(e);
            }
            protected override void OnMouseMove(MouseEventArgs e) {
                if(Capture) MovePage((e.Y-grab)*Limit/Math.Max(1,Height-Thumb));
            }
            protected override void OnMouseUp(MouseEventArgs e) { Capture=false;Invalidate(); }
        }
        readonly Surface view=new Surface {BackColor=Bg}, footer=new Surface {BackColor=Bg};
        readonly Page page=new Page();
        readonly Rail rail=new Rail();
        readonly List<Control> blocks=new List<Control>();
        readonly List<NavButton> links=new List<NavButton>();
        readonly Dictionary<string,Fold> rows=new Dictionary<string,Fold>();
        Fold connection;
        Heading campaign;
        Button disconnect,allOff;
        Button useSavedTiming;
        void ShowError(string title,string message) {
            MessageBox.Show(this,message,title,MessageBoxButtons.OK,MessageBoxIcon.Error);
        }
        Button[] powers;
        bool layoutPending,ready;
        int scrollY;
        NavButton jump;
        void ScrollTo(int y) {
            if(y!=scrollY) jump=null;
            int limit=Math.Max(0,page.Height-view.Height);
            scrollY=Math.Max(0,Math.Min(limit,y));page.Top=-scrollY;
            rail.Limit=limit;rail.Offset=scrollY;rail.Invalidate();
            int selected=0;
            for(int i=1;i<links.Count;i++) if(links[i].AnchorRow.Top<=scrollY+8) selected=i;
            if(scrollY>0&&scrollY==limit) selected=links.Count-1;
            if(jump!=null) selected=links.IndexOf(jump);
            for(int i=0;i<links.Count;i++) {
                links[i].Selected=i==selected;links[i].Invalidate();
            }
        }
        void ArrangePage() {
            if(!ready||ClientSize.Width<100)return;
            layoutPending=false;
            int w=Math.Min(ClientSize.Width,862),x=(ClientSize.Width-w)/2;
            view.SetBounds(0,0,ClientSize.Width,Math.Max(1,ClientSize.Height-46));
            rail.SetBounds(ClientSize.Width-13,0,12,view.Height);
            footer.SetBounds(x+20,view.Height,w-40,46);
            for(int i=0;i<links.Count;i++) links[i].SetBounds(i*footer.Width/links.Count,1,footer.Width/links.Count,42);
            page.SuspendLayout();
            int y=158;
            foreach(Control c in blocks) {
                var row=c as Fold;
                if(row!=null) {
                    row.Location=new Point(31,y);
                    y+=row.Arrange(w-62)+(row.Connection?2:7);
                } else { c.SetBounds(31,y,w-62,c.Height);y+=c.Height; }
            }
            page.SetBounds(x,-scrollY,w,y+12);page.ResumeLayout();
            ScrollTo(scrollY);
        }
        void Reveal(int top,int bottom) {
            if(top<scrollY||bottom-top>=view.Height) ScrollTo(top-6);
            else if(bottom>scrollY+view.Height) ScrollTo(bottom-view.Height+6);
        }
        void KeyboardFocus(Control parent) {
            foreach(Control child in parent.Controls) {
                Control c=child;
                if(c.TabStop) c.Enter+=delegate {
                    if(ready&&Control.MouseButtons==MouseButtons.None) {
                        int top=page.PointToClient(c.PointToScreen(Point.Empty)).Y;
                        Reveal(top,top+c.Height);
                    }
                };
                KeyboardFocus(c);
            }
        }
        protected override void OnMouseWheel(MouseEventArgs e) {
            ScrollTo(scrollY-e.Delta);base.OnMouseWheel(e);
        }
        protected override bool ProcessCmdKey(ref Message msg,Keys key) {
            if(ready&&(key==Keys.PageDown||key==Keys.PageUp||key==(Keys.Control|Keys.Home)||key==(Keys.Control|Keys.End))&&!hackingFactor.DroppedDown) {
                ScrollTo(key==Keys.PageDown?scrollY+view.Height-62:key==Keys.PageUp?scrollY-view.Height+62:key==(Keys.Control|Keys.Home)?0:page.Height);
                return true;
            }
            return base.ProcessCmdKey(ref msg,key);
        }
        void AddBlock(Control c) { blocks.Add(c); page.Controls.Add(c); }
        Heading Group(string name) { var h=new Heading(name);AddBlock(h);return h; }
        void Nav(string name,Control anchor) {
            var b=new NavButton {Text=name,AnchorRow=anchor};links.Add(b);footer.Controls.Add(b);
            b.Click+=delegate {
                ScrollTo(b==links[0]?0:anchor.Top-6);
                jump=b; ScrollTo(scrollY);
            };
        }
        Fold AddRow(string key,string title) {
            var row=new Fold(key,title); rows.Add(key,row); AddBlock(row);
            var h=row.Head;
            h.Click+=delegate {
                h.Open=!h.Open;row.Body.Visible=h.Open;
                if(!h.Open&&key=="time") DismissTimingReview();
                h.AccessibleName=title+" details, "+(h.Open?"expanded":"collapsed");
                h.Invalidate();row.Invalidate();ArrangePage();
                if(h.Open) Reveal(row.Top,row.Bottom);
            };
            return row;
        }
        static void EndControl(Fold row,Control c) {
            row.End=c;row.Controls.Add(c);row.Body.BringToFront();
            row.Head.TabIndex=0;c.TabIndex=1;row.Body.TabIndex=2;
        }
        Button Power(Fold row,Action click,bool enabled=false) {
            var b=new ToggleButton { Text=row.Head.Text+": OFF",Enabled=enabled,Size=new Size(66,46) };
            b.Click+=delegate { click();RefreshRows(); };
            EndControl(row,b);return b;
        }
        Label Detail(Fold row,string text,bool bright=false) {
            var l=new Label {Text=text,ForeColor=bright?White:Dim,UseMnemonic=false,Font=bright?NormalFace:SmallFace,AutoSize=false};
            l.TextChanged+=delegate { if(row.Head.Open) layoutPending=true; };
            row.Body.Controls.Add(l);return l;
        }
        static Button Action(Control p,string text,int width,Action click,int x=0) {
            var b=new PaintedButton {Text=text,Width=width,Height=34,Left=x,Font=SmallFace};
            b.Click+=delegate {click();};p.Controls.Add(b);return b;
        }
        static Panel LinePanel(Fold row) {
            var p=new Surface {Height=36,Width=540};row.Body.Controls.Add(p);return p;
        }
        void ShutDownModes(bool detach) {
            string why=detach?"manual disconnect":"all off";
            StopRecording(why);
            if(discoveryOn) ToggleDiscovery();
            CancelRecovery(why);autoRecovery.Checked=false;
            Disarm();ClearAmmo();ClearHacking(why);ClearSecurity(why);
            if(detach) game.Dispose();
            ResetSnapshot();
            if(detach) { state.Text="Disconnected";state.ForeColor=Muted; }
            note.Text="All toggles OFF. If cleanup was unverified, restart BioShock before rearming.";
            RefreshRows();
        }
        void BuildConnection() {
            connection=AddRow("connection","Connection");
            var bar=new Surface {Size=new Size(125,34)};
            EndControl(connection,bar);
            connect=Action(bar,"Connect",116,delegate {Attach();RefreshRows();if(!game.Connected&&!connection.Head.Open) connection.Head.PerformClick();});
            connect.BackColor=Accent;
            scanAmmo=Action(bar,"Find Inventory",123,delegate {if(pendingInventory!=null) StopWait("manual stop");else FindAmmo();RefreshRows();});
            scanAmmo.Enabled=false;
            allOff=Action(bar,"All off",79,delegate {ShutDownModes(false);},131);
            allOff.AccessibleDescription="Stop all modes, recording and recovery. Clears inventory scan.";
            var line=LinePanel(connection);
            var refresh=Action(line,"Connect / Refresh",150,delegate {Attach();RefreshRows();});
            disconnect=Action(line,"Disconnect",116,delegate {ShutDownModes(true);},160);
            refresh.AccessibleDescription="Stop active modes and reconnect";
            Detail(connection,"Pause before finding inventory. Refresh stops active modes. All off also clears the inventory scan.");
            state=Detail(connection,"Disconnected",true);
            addressText=Detail(connection,"Pointer address: —");
            note=Detail(connection,"Load a separate save and check your in-game values before enabling.");
        }
        void Currency(bool isAdam) {
            string name=isAdam?"ADAM":"Money";
            var row=AddRow(isAdam?"adam":"money","Unlimited "+name);
            var amount=Detail(row,isAdam?"Current ADAM: —":"Current money: —",true);
            var line=LinePanel(row);
            line.Controls.Add(new Label {Text=isAdam?"ADAM target (0–3,360)":"Money target ($0–500)",Bounds=new Rectangle(0,0,174,34),TextAlign=ContentAlignment.MiddleLeft,ForeColor=Dim});
            var input=new NumericUpDown {AccessibleName=name+" target",Left=176,Top=5,Width=98,Maximum=isAdam?Game.AdamWriteLimit:500,Value=100,BackColor=Bg,ForeColor=White,BorderStyle=BorderStyle.FixedSingle};
            line.Controls.Add(input);
            var set=Action(line,"Set "+name,115,delegate {if(isAdam) ApplyAdam(false);else Apply();RefreshRows();},290);
            set.Enabled=false;
            Detail(row,"Set immediately replaces your balance, even if the target is lower. Unlimited keeps higher balances.");
            if(isAdam) {
                adamValues=amount;adamTarget=input;adamApply=set;
                adamToggle=Power(row,delegate {LogUserToggle("ADAM",delegate{return adamArmed;},delegate{ApplyAdam(true);});});
                adamStatus=Detail(row,"Verify ADAM before enabling.");
            } else {
                money=amount;target=input;apply=set;
                toggle=Power(row,delegate {LogUserToggle("Money",delegate{return armed;},delegate{Toggle();});});
                var result=Detail(row,note.Text);
                note.TextChanged+=delegate {result.Text=note.Text;};
            }
        }
        void BuildCampaign() {
            campaign=Group("Campaign controls");Nav("Player",campaign);
            var hp=AddRow("health","Unlimited Health");
            healthToggle=Power(hp,delegate {LogUserToggle("Health",delegate{return healthArmed;},ToggleHealth);});
            healthValues=Detail(hp,"Current Health: — / —",true);
            healthStatus=Detail(hp,"Restores a living player to verified capacity. Check health before enabling.");
            var energy=AddRow("eve","Unlimited EVE");
            eveToggle=Power(energy,delegate {LogUserToggle("EVE",delegate{return eveArmed;},ToggleEve);});
            eveValues=Detail(energy,"Current EVE: — / —",true);
            eveStatus=Detail(energy,"Load a test save and verify EVE before enabling.");
            Currency(false); Currency(true);Nav("Resources",rows["money"]);
            var a=AddRow("ammo","Unlimited Ammo");
            allAmmoToggle=Power(a,delegate {LogUserToggle("All Weapon Ammo",AnyWeaponAmmo,ToggleAllAmmo);});
            allAmmoStatus=Detail(a,"Pause BioShock and use Find Inventory after connecting.");
            Detail(a,"New ammo types join automatically. Keep at least two rounds to start replenishing. Enable No Reload separately to refill the magazine.");
            var search=Action(a.Body,"Find Inventory",145,delegate {scanAmmo.PerformClick();});
            search.Enabled=scanAmmo.Enabled;
            scanAmmo.EnabledChanged+=delegate {search.Enabled=scanAmmo.Enabled;};
            scanAmmo.TextChanged+=delegate {search.Text=scanAmmo.Text;};
            ammoValues=Detail(a,"Pistol: —",true);machineValues=Detail(a,"Machine Gun: —",true);
            shotgunValues=Detail(a,"Shotgun: —",true);launcherValues=Detail(a,"Launcher: —",true);
            chemicalValues=Detail(a,"Chemical: —",true);crossbowValues=Detail(a,"Crossbow: —",true);
            // Retain the legacy per-weapon state without adding independent switches.
            ammoToggle=HiddenButton(a);machineToggle=HiddenButton(a);shotgunToggle=HiddenButton(a);
            launcherToggle=HiddenButton(a);chemicalToggle=HiddenButton(a);crossbowToggle=HiddenButton(a);
            ammoStatus=HiddenLabel(a);machineStatus=HiddenLabel(a);shotgunStatus=HiddenLabel(a);
            launcherStatus=HiddenLabel(a);chemicalStatus=HiddenLabel(a);crossbowStatus=HiddenLabel(a);
            BuildNoReload();Nav("Inventory",a);
            AddBlock(new Label {Text="Turn off before loading another save. Changes can persist in autosaves and Steam Cloud.",Font=SmallFace,ForeColor=Dim,BackColor=Bg,Height=32,TextAlign=ContentAlignment.MiddleLeft});
            Group("Inventory");
            var craft=AddRow("craft","Unlimited Crafting Materials");
            craftToggle=Power(craft,delegate {LogUserToggle("Crafting Materials",delegate{return craftArmed;},delegate { ToggleSupplement(true); });});
            craftValues=Detail(craft,"Find Inventory to display materials.",true);
            craftStatus=Detail(craft,"Owned materials only. Quest components remain read-only.");
            Detail(craft,"Restores ordinary materials you own to at least 10. Empty stacks and quest items stay unchanged.");
            var film=AddRow("film","Unlimited Camera Film");
            filmToggle=Power(film,delegate {LogUserToggle("Camera Film",delegate{return filmArmed;},ToggleFilm);});
            filmValues=Detail(film,"Camera Film: —",true);filmStatus=Detail(film,"Pause game before using Find Inventory.");
            var tool=AddRow("tool","Unlimited Auto-Hack Tools");
            toolToggle=Power(tool,delegate {LogUserToggle("Auto-Hack Tools",delegate{return toolArmed;},ToggleTool);});
            toolValues=Detail(tool,"Auto-Hack Tools: —",true);toolStatus=Detail(tool,"Pause game before using Find Inventory.");
            Detail(tool,"Maintains at least two tools when you already own one. Wait for replenishment between hacks.");
            Nav("Research",Group("Research"));
            var research=AddRow("research","Instant Maximum Research");
            researchToggle=Power(research,delegate {LogUserToggle("Research",delegate{return researchArmed;},ToggleResearch);});
            researchStatus=Detail(research,"Load a test save. Enable before taking a photo.");
            Detail(research,"Enable before taking a photo. Leave the grade screen open for at least two seconds.");
            BuildResearchProgress(research);
        }
        void BuildHacking() {
            Nav("Hacking",Group("Hacking & security"));
            var hack=AddRow("time","Unlimited Hacking Time");
            hackingToggle=Power(hack,delegate {LogUserToggle("Hacking Time",delegate{return game.HackingRequested;},ToggleHacking);});
            hackingStatus=Detail(hack,"Enable before opening a hack menu. Wait until ready before starting.");
            useSavedTiming=Action(hack.Body,"Use saved 20x timing",180,UseSavedTiming);
            useSavedTiming.Visible=false;
            var line=LinePanel(hack);
            line.Controls.Add(new Label {Text="Delay multiplier",Bounds=new Rectangle(0,0,125,34),TextAlign=ContentAlignment.MiddleLeft,ForeColor=Dim});
            hackingFactor=new ComboBox {AccessibleName="Delay multiplier",Left=130,Top=4,Width=83,DropDownStyle=ComboBoxStyle.DropDownList,BackColor=Bg,ForeColor=White,FlatStyle=FlatStyle.Flat};
            hackingFactor.Items.AddRange(new object[]{"5x","20x","100x"});hackingFactor.SelectedIndex=1;line.Controls.Add(hackingFactor);
            hackingFactor.SelectedIndexChanged+=delegate { DismissTimingReview(); RefreshRows(); };
            Action(line,"Test ready",110,delegate {MachineSound(false,true,"preview");},230);
            Action(line,"Test warning",125,delegate {MachineSound(true,true,"preview");},352);
            machineSound=new OptionSwitch {Text="Timing sounds     2 rising = ready     1 low = check trainer",Checked=true};
            machineSound.CheckedChanged+=delegate {Game.LogSound("SETTING | "+(machineSound.Checked?"ON":"OFF"));};
            hack.Body.Controls.Add(machineSound);
            BuildFlowGrid(hack);
            var security=AddRow("alarm","Disable Security Alarms");
            securityToggle=Power(security,delegate {LogUserToggle("Security Alarms",delegate{return game.SecurityEnabled;},ToggleSecurity);});
            securityStatus=Detail(security,"Verified build only. Friendly security preserved in trials.");
            Detail(security,"A short alarm sound may still play. Scripted events may behave differently. Turn off before changing saves.");
        }
        void BuildTools() {
            var diagnostics=Group("Session & diagnostics");
            Nav("Logs",diagnostics);
            viewLogs=Action(diagnostics,"View logs",116,delegate {ShowLog(LogKind.Inventory);});
            viewLogs.AccessibleDescription="Read the trainer's local diagnostic logs. No game connection required.";
            diagnostics.Resize+=delegate {viewLogs.Location=new Point(Math.Max(0,diagnostics.Width-viewLogs.Width),7);};
            var recorder=AddRow("record","Session Recorder");
            Detail(recorder,"BioShock window while focused, Xbox buttons and Slow Flow events. No audio. Local ZIP.");
            var line=LinePanel(recorder);
            recordButton=Action(line,"Start Recording",159,delegate { ToggleRecording();RefreshRows(); });
            recordButton.Enabled=false;
            Action(line,"Open Recordings",163,delegate {
                try {
                    Directory.CreateDirectory(RecordingSession.Folder);
                    Process.Start(new ProcessStartInfo(RecordingSession.Folder){UseShellExecute=true});
                } catch(Exception ex) {recordStatus.Text="Could not open Recordings. "+ex.Message;}
            },170);
            recordFlow=Detail(recorder,"");recordFlow.AccessibleName="Slow Flow status for this recording";
            recordStatus=Detail(recorder,"Connect to BioShock, start recording and return to the game.");baseTitle=Text;
            var resume=AddRow("resume","Level Recovery");
            autoRecovery=new OptionSwitch {Text="Resume active toggles after level change",AccessibleName="Resume active toggles after level change",Width=60};
            EndControl(resume,autoRecovery);
            autoRecovery.AccessibleDescription="Turn off before loading another save.";
            Detail(resume,"Resume active toggles after a level change (alpha). Turn off before loading a different save.");
            recoveryStatus=Detail(resume,"Off by default. Enable before transition.");
            autoRecovery.CheckedChanged+=delegate {
                if(!autoRecovery.Checked) { healthWindow.Clear(); eveWindow.Clear(); CancelRecovery("user cancelled"); recoveryStatus.Text="Automatic recovery OFF. Current active toggles unchanged unless recovery was pending."; return; }
                if(!game.Connected||game.VerifiedBuild!="27327739") {autoRecovery.Checked=false;note.Text=recoveryStatus.Text="Connect to verified build 27327739 first.";return;}
                recoveryStatus.Text="ON for this connection. Same-process save reloads can also trigger recovery. Turn off before changing saves.";
                InventoryLog.Add("RECOVERY CONSENT ON | PID="+game.DiscoveryProcessId);
            };
            var discovery=AddRow("discovery","Discovery");
            discoveryToggle=Power(discovery,delegate {LogUserToggle("Discovery",delegate{return discoveryOn;},ToggleDiscovery);},true);
            discoveryStatus=Detail(discovery,"Read-only inventory monitoring. Use Find Inventory to record new items.");
            viewDiscovery=Action(discovery.Body,"Open Discovery Log",174,delegate {ShowLog(LogKind.Discovery);});
            Detail(discovery,"Log note");
            discoveryNote=new TextBox {AccessibleName="Log note",MaxLength=180,BackColor=Bg,ForeColor=White,BorderStyle=BorderStyle.FixedSingle};
            discovery.Body.Controls.Add(discoveryNote);
            Action(discovery.Body,"Log Note",110,delegate {MarkDiscovery();});
            var feedback=Detail(discovery,note.Text);note.TextChanged+=delegate {feedback.Text=note.Text;};
        }
        static string Reading(Label label) {
            string value=label.Text.Substring(label.Text.IndexOf(':')+1).Trim();
            int i=value.IndexOf("    Target:");
            return value.StartsWith("—")?"—":i<0?value:value.Substring(0,i);
        }
        void RefreshRows() {
            if(!ready)return;
            ShowConnection(game.Connected,game.VerifiedBuild);
            ShowReadings();
            if(layoutPending) ArrangePage();
        }
        void ShowConnection(bool linked,string build) {
            string displayBuild=linked?build:"27327739";
            if(page.Build!=displayBuild) {page.Build=displayBuild;page.Invalidate();}
            disconnect.Enabled=linked;
            autoRecovery.Enabled=linked&&build=="27327739";
            discoveryToggle.Enabled=linked&&build=="27327739";
            var bar=connection.End;
            int width=linked?216:122;
            if(bar.Width!=width) { bar.Width=width;layoutPending=true; }
            connect.Visible=!linked; scanAmmo.Visible=allOff.Visible=linked;
            var h=connection.Head;
            string status=linked?"Connected   /   Build matched":state.Text.StartsWith("Connection unavailable")?"Connection unavailable":"Disconnected";
            string hint=recovery!=null?recoveryStatus.Text:pendingInventory!=null?addressText.Text:note.Text;
            if(h.Text!=status||h.Hint!=hint) { h.Text=status;h.Hint=hint;h.Invalidate(); }
            h.ShowValue(linked?"Connected":"Disconnected",status=="Connection unavailable");
            h.AccessibleDescription=status+"  "+hint;
        }
        void ShowReadings() {
            int count=0;
            foreach(Button button in powers) if(button.BackColor==Accent) count++;
            string total=count+" / "+powers.Length+" active";
            if(campaign.Count!=total) {campaign.Count=total;campaign.Invalidate();}
            rows["health"].Head.ShowValue(Reading(healthValues));
            rows["eve"].Head.ShowValue(Reading(eveValues));
            rows["money"].Head.ShowValue(Reading(money));
            rows["adam"].Head.ShowValue(Reading(adamValues));
            int mask=AmmoProgression.Types(ammo,1),types=0;
            while(mask!=0){types+=mask&1;mask>>=1;}
            string qty=ammo==null?"—":types+" / 18 types";
            if(allAmmoToggle.Text.Contains("PARTIAL")) qty=allAmmoToggle.Text.Substring(allAmmoToggle.Text.IndexOf('(')+1).TrimEnd(')')+" active";
            rows["ammo"].Head.ShowValue(qty,allAmmoStatus.Text.Contains("failed"));
            int materials=0;
            if(ammo!=null) foreach(int k in CraftItems) if(ammo.Extra[k]!=0&&ammo.ExtraQty[k]>0) materials++;
            rows["craft"].Head.ShowValue(ammo==null?"—":materials+" / 9 types");
            rows["film"].Head.ShowValue(Reading(filmValues));
            rows["tool"].Head.ShowValue(Reading(toolValues));
            rows["research"].Head.ShowValue(progressLast==null?"—":researchProgressStatus.Text.Split('•')[0].Trim());
            bool held=game.HackingSuspended||game.FlowActivity=="Check timing";
            rows["time"].Head.ShowValue(game.HackingSuspended?"Suspended":held?"Check timing":(game.HackingEnabled?"Ready  ·  ":"")+hackingFactor.Text,held);
            rows["record"].Head.ShowValue(recording==null?"":"Recording",recording!=null);
            rows["resume"].Head.ShowValue(recovery==null?"Alpha":"Recovering",recovery!=null);
            rows["health"].Head.Report(healthStatus);
            rows["eve"].Head.Report(eveStatus);
            rows["adam"].Head.Report(adamStatus);
            rows["ammo"].Head.Report(allAmmoStatus);
            rows["reload"].Head.Report(reloadStatus);
            rows["craft"].Head.Report(craftStatus);
            rows["film"].Head.Report(filmStatus);
            rows["tool"].Head.Report(toolStatus);
            rows["research"].Head.Report(researchStatus);
            rows["alarm"].Head.Report(securityStatus);
            rows["time"].Head.Report(hackingStatus);
            rows["record"].Head.Report(recordStatus);
            rows["discovery"].Head.Report(discoveryStatus);
            rows["resume"].Head.Report(recoveryStatus);
        }
        public TrainerForm() {
            Text="Legacy Trainer  /  BioShock: Legacy Edition  "+Program.VersionLabel;
            Font=NormalFace;BackColor=Bg;ForeColor=White;AutoScaleMode=AutoScaleMode.None;
            StartPosition=FormStartPosition.CenterScreen;MinimumSize=new Size(636,492);
            ClientSize=new Size(686,Math.Min(767,Screen.PrimaryScreen.WorkingArea.Height-70));
            Controls.Add(view);view.Controls.Add(page);Controls.Add(rail);rail.BringToFront();Controls.Add(footer);
            rail.MovePage=ScrollTo;
            BuildConnection();BuildCampaign();BuildHacking();BuildTools();
            powers=new[]{healthToggle,eveToggle,toggle,adamToggle,allAmmoToggle,reloadToggle,craftToggle,filmToggle,toolToggle,researchToggle,hackingToggle,securityToggle};
            KeyboardFocus(page);
            ready=true;ArrangePage();RefreshRows();
            Resize+=delegate {if(WindowState!=FormWindowState.Minimized) ArrangePage();};
            StartUpdates();timer.Tick+=delegate {RefreshRows();};
        }
    }
}
