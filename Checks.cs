using System;
using System.IO;
using System.Net;
using System.Linq;
using System.Threading.Tasks;
using System.Threading;
using System.IO.Pipes;
using System.Diagnostics;
class Checks{
 static void ProfilesTest(){
  var s=new Settings();s.Init();
  if(s.Routes.Count!=2||!s.Routes[0].Disabled||s.Routes[1].Name!="Default Russia"||s.AppIndex!=0)throw new Exception("Clean defaults");
  s.Routes.Add(new RouteSet());
  s.Routes.Add(new RouteSet{Name="Work",Direct="example.org,app:demo.exe",Block="app:DEMO.exe",Tunnel="app:browser.exe"});
  s.UseRoute(3);s.Init();
  if(s.Routes.Count!=3||s.RouteIndex!=2||s.AppIndex!=1||s.Direct!="example.org"||s.AppProfiles[1].Rules.Count!=2)throw new Exception("Migration");
  var rules=Engine.Rules(s);
  if(!rules.Contains("PROCESS-NAME,DEMO.exe,REJECT")||!rules.Contains("PROCESS-NAME,browser.exe,Relay")||!rules[0].StartsWith("PROCESS-NAME,"))throw new Exception("Rule priority");
  s.UseRoute(0);
  if(Engine.Rules(s).Length!=3||Engine.Rules(s).Last()!="MATCH,Relay")throw new Exception("Independent apps");
  s.AppIndex=0;s.UseRoute(2);
  if(Engine.Rules(s).Any(x=>x.StartsWith("PROCESS-NAME,"))||!Engine.Rules(s).Contains("DOMAIN-SUFFIX,example.org,DIRECT"))throw new Exception("Independent routing");
  s.Routes[1].Block="example.net";s.UseRoute(1);s.AppIndex=1;
  s.Save();s=Settings.Load();s.Init();
  if(s.Routes.Count!=4||s.RouteIndex<2||s.Block!="example.net"||s.AppProfiles.Count!=2||s.AppIndex!=1||s.Routes[1].Block!=Geo.Russia().Block)throw new Exception("Custom preset preservation");
  File.Delete(Settings.FileName);
  Console.WriteLine("PASS independent profiles, migration, priority, preset protection and persistence");
 }
 static void ServiceTest(string[] links){
  var s=new Settings{Mode=1,Port=0};s.Init();s.UseRoute(0);
  var listener=new System.Net.Sockets.TcpListener(IPAddress.Loopback,0);
  listener.Start();s.Port=((IPEndPoint)listener.LocalEndpoint).Port;listener.Stop();
  s.Profiles.Add(new Profile{Links=links.ToList(),Url="https://example.org/not-for-service"});
  var request=TunnelRequest.Create(s);
  request.Version=1;
  string json=Profile.Json.Serialize(request);
  if(json.Contains("not-for-service"))throw new Exception("Subscription URL in request");
  request.Port=80;
  try{request.Build();throw new Exception("Reserved port accepted");}catch(InvalidDataException){}
  request.Port=s.Port;request.Version=0;
  try{request.Build();throw new Exception("Wrong version accepted");}catch(InvalidDataException){}
  request.Version=1;
  using(var core=new Engine{InlineGroups=request.Groups})core.Start(request.Build(),links[0],false,true);
  Console.WriteLine("PASS TUN configuration and request validation");
  string name="v2client-test-"+Guid.NewGuid();
  var sid=System.Security.Principal.WindowsIdentity.GetCurrent().User;
  if(!TunnelService.Access(sid).AreAccessRulesProtected)throw new Exception("Service ACL");
  using(var server=new System.IO.Pipes.NamedPipeServerStream(name,System.IO.Pipes.PipeDirection.InOut,1,System.IO.Pipes.PipeTransmissionMode.Byte,System.IO.Pipes.PipeOptions.Asynchronous,8192,8192))
  using(var client=Frames.Connect(name)){
   var job=Task.Run(()=>{server.WaitForConnection();try{TunnelService.Session(server,System.Threading.CancellationToken.None);}catch{server.Dispose();throw;}});
   Frames.Write(client,json);
   try{
    foreach(string pair in new[]{"|ready 0","select 1|ok","select 0|ok","stop|stopped"}){
     var parts=pair.Split('|');
     if(parts[0]!="")Frames.Write(client,parts[0]);
     if(Frames.Read(client,128,10000)!=parts[1])throw new Exception("Session: "+parts[0]);
    }
   }finally{client.Dispose();if(!job.Wait(15000))throw new TimeoutException();}
  }
  Console.WriteLine("PASS local service IPC, engine startup, server selection and shutdown without TUN");
 }
 static void Require(bool ok,string name){
  if(!ok)throw new Exception(name);
 }
 static void Reject(Action action){
  try{action();}catch(InvalidDataException){return;}
  throw new Exception("Invalid request accepted");
 }
 static void ServiceRegression(){
  var settings=new Settings{Mode=1};settings.Init();settings.UseRoute(0);
  settings.Profiles.Add(new Profile{Links=new System.Collections.Generic.List<string>{"https://example.org:443","https://example.net:443"}});
  var request=TunnelRequest.Create(settings);
  request.Version=3;Reject(()=>request.Build());request.Version=2;
  request.Groups.Add("geoip:unrequested",new System.Collections.Generic.List<string>());
  Reject(()=>request.Build());request.Groups.Clear();
  request.Selected=2;Reject(()=>request.Build());request.Selected=0;
  request.Dns="file:///not-dns";Reject(()=>request.Build());request.Dns=settings.Dns;
  var sid=System.Security.Principal.WindowsIdentity.GetCurrent().User;
  var acl=TunnelService.Access(sid);
  var entries=acl.GetAccessRules(true,true,typeof(System.Security.Principal.SecurityIdentifier)).Cast<PipeAccessRule>().ToArray();
  Require(entries.Length==3&&entries.Any(x=>x.IdentityReference.Equals(sid)&&(x.PipeAccessRights&PipeAccessRights.CreateNewInstance)==0)
    &&entries.Any(x=>x.AccessControlType==System.Security.AccessControl.AccessControlType.Deny&&
      ((System.Security.Principal.SecurityIdentifier)x.IdentityReference).IsWellKnown(System.Security.Principal.WellKnownSidType.NetworkSid)),"Pipe permissions");
  Console.WriteLine("PASS protocol version, group, index, DNS and access policy");
  string name="v2client-test-"+Guid.NewGuid();
  using(var server=new NamedPipeServerStream(name,PipeDirection.InOut,1,PipeTransmissionMode.Byte,PipeOptions.Asynchronous,8192,8192))
  using(var client=Frames.Connect(name)){
   server.WaitForConnection();
   foreach(int length in new[]{-1,0,65,int.MaxValue}){
    client.Write(BitConverter.GetBytes(length),0,4);Reject(()=>Frames.Read(server,64,1000));
   }
   client.Write(BitConverter.GetBytes(2),0,4);client.WriteByte(65);
   try{Frames.Read(server,64,150);throw new Exception("Truncated frame");}catch(TimeoutException){}
  }
  Console.WriteLine("PASS malformed frames and bounded reads");
  using(var server=new NamedPipeServerStream(name,PipeDirection.InOut,1,PipeTransmissionMode.Byte,PipeOptions.Asynchronous,8192,8192))
  using(var client=Frames.Connect(name)){
   server.WaitForConnection();
   var startup=new TunnelClient();
   var open=Task.Run(()=>{try{startup.Handshake(client,"request");return false;}catch{return true;}});
   Require(Frames.Read(server,32,2000)=="request","missing handshake");
   startup.AbortStartup();
   Require(open.Wait(3000)&&open.Result&&!startup.Alive,"quit during handshake");
  }
  Console.WriteLine("PASS quit during startup");
  var listener=new System.Net.Sockets.TcpListener(IPAddress.Loopback,0);
  listener.Start();request.Port=((IPEndPoint)listener.LocalEndpoint).Port;listener.Stop();
  string json=Profile.Json.Serialize(request);
  var occupied=new System.Net.Sockets.TcpListener(IPAddress.Loopback,request.Port);
  occupied.Start();
  try{
   try{Engine.WaitForPort(request.Port);throw new Exception("Occupied port accepted");}catch(ApplicationException){}
   var releaseTask=Task.Run(()=>{Thread.Sleep(120);occupied.Stop();});
   Engine.WaitForPort(request.Port);releaseTask.Wait();
  }finally{occupied.Stop();}
  Console.WriteLine("PASS occupied port and delayed listener release");
  for(int round=0;round<4;round++){
   using(var server=new NamedPipeServerStream(name,PipeDirection.InOut,1,PipeTransmissionMode.Byte,PipeOptions.Asynchronous,8192,8192))
   using(var client=Frames.Connect(name))
   using(var hold=new ManualResetEventSlim())
   using(var started=new CountdownEvent(4))
   using(var lost=new ManualResetEventSlim()){
    var session=new TunnelClient();session.Lost+=()=>lost.Set();
    var worker=Task.Factory.StartNew(()=>{
     try{
      server.WaitForConnection();
      TunnelService.Session(server,CancellationToken.None,i=>{
       if(!started.IsSet)started.Signal();
       if(!hold.Wait(9000))throw new TimeoutException();
       if(i==-1)throw new IOException();
       return 37+i;
      });
     }catch(Exception){if(round!=1&&round!=2)throw;}
     finally{server.Dispose();}
    },TaskCreationOptions.LongRunning);
    try{
     session.Handshake(client,json);
     if(round==0||round==3){
      var probes=Enumerable.Range(0,4).Select(n=>Task.Factory.StartNew(()=>{
       try{return session.Call("delay "+(n%2));}catch(IOException){return "closed";}
      },TaskCreationOptions.LongRunning)).ToArray();
      Require(started.Wait(6000),"four concurrent probes");
      var timer=Stopwatch.StartNew();
      using(var sample=new ManualResetEventSlim())
      using(var stopMeter=new CancellationTokenSource()){
       var meter=session.Traffic(stopMeter.Token,(d,u)=>{if(d>=0&&u>=0)sample.Set();});
       Require(sample.Wait(4000),"meter starvation");
       stopMeter.Cancel();
       try{meter.Wait(1500);}catch(AggregateException){if(!meter.IsCanceled)throw;}
      }
      Require(session.Call("select 1")=="ok","switch during probes");
      Require(session.Call("close 0")=="ok","close streams during probes");
      if(round==0){
       hold.Set();
       Require(Task.WaitAll(probes,4000),"probe completion");
       for(int n=0;n<4;n++)Require(probes[n].Result==(37+n%2).ToString(),"probe result mismatch");
       Require(session.Call("delay -1")=="error"&&session.Alive,"isolated probe failure");
       Console.WriteLine("PASS four slow probes, live meter, switch, close and failure isolation");
      }
      timer.Restart();
      Require(session.Stop()&&session.Stop()&&!lost.IsSet,"clean stop");
      Require(timer.ElapsedMilliseconds<5000,"slow stop");
      hold.Set();
      Require(Task.WaitAll(probes,4000),"probe shutdown");
      Console.WriteLine("PASS disconnect and repeat stop in "+timer.ElapsedMilliseconds+" ms");
     }else if(round==1){
      client.Dispose();
      Require(worker.Wait(6000),"service did not release engine on client exit");
      Console.WriteLine("PASS dropped client and immediate port reuse");
     }else{
      server.Dispose();
      Require(lost.Wait(6000)&&!session.Alive,"missing service loss event");
      Console.WriteLine("PASS service interruption and client notification");
     }
    }finally{
     hold.Set();client.Dispose();
     Require(worker.Wait(9000),"session teardown");
    }
   }
   var release=Stopwatch.StartNew();
   Engine.WaitForPort(request.Port);
   Console.WriteLine("PASS port released after "+release.ElapsedMilliseconds+" ms");
  }
 }
 static void Formats(){
  Settings.Root=Path.Combine(Path.GetTempPath(),"v2client-"+Guid.NewGuid().ToString("N"));
  ProfilesTest();
  Func<string,string> b=x=>Convert.ToBase64String(System.Text.Encoding.UTF8.GetBytes(x));
  string id=Guid.NewGuid().ToString(),host="example.org:443";
  string key=Convert.ToBase64String(Enumerable.Range(1,32).Select(x=>(byte)x).ToArray());
  string[] links={
   "vmess://"+b(Profile.Json.Serialize(Profile.M("add","example.org","port","443","ps","Example","id",id,"net","ws","tls","tls","path","/","host","example.org"))),
   "vless://"+id+"@"+host+"?security=tls&type=grpc&serviceName=test",
   "vless://"+id+"@"+host+"?security=tls&type=xhttp&path=%2F",
   "trojan://demo@"+host+"?type=ws",
   "tuic://"+id+":demo@"+host+"?alpn=h3",
   "hysteria://"+host+"?auth=demo&peer=example.org",
   "hy2://demo@"+host,
   "anytls://demo@"+host,
   "ss://"+b("aes-256-gcm:demo@"+host),
   "ssr://"+b(host+":origin:aes-256-cfb:plain:"+b("demo")+"/?remarks="+b("Example")),
   "socks5://user:pass@"+host,"http://"+host,"https://"+host,
   "wireguard://"+Uri.EscapeDataString(key)+"@"+host+"?publickey="+Uri.EscapeDataString(key)+"&address=10.1.1.1%2F32"
  };
  ServiceTest(new[]{links[1],links[3]});
  foreach(var l in links){
   try{using(var e=new Engine())e.Start(new Settings(),l,true,true);Console.WriteLine("PASS "+l.Split(':')[0]);}
   catch(Exception ex){Console.WriteLine("FAIL "+l.Split(':')[0]+" "+ex.GetType().Name);Environment.ExitCode=1;}
  }
  if(Profile.Import("Sample",b(string.Join("\n",links)),false).Links.Count!=links.Length)Environment.ExitCode=1;
  if(Directory.Exists(Settings.Root)&&!Directory.EnumerateFileSystemEntries(Settings.Root).Any())Directory.Delete(Settings.Root);
 }
 static void Main(string[] args){
  Job.Init();Engine.Verify();
  ServicePointManager.SecurityProtocol=SecurityProtocolType.Tls12;
  if(args.Length!=1){Console.WriteLine("Specify an empty test directory, --formats, --service or --service-geo");return;}
  if(args[0]=="--service"){
   Settings.Root=Path.Combine(Path.GetTempPath(),"v2client-"+Guid.NewGuid().ToString("N"));
   try{ServiceRegression();}finally{if(Directory.Exists(Settings.Root))Directory.Delete(Settings.Root,true);}
   return;
  }
  if(args[0]=="--service-geo"){
   var demo=new Settings{Mode=1};demo.Init();demo.UseRoute(1);demo.Routes[1].Daily=false;
   var sample=new Profile{Links=new System.Collections.Generic.List<string>{"https://example.org:443"}};
   demo.Profiles.Add(sample);
   var a=new ApplicationProfile{Name="Test"};a.Rules.Add("demo.exe",1);demo.AddApplications(a,true);
   var json=Profile.Json.Serialize(TunnelRequest.Create(demo));
   var r=Profile.Json.Deserialize<TunnelRequest>(json);
   var config=r.Build();
   if(!Engine.Rules(demo).SequenceEqual(Engine.Rules(config)))throw new Exception("Rules changed");
   using(var e=new Engine{InlineGroups=r.Groups})e.Start(config,sample.Links[0],false,true);
   Console.WriteLine("PASS Default Russia + app rules, "+r.Groups.Count+" inline groups, "+json.Length+" characters");
   return;
  }
  if(args[0]=="--formats"){Formats();return;}
  var s=new Settings();var p=Profile.Import("3X-UI",Console.ReadLine(),true);
  s.Profiles.Add(p);Console.WriteLine("Imported "+p.Links.Count+" skipped "+p.Skipped);
  if(args.Length>0)Settings.Root=Path.GetFullPath(args[0]);
  if(File.Exists(Settings.FileName))throw new Exception("Test store exists");
  s.Save();s=Settings.Load();
  s.Direct="example.org,192.0.2.0/24,app:demo.exe";s.Block="example.net";s.Tunnel="example.com";
  s.Mode=1;
  using(var e=new Engine())e.Start(s,p.Links[0],false,true);
  Console.WriteLine("TUN + routing validated");
  s.Mode=2;
  var results=new int[p.Links.Count];
  Parallel.For(0,p.Links.Count,new ParallelOptions{MaxDegreeOfParallelism=4},i=>{
   var link=s.Profiles[0].Links[i];string id=(i+1)+" "+Profile.Parse(link)["type"];
   try{using(var e=new Engine()){
    e.Start(s,link,true,false);
    int ms=e.Delay();
    var r=(HttpWebRequest)WebRequest.Create("https://www.gstatic.com/generate_204");
    r.Proxy=new WebProxy("127.0.0.1",e.Port);r.Timeout=10000;r.KeepAlive=false;
    using(var resp=(HttpWebResponse)r.GetResponse()){
     Console.WriteLine(id+" "+ms+" ms HTTP "+(int)resp.StatusCode);
     if((int)resp.StatusCode==204){
      var psi=new System.Diagnostics.ProcessStartInfo(Path.Combine(Environment.SystemDirectory,"curl.exe"),"-q -sSf --max-time 12 --proxy socks5h://127.0.0.1:"+e.Port+" https://www.gstatic.com/generate_204 -o NUL -w %{http_code}"){UseShellExecute=false,CreateNoWindow=true,RedirectStandardOutput=true,RedirectStandardError=true};
      psi.EnvironmentVariables["NO_PROXY"]="";
      using(var curl=System.Diagnostics.Process.Start(psi)){
       string status=curl.StandardOutput.ReadToEnd();curl.WaitForExit();
       Console.WriteLine(id+" SOCKS5 "+status);
       if(status=="204"&&curl.ExitCode==0)results[i]=ms;
      }
     }
    }
   }}catch(Exception ex){Console.WriteLine(id+" "+(ex is ApplicationException?ex.Message:ex.GetType().Name));}
  });
  if(results.Any(n=>n==0))Environment.ExitCode=1;
  if(results.Any(n=>n>0))s.Profiles[0].Selected=Array.IndexOf(results,results.Where(n=>n>0).Min());
  s.Mode=2;s.Block=s.Tunnel=s.Direct="";s.Save();
 }
}
