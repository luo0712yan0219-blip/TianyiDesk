using System;
using System.Runtime.InteropServices;

// One app-owned generic credential, scoped to the current Windows user.
// No credential enumeration. Never put the key in PlayerPrefs or the scene.
internal static class DeepSeekKey
{
    const string Target="TianyiDesk/DeepSeek/api.deepseek.com";
    [StructLayout(LayoutKind.Sequential,CharSet=CharSet.Unicode)]
    struct Credential {
        public uint flags,type;
        public string target,comment;
        public long modified;
        public uint size;
        public IntPtr blob;
        public uint persist,count;
        public IntPtr attributes;
        public string alias,user;
    }
    [DllImport("advapi32.dll",CharSet=CharSet.Unicode,SetLastError=true,ExactSpelling=true)]
    static extern bool CredReadW(string target,uint type,uint flags,out IntPtr record);
    [DllImport("advapi32.dll",CharSet=CharSet.Unicode,SetLastError=true,ExactSpelling=true)]
    static extern bool CredWriteW(ref Credential record,uint flags);
    [DllImport("advapi32.dll",CharSet=CharSet.Unicode,SetLastError=true,ExactSpelling=true)]
    static extern bool CredDeleteW(string target,uint type,uint flags);
    [DllImport("advapi32.dll")] static extern void CredFree(IntPtr ptr);
    internal static string Read(){
        if(!CredReadW(Target,1,0,out var p)){
            int error=Marshal.GetLastWin32Error();
            if(error==1168)return "";
            throw new InvalidOperationException("Credential unavailable, Win32 "+error);
        }
        try{
            var item=(Credential)Marshal.PtrToStructure(p,typeof(Credential));
            if(item.size==0||item.size>512||item.size%2!=0)return "";
            return Marshal.PtrToStringUni(item.blob,(int)item.size/2);
        }finally{CredFree(p);}
    }
    internal static bool Save(string key){
        if(!DeepSeekSession.ValidKey(key))return false;
        var item=new Credential {type=1,target=Target,persist=2,user="DeepSeek",
            size=(uint)(key.Length*2),blob=Marshal.StringToHGlobalUni(key)};
        try{return CredWriteW(ref item,0);}
        finally{Marshal.ZeroFreeGlobalAllocUnicode(item.blob);}
    }
    internal static bool Clear()=>CredDeleteW(Target,1,0)||Marshal.GetLastWin32Error()==1168;
}
