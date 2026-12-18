using System;
using System.IO;
using System.Collections.Generic;
using System.Linq;
using System.Net;
using System.Text;
using System.Text.RegularExpressions;
using System.Security.Cryptography;
using Map=System.Collections.Generic.Dictionary<string,object>;

public class IncyRoute {
 public string Name,RemoteDns,DomesticDns,RemoteDNSDomain,DomesticDNSDomain,Geositeurl,Geoipurl,DomainStrategy,RouteOrder,RemoteDNSType,DomesticDNSType;
 public string[] DirectSites,DirectIp,BlockSites,BlockIp,ProxySites,ProxyIp;
 public bool FakeDNS,GlobalProxy=true,bypassPrivateIPs=true;
 public Dictionary<string,string> DnsHosts;
 static string Lines(string[] a,string[] b){return string.Join("\r\n",(a??new string[0]).Concat(b??new string[0]));}
 public static RouteSet Parse(string text){
  var json=text.Replace("&#x20;"," ").Replace(@"\:",":").Replace("\\\r\n","\n").Replace("\\\n","\n").Trim().TrimEnd('\\');
  var p=Profile.Json.Deserialize<IncyRoute>(json);
  if(p==null||String.IsNullOrWhiteSpace(p.Name)||p.Name.Length>55||p.DirectSites==null&&p.ProxySites==null&&p.BlockSites==null&&p.DirectIp==null&&p.BlockIp==null&&p.ProxyIp==null)throw new ApplicationException("Paste an Incy routing profile with a name and rule arrays.");
  if(new[]{p.RemoteDNSType,p.DomesticDNSType}.Any(v=>!string.IsNullOrEmpty(v)&&v!="DoH"))throw new ApplicationException("Only DNS over HTTPS is supported for profile DNS.");
  var r=new RouteSet{Name=p.Name.Trim(),Direct=Lines(p.DirectSites,p.DirectIp),Tunnel=Lines(p.ProxySites,p.ProxyIp),Block=Lines(p.BlockSites,p.BlockIp),Lan=p.bypassPrivateIPs,Policy=p.GlobalProxy?0:1,Order=p.RouteOrder??"block-proxy-direct",Strategy=p.DomainStrategy??"AsIs",Remote=p.RemoteDns??p.RemoteDNSDomain??"",Domestic=p.DomesticDns??p.DomesticDNSDomain??"",Fake=p.FakeDNS,SiteUrl=p.Geositeurl??Geo.Sites,IpUrl=p.Geoipurl??Geo.Ips};
  if(p.DnsHosts!=null)r.HostLines=string.Join("\r\n",p.DnsHosts.Select(k=>k.Key+" "+k.Value));
  Geo.Validate(r);return r;
 }
}
static class Geo {
 public const string Sites="https://cdn.jsdelivr.net/gh/hydraponique/roscomvpn-geosite/release/geosite.dat",Ips="https://cdn.jsdelivr.net/gh/hydraponique/roscomvpn-geoip/release/geoip.dat";
 public static RouteSet Russia(){
  return new RouteSet{Name="Default Russia",Order="block-proxy-direct",Strategy="IPIfNonMatch",Remote="https://8.8.8.8/dns-query",Domestic="https://77.88.8.8/dns-query",Fake=false,HostLines="lkfl2.nalog.ru 213.24.64.175\r\nlknpd.nalog.ru 213.24.64.181",
   Block="geosite:win-spy\r\ngeosite:torrent\r\ngeosite:category-ads",
   Tunnel="geosite:google-play\r\ngeosite:github\r\ngeosite:twitch-ads\r\ngeosite:youtube\r\ngeosite:telegram",
   Direct="geosite:private\r\ngeosite:category-ru\r\ngeosite:whitelist\r\ngeosite:microsoft\r\ngeosite:apple\r\ngeosite:epicgames\r\ngeosite:riot\r\ngeosite:escapefromtarkov\r\ngeosite:steam\r\ngeosite:twitch\r\ngeosite:pinterest\r\ngeosite:faceit\r\ndomain:elderscrollsonline.com\r\ngeoip:private\r\ngeoip:direct\r\n159.100.230.0/24\r\n195.122.154.0/23\r\n198.20.198.0/24\r\n198.20.200.0/24"};
 }
 public static string[] Orders={"block-proxy-direct","block-direct-proxy","proxy-direct-block","proxy-block-direct","direct-proxy-block","direct-block-proxy"};
 public static bool Needed(RouteSet r){return Regex.IsMatch(r.Direct+"\n"+r.Block+"\n"+r.Tunnel,@"(?im)(^|,)\s*geo(site|ip):");}
 public static void Validate(RouteSet r){
  if(!Orders.Contains(r.Order)||!new[]{"AsIs","IPIfNonMatch","IPOnDemand"}.Contains(r.Strategy))throw new ApplicationException("Unsupported route order or domain strategy.");
  foreach(string url in new[]{r.Remote,r.Domestic,r.SiteUrl,r.IpUrl}){
   Uri u;if(url!=""&&(!Uri.TryCreate(url,UriKind.Absolute,out u)||u.Scheme!="https"||u.UserInfo!=""||u.Fragment!=""))throw new ApplicationException("Use HTTPS URLs without fragments or credentials.");
  }
  if(Needed(r)&&(r.SiteUrl==""||r.IpUrl==""))throw new ApplicationException("Set both geo download URLs.");
  Hosts(r);Engine.RouteRules(r);
 }
 static Map Hosts(RouteSet r){
  var hosts=new Map();
  foreach(string entry in r.HostLines.Split(new[]{'\n','\r'},StringSplitOptions.RemoveEmptyEntries)){
   if(entry.Trim()=="")continue;
   var pair=Regex.Split(entry.Trim(),@"\s+");IPAddress ip;
   if(pair.Length!=2||Uri.CheckHostName(pair[0])!=UriHostNameType.Dns||!IPAddress.TryParse(pair[1],out ip))throw new ApplicationException("Enter one hostname and IP per line, separated by a space.");
   hosts[pair[0]]=ip.ToString();
  }return hosts;
 }
 static string Hash(byte[] bytes){using(var sha=SHA256.Create())return BitConverter.ToString(sha.ComputeHash(bytes)).Replace("-","").ToLowerInvariant();}
 static string Folder(RouteSet r){return Path.Combine(Settings.Root,"Geo",Hash(Encoding.UTF8.GetBytes(r.SiteUrl+"\n"+r.IpUrl)).Substring(0,24));}
 static string Index(RouteSet r){return Path.Combine(Folder(r),"active.txt");}
 static string[] Info(RouteSet r){
  if(!File.Exists(Index(r)))return null;var lines=File.ReadAllLines(Index(r));
  if(lines.Length!=2||lines.Any(v=>!Regex.IsMatch(v,"^[0-9a-f]{64}$")||!File.Exists(Path.Combine(Folder(r),v+".dat"))))return null;
  return lines;
 }
 public static string Status(RouteSet r){
  var i=Info(r);return i==null?"No local files. Download before using geo categories.":"Saved "+File.GetLastWriteTime(Index(r)).ToString("g")+"   ·   GeoSite "+i[0].Substring(0,10)+"   ·   GeoIP "+i[1].Substring(0,10);
 }
 static byte[] Fetch(string url){
  var req=(HttpWebRequest)WebRequest.Create(url);req.Timeout=20000;req.ReadWriteTimeout=20000;req.AllowAutoRedirect=false;req.UserAgent="v2client/2.4";
  using(var response=(HttpWebResponse)req.GetResponse())using(var stream=response.GetResponseStream())using(var memory=new MemoryStream()){
   if(response.StatusCode!=HttpStatusCode.OK)throw new ApplicationException("Geo source must return HTTP 200 without redirects.");
   byte[] buffer=new byte[32768];int n;
   while((n=stream.Read(buffer,0,buffer.Length))>0){if(memory.Length+n>48*1024*1024)throw new ApplicationException("Geo file exceeds 48 MiB.");memory.Write(buffer,0,n);}
   return memory.ToArray();
  }
 }
 static readonly object gate=new object();
 public static void Update(RouteSet r){
  Validate(r);Store(r,Fetch(r.SiteUrl),Fetch(r.IpUrl));
 }
 public static void Store(RouteSet r,byte[] sites,byte[] ips){
  var data=ReadPair(sites,ips);VerifyGroups(r,data);
  lock(gate){
   var dir=Folder(r);Directory.CreateDirectory(dir);string[] hashes={Hash(sites),Hash(ips)};
   int j=0;foreach(var bytes in new[]{sites,ips}){
    var file=Path.Combine(dir,hashes[j++]+".dat");if(!File.Exists(file)||Hash(File.ReadAllBytes(file))!=Hash(bytes)){File.WriteAllBytes(file+".part",bytes);Publish(file);}
   }
   File.WriteAllLines(Index(r)+".part",hashes);Publish(Index(r));
  }
 }
 static void Publish(string path){if(File.Exists(path))File.Replace(path+".part",path,null);else File.Move(path+".part",path);}
 static Dictionary<string,List<string>> ReadPair(byte[] site,byte[] ip){
  var data=new Dictionary<string,List<string>>(StringComparer.OrdinalIgnoreCase);
  ReadFile(site,false,data);ReadFile(ip,true,data);return data;
 }
 public static Dictionary<string,List<string>> Load(RouteSet r){
  string[] hashes=Info(r);
  if(hashes==null){Update(r);hashes=Info(r);}
  else if(r.Daily&&File.GetLastWriteTimeUtc(Index(r))<DateTime.UtcNow.AddDays(-1)){
   try{Update(r);hashes=Info(r);}catch{ /* Continue with the verified pair. */ }
  }
  byte[][] files=hashes.Select(h=>File.ReadAllBytes(Path.Combine(Folder(r),h+".dat"))).ToArray();
  if(Hash(files[0])!=hashes[0]||Hash(files[1])!=hashes[1])throw new ApplicationException("Geo files changed. Download them again in Routing.");
  var data=ReadPair(files[0],files[1]);VerifyGroups(r,data);return data;
 }
 public static string Groups(RouteSet r){
  var i=Info(r);if(i==null)return "";
  var tags=new Dictionary<string,List<string>>(StringComparer.OrdinalIgnoreCase);
  for(int n=0;n<i.Length;n++){
   byte[] bytes=File.ReadAllBytes(Path.Combine(Folder(r),i[n]+".dat"));
   if(Hash(bytes)!=i[n])throw new ApplicationException("Geo files changed. Download them again in Routing.");
   ReadFile(bytes,n==1,tags,true);
  }
  return string.Join("   ",tags.Keys.OrderBy(x=>x));
 }
 static void VerifyGroups(RouteSet r,Dictionary<string,List<string>> data){
  foreach(string rule in Engine.RouteRules(r).Where(x=>x.StartsWith("RULE-SET,"))){
   string tag=rule.Split(',')[1];if(!data.ContainsKey(tag))throw new ApplicationException("Missing category "+tag+". Check the rule or update the files.");
  }
 }
 // Bounded reader for V2Ray GeoSiteList and GeoIPList protobuf fields.
 class Reader {
  byte[] bytes;int pos,end;
  public Reader(byte[] b){bytes=b;end=b.Length;}
  public bool More{get{return pos<end;}}
  public int Number(){int n=0;for(int k=0;k<32&&pos<end;k+=7){int x=bytes[pos++];n|=(x&127)<<k;if(x<128&&n>=0)return n;}throw new InvalidDataException();}
  public Reader Slice(){
   int length=Number();if(length>end-pos)throw new InvalidDataException();
   var child=new Reader(bytes){pos=pos,end=pos+length};pos+=length;return child;
  }
  public byte[] Bytes(){var part=Slice();if(part.end-part.pos>8192)throw new InvalidDataException();var v=new byte[part.end-part.pos];Buffer.BlockCopy(bytes,part.pos,v,0,v.Length);return v;}
  public void Skip(int tag){if((tag&7)==0)Number();else if((tag&7)==2)Slice();else throw new InvalidDataException();}
 }
 static void ReadFile(byte[] bytes,bool ip,Dictionary<string,List<string>> output,bool namesOnly=false){
  int before=output.Count;var file=new Reader(bytes);int count=0;
  while(file.More){
   int tag=file.Number();if(tag!=10){file.Skip(tag);continue;}
   var group=file.Slice();string name="";var rows=new List<string>();
   while(group.More){
    int f=group.Number();
    if(f==10){name=Encoding.UTF8.GetString(group.Bytes()).ToLowerInvariant();if(namesOnly)break;}
    else if(f==18){
     if(++count>1200000)throw new InvalidDataException();
     var item=group.Slice();int kind=0;byte[] val=null;
     while(item.More){
      int t=item.Number();if(t==(ip?10:18))val=item.Bytes();else if(t==(ip?16:8))kind=item.Number();else item.Skip(t);
     }
     if(val==null||val.Length==0)throw new InvalidDataException();
     if(ip){
      if((val.Length!=4&&val.Length!=16)||kind>val.Length*8)throw new InvalidDataException();
      rows.Add(new IPAddress(val)+"/"+kind);
     }else{
      string v=Encoding.UTF8.GetString(val);
      if(kind>3||v.Contains("\n")||v.Contains("\r")||kind!=1&&v.Contains(","))throw new InvalidDataException();
      rows.Add(new[]{"DOMAIN-KEYWORD,","DOMAIN-REGEX,","DOMAIN-SUFFIX,","DOMAIN,"}[kind]+v);
     }
    }else if(ip&&f==24){if(group.Number()!=0)throw new ApplicationException("Inverted IP groups are unsupported.");}else group.Skip(f);
   }
   if(name==""||(!namesOnly&&rows.Count==0))throw new InvalidDataException();
   output[(ip?"geoip:":"geosite:")+name]=rows;
  }
  if(output.Count==before)throw new InvalidDataException();
 }
 public static void Configure(Map cfg,Settings s,Dictionary<string,List<string>> inline){
  var r=Engine.Route(s);
  var policy=new Map();var groups=new Map();
  if(Needed(r)){
   var data=inline??Load(r);
   foreach(string rule in ((string[])cfg["rules"]).Where(x=>x.StartsWith("RULE-SET,"))){
    var fields=rule.Split(',');var tag=fields[1];bool ip=tag.StartsWith("geoip:");
    groups[tag]=Profile.M("type","inline","behavior",ip?"ipcidr":"classical","payload",data[tag].ToArray());
    if(!ip&&fields[2]=="DIRECT"&&r.Domestic!="")policy["rule-set:"+tag]=new[]{r.Domestic};
   }
   cfg["rule-providers"]=groups;
  }
  Map hosts=Hosts(r);if(hosts.Count>0)cfg["hosts"]=hosts;
  if(r.Domestic!=""){
   foreach(string rule in (string[])cfg["rules"]){
    var f=rule.Split(',');if(f.Length>2&&f[2]=="DIRECT"&&(f[0]=="DOMAIN"||f[0]=="DOMAIN-SUFFIX"))policy[(f[0]=="DOMAIN"?"":"+.")+f[1]]=new[]{r.Domestic};
   }
  }
  if(s.Mode==1||r.Remote!=""||r.Domestic!=""||hosts.Count>0){
   var dns=Profile.M("enable",true,"use-hosts",true,"ipv6",true,"enhanced-mode",r.Fake&&s.Mode==1?"fake-ip":"redir-host","fake-ip-range","198.18.0.1/16","nameserver",new[]{(r.Remote!=""?r.Remote:s.Dns)+"#Relay"},"proxy-server-nameserver",new[]{"system"});
   if(r.Domestic!=""){dns["direct-nameserver"]=new[]{r.Domestic};dns["nameserver-policy"]=policy;}
   cfg["dns"]=dns;
  }
 }
}
