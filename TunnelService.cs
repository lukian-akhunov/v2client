using System;
using System.Collections.Generic;
using System.IO;
using System.IO.Pipes;
using System.Net;
using System.Linq;
using System.Security.AccessControl;
using System.Security.Principal;
using System.ServiceProcess;
using System.Threading;
using System.Threading.Tasks;

sealed class TunnelService : ServiceBase {
 readonly SecurityIdentifier owner;
 readonly object gate=new object();
 NamedPipeServerStream pipe;
 Thread worker;
 volatile bool stopping;
 readonly CancellationTokenSource shutdown=new CancellationTokenSource();

 TunnelService(SecurityIdentifier sid){
  owner=sid;ServiceName=TunnelRequest.Service;CanShutdown=true;
 }
 static void Main(string[] args){
  if(args.Length!=1||Environment.UserInteractive||!WindowsIdentity.GetCurrent().IsSystem)return;
  Run(new TunnelService(new SecurityIdentifier(args[0])));
 }
 protected override void OnStart(string[] args){
  ServicePointManager.SecurityProtocol=SecurityProtocolType.Tls12;
  Engine.Verify();Job.Init();
  worker=new Thread(Listen){IsBackground=true};worker.Start();
 }
 protected override void OnStop(){
  NamedPipeServerStream current;
  lock(gate){stopping=true;current=pipe;}
  shutdown.Cancel();
  if(current!=null)current.Dispose();
  if(worker!=null)worker.Join(10000);
 }
 protected override void OnShutdown(){OnStop();}
 internal static PipeSecurity Access(SecurityIdentifier sid){
  var acl=new PipeSecurity();
  acl.SetAccessRuleProtection(true,false);
  acl.AddAccessRule(new PipeAccessRule(new SecurityIdentifier(WellKnownSidType.NetworkSid,null),PipeAccessRights.FullControl,AccessControlType.Deny));
  acl.AddAccessRule(new PipeAccessRule(new SecurityIdentifier(WellKnownSidType.LocalSystemSid,null),PipeAccessRights.FullControl,AccessControlType.Allow));
  acl.AddAccessRule(new PipeAccessRule(sid,PipeAccessRights.ReadWrite|PipeAccessRights.Synchronize,AccessControlType.Allow));
  return acl;
 }
 void Listen(){
  while(!stopping){
   try{
    using(var channel=new NamedPipeServerStream(TunnelRequest.Pipe,PipeDirection.InOut,1,PipeTransmissionMode.Byte,PipeOptions.Asynchronous,8192,8192,Access(owner))){
     lock(gate){if(stopping)return;pipe=channel;}
     channel.WaitForConnection();
     try{Session(channel,shutdown.Token);}
     catch(System.TimeoutException){}
     catch{if(!stopping)try{Frames.Write(channel,"failed");}catch{}}
    }
   }catch{if(!stopping)Thread.Sleep(500);}
   finally{lock(gate){pipe=null;}}
  }
 }
 [System.Runtime.InteropServices.DllImport("kernel32.dll",SetLastError=true)]
 static extern bool PeekNamedPipe(Microsoft.Win32.SafeHandles.SafePipeHandle pipe,IntPtr buffer,int size,IntPtr read,IntPtr available,IntPtr left);
 static void CheckPeer(PipeStream channel){
  if(!PeekNamedPipe(channel.SafePipeHandle,IntPtr.Zero,0,IntPtr.Zero,IntPtr.Zero,IntPtr.Zero))throw new EndOfStreamException();
 }
 internal static void Session(PipeStream channel,CancellationToken shutdown,Func<int,int> testDelay=null){
  var request=Profile.Json.Deserialize<TunnelRequest>(Frames.Read(channel,16000000,20000));
  var settings=request.Build();
#if CHECKS
  // Offline tests run the real engine and controller without changing routes or DNS.
  settings.Mode=2;
#endif
  using(var cancel=CancellationTokenSource.CreateLinkedTokenSource(shutdown))
  using(var core=new Engine{InlineGroups=request.Groups,SessionEnd=cancel.Token}){
   CheckPeer(channel);
   if(Engine.Rules(settings).Any(v=>v.StartsWith("PROCESS-NAME,")))Engine.CheckDetection();
   else Engine.Verify();
   Engine.WaitForPort(settings.Port);
   CheckPeer(channel);
   core.Start(settings,request.Links[request.Selected],false,false);
   CheckPeer(channel);
   if(core.Selected()!=Engine.Node(request.Selected))core.Select(request.Selected);
   long down=-1,up=-1;
   var traffic=core.Traffic(cancel.Token,(d,u)=>{Interlocked.Exchange(ref down,d);Interlocked.Exchange(ref up,u);});
   var work=new Operations(core,request.Links.Count,testDelay);
   try{
    Frames.Write(channel,"ready "+core.SkippedCount);
    while(core.Alive&&!cancel.IsCancellationRequested){
     string command=Frames.Read(channel,64,60000);
     if(command=="stop")break;
     if(!core.Alive)throw new IOException();
     string result=command=="meter"?Interlocked.Read(ref down)+" "+Interlocked.Read(ref up):work.Handle(command,request.Version);
     Frames.Write(channel,result);
    }
   }finally{
    cancel.Cancel();
    work.Drain(traffic);
   }
   core.Dispose();
   if(core.ShutdownConfirmed)Frames.Write(channel,"stopped");
  }
 }

