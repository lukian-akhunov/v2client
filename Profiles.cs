using System;
using System.IO;
using System.Text;
using System.Linq;
using System.Collections.Generic;
using System.Net;
using System.Security.Cryptography;
using System.Web.Script.Serialization;
using System.Text.RegularExpressions;
using Map=System.Collections.Generic.Dictionary<string,object>;

public class Profile {
 public string Name,Url="",Updated="",Usage="";
 public List<string> Links=new List<string>();
 public int Selected,Skipped;
 public override string ToString(){return Name;}
 public static Profile Import(string name,string input,bool subscription){
  var p=new Profile{Name=name.Trim()};
  if(p.Name.Length==0 || p.Name.Length>64)throw new ApplicationException("Enter a connection name of 1–64 characters.");
  string s=input.Trim();
  if(subscription){
   Uri uri;
   if(!Uri.TryCreate(s,UriKind.Absolute,out uri)||uri.Scheme!="https")throw new ApplicationException("Enter an HTTPS subscription URL.");
   p.Url=s;
   var req=(HttpWebRequest)WebRequest.Create(uri);
   req.Proxy=null;req.UserAgent="v2client/2.8";req.Timeout=15000;req.ReadWriteTimeout=12000;req.AllowAutoRedirect=false;
   req.AutomaticDecompression=DecompressionMethods.GZip|DecompressionMethods.Deflate;
   using(var resp=(HttpWebResponse)req.GetResponse()){
    if(resp.StatusCode!=HttpStatusCode.OK)throw new ApplicationException("Subscription did not return HTTP 200.");
    var info=resp.Headers["Subscription-Userinfo"]??"";
    Func<string,double> num=k=>{double x;double.TryParse(Regex.Match(info,k+@"=(\d+)").Groups[1].Value,out x);return x;};
    if(num("total")>0)p.Usage=String.Format("{0:0.##} / {1:0.##} GB",(num("upload")+num("download"))/1e9,num("total")/1e9);
    if(num("expire")>0&&num("expire")<1e11)p.Usage+="   Expires "+new DateTime(1970,1,1).AddSeconds(num("expire")).ToString("d MMM yyyy");
    using(var reader=new StreamReader(resp.GetResponseStream())){
     var buf=new char[2097153];int count=reader.ReadBlock(buf,0,buf.Length);
     if(count==buf.Length)throw new ApplicationException("Subscription exceeds 2 MiB.");
     s=new string(buf,0,count);
    }
   }
  }
  if(!s.Contains("://"))s=Decode(s);
  foreach(string line in s.Split(new[]{'\n','\r'},StringSplitOptions.RemoveEmptyEntries).Select(l=>l.Trim()).Distinct()){
   if(line.Length==0)continue;
   try{Parse(line);p.Links.Add(line);}catch{p.Skipped++;}
  }
  if(p.Links.Count==0)throw new ApplicationException("No supported links found. Use plain or Base64 share links with certificate verification enabled.");
  p.Updated=DateTime.Now.ToString("g");return p;
 }
 static string Decode(string s){s=Uri.UnescapeDataString(s).Trim().Replace('-','+').Replace('_','/').TrimEnd('=');s=Regex.Replace(s,@"\s","");return Encoding.UTF8.GetString(Convert.FromBase64String(s.PadRight((s.Length+3)/4*4,'=')));}
 public static JavaScriptSerializer Json{get{return new JavaScriptSerializer{MaxJsonLength=16000000};}}
 public static Map M(params object[] pairs){var m=new Map();for(int i=0;i<pairs.Length;i+=2)if(pairs[i+1]!=null)m[(string)pairs[i]]=pairs[i+1];return m;}
 // Windows 11 ships ICU. Localize only the label added by the client.
 [System.Runtime.InteropServices.DllImport("icu.dll",CallingConvention=System.Runtime.InteropServices.CallingConvention.Cdecl)]
 static extern int uloc_getDisplayCountry(string locale,string language,[System.Runtime.InteropServices.Out,System.Runtime.InteropServices.MarshalAs(System.Runtime.InteropServices.UnmanagedType.LPArray,ArraySubType=System.Runtime.InteropServices.UnmanagedType.U2)] char[] output,int capacity,ref int error);
 static string Country(string code,string fallback){
  try{
   int error=0;var buffer=new char[128];
   int size=uloc_getDisplayCountry("und_"+code,"ru",buffer,buffer.Length,ref error);
   if(error<=0&&size>0&&size<buffer.Length)return new string(buffer,0,size);
  }catch(EntryPointNotFoundException){}catch(DllNotFoundException){}
  return fallback;
 }
 public static Map Parse(string link){return Parse(link,false);}
 public static Map Parse(string link,bool russian){
  string[] parts=link.Split(new[]{"//"},2,StringSplitOptions.None);
  string type=parts[0].TrimEnd(':').ToLowerInvariant(), body=parts[1];
  if(type=="hy2")type="hysteria2";
  if(type=="wg")type="wireguard";
  if(type=="socks")type="socks5";
  if(!" vless vmess ss trojan hysteria2 hysteria tuic anytls socks5 http https ssr wireguard ".Contains(" "+type+" ")||!Regex.IsMatch(type,@"^[a-z0-9]+$"))throw new FormatException();
  var m=M("type",type,"udp",true);
  string name=link.Contains("#")?Uri.UnescapeDataString(link.Substring(link.IndexOf('#')+1)):"";
  if(type=="ssr"){
   var fields=Decode(body.Split('#')[0]).Split(new[]{"/?"},2,StringSplitOptions.None);
   var a=fields[0].Split(':');var opts=System.Web.HttpUtility.ParseQueryString(fields.Length>1?fields[1]:"");
   return M("name",opts["remarks"]==null?"ShadowsocksR":Decode(opts["remarks"]),"type",type,"server",a[0],"port",int.Parse(a[1]),"protocol",a[2],"cipher",a[3],"obfs",a[4],"password",Decode(a[5]),"obfs-param",Decode(opts["obfsparam"]??""),"protocol-param",Decode(opts["protoparam"]??""));
  }
  if(type=="vmess"&&!body.Contains("@")){
   var v=Json.Deserialize<Map>(Decode(body.Split('#')[0]));
   Func<string,string> get=k=>v.ContainsKey(k)?Convert.ToString(v[k]):"";
   name=get("ps");m["server"]=get("add");m["port"]=int.Parse(get("port"));m["uuid"]=get("id");m["alterId"]=get("aid")==""?0:int.Parse(get("aid"));m["cipher"]=get("scy")==""?"auto":get("scy");m["tls"]=get("tls")=="tls";m["servername"]=get("sni")==""?get("host"):get("sni");
   Transport(m,get("net"),get("host"),get("path"),get("path"),"");
  }else{
   if(type=="ss"&&!body.Split('#')[0].Contains("@")){
    string raw=Decode(body.Split('#')[0].TrimEnd('/'));int at=raw.LastIndexOf('@');
    body=Convert.ToBase64String(Encoding.UTF8.GetBytes(raw.Substring(0,at))).Replace('/','_').Replace('+','-')+raw.Substring(at);
   }
   var u=new Uri(type+"://"+body);
   var q=System.Web.HttpUtility.ParseQueryString(u.Query.Replace("+","%2B"));
   if(Regex.IsMatch(link,@"(?i)[?&](insecure|allowinsecure|skip-cert-verify)=(1|true)"))throw new FormatException();
   string auth=Uri.UnescapeDataString(u.UserInfo);
   m["server"]=u.Host.Trim('[',']');m["port"]=u.Port<0?443:u.Port;
   if(type=="wireguard"){
    m["private-key"]=auth;m["public-key"]=q["publickey"]??q["public-key"]??q["peerpublickey"];
    foreach(string address in (q["address"]??q["ip"]??"").Split(',')){
     string ip=address.Split('/')[0];if(ip!="")m[ip.Contains(":")?"ipv6":"ip"]=ip;
    }
    if(q["mtu"]!=null)m["mtu"]=int.Parse(q["mtu"]);
    if(q["reserved"]!=null)m["reserved"]=q["reserved"].Split(',').Select(x=>int.Parse(x)).ToArray();
    if(q["presharedkey"]!=null)m["pre-shared-key"]=q["presharedkey"];
    if(!m.ContainsKey("ip")&&!m.ContainsKey("ipv6")||m["public-key"]==null)throw new FormatException();
   }else if(type=="ss"){
    if(!auth.Contains(":"))auth=Decode(auth);
    var a=auth.Split(new[]{':'},2);m["cipher"]=a[0];m["password"]=a[1];
    if(q["plugin"]!=null){
     var args=q["plugin"].Split(';');var opts=M();
     foreach(var x in args.Skip(1)){var pair=x.Split(new[]{'='},2);opts[pair[0].Replace("obfs-host","host").Replace("obfs","mode")]=pair.Length==1?(object)true:pair[1];}
     m["plugin"]=args[0]=="obfs-local"?"obfs":args[0];m["plugin-opts"]=opts;
    }
   }else if(type=="http"||type=="https"||type=="socks5"){
    if(type!="socks5"){m["type"]="http";m["tls"]=type=="https";m["udp"]=false;}
    var a=auth.Split(new[]{':'},2);if(a.Length==2){m["username"]=a[0];m["password"]=a[1];}
   }else{
    if(auth==""&&type!="hysteria")throw new FormatException();
    string sni=q["sni"]??q["peer"]??"";
    if(sni!="")m[type=="vless"||type=="vmess"?"servername":"sni"]=sni;
    if(q["alpn"]!=null)m["alpn"]=q["alpn"].Split(',');
    if(q["ech"]!=null)m["ech-opts"]=M("enable",true,"config",q["ech"]);
    if(type=="vless"||type=="vmess"){
     m["uuid"]=auth;m["tls"]=q["security"]=="tls"||q["security"]=="reality";
     if(type=="vmess"){m["cipher"]="auto";m["alterId"]=0;}
     if(q["flow"]!=null)m["flow"]=q["flow"];
     if(q["encryption"]!=null)m["encryption"]=q["encryption"];
    }else if(type=="tuic"){
     var a=auth.Split(new[]{':'},2);
     if(a.Length==1)m["token"]=auth;else{m["uuid"]=a[0];m["password"]=a[1];}
     m["congestion-controller"]=q["congestion_control"]??"cubic";
    }else if(type=="hysteria"){
     m["auth-str"]=q["auth"]??auth;m["up"]=q["upmbps"]??"20";m["down"]=q["downmbps"]??"100";m["obfs"]=q["obfs"]??"";
    }else m["password"]=auth;
    if(type=="hysteria2"){
     if(q["obfs"]!=null){m["obfs"]=q["obfs"];m["obfs-password"]=q["obfs-password"];}
     if(q["pinSHA256"]!=null)m["fingerprint"]=q["pinSHA256"];
     if(q["mport"]!=null)m["ports"]=q["mport"];
    }
    if(type=="vless"||type=="vmess"||type=="trojan"||type=="anytls"){
     if(q["fp"]!=null)m["client-fingerprint"]=q["fp"];
     if(q["security"]=="reality"){
      if(String.IsNullOrEmpty(q["pbk"]))throw new FormatException();
      m["reality-opts"]=M("public-key",q["pbk"],"short-id",q["sid"]??"","support-x25519mlkem768",q["support-x25519mlkem768"]!="0"&&q["support-x25519mlkem768"]!="false");m["client-fingerprint"]=q["fp"]=="edge"?"chrome":q["fp"]??"chrome";
     }
     Transport(m,q["type"]??"tcp",q["host"],q["path"],q["serviceName"],q["mode"]);
    }
   }
  }
  if(String.IsNullOrWhiteSpace((string)m["server"])||(int)m["port"]<1)throw new FormatException();
  name=Regex.Replace(name,@"(?:\uD83C[\uDDE6-\uDDFF]){2}",match=>{
   string code=""+(char)('A'+match.Value[1]-0xDDE6)+(char)('A'+match.Value[3]-0xDDE6);
   try{
    var english=new System.Globalization.RegionInfo(code).EnglishName;
    var country=russian?Country(code,english):english;
    if(name.IndexOf(english,StringComparison.OrdinalIgnoreCase)>=0)return match.Value+" ";
    return match.Value+" "+(name.IndexOf(country,StringComparison.OrdinalIgnoreCase)>=0?"":country+"  ·  ");
   }catch{return match.Value+" ";}
  });
  name=Regex.Replace(name,@"(?!\u200D)[\p{Cc}\p{Cf}]","").Trim();
  m["name"]=String.IsNullOrWhiteSpace(name)?type.ToUpper()+" · "+m["server"]:name;return m;
 }
 static void Transport(Map m,string net,string host,string path,string service,string mode){
  if(net==""||net=="tcp"||net=="raw")return;
  m["network"]=net;
  switch(net){
   case "ws":case "httpupgrade":m["network"]="ws";m["ws-opts"]=M("path",path??"/","headers",host==null?null:M("Host",host),"v2ray-http-upgrade",net=="httpupgrade");break;
   case "grpc":m["grpc-opts"]=M("grpc-service-name",service??"");break;
   case "xhttp":m["xhttp-opts"]=M("host",host,"path",path,"mode",mode);break;
   case "h2":m["h2-opts"]=M("host",new[]{host??""},"path",path);break;
   case "http":m["http-opts"]=M("headers",M("Host",new[]{host??""}),"path",new[]{path??"/"});break;
   default:throw new FormatException();
  }
 }
}
public class RouteSet {
 public bool Disabled;
 public static RouteSet Off(){return new RouteSet{Name="Disabled",Disabled=true,Lan=false};}

