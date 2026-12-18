using System;
using System.IO;
using System.IO.Pipes;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading;
using System.Threading.Tasks;

// This is a connection request, never a Mihomo config, command line or path.
sealed class TunnelRequest {
 public const string Service="V2ClientTunnel";
 public const string Pipe="v2client.tun.v1";
 public int Version,Port,Selected;
 public string Dns;
 public List<string> Links;
 public RouteSet Route;
 public ApplicationProfile Apps;
 public Dictionary<string,List<string>> Groups;

 public static TunnelRequest Create(Settings s){
  var route=Engine.Route(s);
  var profile=s.Profiles[s.Active];
  var request=new TunnelRequest{Version=2,Port=s.Port,Dns=s.Dns,Links=profile.Links,Selected=profile.Selected,
   Route=route,Apps=s.AppIndex==0?null:s.AppProfiles[s.AppIndex],Groups=new Dictionary<string,List<string>>()};
  if(Geo.Needed(route)){
   var data=Geo.Load(route);
   foreach(string rule in Engine.RouteRules(route).Where(x=>x.StartsWith("RULE-SET,"))){
    string tag=rule.Split(',')[1];request.Groups[tag]=data[tag];
   }
  }
  return request;
 }
 public Settings Build(){
  Uri endpoint;
  if((Version!=1&&Version!=2)||Groups==null||Links==null||Route==null||Port<1024||Port>65535||Selected<0||Selected>=Links.Count||Links.Count>10000||
   !Uri.TryCreate(Dns,UriKind.Absolute,out endpoint)||endpoint.Scheme!="https"||endpoint.Fragment!=""||endpoint.UserInfo!="")
   throw new InvalidDataException();
  if(Apps!=null&&(Apps.Name==null||Apps.Rules==null||Apps.Rules.Any(x=>x.Value<0||x.Value>2)))throw new InvalidDataException();
  Geo.Validate(Route);
  var required=new HashSet<string>(Engine.RouteRules(Route).Where(x=>x.StartsWith("RULE-SET,")).Select(x=>x.Split(',')[1]));
  if(!required.SetEquals(Groups.Keys))throw new InvalidDataException();
  foreach(var pair in Groups){
   if(pair.Value==null)throw new InvalidDataException();
   bool ip=pair.Key.StartsWith("geoip:",StringComparison.Ordinal);
   foreach(string row in pair.Value){
    if(string.IsNullOrEmpty(row)||row.Length>8192||row.IndexOfAny(new[]{'\0','\r','\n'})>=0)throw new InvalidDataException();
    if(ip){
     var parts=row.Split('/');System.Net.IPAddress address;int bits;
     if(parts.Length!=2||!System.Net.IPAddress.TryParse(parts[0],out address)||!int.TryParse(parts[1],out bits)||bits<0||bits>address.GetAddressBytes().Length*8)throw new InvalidDataException();
    }else if(!new[]{"DOMAIN,","DOMAIN-SUFFIX,","DOMAIN-KEYWORD,","DOMAIN-REGEX,"}.Any(x=>row.StartsWith(x,StringComparison.Ordinal)))throw new InvalidDataException();
   }
  }
  foreach(string link in Links){
   if(string.IsNullOrEmpty(link)||link.Length>65536)throw new InvalidDataException();
   var node=Profile.Parse(link);
   if(node.ContainsKey("plugin")){
    var opts=(Dictionary<string,object>)node["plugin-opts"];
    if(!new[]{"obfs","v2ray-plugin"}.Contains((string)node["plugin"])||
       opts.Keys.Any(k=>!new[]{"mode","host","path","tls","mux"}.Contains(k)))throw new InvalidDataException();
   }
  }
  var s=new Settings{Port=Port,Dns=Dns,Mode=1};
  s.Profiles.Add(new Profile{Links=Links,Selected=Selected});
  s.Routes.Add(Route);s.UseRoute(0);
  if(Apps!=null){s.AppProfiles.Add(new ApplicationProfile{Name="Disabled"});s.AddApplications(Apps,true);}
  Engine.Rules(s);
  return s;
 }
}

// Bound each frame before allocating memory. A stalled peer loses the session.
static class Frames {
 const int Max=16000000;
 [System.Runtime.InteropServices.DllImport("kernel32.dll",CharSet=System.Runtime.InteropServices.CharSet.Unicode,SetLastError=true)]
 static extern Microsoft.Win32.SafeHandles.SafePipeHandle CreateFile(string name,int access,int share,IntPtr security,int mode,int flags,IntPtr template);
 public static NamedPipeClientStream Connect(string name){
  // Request data access without FILE_CREATE_PIPE_INSTANCE. Limit impersonation to identification.
  const int overlapped=0x40000000,sqos=0x100000,identify=0x10000;
  var watch=System.Diagnostics.Stopwatch.StartNew();
  for(;;){
   var handle=CreateFile(@"\\.\pipe\"+name,(int)(PipeAccessRights.ReadWrite|PipeAccessRights.Synchronize),0,IntPtr.Zero,3,overlapped|sqos|identify,IntPtr.Zero);
   if(!handle.IsInvalid){
    try{return new NamedPipeClientStream(PipeDirection.InOut,true,true,handle);}
    catch{handle.Dispose();throw;}
   }
   int error=System.Runtime.InteropServices.Marshal.GetLastWin32Error();
   handle.Dispose();
   if((error!=2&&error!=231)||watch.ElapsedMilliseconds>3500)throw new IOException();
   Thread.Sleep(100);
  }
 }
 public static void Write(PipeStream pipe,string value){
  var bytes=Encoding.UTF8.GetBytes(value);
  if(bytes.Length==0||bytes.Length>Max)throw new InvalidDataException();
  if(bytes.Length<256){
   var frame=new byte[bytes.Length+4];
   Buffer.BlockCopy(BitConverter.GetBytes(bytes.Length),0,frame,0,4);
   Buffer.BlockCopy(bytes,0,frame,4,bytes.Length);
   WriteBytes(pipe,frame);
  }else{
   WriteBytes(pipe,BitConverter.GetBytes(bytes.Length));WriteBytes(pipe,bytes);
  }
 }
 static void WriteBytes(PipeStream pipe,byte[] buf){
  if(!pipe.WriteAsync(buf,0,buf.Length).Wait(15000))throw new TimeoutException();
 }
 static byte[] ReadBytes(PipeStream pipe,int count,int timeout){
  var buf=new byte[count];int pos=0;
  var watch=System.Diagnostics.Stopwatch.StartNew();
  while(pos<count){
   var task=pipe.ReadAsync(buf,pos,count-pos);
   int remaining=timeout-(int)watch.ElapsedMilliseconds;
   if(remaining<=0||!task.Wait(remaining))throw new TimeoutException();
   if(task.Result==0)throw new EndOfStreamException();
   pos+=task.Result;
  }
  return buf;
 }
 public static string Read(PipeStream pipe,int limit,int timeout){
  var clock=System.Diagnostics.Stopwatch.StartNew();
  int size=BitConverter.ToInt32(ReadBytes(pipe,4,timeout),0);
  if(size<1||size>limit||size>Max)throw new InvalidDataException();
  return new UTF8Encoding(false,true).GetString(ReadBytes(pipe,size,Math.Max(1,timeout-(int)clock.ElapsedMilliseconds)));
 }
}
