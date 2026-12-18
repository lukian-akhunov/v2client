using System;
using System.IO;
using System.IO.Pipes;
using System.Net;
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
  lock(gate){stopping=true;if(pipe!=null)pipe.Dispose();}
  worker.Join(6500);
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
     try{Session(channel);}catch{try{Frames.Write(channel,"failed");}catch{}}
    }
   }catch{if(!stopping)Thread.Sleep(500);}
   finally{lock(gate){pipe=null;}}
  }
 }
 internal static void Session(PipeStream channel){
  var request=Profile.Json.Deserialize<TunnelRequest>(Frames.Read(channel,16000000,20000));
  var settings=request.Build();
#if CHECKS
  // The offline IPC test must never change Windows routes or DNS.
  settings.Mode=2;
#endif
  using(var core=new Engine{InlineGroups=request.Groups})
  using(var cancel=new CancellationTokenSource()){
   Engine.Verify();
   core.Start(settings,request.Links[request.Selected],false,false);
   if(core.Selected()!=Engine.Node(request.Selected))core.Select(request.Selected);
   long down=-1,up=-1;
   var traffic=core.Traffic(cancel.Token,(d,u)=>{Interlocked.Exchange(ref down,d);Interlocked.Exchange(ref up,u);});
   try{
    Frames.Write(channel,"ready "+core.SkippedCount);
    while(core.Alive){
     string command=Frames.Read(channel,64,60000);
     if(command=="stop")break;
     if(!core.Alive)throw new IOException();
     string result;
     if(command=="meter")result=Interlocked.Read(ref down)+" "+Interlocked.Read(ref up);
     else{
      var fields=command.Split(' ');int index;
      if(fields.Length!=2||!int.TryParse(fields[1],out index)||index < -1||index>=request.Links.Count)throw new InvalidDataException();
      try{
       if(fields[0]=="delay")result=core.Delay(index<0?"Relay":Engine.Node(index)).ToString();
       else if(fields[0]=="select"&&index>=0){core.Select(index);result="ok";}
       else if(fields[0]=="close"&&index>=0)result=core.CloseOldStreams(index)?"ok":"pending";
       else throw new InvalidDataException();
      }catch(ApplicationException){result="error";}catch(WebException){result="error";}
     }
     Frames.Write(channel,result);
    }
   }finally{cancel.Cancel();try{traffic.Wait(500);}catch{}}
   core.Dispose();
   if(core.ShutdownConfirmed)Frames.Write(channel,"stopped");
  }
 }
}
