using System;
using System.IO;
using System.Runtime.InteropServices;

namespace LegacyTrainer {
    // ABI for the Windows x64 interfaces used on the recorder's MTA worker.
    // All returned COM references are owned. No injected code or display capture.
    internal static class VideoNative {
        internal static void Check(int hr) { if(hr<0) Marshal.ThrowExceptionForHR(hr); }
        internal static T Method<T>(IntPtr p,int index) where T:class {
            if(p==IntPtr.Zero) throw new InvalidOperationException("Empty Windows video interface");
            IntPtr fn=Marshal.ReadIntPtr(Marshal.ReadIntPtr(p),index*IntPtr.Size);
            return (T)(object)Marshal.GetDelegateForFunctionPointer(fn,typeof(T));
        }
        internal delegate int Call(IntPtr self);
        internal delegate int GetPtr(IntPtr self,out IntPtr value);
        internal delegate int GetById(IntPtr self,ref Guid iid,out IntPtr value);
        internal static IntPtr As(IntPtr p,string iid) {
            Guid id=new Guid(iid); IntPtr result;
            Check(Marshal.QueryInterface(p,ref id,out result)); return result;
        }
        internal static void Free(ref IntPtr p) {
            if(p==IntPtr.Zero) return;
            IntPtr old=p; p=IntPtr.Zero; Marshal.Release(old);
        }
        internal static void Close(ref IntPtr p) {
            if(p==IntPtr.Zero) return;
            IntPtr c=IntPtr.Zero;
            try { c=As(p,"30d5a829-7fa4-4026-83bb-d75bae4ea99e"); Method<Call>(c,6)(c); }
            catch(COMException) {}
            finally { Free(ref c); Free(ref p); }
        }
        [DefaultDllImportSearchPaths(DllImportSearchPath.System32)]
        [DllImport("combase.dll",ExactSpelling=true)] internal static extern int RoInitialize(int type);
        [DefaultDllImportSearchPaths(DllImportSearchPath.System32)]
        [DllImport("combase.dll",ExactSpelling=true)] internal static extern void RoUninitialize();
        [DefaultDllImportSearchPaths(DllImportSearchPath.System32)]
        [DllImport("combase.dll",ExactSpelling=true,CharSet=CharSet.Unicode)] static extern int WindowsCreateString(string text,int length,out IntPtr value);
        [DefaultDllImportSearchPaths(DllImportSearchPath.System32)]
        [DllImport("combase.dll",ExactSpelling=true)] static extern int WindowsDeleteString(IntPtr value);
        [DefaultDllImportSearchPaths(DllImportSearchPath.System32)]
        [DllImport("combase.dll",ExactSpelling=true)] static extern int RoGetActivationFactory(IntPtr name,ref Guid iid,out IntPtr value);
        internal static IntPtr Factory(string name,string iid) {
            IntPtr h,ptr; Guid id=new Guid(iid);
            Check(WindowsCreateString(name,name.Length,out h));
            try { Check(RoGetActivationFactory(h,ref id,out ptr)); return ptr; }
            finally { WindowsDeleteString(h); }
        }
    }

