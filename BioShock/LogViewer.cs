using System;
using System.Drawing;
using System.IO;
using System.Text;
using System.Windows.Forms;

namespace LegacyTrainer {
    internal enum LogKind { Inventory, Discovery, Hacking, Security, Performance }

    // Only trainer-owned diagnostic names are selectable. No filename is taken from UI or log content.
    internal static class DiagnosticLogs {
        internal const int PageSize=32768;
        const int LookAhead=1024;
        internal static string PathFor(LogKind kind) {
            if(!Enum.IsDefined(typeof(LogKind),kind)) throw new ArgumentOutOfRangeException("kind");
            if(kind==LogKind.Inventory) return InventoryLog.LogPath;
            return Path.Combine(AppDomain.CurrentDomain.BaseDirectory,kind+"_Diagnostic.txt");
        }
        internal sealed class Page {
            internal long Size, Index, Count;
            internal string Content="";
        }

        // Page zero is the tail. A page boundary is a function of the same snapshot on
        // both sides, including when a line exceeds the look-ahead or a UTF-8 character straddles it.
        static long Boundary(Stream stream,long offset,long size) {
            if(offset<=0||offset>=size) return Math.Max(0,Math.Min(size,offset));
            stream.Position=offset-1;
            if(stream.ReadByte()==10) return offset;
            int limit=(int)Math.Min(LookAhead,size-offset);
            long aligned=offset;
            for(int i=0;i<limit;i++) {
                int b=stream.ReadByte();
                if(b<0) throw new EndOfStreamException();
                if(b==10) return offset+i+1;
                if(aligned==offset+i&&(b&0xC0)==0x80) aligned++;
            }
            return aligned;
        }
        internal static Page ReadPage(Stream stream,long index,long snapshot) {
            long length=stream.Length;
            if(snapshot<=0||length<snapshot) { snapshot=length; index=0; }
            if(snapshot==0) return new Page();
            long count=1+(snapshot-1)/PageSize;
            index=Math.Max(0,Math.Min(index,count-1));
            long end=snapshot-index*PageSize;
            long first=Boundary(stream,end-PageSize,snapshot);
            long last=Boundary(stream,end,snapshot);
            byte[] bytes=new byte[checked((int)(last-first))];
            stream.Position=first;
            for(int done=0;done<bytes.Length;) {
                int n=stream.Read(bytes,done,bytes.Length-done);
                if(n==0) throw new EndOfStreamException();
                done+=n;
            }
            string text=Encoding.UTF8.GetString(bytes);
            if(first==0&&text.Length>0&&text[0]=='\uFEFF') text=text.Substring(1);
            // The native Windows text control would stop displaying data at a NUL.
            return new Page { Index=index, Count=count, Size=snapshot, Content=text.Replace('\0','\uFFFD') };
        }
        internal static Page Read(LogKind kind,long index,long snapshot) {
            string path=PathFor(kind);
            var attributes=File.GetAttributes(path);
            if((attributes&(FileAttributes.ReparsePoint|FileAttributes.Directory|FileAttributes.Device))!=0)
                throw new UnauthorizedAccessException();
            using(var file=new FileStream(path,FileMode.Open,FileAccess.Read,FileShare.ReadWrite|FileShare.Delete))
                return ReadPage(file,index,snapshot);
        }
    }

    internal sealed partial class TrainerForm {
        Button viewLogs,viewDiscovery;
        LogViewer logViewer;
        void ShowLog(LogKind kind) {
            if(logViewer==null||logViewer.IsDisposed) {
                logViewer=new LogViewer();
                logViewer.FormClosed+=delegate {logViewer=null;};
                logViewer.Show(this);
            }
            if(logViewer.WindowState==FormWindowState.Minimized) logViewer.WindowState=FormWindowState.Normal;
            logViewer.SelectLog(kind);
            logViewer.Activate();
        }

