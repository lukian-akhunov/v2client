using System;
using System.IO;
using System.Net;
using System.Linq;
using System.Threading.Tasks;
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
  if(args.Length!=1){Console.WriteLine("Specify an empty test directory or --formats");return;}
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
