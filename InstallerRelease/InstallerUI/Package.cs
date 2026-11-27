using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.IO.Compression;
using System.Linq;
using System.Reflection;
using System.Security.AccessControl;
using System.Security.Cryptography;
using System.Security.Principal;
using System.Text;
using System.Threading;
using System.Web.Script.Serialization;

namespace InterceptorSetup {
 public static class Package {
  public static JavaScriptSerializer Json {get{return new JavaScriptSerializer{MaxJsonLength=16*1024*1024};}}
  static Stream Resource(string name){var stream=Assembly.GetExecutingAssembly().GetManifestResourceStream(name);if(stream==null)throw new InvalidDataException("Missing resource: "+name);return stream;}
  public static string TextResource(string name){using(var stream=Resource(name))using(var reader=new StreamReader(stream,Encoding.UTF8))return reader.ReadToEnd();}
  public static string Digest(Stream data){using(var hash=SHA256.Create())return BitConverter.ToString(hash.ComputeHash(data)).Replace("-","");}
  public static Dictionary<string,string> Manifest(){
   var text=TextResource("PayloadHashes.json");if(text.Length>65536)throw new InvalidDataException("Package manifest is too large.");
   var manifest=Json.Deserialize<Dictionary<string,string>>(text);
   if(manifest==null||manifest.Count==0||manifest.Count>256)throw new InvalidDataException("Invalid package manifest size.");
   foreach(var pair in manifest){ValidateName(pair.Key);if(pair.Value==null||pair.Value.Length!=64||pair.Value.Any(c=>!Uri.IsHexDigit(c)))throw new InvalidDataException("Invalid package digest.");}
   return manifest;
  }
  // ZipArchiveEntry.Length is attacker-controlled metadata. Bound bytes read
  // from the decoder and validate EOF even when a caller returns early.
  sealed class BoundedEntryStream : Stream {
   Stream input;readonly long declared,maximum;readonly Action<int> decoded;long actual;bool ended,failed;
   internal BoundedEntryStream(ZipArchiveEntry entry,long limit,Action<int> onRead) {
    if(entry==null||entry.Length<0||entry.Length>limit)throw new InvalidDataException("Embedded entry exceeds its size limit.");
    declared=entry.Length;maximum=limit;decoded=onRead;input=entry.Open();
   }
   public override int Read(byte[] buffer,int offset,int count) {
    if(count==0)return 0;
    try {
     int n=input.Read(buffer,offset,count);
     if(n==0){if(actual!=declared)throw new InvalidDataException("Decoded embedded entry length does not match its metadata.");ended=true;return 0;}
     actual=checked(actual+n);
     if(actual>maximum||actual>declared)throw new InvalidDataException("Decoded embedded entry exceeds its declared size or safe limit.");
     if(decoded!=null)decoded(n);return n;
    }catch{failed=true;throw;}
   }
   protected override void Dispose(bool disposing) {
    if(disposing&&input!=null){try{if(!failed&&!ended){var buffer=new byte[65536];while(Read(buffer,0,buffer.Length)!=0){}}}finally{input.Dispose();input=null;}}
    base.Dispose(disposing);
   }
   public override bool CanRead{get{return input!=null;}}public override bool CanSeek{get{return false;}}public override bool CanWrite{get{return false;}}
   public override long Length{get{return declared;}}public override long Position{get{return actual;}set{throw new NotSupportedException();}}
   public override void Flush(){}public override long Seek(long offset,SeekOrigin origin){throw new NotSupportedException();}
   public override void SetLength(long value){throw new NotSupportedException();}public override void Write(byte[] buffer,int offset,int count){throw new NotSupportedException();}
  }
  internal static Stream OpenEntry(ZipArchiveEntry entry,long maximum,Action<int> decoded=null){return new BoundedEntryStream(entry,maximum,decoded);}
  public static string DriverVersion(){using(var stream=Resource("Payload.zip"))using(var zip=new ZipArchive(stream,ZipArchiveMode.Read)){var entry=zip.GetEntry("Payload/InterceptorKeyboardMouseReleaseControl.inf");if(entry==null||entry.Length>65536)return "unknown version";using(var reader=new StreamReader(OpenEntry(entry,65536))){string line;while((line=reader.ReadLine())!=null)if(line.TrimStart().StartsWith("DriverVer=",StringComparison.OrdinalIgnoreCase)){int comma=line.IndexOf(',');return comma>=0?line.Substring(comma+1).Trim():"unknown version";}}}return "unknown version";}
  internal static string ExtractDiagnosticWorker(){
   string root=CreatePrivateDirectory();try{using(var input=Resource("InterceptorDiagnosticWorker.exe")){string expected=TextResource("DiagnosticWorker.sha256").Trim();if(!Digest(input).Equals(expected,StringComparison.OrdinalIgnoreCase))throw new InvalidDataException("The diagnostic worker hash is invalid.");input.Position=0;using(var output=new FileStream(Path.Combine(root,"InterceptorDiagnosticWorker.exe"),FileMode.CreateNew,FileAccess.Write,FileShare.None)){input.CopyTo(output);output.Flush(true);}}return root;}catch{Cleanup(root);throw;}
  }
  public static string SigningMode() {
   using(var stream=Resource("Payload.zip"))using(var zip=new ZipArchive(stream,ZipArchiveMode.Read)){
    var entry=zip.GetEntry("Payload/Signing.json");if(entry==null)throw new InvalidDataException("Package signing policy is missing.");
    if(entry.Length>4096)throw new InvalidDataException("The signing policy is too large.");
    using(var input=OpenEntry(entry,4096))using(var reader=new StreamReader(input,Encoding.UTF8)){
     var policy=Json.Deserialize<Dictionary<string,object>>(reader.ReadToEnd());
     if(policy==null||!policy.ContainsKey("Schema")||Convert.ToInt32(policy["Schema"])!=1||!policy.ContainsKey("Mode"))throw new InvalidDataException("Invalid signing policy.");
     if(!policy.ContainsKey("LicenseProduct")||Convert.ToInt32(policy["LicenseProduct"])!=133||!policy.ContainsKey("LicenseProtocol")||Convert.ToInt32(policy["LicenseProtocol"])!=5)throw new InvalidDataException("The package belongs to a different licensed product or protocol.");
     string mode=Convert.ToString(policy["Mode"]);if(mode!="Development"&&mode!="Microsoft")throw new InvalidDataException("Unknown signing mode.");return mode;
    }
   }
  }
  public static string Verify() {
   var manifest=Manifest();long total=0;var seen=new HashSet<string>(StringComparer.OrdinalIgnoreCase);using(var stream=Resource("Payload.zip"))using(var zip=new ZipArchive(stream,ZipArchiveMode.Read))foreach(var entry in zip.Entries){if(entry.FullName.EndsWith("/"))throw new InvalidDataException("Unexpected package directory entry.");ValidateName(entry.FullName);if(entry.Length<0||entry.Length>32*1024*1024||total+entry.Length>128*1024*1024)throw new InvalidDataException("Embedded package exceeds size limits.");string hash;if(!manifest.TryGetValue(entry.FullName,out hash) || !seen.Add(entry.FullName))throw new InvalidDataException("Unknown or duplicate package entry.");using(var input=OpenEntry(entry,32L*1024*1024,n=>{total=checked(total+n);if(total>128L*1024*1024)throw new InvalidDataException("Decoded package exceeds its total size limit.");}))if(!Digest(input).Equals(hash,StringComparison.OrdinalIgnoreCase))throw new InvalidDataException("Integrity check failed: "+entry.FullName);}
   if(seen.Count!=manifest.Count || !seen.Contains("Set-InterceptorReadFilter.ps1") || !seen.Contains("Payload/InterceptorKeyboardMouseReadClass.sys") || !seen.Contains("Install.ps1") || !seen.Contains("Uninstall.ps1") || !seen.Contains("Maintenance.ps1") || !seen.Contains("Payload/InterceptorKeyboardMouseRelease.sys") || !seen.Contains("Payload/InterceptorKeyboardMouseReleaseControl.inf") || !seen.Contains("Payload/InterceptorKeyboardMouseReleaseControl.cat"))throw new InvalidDataException("Incomplete embedded package (PnP control endpoint required).");return seen.Count+" embedded files · SHA-256 verified";
  }
  internal static void ValidateName(string name){
   if(String.IsNullOrWhiteSpace(name)||name.Length>240||name.Contains(":")||name.Contains("\\")||name.StartsWith("/"))throw new InvalidDataException("Unsafe package path.");
   var parts=name.Split('/');if(parts.Length>8)throw new InvalidDataException("Package path is too deep.");
   foreach(var part in parts){
    string device=part.Split('.')[0].ToUpperInvariant();
    bool reserved=device=="CON"||device=="PRN"||device=="AUX"||device=="NUL"||
     (device.Length==4&&(device.StartsWith("COM")||device.StartsWith("LPT"))&&device[3]>='1'&&device[3]<='9');
    if(String.IsNullOrWhiteSpace(part)||part!=part.Trim()||part.EndsWith(".")||part.IndexOfAny(Path.GetInvalidFileNameChars())>=0||part=="."||part==".."||reserved)throw new InvalidDataException("Unsafe package path component.");
   }
  }
  internal static string CreatePrivateDirectory() {
   // Administrators and SYSTEM only. An unpredictable child of the protected
   // Windows directory avoids executing extracted scripts from a user-writable tree.
   string parent=Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.Windows),"Temp");
   for(string ancestor=parent;!String.IsNullOrEmpty(ancestor);ancestor=Path.GetDirectoryName(ancestor))
    if((File.GetAttributes(ancestor)&FileAttributes.ReparsePoint)!=0)throw new IOException("The setup directory or an ancestor is redirected.");
   string path=Path.Combine(parent,"InterceptorSetup-"+Guid.NewGuid().ToString("N"));
   var security=new DirectorySecurity();security.SetAccessRuleProtection(true,false);
   security.SetOwner(new SecurityIdentifier(WellKnownSidType.BuiltinAdministratorsSid,null));
   foreach(var sid in new[]{WellKnownSidType.BuiltinAdministratorsSid,WellKnownSidType.LocalSystemSid})security.AddAccessRule(new FileSystemAccessRule(new SecurityIdentifier(sid,null),FileSystemRights.FullControl,InheritanceFlags.ContainerInherit|InheritanceFlags.ObjectInherit,PropagationFlags.None,AccessControlType.Allow));
   Directory.CreateDirectory(path,security);return path;
  }
  public static string Extract() {
   Verify();long decodedTotal=0;string root=CreatePrivateDirectory();try{using(var stream=Resource("Payload.zip"))using(var zip=new ZipArchive(stream,ZipArchiveMode.Read))foreach(var entry in zip.Entries){if(entry.FullName.EndsWith("/"))continue;ValidateName(entry.FullName);string path=Path.GetFullPath(Path.Combine(root,entry.FullName.Replace('/',Path.DirectorySeparatorChar)));if(!path.StartsWith(root+Path.DirectorySeparatorChar,StringComparison.OrdinalIgnoreCase))throw new IOException("Extraction outside the private directory.");Directory.CreateDirectory(Path.GetDirectoryName(path));using(var input=OpenEntry(entry,32L*1024*1024,n=>{decodedTotal=checked(decodedTotal+n);if(decodedTotal>128L*1024*1024)throw new InvalidDataException("Decoded package exceeds its total size limit.");}))using(var output=new FileStream(path,FileMode.CreateNew,FileAccess.Write,FileShare.None))input.CopyTo(output);}return root;}catch{Cleanup(root);throw;}
  }
  public static void Cleanup(string root) {
   if(String.IsNullOrEmpty(root))return;string parent=Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.Windows),"Temp")+Path.DirectorySeparatorChar;
   string path=Path.GetFullPath(root);if(!path.StartsWith(parent+"InterceptorSetup-",StringComparison.OrdinalIgnoreCase)||Path.GetDirectoryName(path)+Path.DirectorySeparatorChar!=parent)throw new IOException("Cleanup outside the expected temporary directory.");
   if(Directory.Exists(path)){
    var pending=new Stack<string>();pending.Push(path);
    while(pending.Count!=0){string current=pending.Pop();if((File.GetAttributes(current)&FileAttributes.ReparsePoint)!=0)throw new IOException("Setup cleanup refuses redirected directories.");
     foreach(string child in Directory.EnumerateFileSystemEntries(current)){var flags=File.GetAttributes(child);if((flags&FileAttributes.ReparsePoint)!=0)throw new IOException("Setup cleanup refuses redirected entries.");if((flags&FileAttributes.Directory)!=0)pending.Push(child);}}
    Directory.Delete(path,true);
   }
  }
  public static int Execute(string action,Action<string> log,Action<string> phase) {
   if(!new WindowsPrincipal(WindowsIdentity.GetCurrent()).IsInRole(WindowsBuiltInRole.Administrator))throw new UnauthorizedAccessException("Administrator rights are required.");
   // Cover helper/service setup before and after the native transaction too.
   // The child PowerShell maintenance mutex has a different name.
   var security=new MutexSecurity();security.SetAccessRuleProtection(true,false);
   security.SetOwner(new SecurityIdentifier(WellKnownSidType.BuiltinAdministratorsSid,null));
   foreach(var sid in new[]{WellKnownSidType.LocalSystemSid,WellKnownSidType.BuiltinAdministratorsSid})
    security.AddAccessRule(new MutexAccessRule(new SecurityIdentifier(sid,null),MutexRights.FullControl,AccessControlType.Allow));
   bool created,owned=false;
   using(var operation=new Mutex(false,"Global\\InterceptorKeyboardMouseReleaseSetup-Transaction",out created,security)) {
    var actual=operation.GetAccessControl();var owner=actual.GetOwner(typeof(SecurityIdentifier)) as SecurityIdentifier;
    if(owner==null||(!owner.IsWellKnown(WellKnownSidType.LocalSystemSid)&&!owner.IsWellKnown(WellKnownSidType.BuiltinAdministratorsSid)))throw new UnauthorizedAccessException("Setup transaction mutex has an untrusted owner.");
    foreach(MutexAccessRule rule in actual.GetAccessRules(true,true,typeof(SecurityIdentifier))) {
     var sid=rule.IdentityReference as SecurityIdentifier;
     if(rule.AccessControlType==AccessControlType.Allow&&(sid==null||(!sid.IsWellKnown(WellKnownSidType.LocalSystemSid)&&!sid.IsWellKnown(WellKnownSidType.BuiltinAdministratorsSid))))throw new UnauthorizedAccessException("Setup transaction mutex permits an untrusted principal.");
    }
    try {
     try{owned=operation.WaitOne(0);}catch(AbandonedMutexException){owned=true;}
     if(!owned){Report(log,"Another setup transaction is running (Windows error 1618).");return 1618;}
     return ExecuteLocked(action,log,phase);
    }finally{if(owned)operation.ReleaseMutex();}
   }
  }
  static int ExecuteLocked(string action,Action<string> log,Action<string> phase) {
   if(!new WindowsPrincipal(WindowsIdentity.GetCurrent()).IsInRole(WindowsBuiltInRole.Administrator))throw new UnauthorizedAccessException("Administrator rights are required.");
   if(action!="Uninstall"&&SigningMode()!="Microsoft")throw new InvalidOperationException("Microsoft signing is pending for this driver. No Windows setting was changed.");
   if(action!="Install"&&action!="Uninstall"&&action!="Associate"&&action!="CompleteAssociation")throw new ArgumentException("Unknown action.");string root=null;
   try {phase("Checking and extracting the package…");root=Extract();log(Verify());phase(action=="Install"?"Installing and associating devices…":action=="Uninstall"?"Restoring Windows drivers and uninstalling…":"Associating connected devices…");
    var start=new ProcessStartInfo(Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.System),@"WindowsPowerShell\v1.0\powershell.exe"),"-NoProfile -NonInteractive -ExecutionPolicy Bypass -File \""+Path.Combine(root,action+".ps1")+"\""){UseShellExecute=false,CreateNoWindow=true,RedirectStandardOutput=true,RedirectStandardError=true,WorkingDirectory=root};
    // PowerShell emits UTF-8; the worker decodes Windows utility output separately.
    start.StandardOutputEncoding=start.StandardErrorEncoding=new UTF8Encoding(false);
    int result=RunSetupProcess(start,line=>{Report(log,line);if(line.StartsWith("SETUP_STAGE: ",StringComparison.Ordinal))Report(phase,line.Substring(13));});
    return LicenseSetup.After(action,result,line=>Report(log,line));
   }finally{if(root!=null){try{Cleanup(root);}catch(Exception e){Report(log,"Cleanup deferred: "+e.Message);}}}
  }
  static void Report(Action<string> callback,string message){
   if(callback==null)return;
   try{callback(message);}catch(Exception error){Debug.WriteLine("Setup display callback failed: "+error);}
  }
  internal static int RunSetupProcess(ProcessStartInfo start,Action<string> output){
   object gate=new object();
   using(var process=new Process{StartInfo=start}){
    DataReceivedEventHandler report=(sender,eventArgs)=>{if(eventArgs.Data!=null)lock(gate)Report(output,eventArgs.Data);};
    process.OutputDataReceived+=report;process.ErrorDataReceived+=report;
    if(!process.Start())throw new IOException("Cannot start the setup worker.");
    var held=process.Handle;
    process.BeginOutputReadLine();process.BeginErrorReadLine();
    process.WaitForExit(); // Complete both asynchronous streams before reading the exit code.
    return process.ExitCode;
   }
  }
  public static bool PendingControllerAssociation() {
   string path=Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.CommonApplicationData),@"InterceptorKeyboardMouseRelease\state.json");
   if(!File.Exists(path))return false;
   var state=Json.Deserialize<Dictionary<string,object>>(File.ReadAllText(path,Encoding.UTF8));
   return PendingControllerAssociation(state,Convert.ToString(Manifest()["Payload/InterceptorKeyboardMouseRelease.sys"]));
  }
  internal static bool PendingControllerAssociation(Dictionary<string,object> state,string expectedHash) {
   object value;if(state==null||!state.TryGetValue("Schema",out value)||Convert.ToInt32(value)!=1)return false;
   if(state.TryGetValue("Operation",out value)){
    var operation=value as Dictionary<string,object>;object status;
    if(operation!=null&&operation.TryGetValue("Status",out status)&&(Convert.ToString(status)=="Running"||Convert.ToString(status)=="Failed"))return false;
   }
   if(state.TryGetValue("PendingUninstall",out value)&&Convert.ToBoolean(value))return false;
   if(!state.TryGetValue("ControllerAssociation",out value))return false;
   var pending=value as Dictionary<string,object>;object enabled,hash,verified;
   if(pending==null||!pending.TryGetValue("DriverSHA256",out hash)||!string.Equals(Convert.ToString(hash),expectedHash,StringComparison.OrdinalIgnoreCase))return false;
   return (pending.TryGetValue("Pending",out enabled)&&Convert.ToBoolean(enabled))||
     !pending.TryGetValue("UsbMigrationVerified",out verified)||!Convert.ToBoolean(verified);
  }
 }
}