        // A single owned, modeless window keeps the trainer controls and recovery timer available.
        sealed class LogViewer : Form {
            static readonly Font Mono=new Font("Consolas",10);
            static readonly Font Display=new Font("Segoe UI Semibold",18,FontStyle.Bold);
            readonly Label heading,identity,fileLabel,position,notice,searchLabel;
            internal readonly TextBox content,find;
            readonly Surface card;
            internal readonly Button earlier,later,latest,next,done;
            internal readonly Button[] kinds;
            internal LogKind Selected { get; private set; }
            DiagnosticLogs.Page pageData=new DiagnosticLogs.Page();
            static Label Caption(Control host,string caption,Font face,Color color) {
                var label=new Label {Text=caption,Font=face,ForeColor=color,BackColor=host.BackColor,
                    UseMnemonic=false,TextAlign=ContentAlignment.MiddleLeft,AutoEllipsis=true};
                host.Controls.Add(label);
                return label;
            }
            internal LogViewer() {
                Text="Legacy Trainer  /  Diagnostic logs  "+Program.VersionLabel;
                StartPosition=FormStartPosition.CenterParent;
                AutoScaleMode=AutoScaleMode.None;
                BackColor=Bg; ForeColor=White; Font=NormalFace;
                MinimumSize=new Size(650,450);
                var screen=Screen.FromPoint(Cursor.Position).WorkingArea;
                ClientSize=new Size(Math.Min(870,screen.Width-60),Math.Min(568,screen.Height-80));
                identity=Caption(this,"LEGACY TRAINER     /     "+Program.VersionLabel,SmallFace,Accent);
                heading=Caption(this,"Diagnostic logs",Display,White);
                latest=Action(this,"Refresh  (F5)",118,delegate {LoadPage(0,0);});
                latest.AccessibleDescription="Reload the latest entries in this log.";
                latest.BackColor=Accent;
                kinds=new Button[Enum.GetValues(typeof(LogKind)).Length];
                foreach(LogKind kind in Enum.GetValues(typeof(LogKind))) {
                    LogKind choice=kind;
                    kinds[(int)kind]=Action(this,kind.ToString(),112,delegate {SelectLog(choice);});
                }
                card=new Surface();
                Controls.Add(card);
                fileLabel=Caption(card,"",SmallFace,Dim);
                position=Caption(card,"",SmallFace,Accent);
                position.TextAlign=ContentAlignment.MiddleRight;
                content=new TextBox {AccessibleName="Read-only log text",ReadOnly=true,Multiline=true,
                    Font=Mono,BackColor=PanelColor,ForeColor=White,BorderStyle=BorderStyle.None,
                    ScrollBars=ScrollBars.Vertical,WordWrap=true,HideSelection=false,AllowDrop=false};
                card.Controls.Add(content);
                searchLabel=Caption(this,"Find on page",SmallFace,Dim);
                find=new TextBox {AccessibleName="Find on page",Font=NormalFace,BackColor=Tile,
                    ForeColor=White,BorderStyle=BorderStyle.FixedSingle,MaxLength=120};
                Controls.Add(find);
                next=Action(this,"Find next",88,FindNext);
                earlier=Action(this,"Older",75,delegate {LoadPage(pageData.Index+1,pageData.Size);});
                later=Action(this,"Newer",75,delegate {LoadPage(pageData.Index-1,pageData.Size);});
                done=Action(this,"Close",75,Close);
                notice=Caption(this,"",SmallFace,Dim);
                find.TextChanged+=delegate {next.Enabled=find.TextLength>0&&content.TextLength>0;ShowHint();};
                ArrangeViewer();
            }
            protected override void OnResize(EventArgs e) {
                base.OnResize(e);
                if(notice!=null&&WindowState!=FormWindowState.Minimized) ArrangeViewer();
            }
            void ArrangeViewer() {
                int w=ClientSize.Width-40,h=ClientSize.Height;
                identity.SetBounds(20,10,w-130,20);
                heading.SetBounds(18,30,w-130,38);
                latest.Location=new Point(w-98,23);
                int unit=(w+6)/kinds.Length;
                for(int i=0;i<kinds.Length;i++) kinds[i].SetBounds(20+unit*i,79,i==kinds.Length-1?w-unit*i:unit-6,34);
                card.SetBounds(20,125,w,Math.Max(85,h-212));
                fileLabel.SetBounds(14,5,w-220,27);
                position.SetBounds(w-205,5,191,27);
                content.SetBounds(14,39,w-24,card.Height-51);
                int y=h-73;
                searchLabel.SetBounds(20,y,86,34);
                find.SetBounds(108,y+5,w-452,25);
                next.Location=new Point(w-335,y);
                earlier.Location=new Point(w-221,y);
                later.Location=new Point(w-140,y);
                done.Location=new Point(w-55,y);
                notice.SetBounds(20,h-34,w,26);
            }
            internal void SelectLog(LogKind kind) {
                Selected=kind;
                for(int i=0;i<kinds.Length;i++) {
                    bool current=i==(int)kind;
                    kinds[i].BackColor=current?Accent:Bg;
                    kinds[i].AccessibleName=kinds[i].Text+(current?", selected":"");
                }
                find.Clear();
                LoadPage(0,0);
            }
            void ShowHint() {
                if(content.TextLength>0) {
                    notice.ForeColor=Dim;
                    notice.Text="Read only     •     Ctrl+F to find     •     Ctrl+C to copy selected text     •     Esc to close";
                }
            }
            void LoadPage(long index,long snapshot) {
                string name=Path.GetFileName(DiagnosticLogs.PathFor(Selected));
                fileLabel.Text=name+(name.StartsWith("LegacyTrainer_")?"  (temporary folder)":"");
                string issue=null;
                pageData=new DiagnosticLogs.Page();
                try { pageData=DiagnosticLogs.Read(Selected,index,snapshot); }
                catch(FileNotFoundException) { }
                catch(DirectoryNotFoundException) { }
                catch(UnauthorizedAccessException) {issue="Cannot open this log. Select a regular, readable trainer log.";}
                catch(IOException) {issue="Log unavailable or in use. Press F5 to try again.";}
                catch(System.Security.SecurityException) {issue="Windows denied access to this log.";}
                earlier.Enabled=pageData.Index+1<pageData.Count;
                later.Enabled=pageData.Index>0;
                content.Text=pageData.Content;
                next.Enabled=find.TextLength>0&&content.TextLength>0;
                if(content.TextLength==0) {
                    position.Text=issue==null?"No entries":"Unavailable";
                    notice.ForeColor=issue==null?Dim:Gold;
                    notice.Text=issue??(Selected==LogKind.Discovery?
                        "No entries yet. Enable Discovery and run Find Inventory, then refresh.":
                        "No entries yet. Press F5 after the trainer writes to this log.");
                    return;
                }
                position.Text=(pageData.Index==0?"Latest    •    ":"")+"Page "+(pageData.Count-pageData.Index)+" of "+pageData.Count;
                ShowHint();
                content.Select(pageData.Index==0?content.TextLength:0,0);
                content.ScrollToCaret();
            }
            internal void FindNext() {
                if(!next.Enabled) return;
                string query=find.Text, value=content.Text;
                int start=Math.Min(value.Length,content.SelectionStart+content.SelectionLength);
                int at=value.IndexOf(query,start,StringComparison.OrdinalIgnoreCase);
                if(at<0) at=value.IndexOf(query,StringComparison.OrdinalIgnoreCase);
                if(at<0) {notice.Text="No match on this page.";notice.ForeColor=Gold;return;}
                ShowHint();
                content.Select(at,query.Length);
                content.ScrollToCaret();
            }
            protected override bool ProcessCmdKey(ref Message msg,Keys key) {
                if(key==Keys.Escape) {Close();return true;}
                if(key==Keys.F5) {LoadPage(0,0);return true;}
                if(key==(Keys.Control|Keys.F)) {find.Focus();find.SelectAll();return true;}
                if(key==Keys.F3||(key==Keys.Enter&&find.Focused)) {FindNext();return true;}
                if(key==(Keys.Control|Keys.A)&&content.Focused) {content.SelectAll();return true;}
                return base.ProcessCmdKey(ref msg,key);
            }
        }
    }
}