 public string Order="block-proxy-direct",Strategy="AsIs",Remote="",Domestic="",HostLines="",SiteUrl=Geo.Sites,IpUrl=Geo.Ips;
 public bool Fake=true,Daily=false;
 public RouteSet Copy(){return (RouteSet)MemberwiseClone();}
 public string Name="Default",Direct="",Tunnel="",Block="";
 public bool Lan=true;
 public int Policy;
 public override string ToString(){return Name;}
}
public class ApplicationProfile {
 public string Name;
 public Dictionary<string,int> Rules=new Dictionary<string,int>();
 public ApplicationProfile Copy(){
  return new ApplicationProfile{Name=Name,Rules=new Dictionary<string,int>(Rules,StringComparer.OrdinalIgnoreCase)};
 }
 public static string[] Entries(string text){
  return text.Split(new[]{',','\r','\n'},StringSplitOptions.RemoveEmptyEntries).Select(x=>x.Trim()).Where(x=>x!="").ToArray();
 }
 static bool IsApp(string value){return Regex.IsMatch(value,@"^(domain:)?app:",RegexOptions.IgnoreCase);}
 public static bool ContainsApps(RouteSet r){
  return new[]{r.Tunnel,r.Direct,r.Block}.Any(t=>Entries(t).Any(IsApp));
 }
 // Preserve the first matching action in a legacy profile, including custom rule order.
 public static ApplicationProfile Extract(RouteSet r){
  if(!ContainsApps(r))return null;
  var result=new ApplicationProfile{Name=r.Name,Rules=new Dictionary<string,int>(StringComparer.OrdinalIgnoreCase)};
  var columns=new[]{r.Tunnel,r.Direct,r.Block};
  foreach(var action in r.Order.Split('-')){
   int i=action=="proxy"?0:action=="direct"?1:2;
   var entries=Entries(columns[i]);
   foreach(var item in entries.Where(IsApp)){
    string name=item.Substring(item.LastIndexOf(':')+1);
    if(!result.Rules.ContainsKey(name))result.Rules.Add(name,i);
   }
   columns[i]=string.Join("\r\n",entries.Where(x=>!IsApp(x)));
  }
  r.Tunnel=columns[0];r.Direct=columns[1];r.Block=columns[2];
  return result;
 }
}
public class Settings {
 public List<ApplicationProfile> AppProfiles=new List<ApplicationProfile>();
 public int AppIndex;
 public void AddApplications(ApplicationProfile p,bool activate){
  string stem=p.Name.Substring(0,Math.Min(45,p.Name.Length));
  int n=2;
  while(AppProfiles.Any(a=>a.Name.Equals(p.Name,StringComparison.OrdinalIgnoreCase)))p.Name=stem+" "+n++;
  AppProfiles.Add(p);
  if(activate)AppIndex=AppProfiles.Count-1;
 }

