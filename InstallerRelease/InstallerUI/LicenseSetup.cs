using System;
using System.ComponentModel;
using System.IO;
using System.Runtime.InteropServices;
using System.Security.AccessControl;
using System.Security.Principal;
using System.ServiceProcess;

namespace InterceptorSetup {
 internal static class LicenseSetup {
  const string ServiceName="InterceptorKeyboardMouseReleaseLicense";
  internal static string InstalledAgent {get{return Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ProgramFiles),@"TitanCSA\InterceptorKeyboardMouseRelease\InterceptorLicenseAgent.exe");}}
  static string Quote(string path){return "\""+path+"\"";}
  static bool AgentFileExists(string path) {
   try {
    FileAttributes attributes=File.GetAttributes(path);
    if((attributes&(FileAttributes.ReparsePoint|FileAttributes.Directory))!=0)throw new IOException("The licensing agent path is redirected or is not a regular file.");
    return true;
   }catch(FileNotFoundException){return false;}catch(DirectoryNotFoundException){return false;}
  }
  static void CheckOwner(SecurityIdentifier owner) {
   if(owner==null||(!owner.IsWellKnown(WellKnownSidType.BuiltinAdministratorsSid)&&!owner.IsWellKnown(WellKnownSidType.LocalSystemSid)))throw new IOException("The licensing location has an untrusted owner.");
  }
  internal static void ValidateProtectedAcl(FileSystemSecurity security) {
   CheckOwner(security.GetOwner(typeof(SecurityIdentifier)) as SecurityIdentifier);
   bool system=false,administrators=false;
   const FileSystemRights write=FileSystemRights.Write|FileSystemRights.Delete|FileSystemRights.DeleteSubdirectoriesAndFiles|FileSystemRights.ChangePermissions|FileSystemRights.TakeOwnership;
   foreach(FileSystemAccessRule rule in security.GetAccessRules(true,true,typeof(SecurityIdentifier))) {
    if(rule.AccessControlType!=AccessControlType.Allow)continue;
    var sid=rule.IdentityReference as SecurityIdentifier;
    bool trusted=sid!=null&&(sid.IsWellKnown(WellKnownSidType.LocalSystemSid)||sid.IsWellKnown(WellKnownSidType.BuiltinAdministratorsSid));
    if(!trusted&&(rule.FileSystemRights&write)!=0)throw new IOException("The installed licensing agent or directory is writable by an untrusted principal.");
    if(trusted&&(rule.PropagationFlags&PropagationFlags.InheritOnly)==0&&(rule.FileSystemRights&FileSystemRights.FullControl)==FileSystemRights.FullControl) {
     system|=sid.IsWellKnown(WellKnownSidType.LocalSystemSid);administrators|=sid.IsWellKnown(WellKnownSidType.BuiltinAdministratorsSid);
    }
   }
   if(!system||!administrators)throw new IOException("The licensing location is missing its SYSTEM or administrator permissions.");
  }
  static bool ExistingDirectory(string path) {
   try {
    FileAttributes attributes=File.GetAttributes(path);
    if((attributes&FileAttributes.ReparsePoint)!=0||(attributes&FileAttributes.Directory)==0)throw new IOException("A licensing directory is redirected or is not a directory.");
    return true;
   }catch(FileNotFoundException){return false;}catch(DirectoryNotFoundException){return false;}
  }
  static bool ValidateOptionalInstalledLocation() {
   string directory=Path.GetDirectoryName(InstalledAgent);
   for(string path=directory;!String.IsNullOrEmpty(path);path=Path.GetDirectoryName(path))
    ExistingDirectory(path);
   foreach(string path in new[]{Path.GetDirectoryName(directory),directory})
    if(ExistingDirectory(path))ValidateProtectedAcl(Directory.GetAccessControl(path,AccessControlSections.Owner|AccessControlSections.Access));
   if(!AgentFileExists(InstalledAgent))return false;
   ValidateProtectedAcl(File.GetAccessControl(InstalledAgent,AccessControlSections.Owner|AccessControlSections.Access));
   return true;
  }
  [StructLayout(LayoutKind.Sequential,CharSet=CharSet.Unicode)]
  struct ServiceConfiguration {
   public uint Type,Start,Error;public IntPtr Binary,Group;public uint Tag;public IntPtr Dependencies,Account,Display;
  }
  [DllImport("advapi32.dll",EntryPoint="OpenSCManagerW",CharSet=CharSet.Unicode,SetLastError=true,ExactSpelling=true)]static extern IntPtr OpenManager(string machine,string database,uint access);
  [DllImport("advapi32.dll",EntryPoint="OpenServiceW",CharSet=CharSet.Unicode,SetLastError=true,ExactSpelling=true)]static extern IntPtr OpenService(IntPtr manager,string name,uint access);
  [DllImport("advapi32.dll",EntryPoint="QueryServiceConfigW",SetLastError=true,ExactSpelling=true)]static extern bool ReadService(IntPtr service,IntPtr buffer,int size,out int needed);
  [DllImport("advapi32.dll",SetLastError=true)]static extern bool CloseServiceHandle(IntPtr handle);
  [DllImport("advapi32.dll",SetLastError=true)]static extern bool DeleteService(IntPtr handle);
  internal static void ValidateServiceIdentity(uint type,string binary,string account) {
   if(type!=0x10||!String.Equals(binary,Quote(InstalledAgent)+" --service",StringComparison.OrdinalIgnoreCase)||!String.Equals(account,"LocalSystem",StringComparison.OrdinalIgnoreCase))throw new IOException("The licensing service points outside its owned release agent. It was retained.");
  }

  // Migration only. Never start or execute a file from the old installation.
  internal static int After(string action,int result,Action<string> log) {
   if((result!=0&&result!=3010)||(action!="Install"&&action!="CompleteAssociation"&&action!="Uninstall"))return result;
   try {RemoveLegacyAgent(log);}
   catch(IOException error){LogCleanupError(error,log);}
   catch(UnauthorizedAccessException error){LogCleanupError(error,log);}
   catch(Win32Exception error){LogCleanupError(error,log);}
   catch(InvalidOperationException error){LogCleanupError(error,log);}
   catch(System.ServiceProcess.TimeoutException error){LogCleanupError(error,log);}
   return result;
  }
  static void LogCleanupError(Exception error,Action<string> log){log("Legacy licensing cleanup: "+error.Message);}
  static void RemoveLegacyAgent(Action<string> log) {
   IntPtr manager=OpenManager(null,null,1);
   if(manager==IntPtr.Zero)throw new Win32Exception(Marshal.GetLastWin32Error());
   try {
    IntPtr service=OpenService(manager,ServiceName,1|0x10000);
    if(service==IntPtr.Zero){
     int error=Marshal.GetLastWin32Error();
     if(error==1072)return; // The old service is still pending deletion.
     if(error!=1060)throw new Win32Exception(error);
    }else{
     try {
      VerifyService(service);
      using(var controller=new ServiceController(ServiceName)){
       if(controller.Status!=ServiceControllerStatus.Stopped){
        try {
         if(controller.Status!=ServiceControllerStatus.StopPending)controller.Stop();
         controller.WaitForStatus(ServiceControllerStatus.Stopped,TimeSpan.FromSeconds(10));
        }catch(InvalidOperationException error) {
         var native=error.InnerException as Win32Exception;
         if(native==null||native.NativeErrorCode!=1062)throw;
        }
       }
      }
      if(!DeleteService(service)){
       int error=Marshal.GetLastWin32Error();
       if(error!=1072)throw new Win32Exception(error);
      }
      log("Removed the legacy verification service.");
     }finally{CloseServiceHandle(service);}
    }
    if(ValidateOptionalInstalledLocation()){
     File.Delete(InstalledAgent);
     log("Removed the legacy verification agent.");
    }
   }finally{CloseServiceHandle(manager);}
  }
  static void VerifyService(IntPtr service) {
   int needed;
   ReadService(service,IntPtr.Zero,0,out needed);
   if(needed<=0||needed>65536)throw new Win32Exception(Marshal.GetLastWin32Error());
   IntPtr buffer=Marshal.AllocHGlobal(needed);
   try {
    if(!ReadService(service,buffer,needed,out needed))throw new Win32Exception(Marshal.GetLastWin32Error());
    var config=(ServiceConfiguration)Marshal.PtrToStructure(buffer,typeof(ServiceConfiguration));
    ValidateServiceIdentity(config.Type,Marshal.PtrToStringUni(config.Binary),Marshal.PtrToStringUni(config.Account));
   }finally{Marshal.FreeHGlobal(buffer);}
  }
 }
}