 // Only the session thread touches the pipe and job table. Slow controller
 // requests run independently. Keep one mutation and up to four probes in flight.
 sealed class Operations {
  readonly Engine core;
  readonly int count;
#if CHECKS
  readonly Func<int,int> testDelay;
#endif
  readonly Dictionary<int,Task<string>> jobs=new Dictionary<int,Task<string>>();
  readonly HashSet<int> abandoned=new HashSet<int>();
  int serial,mutation;
  public Operations(Engine engine,int size,Func<int,int> probe){
   core=engine;count=size;
#if CHECKS
   testDelay=probe;
#endif
  }
  public string Handle(string command,int version){
   var fields=command.Split(' ');int n;
   if(fields.Length!=2||!int.TryParse(fields[1],out n))throw new InvalidDataException();
   string verb=fields[0];
   foreach(var key in abandoned.Where(k=>jobs[k].IsCompleted).ToArray()){
    jobs.Remove(key);abandoned.Remove(key);
   }
   if(version==2&&verb=="forget"){
    if(n==mutation||!jobs.ContainsKey(n))return "error";
    abandoned.Add(n);return "ok";
   }
   if(version==2&&verb=="poll"){
    if(abandoned.Contains(n))return "error";
    Task<string> job;
    if(!jobs.TryGetValue(n,out job))return "error";
    if(!job.IsCompleted)return "wait";
    jobs.Remove(n);
    if(n==mutation)mutation=0;
    return job.Status==TaskStatus.RanToCompletion?job.Result:"error";
   }
   bool probe=verb=="delay";
   if((!probe&&verb!="select"&&verb!="close")||n<(probe?-1:0)||n>=count)throw new InvalidDataException();
   if(version==1)return Run(verb,n);
   if(probe?jobs.Count-(mutation==0?0:1)>=4:mutation!=0)return "busy";
   int id=checked(++serial);
   if(!probe)mutation=id;
   jobs.Add(id,Task.Run(()=>Run(verb,n)));
   return "job "+id;
  }
  string Run(string verb,int index){
   try{
    core.SessionEnd.ThrowIfCancellationRequested();
    if(verb=="delay"){
#if CHECKS
     if(testDelay!=null)return testDelay(index).ToString();
#endif
     return core.Delay(index<0?"Relay":Engine.Node(index)).ToString();
    }
    if(verb=="select"){core.Select(index);return "ok";}
    return core.CloseOldStreams(index)?"ok":"pending";
   }catch(Exception){return "error";}
  }
  public void Drain(Task traffic){
   var tasks=new List<Task>{traffic};
   tasks.AddRange(jobs.Values);
   try{Task.WaitAll(tasks.ToArray(),1200);}catch(AggregateException){}
  }
 }
}
