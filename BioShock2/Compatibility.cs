using System;
using System.IO;
using System.Runtime.InteropServices;
using System.Security.Cryptography;
using System.Security.Cryptography.X509Certificates;
using System.Text.RegularExpressions;

// Steam metadata is optional. It never grants or denies game access.
sealed class SteamRelease {
    public readonly string Build,Manifest;
    SteamRelease(string build,string manifest){Build=build;Manifest=manifest;}
    static readonly Regex entry=new Regex("^\"([^\"\\r\\n]+)\"(?:[ \\t]+\"([^\"\\r\\n]*)\")?$");
    static bool Is(DirectoryInfo folder,string name){
        return folder!=null && String.Equals(folder.Name,name,StringComparison.OrdinalIgnoreCase);
    }
    public static SteamRelease Read(string folder){
        try{
            var build=new DirectoryInfo(folder).Parent;
            if(!Is(build,"Build") || build.Parent==null)return null;
            var root=build.Parent;
            if(!Is(root.Parent,"common") || !Is(root.Parent.Parent,"steamapps"))return null;
            string acf=Path.Combine(root.Parent.Parent.FullName,"appmanifest_409720.acf");
            using(var file=File.OpenRead(acf)){
                if(file.Length>131072)return null;
                using(var input=new StreamReader(file)){
                    string[] sections=new string[12];
                    int depth=0;
                    string pending=null,app=null,install=null,id=null,manifest=null,line;
                    while((line=input.ReadLine())!=null){
                        line=line.Trim();
                        if(line.Length==0)continue;
                        if(line=="{"){
                            if(pending==null || depth==sections.Length)return null;
                            sections[depth++]=pending;pending=null;continue;
                        }
                        if(pending!=null)return null;
                        if(line=="}"){if(--depth<0)return null;continue;}
                        var pair=entry.Match(line);
                        if(!pair.Success)return null;
                        string key=pair.Groups[1].Value.ToLowerInvariant();
                        if(!pair.Groups[2].Success){pending=key;continue;}
                        if(depth<1 || sections[0]!="appstate")continue;
                        if(depth==1){
                            switch(key){
                                case "appid":if(app!=null)return null;app=pair.Groups[2].Value;break;
                                case "installdir":if(install!=null)return null;install=pair.Groups[2].Value;break;
                                case "buildid":if(id!=null)return null;id=pair.Groups[2].Value;break;
                            }
                        }else if(depth==3 && sections[1]=="installeddepots" && sections[2]=="409721" && key=="manifest"){
                            if(manifest!=null)return null;
                            manifest=pair.Groups[2].Value;
                        }
                    }
                    if(depth!=0 || pending!=null || app!="409720" ||
                       !String.Equals(root.Name,install,StringComparison.OrdinalIgnoreCase) ||
                       id==null || !Regex.IsMatch(id,@"^[1-9][0-9]{0,9}$"))return null;
                    if(manifest!=null && !Regex.IsMatch(manifest,@"^[1-9][0-9]{0,19}$"))manifest=null;
                    return new SteamRelease(id,manifest);
                }
            }
        }catch(Exception){return null;}
    }
}