 public Dictionary<string,double> FieldHeights=new Dictionary<string,double>();
 public bool CloseToTray=true,Maximized;
 public int Theme,RouteIndex;
 public bool StartHidden=false,RussiaAdded;
 public int? WindowX,WindowY;
 public int Language;
 public bool AutoUpdate;
 public double Width=1000,Height=760;
 public List<RouteSet> Routes=new List<RouteSet>();
 public string LastServer="";
 public void UseRoute(int i){
  RouteIndex=i;var r=Routes[i];Direct=r.Direct;Tunnel=r.Tunnel;Block=r.Block;Policy=r.Policy;Lan=r.Lan;
 }
 public bool Migrated26;
 public void Init(){
  if(Routes.Count==0)Routes.Add(new RouteSet{Direct=Direct,Tunnel=Tunnel,Block=Block,Policy=Policy,Lan=Lan});
  var selected=Routes[Math.Max(0,Math.Min(RouteIndex,Routes.Count-1))];
  var empty=Profile.Json.Serialize(new RouteSet());
  var preset=Geo.Russia();
  var legacy=preset.Copy();legacy.Name="Russia";
  if(AppProfiles.Count==0)AppProfiles.Add(new ApplicationProfile{Name="Disabled"});
  AppProfiles[0]=new ApplicationProfile{Name="Disabled"};
  if(AppIndex<0||AppIndex>=AppProfiles.Count)AppIndex=0;
  var original=Routes;
  Routes=new List<RouteSet>{RouteSet.Off(),preset};
  RouteIndex=0;
  foreach(var r in original){
   if(r.Disabled)continue;
   var apps=ApplicationProfile.Extract(r);
   if(apps!=null)AddApplications(apps,r==selected);
   var serialized=Profile.Json.Serialize(r);
   if(serialized==empty)continue;
   if(serialized==Profile.Json.Serialize(preset)||(!Migrated26&&serialized==Profile.Json.Serialize(legacy))){
    if(r==selected)RouteIndex=1;
    continue;
   }
   // Keep custom versions of reserved profiles under a distinct, editable name.
   string stem=r.Name.Substring(0,Math.Min(r.Name.Length,45));
   int n=1;
   while(Routes.Any(x=>x.Name.Equals(r.Name,StringComparison.OrdinalIgnoreCase)))
    r.Name=stem+" "+n++;
   Routes.Add(r);
   if(r==selected)RouteIndex=Routes.Count-1;
  }
  Migrated26=RussiaAdded=true;
  Active=Math.Max(0,Math.Min(Active,Profiles.Count-1));
  foreach(var p in Profiles)p.Selected=Math.Max(0,Math.Min(p.Selected,p.Links.Count-1));
  UseRoute(Math.Max(0,Math.Min(RouteIndex,Routes.Count-1)));
 }

