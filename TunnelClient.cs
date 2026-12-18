using System;
using System.IO;
using System.IO.Pipes;
using System.Threading;
using System.Threading.Tasks;
using System.Diagnostics;
using System.Reflection;
using System.Security.Principal;
using System.Windows;

sealed class TunnelClient : TunnelSession {
 NamedPipeClientStream pipe;
 readonly object gate=new object();
 volatile bool active;
 int skipped;
 long down=-1,up=-1;
 public bool Alive {get{return active;}}
 public int Skipped {get{return skipped;}}
 public event Action Lost;
 public void Start(Settings s){
  string request=Profile.Json.Serialize(TunnelRequest.Create(s));
  try{
   pipe=Frames.Connect(TunnelRequest.Pipe);
   TunnelSetup.CheckServer(pipe);
   Frames.Write(pipe,request);
   var reply=Frames.Read(pipe,64,45000).Split(' ');
   if(reply.Length!=2||reply[0]!="ready"||!int.TryParse(reply[1],out skipped))throw new IOException();
   active=true;
   Task.Run((Func<Task>)MonitorSession);
  }catch{if(pipe!=null)pipe.Dispose();throw new ApplicationException("Could not start TUN service mode. Check the service, server and routing settings.");}
 }
 async Task MonitorSession(){
  while(active){
   try{
    var values=Call("meter").Split(' ');
    Interlocked.Exchange(ref down,long.Parse(values[0]));
    Interlocked.Exchange(ref up,long.Parse(values[1]));
   }catch{
    if(active){active=false;pipe.Dispose();var notify=Lost;if(notify!=null)notify();}
    return;
   }
   await Task.Delay(1000).ConfigureAwait(false);
  }
 }
 public async Task Traffic(CancellationToken token,Action<long,long> publish){
  while(active&&!token.IsCancellationRequested){
   publish(Interlocked.Read(ref down),Interlocked.Read(ref up));
   await Task.Delay(1000,token).ConfigureAwait(false);
  }
 }
 public string Call(string command){
  lock(gate){
   if(!active)throw new IOException();
   Frames.Write(pipe,command);
   return Frames.Read(pipe,128,20000);
  }
 }
 public bool Stop(){
  if(!active)return true;
  active=false;
  try{
   if(!Monitor.TryEnter(gate,500))return false;
   try{Frames.Write(pipe,"stop");return Frames.Read(pipe,64,5500)=="stopped";}
   finally{Monitor.Exit(gate);}
  }catch{return false;}finally{pipe.Dispose();}
 }
}

partial class App {
 void ServicePanel(int i){
  Get<FrameworkElement>("Privilege").Visibility=i==1?Visibility.Visible:Visibility.Collapsed;
  if(i!=1)return;
  bool installed=TunnelSetup.Installed;
  Btn("ServiceAction").Content=L(installed?"Remove service":"Install service");
  Btn("Elevate").Visibility=installed||elevated?Visibility.Collapsed:Visibility.Visible;
  Text("ServiceHint",installed?(TunnelSetup.Running?
   (elevated?"Service installed. Clear Run this program as an administrator in Compatibility and restart normally.":"Service mode is ready. TUN can connect without an administrator prompt."):
   "The service is stopped. Remove and reinstall it or restart Windows."):
   "Install the TUN service once to connect without running v2client as administrator.");
 }
 async void ChangeService(){
  if(engine!=null||busy||closing)return;
  bool install=!TunnelSetup.Installed;
  if(MessageBox.Show(w,L(install?"Install the Windows service for this account? It starts with Windows and runs Mihomo only during a TUN session.":"Remove the TUN service? Future TUN sessions will require administrator rights."),"v2client",MessageBoxButton.OKCancel,MessageBoxImage.Question)!=MessageBoxResult.OK)return;
  Lock(true);
  try{
   var start=new ProcessStartInfo(Assembly.GetExecutingAssembly().Location,(install?"--install-tunnel ":"--remove-tunnel ")+TunnelSetup.Sid){
    Verb="runas",UseShellExecute=true,WorkingDirectory=Environment.SystemDirectory};
   using(var child=Process.Start(start)){
    await Task.Run(()=>child.WaitForExit());
    if(child.ExitCode!=0)throw new IOException();
   }
   Note(install?"TUN service installed.":"TUN service removed.");
  }catch(System.ComponentModel.Win32Exception e){Note(e.NativeErrorCode==1223?"Service setup cancelled.":"Could not change the TUN service. Use the same Windows administrator account.");}
  catch{Note("Could not change the TUN service. Use the same Windows administrator account.");}
  finally{if(!closing){ServicePanel(mode);Lock(false);}}
 }
}
