using System;
using System.IO;
using System.IO.Pipes;
using System.Threading;
using System.Threading.Tasks;
using System.Diagnostics;
using System.Reflection;
using System.Security.Principal;
#if !CHECKS
using System.Windows;
#endif

sealed class TunnelClient : TunnelSession {
 NamedPipeClientStream pipe;
 readonly object gate=new object();
 const int Idle=0,Running=1,Stopping=2,Closed=3,Failed=4;
 public void AbortStartup(){
  if(Interlocked.CompareExchange(ref state,Closed,Idle)==Idle){
   var channel=pipe;
   if(channel!=null)channel.Dispose();
  }else if(Alive)Stop();
 }
 int state;
 int skipped;
 long down=-1,up=-1;
 public bool Alive {get{return Volatile.Read(ref state)==Running;}}
 public int Skipped {get{return skipped;}}
 public event Action Lost;
 public void Start(Settings s){
  string request=Profile.Json.Serialize(TunnelRequest.Create(s));
  try{
   if(Volatile.Read(ref state)!=Idle)throw new OperationCanceledException();
   pipe=Frames.Connect(TunnelRequest.Pipe);
   TunnelSetup.CheckServer(pipe);
   Handshake(pipe,request);
  }catch{
   if(pipe!=null)pipe.Dispose();
   throw new ApplicationException("Could not start TUN service mode. Check the service, server and routing settings.");
  }
 }
 internal void Handshake(NamedPipeClientStream channel,string request){
  pipe=channel;
  if(Volatile.Read(ref state)!=Idle)throw new OperationCanceledException();
  Frames.Write(pipe,request);
  var reply=Frames.Read(pipe,64,45000).Split(' ');
  if(reply.Length!=2||reply[0]!="ready"||!int.TryParse(reply[1],out skipped))throw new IOException();
  if(Interlocked.CompareExchange(ref state,Running,Idle)!=Idle)throw new OperationCanceledException();
  Task.Run((Func<Task>)MonitorSession);
 }
 void Fail(){
  if(Interlocked.CompareExchange(ref state,Failed,Running)!=Running)return;
  pipe.Dispose();
  var notify=Lost;if(notify!=null)notify();
 }
 async Task MonitorSession(){
  while(Alive){
   try{
    var values=Exchange("meter").Split(' ');
    Interlocked.Exchange(ref down,long.Parse(values[0]));
    Interlocked.Exchange(ref up,long.Parse(values[1]));
   }catch{Fail();return;}
   await Task.Delay(1000).ConfigureAwait(false);
  }
 }
 public async Task Traffic(CancellationToken token,Action<long,long> publish){
  while(Alive&&!token.IsCancellationRequested){
   publish(Interlocked.Read(ref down),Interlocked.Read(ref up));
   await Task.Delay(1000,token).ConfigureAwait(false);
  }
 }
 string Exchange(string command){
  lock(gate){
   if(!Alive)throw new IOException();
   try{
    Frames.Write(pipe,command);
    return Frames.Read(pipe,128,5000);
   }catch{Fail();throw;}
  }
 }
 public string Call(string command){
  var watch=Stopwatch.StartNew();
  string reply;
  do{
   reply=Exchange(command);
   if(reply!="busy")break;
   Thread.Sleep(75);
  }while(watch.ElapsedMilliseconds<18000);
  int id;
  if(!reply.StartsWith("job ",StringComparison.Ordinal)||!int.TryParse(reply.Substring(4),out id)||id<=0)
   throw new IOException();
  watch.Restart();
  while(watch.ElapsedMilliseconds<20000){
   reply=Exchange("poll "+id);
   if(reply!="wait")return reply;
   Thread.Sleep(75);
  }
  if(command.StartsWith("delay ",StringComparison.Ordinal)){
   Exchange("forget "+id);
   return "error";
  }
  // A timed-out mutation has an unknown outcome. Drop the lease rather
  // than let a late response change the selected server behind the UI.
  Fail();throw new TimeoutException();
 }
 public bool Stop(){
  int prior=Interlocked.CompareExchange(ref state,Stopping,Running);
  if(prior!=Running)return prior==Idle||prior==Closed;
  try{
   if(!Monitor.TryEnter(gate,1500))return false;
   try{
    Frames.Write(pipe,"stop");
    if(Frames.Read(pipe,64,8000)!="stopped")return false;
    Interlocked.Exchange(ref state,Closed);
    return true;
   }finally{Monitor.Exit(gate);}
  }catch{return false;}finally{pipe.Dispose();}
 }
}

#if !CHECKS
partial class App {
 void ServicePanel(int i){
  Get<FrameworkElement>("Privilege").Visibility=i==1?Visibility.Visible:Visibility.Collapsed;
  if(i!=1)return;
  bool installed=TunnelSetup.Installed,foreign=!installed&&TunnelSetup.Exists;
  bool update=installed&&!TunnelSetup.Current,running=installed&&TunnelSetup.Running;
  Btn("ServiceAction").Visibility=foreign||running?Visibility.Collapsed:Visibility.Visible;
  Btn("ServiceAction").Content=L(!installed?"Install service":update?"Update service":"Start service");
  Btn("RemoveService").Content=L("Remove service");
  Btn("RemoveService").Visibility=installed?Visibility.Visible:Visibility.Collapsed;
  Btn("Elevate").Visibility=running||elevated?Visibility.Collapsed:Visibility.Visible;
  Text("ServiceHint",foreign?"The TUN service belongs to another installation or Windows account.":
   !installed?"Install the TUN service once to connect without running v2client as administrator.":
   update?"Update the preview service once to use the new TUN controls.":
   !running?"The TUN service is stopped. Start it to connect without elevating the client.":
   elevated?"Service installed. Clear Run this program as an administrator in Compatibility and restart normally.":
   "Service mode is ready. TUN can connect without an administrator prompt.");
 }
 async void ChangeService(bool remove){
  if(engine!=null||busy||closing)return;
  string action=remove?"--remove-tunnel":!TunnelSetup.Installed?"--install-tunnel":TunnelSetup.Current?"--start-tunnel":"--upgrade-tunnel";
  string prompt=remove?"Remove the TUN service? Future TUN sessions will require administrator rights.":
   action=="--upgrade-tunnel"?"Update and restart the TUN service? This will disconnect any active service session.":
   action=="--start-tunnel"?"Start the TUN service?":
   "Install the Windows service for this account? It starts with Windows and runs Mihomo only during a TUN session.";
  if(MessageBox.Show(w,L(prompt),"v2client",MessageBoxButton.OKCancel,MessageBoxImage.Question)!=MessageBoxResult.OK)return;
  if(engine!=null||busy||closing)return;
  Lock(true);
  try{
   var start=new ProcessStartInfo(Assembly.GetExecutingAssembly().Location,action+" "+TunnelSetup.Sid){
    Verb="runas",UseShellExecute=true,WorkingDirectory=Environment.SystemDirectory};
   using(var child=Process.Start(start)){
    await Task.Run(()=>child.WaitForExit());
    if(child.ExitCode!=0)throw new IOException();
   }
   Note(remove?"TUN service removed.":action=="--install-tunnel"?"TUN service installed.":"TUN service is ready.");
  }catch(System.ComponentModel.Win32Exception e){Note(e.NativeErrorCode==1223?"Service setup cancelled.":"Could not change the TUN service. Use the same Windows administrator account.");}
  catch{Note("Could not change the TUN service. Use the same Windows administrator account.");}
  finally{if(!closing){ServicePanel(mode);Lock(false);}}
 }
}
#endif