    // Windows.Graphics.Capture, CreateForWindow and the free-threaded frame pool.
    internal sealed class GameWindowVideo : IDisposable {
        [DefaultDllImportSearchPaths(DllImportSearchPath.System32)]
        [DllImport("d3d11.dll",ExactSpelling=true)]
        static extern int D3D11CreateDevice(IntPtr adapter,int type,IntPtr software,int flags,IntPtr levels,int count,int sdk,out IntPtr device,out int level,out IntPtr context);
        [DefaultDllImportSearchPaths(DllImportSearchPath.System32)]
        [DllImport("d3d11.dll",ExactSpelling=true)]
        static extern int CreateDirect3D11DeviceFromDXGIDevice(IntPtr dxgi,out IntPtr result);
        [StructLayout(LayoutKind.Sequential)] internal struct Extent { public int W,H; }
        [StructLayout(LayoutKind.Sequential)] internal struct Texture {
            public int W,H,Mips,Array,Format,Samples,Quality,Usage,Bind,Cpu,Misc;
        }
        [StructLayout(LayoutKind.Sequential)] internal struct Mapping { public IntPtr Data; public int Pitch,Depth; }
        delegate int CreateItem(IntPtr self,IntPtr hwnd,ref Guid iid,out IntPtr item);
        delegate int GetSize(IntPtr self,out Extent size);
        delegate int MakePool(IntPtr self,IntPtr device,int format,int count,Extent size,out IntPtr pool);
        delegate int MakeSession(IntPtr self,IntPtr item,out IntPtr session);
        delegate int GetClock(IntPtr self,out long qpc100ns);
        delegate void GetDesc(IntPtr self,out Texture desc);
        delegate int NewTexture(IntPtr self,ref Texture desc,IntPtr init,out IntPtr result);
        delegate void CopyResource(IntPtr self,IntPtr dest,IntPtr source);
        delegate int MapRead(IntPtr self,IntPtr resource,int sub,int kind,int flags,out Mapping result);
        delegate void Unmap(IntPtr self,IntPtr resource,int sub);
        IntPtr device,context,winDevice,item,pool,session,stage;
        Extent size;
        internal IntPtr Target { get; private set; }
        internal void Open(IntPtr hwnd) {
            if(hwnd==IntPtr.Zero) throw new ArgumentException("Missing BioShock window");
            Target=hwnd;
            IntPtr dxgi=IntPtr.Zero,factory=IntPtr.Zero,inspectable=IntPtr.Zero;
            try {
                int level;
                VideoNative.Check(D3D11CreateDevice(IntPtr.Zero,1,IntPtr.Zero,32,IntPtr.Zero,0,7,out device,out level,out context));
                dxgi=VideoNative.As(device,"54ec77fa-1377-44e6-8c32-88fd5f44c84c");
                VideoNative.Check(CreateDirect3D11DeviceFromDXGIDevice(dxgi,out inspectable));
                winDevice=VideoNative.As(inspectable,"a37624ab-8d5f-4650-9d3e-9eae3d9bc670");
                factory=VideoNative.Factory("Windows.Graphics.Capture.GraphicsCaptureItem","3628e81b-3cac-4c60-b7f4-23ce0e0c3356");
                Guid iid=new Guid("79c3f95b-31f7-4ec2-a464-632ef5d30760");
                VideoNative.Check(VideoNative.Method<CreateItem>(factory,3)(factory,hwnd,ref iid,out item));
                VideoNative.Check(VideoNative.Method<GetSize>(item,7)(item,out size));
                if(size.W<1||size.H<1||size.W>16384||size.H>16384) throw new InvalidDataException("Invalid game dimensions");
                VideoNative.Free(ref factory);
                factory=VideoNative.Factory("Windows.Graphics.Capture.Direct3D11CaptureFramePool","589b103f-6bbc-5df5-a991-02e28b3b66d5");
                VideoNative.Check(VideoNative.Method<MakePool>(factory,6)(factory,winDevice,87,2,size,out pool));
                VideoNative.Check(VideoNative.Method<MakeSession>(pool,10)(pool,item,out session));
                VideoNative.Check(VideoNative.Method<VideoNative.Call>(session,6)(session));
            } finally { VideoNative.Free(ref factory); VideoNative.Free(ref inspectable); VideoNative.Free(ref dxgi); }
        }
        internal enum Grab { Empty, Resize, Image }
        internal Grab Read(VideoCanvas target,out long time100ns) {
            time100ns=0;
            IntPtr frame=IntPtr.Zero,surface=IntPtr.Zero,access=IntPtr.Zero,texture=IntPtr.Zero;
            try {
                // Drain older queued frames before fetching the texture. Keep work bounded even at high refresh rates.
                for(int i=0;i<3;i++) {
                    IntPtr next;
                    VideoNative.Check(VideoNative.Method<VideoNative.GetPtr>(pool,7)(pool,out next));
                    if(next==IntPtr.Zero) break;
                    VideoNative.Close(ref frame); frame=next;
                }
                if(frame==IntPtr.Zero) return Grab.Empty;
                Extent content;
                VideoNative.Check(VideoNative.Method<GetSize>(frame,8)(frame,out content));
                if(content.W!=size.W||content.H!=size.H) return Grab.Resize;
                VideoNative.Check(VideoNative.Method<GetClock>(frame,7)(frame,out time100ns));
                VideoNative.Check(VideoNative.Method<VideoNative.GetPtr>(frame,6)(frame,out surface));
                access=VideoNative.As(surface,"a9b3d012-3df2-4ee3-b8d1-8695f457d3c1");
                Guid id=new Guid("6f15aaf2-d208-4e89-9ab4-489535d34f9c");
                VideoNative.Check(VideoNative.Method<VideoNative.GetById>(access,3)(access,ref id,out texture));
                Texture desc; VideoNative.Method<GetDesc>(texture,10)(texture,out desc);
                if(desc.W!=size.W||desc.H!=size.H||desc.Format!=87||desc.Samples!=1) throw new InvalidDataException("Unexpected capture texture");
                if(stage==IntPtr.Zero) {
                    desc.Usage=3; desc.Bind=desc.Misc=0; desc.Cpu=0x20000;
                    VideoNative.Check(VideoNative.Method<NewTexture>(device,5)(device,ref desc,IntPtr.Zero,out stage));
                }
                VideoNative.Method<CopyResource>(context,47)(context,stage,texture);
                Mapping map;
                VideoNative.Check(VideoNative.Method<MapRead>(context,14)(context,stage,0,1,0,out map));
                try { target.Convert(map.Data,map.Pitch,desc.W,desc.H); }
                finally { VideoNative.Method<Unmap>(context,15)(context,stage,0); }
                return Grab.Image;
            } finally {
                VideoNative.Free(ref texture); VideoNative.Free(ref access);
                VideoNative.Free(ref surface); VideoNative.Close(ref frame);
            }
        }
        public void Dispose() {
            VideoNative.Close(ref session); VideoNative.Close(ref pool); VideoNative.Free(ref item);
            VideoNative.Free(ref stage); VideoNative.Close(ref winDevice);
            VideoNative.Free(ref context); VideoNative.Free(ref device); Target=IntPtr.Zero;
        }
    }

