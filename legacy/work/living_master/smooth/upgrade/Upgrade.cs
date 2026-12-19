using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Runtime.InteropServices;
using System.Security.Cryptography;
using System.Security.Principal;
using System.Text;
using System.Threading;

// All candidates must match the executing Windows session, user, package layout,
// exact release image, and the per-folder protocol of that release.
internal sealed class SceneUpgrade {
    internal const string ReleasedHash="FE7DB5AD4DCE2A2A712FF18EAC84D7D18E47116904765A16F81FC1C14BFBE0CF";
    internal const string OldProtocol=@"Local\MizubePondRailway-";
    internal const string NewProtocol=@"Local\MizubePondRailwayVideoV1-";
    internal const string NewFolder="smooth-host-v1";
    readonly string home, oldHash, newHash, oldProtocol, newProtocol, user;
    readonly int session;
    static readonly StringComparer Paths=StringComparer.OrdinalIgnoreCase;
    [DllImport("kernel32.dll")] static extern IntPtr OpenProcess(uint access,bool inherit,int id);
    [DllImport("kernel32.dll")] static extern bool CloseHandle(IntPtr handle);
    [DllImport("advapi32.dll",SetLastError=true)] static extern bool OpenProcessToken(IntPtr process,uint rights,out IntPtr token);

    internal SceneUpgrade(string exe,string oldDigest,string oldPrefix,string newPrefix) {
        home=Path.GetFullPath(exe);
        newHash=Digest(home);
        oldHash=oldDigest; oldProtocol=oldPrefix; newProtocol=newPrefix;
        using (var me=Process.GetCurrentProcess()) session=me.SessionId;
        using (var id=WindowsIdentity.GetCurrent()) user=id.User.Value;
    }
    internal static string Digest(string path) {
        using (var reader=new FileStream(path,FileMode.Open,FileAccess.Read,FileShare.ReadWrite|FileShare.Delete))
        using (var sha=SHA256.Create()) return BitConverter.ToString(sha.ComputeHash(reader)).Replace("-","");
    }
    internal static string Channel(string parent,string prefix) {
        string root=Path.GetFullPath(Path.Combine(parent,".."));
        using (var sha=SHA256.Create())
            return prefix+BitConverter.ToString(sha.ComputeHash(Encoding.UTF8.GetBytes(root.ToUpperInvariant()))).Replace("-","").Substring(0,20);
    }
    bool Mine(int pid) {
        var pp=OpenProcess(0x1000,false,pid);
        if(pp==IntPtr.Zero)return false;
        try {
            IntPtr token;
            if(!OpenProcessToken(pp,8,out token))return false;
            try {using(var identity=new WindowsIdentity(token))return identity.User!=null && identity.User.Value==user;}
            finally {CloseHandle(token);}
        } finally {CloseHandle(pp);}
    }
    static bool HasHost(string channel) {
        try {using(var mutex=Mutex.OpenExisting(channel+"-host"))return true;}
        catch(WaitHandleCannotBeOpenedException){return false;}
    }
    internal static bool Ready(string channel) {
        try {using(var ev=EventWaitHandle.OpenExisting(channel+"-ready"))return ev.WaitOne(0);}
        catch(WaitHandleCannotBeOpenedException){return false;}
    }
    Dictionary<string,string> Candidates(bool sameRootOnly) {
        var result=new Dictionary<string,string>(Paths);
        string targetRoot=Path.GetDirectoryName(Path.GetDirectoryName(home));
        foreach(var p in Process.GetProcessesByName("MizubeDesktop")) using(p) {
            try {
                if(p.SessionId!=session||!Mine(p.Id))continue;
                string path=Path.GetFullPath(p.MainModule.FileName);
                if(Paths.Equals(path,home))continue;
                string dir=Path.GetDirectoryName(path),root=Path.GetDirectoryName(dir);
                if(sameRootOnly&&!Paths.Equals(root,targetRoot))continue;
                string folder=Path.GetFileName(dir);
                bool old=Paths.Equals(folder,"host");
                if(!old&&!Paths.Equals(folder,NewFolder))continue;
                if(!Paths.Equals(Digest(path),old?oldHash:newHash))continue;
                string channel=Channel(dir,old?oldProtocol:newProtocol);
                if(HasHost(channel))result[channel]=root;
            } catch(InvalidOperationException){} catch(System.ComponentModel.Win32Exception){}
              catch(IOException){} catch(UnauthorizedAccessException){}
        }
        return result;
    }
    static void StopChannel(string channel,string root,int timeout) {
        var watch=Stopwatch.StartNew();
        while(HasHost(channel)) {
            try {using(var ev=EventWaitHandle.OpenExisting(channel+"-stop"))ev.Set();}
            catch(WaitHandleCannotBeOpenedException){}  // In startup before the stop latch is registered.
            if(watch.ElapsedMilliseconds>=timeout)throw new IOException(
                "The previous Mizube wallpaper did not finish closing. Close it with its Restore-Wallpaper.cmd and try again. Folder: "+root);
            Thread.Sleep(65);
        }
    }
    internal int Switch(string action,Func<int> activate,Func<bool> stopNew,int timeout) {
        bool apply=action=="apply";
        string mine=Channel(Path.GetDirectoryName(home),newProtocol);
        bool previouslyReady=Ready(mine);
        int rc=activate();
        if(rc!=0)return rc;
        try {
            foreach(var item in Candidates(!apply)) StopChannel(item.Key,item.Value,timeout);
        } catch {
            // Leave the original wallpaper available when an acknowledged upgrade cannot finish.
            // A second invocation must never shut down an already-active smooth player.
            if(apply&&!previouslyReady&&Ready(mine))stopNew();
            throw;
        }
        return 0;
    }
    internal static int Dispatch(string[] args,Func<string[],int> run,Func<bool> stopNew,string exe) {
        if(args.Length==0||(args[0]!="apply"&&args[0]!="restore"))return run(args);
        using(var id=WindowsIdentity.GetCurrent())
        using(var gate=new Mutex(false,@"Local\MizubePondRailway-SwitchV1-"+id.User.Value)) {
            bool acquired=false;
            try {
                try {acquired=gate.WaitOne(TimeSpan.FromSeconds(85));} catch(AbandonedMutexException){acquired=true;}
                if(!acquired)throw new IOException("Another Mizube wallpaper switch is still in progress.");
                var upgrade=new SceneUpgrade(exe,ReleasedHash,OldProtocol,NewProtocol);
                return upgrade.Switch(args[0],delegate {return run(args);},stopNew,13000);
            } finally {if(acquired)gate.ReleaseMutex();}
        }
    }
}
