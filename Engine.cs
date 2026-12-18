using System;
using System.IO;
using System.Net;
using System.Net.Sockets;
using System.Linq;
using System.Text;
using System.Diagnostics;
using System.Runtime.InteropServices;
using System.Threading;
using System.Threading.Tasks;
using System.Collections.Generic;
using System.Security.Cryptography;
using System.Text.RegularExpressions;
using Microsoft.Win32;
using Map=System.Collections.Generic.Dictionary<string,object>;

interface TunnelSession {
 bool Alive{get;}
 int Skipped{get;}
 event Action Lost;
 void Start(Settings s);
 string Call(string command);
 Task Traffic(CancellationToken token,Action<long,long> publish);
 bool Stop();
}

partial class Engine : IDisposable {
 public Process Child;
 public CancellationToken SessionEnd {get;set;}
 public TunnelSession Session {get;set;}
 public Dictionary<string,List<string>> InlineGroups {get;set;}
 volatile bool tunFailed,listenFailed;
 bool tunActive,testingBatch,scratch;
 volatile int rejected=-1;
 readonly HashSet<int> invalid=new HashSet<int>();
 readonly List<int> order=new List<int>();
 public int SkippedCount{get{return Session==null?invalid.Count:Session.Skipped;}}
 void Inspect(object sender,DataReceivedEventArgs args){
  string line=(args.Data??"").ToLowerInvariant();
  if(line.Contains("level=error")||line.Contains("failed")||line.Contains("level=fatal")){
   if(line.Contains("proxy ")){
    var m=Regex.Match(line,@"msg=""(?:parse config error: )?proxy (\d+):");
    int which;if(m.Success&&int.TryParse(m.Groups[1].Value,out which))rejected=which;
   }
   if(line.Contains("tun"))tunFailed=true;
   if(line.Contains("listen")||line.Contains("bind:"))listenFailed=true;
  }
 }
 public int Port,Control;
 string key=Guid.NewGuid().ToString("N");
 public static string Exe=Path.Combine(AppDomain.CurrentDomain.BaseDirectory,"mihomo.exe");
 public static void Verify(){
  using(var f=File.OpenRead(Exe))using(var h=SHA256.Create())
   if(BitConverter.ToString(h.ComputeHash(f)).Replace("-","")!="91252A65F22B21FE9185872F38B58E793C994BD2A3749DF2327612C827EEF292")throw new ApplicationException("Engine integrity check failed. Restore the original mihomo.exe.");
 }
 // The old engine can exit slightly before Windows releases its listener.
 public static void WaitForPort(int port){
  var timer=Stopwatch.StartNew();
  for(;;){
   var listener=new TcpListener(IPAddress.Loopback,port);
   try{listener.ExclusiveAddressUse=true;listener.Start();return;}
   catch(SocketException e){
    if(e.SocketErrorCode!=SocketError.AddressAlreadyInUse||timer.ElapsedMilliseconds>=900)
     throw new ApplicationException("Local port unavailable. Change the port in Settings.");
   }finally{listener.Stop();}
   Thread.Sleep(50);
  }
 }
 static int Free(){for(int i=0;i<100;i++){int port=20000+(Guid.NewGuid().GetHashCode() & 16383);var t=new TcpListener(IPAddress.Loopback,port);try{t.Start();return port;}catch(SocketException){}finally{t.Stop();}}throw new ApplicationException("No free local port.");}
 static void Add(List<string> rules,string input,string dest){
  foreach(string raw in input.Split(new[]{',','\r','\n'},StringSplitOptions.RemoveEmptyEntries)){
   string v=raw.Trim();if(v=="")continue;
   if(Regex.IsMatch(v,@"^(geoip|geosite):[a-z0-9._@!-]+$",RegexOptions.IgnoreCase)){
    rules.Add("RULE-SET,"+v.ToLowerInvariant()+","+dest+(v.StartsWith("geoip:",StringComparison.OrdinalIgnoreCase)?",no-resolve":""));continue;
   }
   if(v.StartsWith("domain:",StringComparison.OrdinalIgnoreCase))v=v.Substring(7);
   if(v.StartsWith("full:",StringComparison.OrdinalIgnoreCase)){
    if(Uri.CheckHostName(v.Substring(5))!=UriHostNameType.Dns)throw new ApplicationException("Invalid exact hostname.");
    rules.Add("DOMAIN,"+v.Substring(5)+","+dest);continue;
   }
   if(v.StartsWith("app:",StringComparison.OrdinalIgnoreCase)){
    if(!Regex.IsMatch(v.Substring(4),@"^[\w. ()+&@#\x27-]+\.exe$",RegexOptions.IgnoreCase))throw new ApplicationException("Use app:program.exe for application rules.");
    rules.Add("PROCESS-NAME,"+v.Substring(4)+","+dest);continue;
   }
   var a=v.Split('/');IPAddress ip;
   if(IPAddress.TryParse(a[0],out ip)){
    bool six=ip.AddressFamily==AddressFamily.InterNetworkV6;int max=six?128:32,n=max;
    if(a.Length>2||a.Length==2&&(!int.TryParse(a[1],out n)||n<0||n>max))throw new ApplicationException("Invalid subnet prefix.");
    rules.Add((six?"IP-CIDR6,":"IP-CIDR,")+ip+"/"+n+","+dest+",no-resolve");
   }else{
    v=v.TrimStart('*','.');if(Uri.CheckHostName(v)!=UriHostNameType.Dns)throw new ApplicationException("Use a domain, subnet, geosite:group or geoip:group.");
    rules.Add("DOMAIN-SUFFIX,"+new System.Globalization.IdnMapping().GetAscii(v)+","+dest);
   }
  }
 }
 public static RouteSet Route(Settings s){
  var r=s.Routes.Count==0?new RouteSet():s.Routes[s.RouteIndex].Copy();
  if(r.Disabled)return RouteSet.Off();
  r.Direct=s.Direct;r.Tunnel=s.Tunnel;r.Block=s.Block;r.Policy=s.Policy;r.Lan=s.Lan;return r;
 }
 public static string[] Rules(Settings s){
  var routes=RouteRules(Route(s));
  if(s.AppIndex==0)return routes;
  var apps=new List<string>();
  string[] targets={"Relay","DIRECT","REJECT"};
  foreach(var item in s.AppProfiles[s.AppIndex].Rules){
   if(item.Key.IndexOfAny(new[]{',','\r','\n'})>=0)throw new FormatException();
   Add(apps,"app:"+item.Key,targets[item.Value]);
  }
  return apps.Concat(routes).ToArray();
 }
 public static string[] RouteRules(RouteSet r){
  if(r.Disabled)return new[]{"MATCH,Relay"};
  var rules=new List<string>();
  foreach(string part in r.Order.Split('-')){
   if(part=="block")Add(rules,r.Block,"REJECT");
   if(part=="proxy")Add(rules,r.Tunnel,"Relay");
   if(part=="direct")Add(rules,r.Direct,"DIRECT");
  }
  if(r.Lan)Add(rules,"localhost,local,127.0.0.0/8,10.0.0.0/8,192.168.0.0/16,172.16.0.0/12,169.254.0.0/16,::1,fc00::/7,fe80::/10","DIRECT");
  if(r.Strategy=="IPIfNonMatch")rules=rules.OrderBy(rule=>rule.EndsWith(",no-resolve")?1:0).ToList();
  if(r.Strategy!="AsIs")rules=rules.Select(rule=>rule.Replace(",no-resolve","")).ToList();
  rules=rules.OrderBy(rule=>rule.StartsWith("PROCESS-NAME,")?0:1).ToList();
  rules.Add("MATCH,"+(r.Policy==0?"Relay":"DIRECT"));return rules.ToArray();
 }
 public string Config(Settings s,string link,bool check){
  var m=Profile.Parse(link);m["name"]="Relay";
  var cfg=Profile.M("mixed-port",Port,"allow-lan",false,"bind-address","127.0.0.1","mode","rule","ipv6",true,"log-level","warning",
   "external-controller","127.0.0.1:"+Control,"secret",key,"proxies",new[]{m},"rules",check?new[]{"MATCH,Relay"}:Rules(s));
  if((!check||testingBatch)&&s.Profiles.Count>0){
   var links=s.Profiles[s.Active].Links;int selected=links.IndexOf(link);
   if(selected>=0){
    order.Clear();var nodes=new List<Map>();var names=new List<string>();
    foreach(int i in Enumerable.Range(0,links.Count).OrderBy(i=>i==selected?0:1)){
     if(invalid.Contains(i))continue;
     order.Add(i);var node=Profile.Parse(links[i]);node["name"]=Node(i);nodes.Add(node);names.Add(Node(i));
    }
    cfg["proxies"]=nodes;
    cfg["proxy-groups"]=new[]{Profile.M("name","Relay","type","select","proxies",names)};
    cfg["profile"]=Profile.M("store-selected",false);
   }
  }
  if(!check&&s.Mode==1){
   cfg["tun"]=Profile.M("enable",true,"device","v2client","stack","mixed","auto-route",true,"auto-detect-interface",true,"strict-route",true,"dns-hijack",new[]{"any:53","tcp://any:53"});
  }
  if(!check){if(((string[])cfg["rules"]).Any(rule=>rule.StartsWith("PROCESS-NAME,")))cfg["find-process-mode"]="strict";Geo.Configure(cfg,s,InlineGroups);}
  return Profile.Json.Serialize(cfg);
 }
 public bool Alive{get{return Session!=null?Session.Alive:Child!=null&&!Child.HasExited;}}
 public void Start(Settings s,string link,bool check,bool validate,bool batch=false){
  if(Session!=null){Session.Start(s);return;}
  scratch=check;testingBatch=batch;
  while(true){
   rejected=-1;tunFailed=false;listenFailed=false;
   SessionEnd.ThrowIfCancellationRequested();
   try{Launch(s,link,check,validate);return;}
   catch(ApplicationException){
    if(Child==null||!Child.HasExited)throw;
    Child.WaitForExit();
    if(rejected<0||rejected>=order.Count||order.Count<2||invalid.Count>=12)throw;
    int bad=order[rejected];
    if(!batch&&bad==s.Profiles[s.Active].Selected)throw new ApplicationException("The selected server has an unsupported configuration. Choose another or refresh the subscription.");
    if(!invalid.Add(bad))throw;
    Dispose();
   }
  }
 }
 void Launch(Settings s,string link,bool check,bool validate){
  Port=check?Free():s.Port;do{Control=Free();}while(Control==Port);
  string json=detection?DetectionConfig():Config(s,link,check);tunActive=!check&&!validate&&s.Mode==1;
  var dir=Path.Combine(Settings.Root,"engine"+(check?Port.ToString():""));
  Directory.CreateDirectory(dir);
  var psi=new ProcessStartInfo(Exe,"-d \""+dir+"\" -f -"+(validate?" -t":"")){WorkingDirectory=dir,UseShellExecute=false,CreateNoWindow=true,RedirectStandardInput=true,RedirectStandardOutput=true,RedirectStandardError=true};
  SessionEnd.ThrowIfCancellationRequested();
  Child=Process.Start(psi);
  Job.Attach(Child);
  Child.OutputDataReceived+=Inspect;Child.ErrorDataReceived+=Inspect;Child.BeginOutputReadLine();Child.BeginErrorReadLine();
  byte[] bytes=Encoding.UTF8.GetBytes(json);Child.StandardInput.BaseStream.Write(bytes,0,bytes.Length);Child.StandardInput.Close();
  if(validate){if(!Child.WaitForExit(15000)||Child.ExitCode!=0)throw new ApplicationException("Engine rejected this configuration.");return;}
  var startup=Stopwatch.StartNew();
  while(startup.ElapsedMilliseconds<15000&&Alive){
   SessionEnd.ThrowIfCancellationRequested();
   if(listenFailed||(!check&&s.Mode==1&&tunFailed))break;
   try{
    Api("/version",400);
    if(!check&&s.Mode==1&&!AdapterUp()){Thread.Sleep(100);continue;}
    using(var tcp=new TcpClient("127.0.0.1",Port))if(!listenFailed)return;
   }catch{Thread.Sleep(85);}
  }
  throw new ApplicationException("Engine could not start. Check the port, server settings and TUN permissions.");
 }
 // Never send the service controller secret to another process racing the local port.
 [DllImport("iphlpapi.dll")]
 static extern uint GetExtendedTcpTable(IntPtr table,ref int length,bool sort,int family,int kind,int reserved);
#if CHECKS
 static int reportedRestriction;
#endif
 void CheckController(){
#if !SERVICE
  if(InlineGroups==null)return;
#endif
  var child=Child;
  if(child==null||child.HasExited)throw new IOException();
  for(int attempt=0;attempt<3;attempt++){
  int length=0;
  uint status=GetExtendedTcpTable(IntPtr.Zero,ref length,false,2,3,0);
#if CHECKS
  if(status==5){
   if(Interlocked.Exchange(ref reportedRestriction,1)==0)Console.WriteLine("SKIP TCP owner lookup: unavailable in restricted token");
   return;
  }
#endif
  if(status!=122||length<4||length>16777216)throw new IOException();
  IntPtr table=Marshal.AllocHGlobal(length);
  try{
   int capacity=length;
   uint result=GetExtendedTcpTable(table,ref length,false,2,3,0);
   if(result==122)continue;
   if(result!=0)throw new IOException();
   int count=Marshal.ReadInt32(table);
   if(count<0||count>(capacity-4)/24)throw new IOException();
   for(int i=0;i<count;i++){
    int offset=4+24*i;
    if(Marshal.ReadInt32(table,offset+4)==0x0100007f&&
       Marshal.ReadByte(table,offset+8)*256+Marshal.ReadByte(table,offset+9)==Control&&
       Marshal.ReadInt32(table,offset+20)==child.Id&&!child.HasExited)return;
   }
   throw new IOException();
  }finally{Marshal.FreeHGlobal(table);}
  }
  throw new IOException();
 }
 public Map Api(string path,int timeout){
  CheckController();
  var req=(HttpWebRequest)WebRequest.Create("http://127.0.0.1:"+Control+path);req.Proxy=null;req.AllowAutoRedirect=false;req.KeepAlive=false;req.Headers["Authorization"]="Bearer "+key;req.ServicePoint.ConnectionLimit=16;req.Timeout=req.ReadWriteTimeout=timeout;
  using(SessionEnd.Register(req.Abort))
  try{using(var r=req.GetResponse())using(var rd=new StreamReader(r.GetResponseStream()))return Profile.Json.Deserialize<Map>(rd.ReadToEnd());}
  catch(WebException ex){if(ex.Response!=null)ex.Response.Dispose();throw;}
 }
 public static string Node(int index){return "Server"+index;}
 public string Selected(){return Convert.ToString(Api("/proxies/Relay",2400)["now"]);}
 void Command(string path,string method,string json){
  CheckController();
  var req=(HttpWebRequest)WebRequest.Create("http://127.0.0.1:"+Control+path);
  req.Method=method;req.AllowAutoRedirect=false;req.Proxy=null;req.KeepAlive=false;req.Timeout=req.ReadWriteTimeout=3000;
  req.Headers["Authorization"]="Bearer "+key;
  using(SessionEnd.Register(req.Abort)){
  if(json!=null){
   req.ContentType="application/json";var body=Encoding.UTF8.GetBytes(json);
   req.ContentLength=body.Length;
   using(var stream=req.GetRequestStream())stream.Write(body,0,body.Length);
  }
  using(var response=req.GetResponse()){}
  }
 }
 public void Select(int index){
  if(Session!=null){if(Session.Call("select "+index)!="ok")throw new IOException();return;}
  string target=Node(index);
  Command("/proxies/Relay","PUT",Profile.Json.Serialize(Profile.M("name",target)));
  if(Selected()!=target)throw new ApplicationException("Server change could not be verified.");
 }
 public bool CloseOldStreams(int index){
  try{
   if(Session!=null)return Session.Call("close "+index)=="ok";
   var rows=Api("/connections",2500)["connections"] as System.Collections.IEnumerable;
   if(rows==null)return true;
   var ids=new List<string>();
   foreach(Map row in rows){
    var chain=row["chains"] as System.Collections.IEnumerable;
    if(chain!=null&&chain.Cast<object>().Any(h=>Convert.ToString(h)==Node(index)))
     ids.Add(Uri.EscapeDataString((string)row["id"]));
   }
   var cleanup=Stopwatch.StartNew();
   Parallel.ForEach(ids,new ParallelOptions{MaxDegreeOfParallelism=6,CancellationToken=SessionEnd},id=>{
    if(cleanup.ElapsedMilliseconds>4500)throw new TimeoutException();
    try{Command("/connections/"+id,"DELETE",null);}catch(WebException ex){
     var response=ex.Response as HttpWebResponse;
     if(response==null||response.StatusCode!=HttpStatusCode.NotFound)throw;
     response.Dispose();
    }
   });
   return true;
  }catch{return false;}
 }
 public int Delay(string node="Relay"){
  if(Session!=null){
   int result;
   if(int.TryParse(Session.Call("delay "+(node=="Relay"?"-1":node.Substring(6))),out result))return result;
   throw new ApplicationException("The selected server failed both HTTPS checks. Try another server.");
  }
  if(node.StartsWith("Server")&&invalid.Contains(int.Parse(node.Substring(6))))throw new ApplicationException("Unsupported server configuration.");
  foreach(string url in new[]{"https://www.gstatic.com/generate_204","https://www.cloudflare.com/cdn-cgi/trace"}){
   SessionEnd.ThrowIfCancellationRequested();
   try{int n=Convert.ToInt32(Api("/proxies/"+node+"/delay?timeout=5000&url="+Uri.EscapeDataString(url),6500)["delay"]);if(n>0)return n;}catch{}
  }
  throw new ApplicationException("The selected server failed both HTTPS checks. Try another server.");
 }
 void DisableTun(){
  CheckController();
  var req=(HttpWebRequest)WebRequest.Create("http://127.0.0.1:"+Control+"/configs");
  req.Proxy=null;req.AllowAutoRedirect=false;req.KeepAlive=false;req.Method="PATCH";req.ContentType="application/json";req.Timeout=req.ReadWriteTimeout=2000;
  req.Headers["Authorization"]="Bearer "+key;
  var body=Encoding.UTF8.GetBytes("{\"tun\":{\"enable\":false}}");
  req.ContentLength=body.Length;
  using(var stream=req.GetRequestStream())stream.Write(body,0,body.Length);
  using(var response=req.GetResponse()){}
 }
 static bool AdapterUp(){
  return System.Net.NetworkInformation.NetworkInterface.GetAllNetworkInterfaces().Any(x=>x.Name=="v2client"&&x.OperationalStatus==System.Net.NetworkInformation.OperationalStatus.Up);
 }
 public bool ShutdownConfirmed=true;
 public void Dispose(){
  if(Session!=null){ShutdownConfirmed=Session.Stop();return;}
  if(Child==null)return;
  try{if(tunActive&&Alive)DisableTun();}catch{}
  ShutdownConfirmed=false;
  for(int attempt=0;attempt<2&&!ShutdownConfirmed;attempt++){
   try{if(Alive)Child.Kill();}catch{}
   try{ShutdownConfirmed=Child.HasExited||Child.WaitForExit(1250);}catch{}
  }
  Child.Dispose();Child=null;
  if(tunActive&&ShutdownConfirmed){
   try{
    var timer=Stopwatch.StartNew();
    while(AdapterUp()&&timer.ElapsedMilliseconds<1500)Thread.Sleep(75);
    if(AdapterUp())ShutdownConfirmed=false;
   }catch{ShutdownConfirmed=false;}
  }
  if(!ShutdownConfirmed||!scratch)return;
  try{var d=Path.Combine(Settings.Root,"engine"+Port);if(Directory.Exists(d)){foreach(var f in new[]{"cache.db","config.yaml"})File.Delete(Path.Combine(d,f));Directory.Delete(d);}}catch{}
 }
}
static class Job{
 [DllImport("kernel32.dll")]static extern IntPtr CreateJobObject(IntPtr a,string b);
 [DllImport("kernel32.dll")]static extern bool SetInformationJobObject(IntPtr j,int t,IntPtr p,uint size);
 [DllImport("kernel32.dll")]static extern bool AssignProcessToJobObject(IntPtr j,IntPtr p);
 static IntPtr handle;
 public static void Init(){
  handle=CreateJobObject(IntPtr.Zero,null);
  int size=IntPtr.Size==8?144:112;
  var mem=Marshal.AllocHGlobal(size);
  try{Marshal.Copy(new byte[size],0,mem,size);Marshal.WriteInt32(mem,16,0x2000);if(!SetInformationJobObject(handle,9,mem,(uint)size))throw new ApplicationException("Cannot initialize engine cleanup.");}finally{Marshal.FreeHGlobal(mem);}
 }
 public static void Attach(Process p){if(!AssignProcessToJobObject(handle,p.Handle)){p.Kill();throw new ApplicationException("Windows denied engine process management.");}}
}
static class SystemProxy{
 const string PathKey=@"Software\Microsoft\Windows\CurrentVersion\Internet Settings";
 static string Backup{get{return Path.Combine(Settings.Root,"proxy.restore");}}
 [DllImport("wininet.dll")]static extern bool InternetSetOption(IntPtr h,int option,IntPtr buffer,int len);
 static void Notify(){InternetSetOption(IntPtr.Zero,39,IntPtr.Zero,0);InternetSetOption(IntPtr.Zero,37,IntPtr.Zero,0);}
 static bool watching;
 public static void Watch(int pid){
  try{using(var parent=Process.GetProcessById(pid))parent.WaitForExit();}catch(ArgumentException){}
  bool acquired=false;
  using(var gate=new Mutex(false,@"Local\Lumen_764603B0")){
   try{try{acquired=gate.WaitOne(1200);}catch(AbandonedMutexException){acquired=true;}
    if(acquired)Restore();
   }finally{if(acquired)gate.ReleaseMutex();}
  }
 }
 public static void Enable(int port){
  Restore();
  using(var k=Registry.CurrentUser.OpenSubKey(PathKey,true)){
   string endpoint="127.0.0.1:"+port;
   string[] old={endpoint,(string)k.GetValue("ProxyServer"),Convert.ToString(k.GetValue("ProxyEnable",0)),(string)k.GetValue("ProxyOverride")};
   if(!watching)using(var current=Process.GetCurrentProcess()){
    using(var watcher=Process.Start(new ProcessStartInfo(current.MainModule.FileName,"--watch "+current.Id){UseShellExecute=false,CreateNoWindow=true})){watching=true;}
   }
   File.WriteAllText(Backup,Profile.Json.Serialize(old));
   k.SetValue("ProxyServer",endpoint);k.SetValue("ProxyOverride","localhost;127.*;[::1]");k.SetValue("ProxyEnable",1);
  }Notify();
 }
 public static void Restore(){
  if(!File.Exists(Backup))return;
  var old=Profile.Json.Deserialize<string[]>(File.ReadAllText(Backup));
  using(var k=Registry.CurrentUser.OpenSubKey(PathKey,true)){
   if((string)k.GetValue("ProxyServer")==old[0]){
    k.SetValue("ProxyEnable",int.Parse(old[2]));
    if(old[1]==null)k.DeleteValue("ProxyServer",false);else k.SetValue("ProxyServer",old[1]);
    if(old[3]==null)k.DeleteValue("ProxyOverride",false);else k.SetValue("ProxyOverride",old[3]);
   }
  }Notify();File.Delete(Backup);
 }
}