// File compatibility is separate from authenticity. Both non-exact paths
// require Windows trust (cache only) AND the reference signing certificate.
static class SignedImage {
    // These are fixed file offsets from the tested 32-bit PE, not values
    // chosen by a candidate executable. The certificate must end at EOF.
    const int Certificate=35665408, Checksum=456, CertDirectory=520;
    const string ImageHash="95211FAF3FD8C9FEC4E89734B67C8BC3BF3EE2C73C2A51D1AD81406989B8FE83";
    const string SignerHash="3DF179CEEF3000B810C3E6BDD494E21E9F56B8B9015BD6511195357020FA0512";
    static string Hex(byte[] bytes){return BitConverter.ToString(bytes).Replace("-","");}
    static bool SameProgram(FileStream file){
        long size=file.Length-Certificate;
        if(size<8 || size>1048576 || size%8!=0)return false;
        var buffer=new byte[65536];
        file.Position=0;
        using(var sha=SHA256.Create()){
            int remaining=Certificate;
            while(remaining>0){
                int length=file.Read(buffer,0,Math.Min(buffer.Length,remaining));
                if(length==0)return false;
                if(remaining==Certificate){
                    if(length<1024 || BitConverter.ToUInt32(buffer,CertDirectory)!=Certificate ||
                       BitConverter.ToUInt32(buffer,CertDirectory+4)!=size)return false;
                    Array.Clear(buffer,Checksum,4);
                    Array.Clear(buffer,CertDirectory+4,4);
                }
                sha.TransformBlock(buffer,0,length,buffer,0);
                remaining-=length;
            }
            sha.TransformFinalBlock(buffer,0,0);
            if(Hex(sha.Hash)!=ImageHash)return false;
        }
        return file.Read(buffer,0,8)==8 && BitConverter.ToUInt32(buffer,0)==size &&
            BitConverter.ToUInt16(buffer,4)==0x200 && BitConverter.ToUInt16(buffer,6)==2;
    }
    [StructLayout(LayoutKind.Sequential)]
    struct FileInfo {
        public uint Size;
        public IntPtr Path,Handle,Subject;
    }
    [StructLayout(LayoutKind.Sequential)]
    struct TrustData {
        public uint Size;
        public IntPtr Policy,Sip;
        public uint UI,Revocation,Choice;
        public IntPtr File;
        public uint Action;
        public IntPtr State,URL;
        public uint Flags,Context;
        public IntPtr SignatureSettings;
    }
    [DllImport("wintrust.dll",ExactSpelling=true)]
    static extern int WinVerifyTrust(IntPtr window,ref Guid action,ref TrustData data);
    static bool Trusted(FileStream file){
        var action=new Guid("00AAC56B-CD44-11D0-8CC2-00C04FC295EE");
        const uint NoUI=2, FileChoice=1, CacheOnly=0x1000;
        var info=new FileInfo{Size=(uint)Marshal.SizeOf(typeof(FileInfo))};
        var data=new TrustData{Size=(uint)Marshal.SizeOf(typeof(TrustData)),UI=NoUI,Choice=FileChoice,Flags=CacheOnly};
        try{
            file.Position=0;
            info.Handle=file.SafeFileHandle.DangerousGetHandle();
            info.Path=Marshal.StringToHGlobalUni(file.Name);
            data.File=Marshal.AllocHGlobal((int)info.Size);
            Marshal.StructureToPtr(info,data.File,false);
            return WinVerifyTrust(new IntPtr(-1),ref action,ref data)==0;
        }finally{
            Marshal.FreeHGlobal(data.File);Marshal.FreeHGlobal(info.Path);
            GC.KeepAlive(file);
        }
    }
    internal static bool SamePublisher(FileStream file){
        try{
            if(!Trusted(file))return false;
            using(var signer=X509Certificate.CreateFromSignedFile(file.Name))
            using(var sha=SHA256.Create())
                return Hex(sha.ComputeHash(signer.GetRawCertData()))==SignerHash;
        }catch(Exception){return false;}
    }
    public static bool Matches(FileStream file){
        return SameProgram(file) && SamePublisher(file);
    }
}

// Fixed offsets from the reference PE32. Candidates cannot select the regions
// we check. Pin the entire section table, loader directories, image base, entry
// point and permissions. Only the COFF time, PE checksum and certificate
// directory may vary in the header. The latter is checked separately.
static class GameLayout {
    public const int MappedSize=40251392;
    const int Headers=1024, Resources=31446528, Relocs=33445376, End=35665408;
    const string HeaderHash="322FD98D164D53F1FC1BE3ACA9906FCDA8862925787C11670B02E652C3DBC50D";
    // All of .text, .rdata, .data, imports, TLS and CFG, including padding.
    const string ProgramHash="8E548931770365C62A2CF39B7863DA58A364CBE995D234B1F91C88E78BA17766";
    // All of .reloc and .2k. Only the read-only .rsrc payload and a bounded
    // non-mapped overlay before the certificate may differ outside the header.
    const string TailHash="AFBC28F14FB548CA9A87D1B2ED0C834FB5DE0F860E508E02457F37F4D1198943";
    static string Hex(byte[] b){return BitConverter.ToString(b).Replace("-","");}
    static bool Range(Stream file,int start,int end,string expected,byte[] buffer){
        file.Position=start;
        using(var sha=SHA256.Create()){
            while(start<end){
                int n=file.Read(buffer,0,Math.Min(end-start,buffer.Length));
                if(n<=0)return false;
                sha.TransformBlock(buffer,0,n,buffer,0);
                start+=n;
            }
            sha.TransformFinalBlock(buffer,0,0);
            return Hex(sha.Hash)==expected;
        }
    }
    // A structural match alone NEVER authorizes a connection.
    public static bool Matches(Stream file){
        if(file.Length<End+8 || file.Length>End+17*1024*1024)return false;
        file.Position=0;
        var buffer=new byte[65536];
        if(file.Read(buffer,0,Headers)!=Headers)return false;
        long certificate=BitConverter.ToUInt32(buffer,520);
        long size=BitConverter.ToUInt32(buffer,524);
        if(certificate<End || certificate>End+16*1024*1024 || (certificate&7)!=0 ||
           size<8 || size>1048576 || (size&7)!=0 || certificate+size!=file.Length)return false;
        Array.Clear(buffer,376,4);
        Array.Clear(buffer,456,4);
        Array.Clear(buffer,520,8);
        using(var sha=SHA256.Create())
            if(Hex(sha.ComputeHash(buffer,0,Headers))!=HeaderHash)return false;
        file.Position=certificate;
        if(file.Read(buffer,0,8)!=8 || BitConverter.ToUInt32(buffer,0)!=size ||
           BitConverter.ToUInt16(buffer,4)!=0x200 || BitConverter.ToUInt16(buffer,6)!=2)return false;
        return Range(file,Headers,Resources,ProgramHash,buffer) &&
               Range(file,Relocs,End,TailHash,buffer);
    }
}