 public List<Profile> Profiles=new List<Profile>();
 public int Active,Mode=0,Policy,Port=17890;
 public bool Lan=true,AutoRefresh,AutoConnect,Tray=true;
 public string Direct="",Tunnel="",Block="",Dns="https://1.1.1.1/dns-query";
 public static string Root=Path.Combine(AppDomain.CurrentDomain.BaseDirectory,"Data");
 public static string FileName{get{return Path.Combine(Root,"profiles.dat");}}
 private byte[] lastHash;
 public void Save(){
  Directory.CreateDirectory(Root);
  byte[] payload=Encoding.UTF8.GetBytes(Profile.Json.Serialize(this));
  byte[] hash;using(var sha=SHA256.Create())hash=sha.ComputeHash(payload);
  if(lastHash!=null&&lastHash.SequenceEqual(hash)&&File.Exists(FileName))return;
  File.WriteAllBytes(FileName+".tmp",ProtectedData.Protect(payload,null,DataProtectionScope.CurrentUser));
  if(File.Exists(FileName))File.Replace(FileName+".tmp",FileName,null);else File.Move(FileName+".tmp",FileName);
  lastHash=hash;
 }
 public static Settings Load(){var store= !File.Exists(FileName)?new Settings():Profile.Json.Deserialize<Settings>(Encoding.UTF8.GetString(ProtectedData.Unprotect(File.ReadAllBytes(FileName),null,DataProtectionScope.CurrentUser)));store.Init();return store;}
}