    // The Windows Media Foundation sink writer receives top-down NV12. One
    // stream only. Presentation times are absolute offsets from recorder start.
    internal sealed class Movie : IDisposable {
        [DefaultDllImportSearchPaths(DllImportSearchPath.System32)]
        [DllImport("mfplat.dll",ExactSpelling=true)] static extern int MFStartup(int version,int flags);
        [DefaultDllImportSearchPaths(DllImportSearchPath.System32)]
        [DllImport("mfplat.dll",ExactSpelling=true)] static extern int MFShutdown();
        [DefaultDllImportSearchPaths(DllImportSearchPath.System32)]
        [DllImport("mfplat.dll",ExactSpelling=true)] static extern int MFCreateMediaType(out IntPtr media);
        [DefaultDllImportSearchPaths(DllImportSearchPath.System32)]
        [DllImport("mfplat.dll",ExactSpelling=true)] static extern int MFCreateMemoryBuffer(int length,out IntPtr buffer);
        [DefaultDllImportSearchPaths(DllImportSearchPath.System32)]
        [DllImport("mfplat.dll",ExactSpelling=true)] static extern int MFCreateSample(out IntPtr sample);
        [DefaultDllImportSearchPaths(DllImportSearchPath.System32)]
        [DllImport("mfreadwrite.dll",ExactSpelling=true,CharSet=CharSet.Unicode)]
        static extern int MFCreateSinkWriterFromURL(string path,IntPtr stream,IntPtr attr,out IntPtr writer);
        delegate int PutGuid(IntPtr self,ref Guid key,ref Guid value);
        delegate int Put32(IntPtr self,ref Guid key,int value);
        delegate int Put64(IntPtr self,ref Guid key,long value);
        delegate int StreamAdd(IntPtr self,IntPtr format,out int stream);
        delegate int StreamIn(IntPtr self,int stream,IntPtr format,IntPtr options);
        delegate int StreamWrite(IntPtr self,int stream,IntPtr sample);
        delegate int BufferLock(IntPtr self,out IntPtr memory,out int capacity,out int used);
        delegate int Length(IntPtr self,int bytes);
        delegate int AddBuffer(IntPtr self,IntPtr buffer);
        delegate int Stamp(IntPtr self,long value);
        IntPtr writer;
        bool started,begun,hasSamples;
        int stream;
        static void SetId(IntPtr media,string key,string value) {
            Guid k=new Guid(key),v=new Guid(value); VideoNative.Check(VideoNative.Method<PutGuid>(media,24)(media,ref k,ref v));
        }
        static void Set(IntPtr media,string key,int value) {
            Guid k=new Guid(key); VideoNative.Check(VideoNative.Method<Put32>(media,21)(media,ref k,value));
        }
        static void Pair(IntPtr media,string key,int a,int b) {
            Guid k=new Guid(key); VideoNative.Check(VideoNative.Method<Put64>(media,22)(media,ref k,((long)a<<32)|(uint)b));
        }
        void Format(bool output) {
            IntPtr media;
            VideoNative.Check(MFCreateMediaType(out media));
            try {
                SetId(media,"48eba18e-f8c9-4687-bf11-0a74c9f96a8f","73646976-0000-0010-8000-00aa00389b71");
                SetId(media,"f7e34c9a-42e8-4714-b74b-cb29d72c35e5",output?"34363248-0000-0010-8000-00aa00389b71":"3231564e-0000-0010-8000-00aa00389b71");
                Set(media,"e2724bb8-e676-4806-b4b2-a8d6efb44ccd",2);
                Pair(media,"1652c33d-d6b2-4012-b834-72030849a37d",VideoCanvas.Width,VideoCanvas.Height);
                Pair(media,"c459a2e8-3d2c-4e44-b132-fee5156c7bb0",VideoCanvas.Fps,1);
                Pair(media,"c6376a1e-8d0a-4027-be45-6d9a0ad39bb6",1,1);
                if(output) {
                    Set(media,"20332624-fb0d-4d9e-bd0d-cbf6786c102e",2400000);
                    VideoNative.Check(VideoNative.Method<StreamAdd>(writer,3)(writer,media,out stream));
                } else {
                    Set(media,"644b4e48-1e02-4516-b0eb-c01ca9d49ac6",VideoCanvas.Width);
                    VideoNative.Check(VideoNative.Method<StreamIn>(writer,4)(writer,stream,media,IntPtr.Zero));
                }
            } finally { VideoNative.Free(ref media); }
        }
        internal void Start(string file) {
            VideoNative.Check(MFStartup(0x20070,0)); started=true;
            VideoNative.Check(MFCreateSinkWriterFromURL(file,IntPtr.Zero,IntPtr.Zero,out writer));
            Format(true); Format(false);
            VideoNative.Check(VideoNative.Method<VideoNative.Call>(writer,5)(writer)); begun=true; hasSamples=false;
        }
        internal void Write(byte[] pixels,long ms,long duration) {
            IntPtr buffer=IntPtr.Zero,sample=IntPtr.Zero;
            try {
                VideoNative.Check(MFCreateMemoryBuffer(pixels.Length,out buffer));
                IntPtr dst; int capacity,used;
                VideoNative.Check(VideoNative.Method<BufferLock>(buffer,3)(buffer,out dst,out capacity,out used));
                try {
                    if(capacity<pixels.Length) throw new InvalidDataException("Short media buffer");
                    Marshal.Copy(pixels,0,dst,pixels.Length);
                } finally { VideoNative.Check(VideoNative.Method<VideoNative.Call>(buffer,4)(buffer)); }
                VideoNative.Check(VideoNative.Method<Length>(buffer,6)(buffer,pixels.Length));
                VideoNative.Check(MFCreateSample(out sample));
                VideoNative.Check(VideoNative.Method<AddBuffer>(sample,42)(sample,buffer));
                VideoNative.Check(VideoNative.Method<Stamp>(sample,36)(sample,ms*10000L));
                VideoNative.Check(VideoNative.Method<Stamp>(sample,38)(sample,duration*10000L));
                VideoNative.Check(VideoNative.Method<StreamWrite>(writer,6)(writer,stream,sample));
                hasSamples=true;
            } finally { VideoNative.Free(ref sample); VideoNative.Free(ref buffer); }
        }
        internal void Finish() {
            if(!begun) return;
            begun=false;
            // An empty sink cannot finalize and would mask the capture error.
            if(!hasSamples) return;
            VideoNative.Check(VideoNative.Method<VideoNative.Call>(writer,11)(writer));
        }
        public void Dispose() {
            try { Finish(); }
            finally { VideoNative.Free(ref writer); if(started) { MFShutdown(); started=false; } }
        }
    }
    // Proportional fit into the picture area. The caption is part of the movie
    // only. All pixel conversion is bounded by the mapped pitch and dimensions.
    internal sealed class VideoCanvas {
        internal const int Width=1024, Picture=576, Height=608, Fps=20, Period=1000/Fps, Plane=Width*Height;
        internal readonly byte[] Pixels=new byte[Plane*3/2];
        readonly int[] xmap=new int[Width];
        int[] row=new int[0];
        internal bool HasLight { get; private set; }
        internal VideoCanvas() { Clear(); }
        internal void Clear() {
            for(int i=0;i<Plane;i++) Pixels[i]=16;
            for(int i=Plane;i<Pixels.Length;i++) Pixels[i]=128;
            HasLight=false;
        }
        internal void Convert(IntPtr data,int pitch,int w,int h) {
            if(data==IntPtr.Zero||w<=0||h<=0||w>16384||h>16384||pitch<w*4||pitch>Int32.MaxValue/h) throw new InvalidDataException("Invalid capture pitch");
            if(row.Length<w) row=new int[w];
            double scale=Math.Min((double)Width/w,(double)Picture/h);
            int dw=Math.Max(2,((int)(w*scale))&~1),dh=Math.Max(2,((int)(h*scale))&~1);
            int ox=((Width-dw)/2)&~1,oy=((Picture-dh)/2)&~1;
            if(dw!=Width||dh!=Picture) Clear();
            for(int x=0;x<dw;x++) xmap[x]=((2*x+1)*w)/(2*dw);
            int bright=0;
            for(int y=0;y<dh;y++) {
                int sy=((2*y+1)*h)/(2*dh);
                Marshal.Copy(IntPtr.Add(data,pitch*sy),row,0,w);
                int lum=(oy+y)*Width+ox,chroma=Plane+((oy+y)/2)*Width+ox;
                for(int x=0;x<dw;x++) {
                    int px=row[xmap[x]],b=px&255,g=(px>>8)&255,r=(px>>16)&255;
                    int l=16+((66*r+129*g+25*b+128)>>8);
                    if(l>32) bright++;
                    Pixels[lum+x]=(byte)l;
                    if(((x|y)&1)==0) {
                        Pixels[chroma+x]=(byte)(128+((-38*r-74*g+112*b+128)>>8));
                        Pixels[chroma+x+1]=(byte)(128+((112*r-94*g-18*b+128)>>8));
                    }
                }
            }
            HasLight=bright>dw*dh/1500;
        }
        // Compact 5x7 glyphs keep captions independent of Windows font scaling.
        const string Keys="0123456789ABCDEFGHIJKLMNOPQRSTUVWXYZ.:/-+_#";
        static readonly string[] Font={
          "3E5149453E","00427F4000","4261514946","2141454B31","1814127F10","2745454539","3C4A494930","0171090503","3649494936","064949291E",
          "7E1111117E","7F49494936","3E41414122","7F4141221C","7F49494941","7F09090901","3E4149497A","7F0808087F","00417F4100","2040413F01",
          "7F08142241","7F40404040","7F020C027F","7F0408107F","3E4141413E","7F09090906","3E4151215E","7F09192946","4649494931","01017F0101",
          "3F4040403F","1F2040201F","3F4038403F","6314081463","0708700807","6151494543","0060600000","0036360000","2010080402","0808080808",
          "08083E0808","4040404040","147F147F14"};
        static readonly byte[,] Glyphs=LoadGlyphs();
        static byte[,] LoadGlyphs() {
            var glyphs=new byte[128,5];
            for(int i=0;i<Keys.Length;i++) for(int x=0;x<5;x++) glyphs[Keys[i],x]=System.Convert.ToByte(Font[i].Substring(2*x,2),16);
            return glyphs;
        }
        void Draw(string text,int left,int max,byte lum) {
            if(text==null) return;
            text=text.ToUpperInvariant();
            for(int k=0;k<Math.Min(text.Length,max);k++) {
                int ch=text[k]; if(ch>127) continue;
                for(int x=0;x<5;x++) for(int y=0;y<7;y++) if((Glyphs[ch,x]&(1<<y))!=0) {
                    int pos=(Picture+9+2*y)*Width+left+k*12+2*x;
                    Pixels[pos]=Pixels[pos+1]=Pixels[pos+Width]=Pixels[pos+Width+1]=lum;
                }
            }
        }
        internal void Caption(long ms,string pad,string status) {
            for(int i=Width*Picture;i<Plane;i++) Pixels[i]=28;
            for(int i=Plane+Width*Picture/2;i<Pixels.Length;i+=2) { Pixels[i]=136; Pixels[i+1]=118; }
            Draw((ms/60000).ToString("00")+":"+((ms/1000)%60).ToString("00")+"."+(ms%1000).ToString("000"),12,9,235);
            Draw(pad,146,29,213); Draw(status,510,42,224);
        }
    }
}
