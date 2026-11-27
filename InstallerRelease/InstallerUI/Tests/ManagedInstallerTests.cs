using System;
using System.Diagnostics;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using InterceptorSetup;
internal static class ManagedInstallerTests {
 static int checks;
 static void Check(bool condition,string message){++checks;if(!condition)throw new Exception(message);}
 static ProcessStartInfo Start(string fixture,string mode){return new ProcessStartInfo(fixture,mode){UseShellExecute=false,CreateNoWindow=true,RedirectStandardOutput=true,RedirectStandardError=true};}
 static byte[] ZipWithDeclaredLength(int actual,uint declared) {
  using(var bytes=new MemoryStream()) {
   using(var zip=new System.IO.Compression.ZipArchive(bytes,System.IO.Compression.ZipArchiveMode.Create,true))
    using(var entry=zip.CreateEntry("Policy.json").Open())entry.Write(new byte[actual],0,actual);
   byte[] value=bytes.ToArray();
   for(int i=0;i+28<value.Length;++i) {
    uint tag=BitConverter.ToUInt32(value,i);int offset=tag==0x04034b50?22:tag==0x02014b50?24:-1;
    if(offset>=0)Array.Copy(BitConverter.GetBytes(declared),0,value,i+offset,4);
   }
   return value;
  }
 }
 static void ZipBounds() {
  foreach(var lengths in new[]{new[]{65536,1},new[]{8,16}}) {
   bool refused=false;
   try{using(var data=new MemoryStream(ZipWithDeclaredLength(lengths[0],(uint)lengths[1])))using(var zip=new System.IO.Compression.ZipArchive(data))using(var input=Package.OpenEntry(zip.Entries[0],4096))input.CopyTo(Stream.Null);}
   catch(InvalidDataException){refused=true;}
   Check(refused,"Decoded ZIP length differed from metadata without rejection");
  }
  bool earlyRefused=false;
  try{using(var data=new MemoryStream(ZipWithDeclaredLength(65536,1)))using(var zip=new System.IO.Compression.ZipArchive(data))using(var input=Package.OpenEntry(zip.Entries[0],4096))Check(input.ReadByte()==0,"Read first fixture byte");}
  catch(InvalidDataException){earlyRefused=true;}
  Check(earlyRefused,"Early policy return bypassed decoded bounds during Dispose");
  using(var data=new MemoryStream(ZipWithDeclaredLength(8,8)))using(var zip=new System.IO.Compression.ZipArchive(data))using(var input=Package.OpenEntry(zip.Entries[0],8)) {
   Check(input.ReadByte()==0,"Valid bounded ZIP read failed");
  }
  bool maxRefused=false;
  try{using(var data=new MemoryStream(ZipWithDeclaredLength(8,8)))using(var zip=new System.IO.Compression.ZipArchive(data))using(var input=Package.OpenEntry(zip.Entries[0],7))input.ReadByte();}
  catch(InvalidDataException){maxRefused=true;}
  Check(maxRefused,"Entry metadata above the hard bound was accepted");
  bool aggregateRefused=false;long total=0;
  try{for(int i=0;i<2;++i)using(var data=new MemoryStream(ZipWithDeclaredLength(8,8)))using(var zip=new System.IO.Compression.ZipArchive(data))using(var input=Package.OpenEntry(zip.Entries[0],8,n=>{total+=n;if(total>12)throw new InvalidDataException("Aggregate fixture bound");}))input.CopyTo(Stream.Null);}
  catch(InvalidDataException){aggregateRefused=true;}
  Check(aggregateRefused,"Decoded aggregate ZIP byte limit was not applied");
 }
 static int Main(string[] args) {
  try {
   ZipBounds();
   if(args.Length!=1)throw new ArgumentException("Fixture path required.");
   for(int i=0;i<120;++i){
    var lines=new List<string>();int expected=i%3==0?3010:i%3==1?0:7;
    int result=Package.RunSetupProcess(Start(args[0],expected.ToString()),lines.Add);
    Check(result==expected,"Worker exit code changed");
    Check(lines.Contains("stdout")&&lines.Contains("stderr"),"Output was not drained");
   }
   Check(Package.RunSetupProcess(Start(args[0],"0"),line=>{throw new IOException("display closed");})==0,"Display failure changed the operation result");
   foreach(string name in new[]{"Payload/ok.sys","Recovery/RecoveryBinding.dll","Maintenance.ps1"}){Package.ValidateName(name);++checks;}
   foreach(string name in new[]{"../bad","/bad","a//b","a/./b","a/../b","C:/bad","a\\bad","a/CON.exe","a/NUL","a/LPT1.txt","a/trailing.","a/trailing ","a/\0bad"}){
    bool rejected=false;try{Package.ValidateName(name);}catch(InvalidDataException){rejected=true;}
    Check(rejected,"Windows path alias accepted");
   }
   var method=typeof(Package).GetMethods(System.Reflection.BindingFlags.Static|System.Reflection.BindingFlags.NonPublic).FirstOrDefault(m=>m.Name=="PendingControllerAssociation"&&m.GetParameters().Length==2);
   if(method!=null){
    const string hash="AAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAA";
    foreach(string state in new[]{"Running","Failed"}){
     var pending=new Dictionary<string,object>{{"Schema",1},{"ControllerAssociation",new Dictionary<string,object>{{"Pending",true},{"DriverSHA256",hash}}},{"Operation",new Dictionary<string,object>{{"Status",state}}}};
     Check(!(bool)method.Invoke(null,new object[]{pending,hash}),"Interrupted operation resumed automatically");
    }
   }
   Console.WriteLine(checks+" managed checks passed; no extraction or driver access.");return 0;
  }catch(Exception error){Console.Error.WriteLine(error);return 1;}
 }
}

