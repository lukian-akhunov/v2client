using System;
using System.Diagnostics;
using System.IO;
using System.Reflection;
using System.Runtime.InteropServices;
using System.Security.AccessControl;
using System.Security.Principal;
using System.ServiceProcess;
using Microsoft.Win32;

static class TunnelSetup {
 const string Name=TunnelRequest.Service;
 const string Key=@"SYSTEM\CurrentControlSet\Services\"+Name;
 static string Folder {get{return Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ProgramFiles),"v2client Tunnel");}}
 static string Host {get{return Path.Combine(Folder,"TunnelService.exe");}}
 public static string Sid {get{return WindowsIdentity.GetCurrent().User.Value;}}
 static string Command {get{return "\""+Host+"\" "+Sid;}}
 public static bool Installed {
  get{
   try{using(var key=Registry.LocalMachine.OpenSubKey(Key))return key!=null&&String.Equals(key.GetValue("ImagePath") as string,Command,StringComparison.OrdinalIgnoreCase);}
   catch{return false;}
  }
 }
 public static bool Exists {
  get{try{using(var key=Registry.LocalMachine.OpenSubKey(Key))return key!=null;}catch{return true;}}
 }
 public static bool Current {
  get{
   try{using(var key=Registry.LocalMachine.OpenSubKey(Key))return Installed&&key!=null&&Equals(key.GetValue("V2ClientProtocol"),2);}
   catch{return false;}
  }
 }
 public static bool Running {
  get{try{using(var sc=new ServiceController(Name))return Current&&sc.Status==ServiceControllerStatus.Running;}catch{return false;}}
 }
 [DllImport("advapi32.dll",SetLastError=true)]
 static extern bool QueryServiceStatusEx(IntPtr handle,int level,[Out] int[] data,int length,out int needed);
 [DllImport("kernel32.dll",SetLastError=true)]
 static extern bool GetNamedPipeServerProcessId(Microsoft.Win32.SafeHandles.SafePipeHandle pipe,out int pid);
 [DllImport("advapi32.dll",CharSet=CharSet.Unicode)]
 static extern IntPtr OpenSCManager(string machine,string database,int access);
 [DllImport("advapi32.dll",CharSet=CharSet.Unicode)]
 static extern IntPtr OpenService(IntPtr manager,string name,int access);
 [DllImport("advapi32.dll")]
 static extern bool CloseServiceHandle(IntPtr handle);
 public static void CheckServer(System.IO.Pipes.NamedPipeClientStream pipe){
  int pid,needed;int[] info=new int[9];
  var manager=OpenSCManager(null,null,1);
  if(manager==IntPtr.Zero)throw new UnauthorizedAccessException();
  try{
   var handle=OpenService(manager,Name,4);
   if(handle==IntPtr.Zero)throw new UnauthorizedAccessException();
   try{
    if(!Current||!GetNamedPipeServerProcessId(pipe.SafePipeHandle,out pid)||pid<=0||
       !QueryServiceStatusEx(handle,0,info,36,out needed)||info[1]!=4||info[7]!=pid)
     throw new UnauthorizedAccessException();
   }finally{CloseServiceHandle(handle);}
  }finally{CloseServiceHandle(manager);}
 }
 static void Sc(string args){
  var psi=new ProcessStartInfo(Path.Combine(Environment.SystemDirectory,"sc.exe"),args){
   UseShellExecute=false,CreateNoWindow=true,WorkingDirectory=Environment.SystemDirectory};
  using(var p=Process.Start(psi))if(!p.WaitForExit(15000)||p.ExitCode!=0)throw new IOException();
 }
 static void Clean(){
  if(!Directory.Exists(Folder))return;
  if((File.GetAttributes(Folder)&FileAttributes.ReparsePoint)!=0)throw new IOException();
  // Only remove files owned by this installation.
  File.Delete(Host);
  File.Delete(Path.Combine(Folder,"mihomo.exe"));
  var data=Path.Combine(Folder,"Data");
  if(Directory.Exists(data)){
   if((File.GetAttributes(data)&FileAttributes.ReparsePoint)!=0)throw new IOException();
   Directory.Delete(data,true);
  }
  Directory.Delete(Folder);
 }
 static void Extract(string destination){
  using(var src=Assembly.GetExecutingAssembly().GetManifestResourceStream("TunnelService.exe"))
  using(var dst=new FileStream(destination,FileMode.CreateNew,FileAccess.Write))src.CopyTo(dst);
 }
 static void Start(){
  if(!Installed)throw new IOException();
  using(var sc=new ServiceController(Name)){
   if(sc.Status==ServiceControllerStatus.Stopped)sc.Start();
   sc.WaitForStatus(ServiceControllerStatus.Running,TimeSpan.FromSeconds(20));
  }
 }
 static void Stop(){
  if(!Installed)throw new IOException();
  using(var sc=new ServiceController(Name)){
   if(sc.Status==ServiceControllerStatus.StartPending)sc.WaitForStatus(ServiceControllerStatus.Running,TimeSpan.FromSeconds(20));
   if(sc.Status==ServiceControllerStatus.Stopped)return;
   if(sc.Status!=ServiceControllerStatus.StopPending)sc.Stop();
   sc.WaitForStatus(ServiceControllerStatus.Stopped,TimeSpan.FromSeconds(20));
  }
 }
 static void MarkCurrent(){
  using(var key=Registry.LocalMachine.OpenSubKey(Key,true))key.SetValue("V2ClientProtocol",2,RegistryValueKind.DWord);
 }
 static void Retry(Action change){
  for(int n=0;;n++){
   try{change();return;}
   catch(IOException){if(n==30)throw;}
   catch(UnauthorizedAccessException){if(n==30)throw;}
   System.Threading.Thread.Sleep(150);
  }
 }
 // The preview and this release pin the same Mihomo build. Replace only
 // the host and keep a rollback copy until the service is running.
 static void Upgrade(){
  if(!Installed||Current||(File.GetAttributes(Folder)&FileAttributes.ReparsePoint)!=0)throw new IOException();
  Engine.Exe=Path.Combine(Folder,"mihomo.exe");Engine.Verify();
  string next=Host+"."+Guid.NewGuid().ToString("N"),backup=next+".bak";
  try{
   Extract(next);
   Stop();
   bool replaced=false;
   try{
    Retry(()=>File.Replace(next,Host,backup));replaced=true;
    Start();MarkCurrent();
   }catch{
    if(replaced){
     Stop();
     Retry(()=>File.Replace(backup,Host,null));
    }
    Start();throw;
   }
   File.Delete(backup);
  }finally{if(File.Exists(next))File.Delete(next);}
 }
 static void Install(){
  using(var k=Registry.LocalMachine.OpenSubKey(Key))if(k!=null)throw new IOException();
  Engine.Verify();
  if(Directory.Exists(Folder))throw new IOException();
  var acl=new DirectorySecurity();acl.SetAccessRuleProtection(true,false);
  foreach(var id in new[]{WellKnownSidType.LocalSystemSid,WellKnownSidType.BuiltinAdministratorsSid})
   acl.AddAccessRule(new FileSystemAccessRule(new SecurityIdentifier(id,null),FileSystemRights.FullControl,
    InheritanceFlags.ContainerInherit|InheritanceFlags.ObjectInherit,PropagationFlags.None,AccessControlType.Allow));
  Directory.CreateDirectory(Folder,acl);
  bool created=false;
  try{
   Extract(Host);
   var target=Path.Combine(Folder,"mihomo.exe");
   using(var src=File.OpenRead(Engine.Exe))
   using(var dst=new FileStream(target,FileMode.CreateNew,FileAccess.Write))src.CopyTo(dst);
   Engine.Exe=target;Engine.Verify();
   Sc("create "+Name+" binPath= \""+Command.Replace("\"","\\\"")+"\" start= auto DisplayName= \"v2client Tunnel\"");
   created=true;
   Start();MarkCurrent();
  }catch{
   if(created){
    if(Installed)Stop();
    Sc("delete "+Name);
   }
   Retry(Clean);throw;
  }
 }
 static void Remove(){
  Stop();
  Sc("delete "+Name);
  Retry(Clean);
 }
 public static int Execute(string action,string sid){
  try{
   if(Sid!=sid||!new WindowsPrincipal(WindowsIdentity.GetCurrent()).IsInRole(WindowsBuiltInRole.Administrator))return 2;
   if(action=="--install-tunnel")Install();
   else if(action=="--remove-tunnel")Remove();
   else if(action=="--upgrade-tunnel")Upgrade();
   else if(action=="--start-tunnel"&&Current)Start();
   else return 2;
   return 0;
  }catch{return 1;}
 }
}
