using System;
using System.IO;
using System.IO.Compression;
using System.Linq;
using System.Collections.Generic;
using System.Net;
using System.Diagnostics;
using System.Reflection;
using System.Security.Cryptography;
using System.Text;
using System.Text.RegularExpressions;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Threading;

internal sealed class Update {
 const string Root="https://github.com/lukian-akhunov/v2client/releases/";
 const string Key="<RSAKeyValue><Modulus>v/M7xDjM8X7QOPoLumkVEE9p7o2SUUJraMDpRgI6fZPV0B1XtviUyZm3+tq2bAqAL7Ru+XAnBv+y6Jas8ICyqFoqBGHiavLideXTH8SYZOFVjGRN0faCvWTTcnWrsDXR6zv86SYD2s3AQLoOyohqmshcz55CpJFt2UGeFTr05LDF3Y75px2D9HZ0QttKMxbRCJ37NCtUgjoB/EBqmKdpinbihMY3hI49xp+nxnGNsfh/eKF2myO7Pnnkx6GCt5YYg/kM2FtceB57A1zcNvQdSekosdLefSyY8Qho3ukA5IgibO3wJn/POnKdZ6IBiL/1BGmpAXyJRsVXkPYEo5E50ydQKD+2Gr6VNq8siKmwIkZuHvGU7mSSko3GaOdHa3iL7PtDg5oz4mLfNxHiT1EyX+aYUsRvi4VXPrNIYY6WdzmtbpEI3ICGwpNwyBizhFA2WRAEUc7qiYAGDlGbE3k/MRPTH7ZaS8L/dLJ9lTSzPDQw2gjX/Nt+gwEYMmt001Wh</Modulus><Exponent>AQAB</Exponent></RSAKeyValue>";
 public const string Invalid="Update verification failed. No files installed.";
 public const string Failed="GitHub update unavailable. Check your connection and try again.";
 public const string InstallError="Update failed. Check folder permissions and available space.";
 public static readonly Version Current=Assembly.GetExecutingAssembly().GetName().Version;
 public Version Version;
 string digest;
 public string Tag{get{return "v"+Version.ToString(3);}}
 static void Require(bool ok){if(!ok)throw new ApplicationException(Invalid);}
 static string Hash(Stream stream){using(var sha=SHA256.Create())return BitConverter.ToString(sha.ComputeHash(stream)).Replace("-","").ToLowerInvariant();}
 static string Hash(string file){using(var f=File.OpenRead(file))return Hash(f);}
 static void Fetch(string url,Stream output,int limit){
  for(int hop=0;hop<6;hop++){
   var u=new Uri(url);
   Require(u.Scheme=="https"&&u.IsDefaultPort&&u.UserInfo==""&&
    (u.Host=="github.com"||u.Host=="release-assets.githubusercontent.com"||u.Host=="objects.githubusercontent.com"));
   var req=(HttpWebRequest)WebRequest.Create(u);
   req.AllowAutoRedirect=false;req.Timeout=15000;req.ReadWriteTimeout=20000;
   req.UserAgent="v2client/"+Current.ToString(3);req.Headers["Cache-Control"]="no-cache";
   using(var resp=(HttpWebResponse)req.GetResponse()){
    int status=(int)resp.StatusCode;
    if(status==301||status==302||status==303||status==307||status==308){
     url=new Uri(u,resp.Headers["Location"]).AbsoluteUri;continue;
    }
    Require(status==200&&resp.ContentLength<=limit);
    using(var source=resp.GetResponseStream()){
     byte[] buf=new byte[65536];int n;
     while((n=source.Read(buf,0,buf.Length))>0){limit-=n;Require(limit>=0);output.Write(buf,0,n);}
    }
    return;
   }
  }
  throw new ApplicationException(Failed);
 }
 public static Update Latest(){
  using(var ms=new MemoryStream()){
   Fetch(Root+"latest/download/update.txt",ms,4096);
   return Parse(Encoding.ASCII.GetString(ms.ToArray()));
  }
 }
 public static Update Parse(string text){
  try{
   string[] parts=text.Trim().Split(' ');
   Require(parts.Length==3&&Regex.IsMatch(parts[0],@"^\d{1,5}\.\d{1,5}\.\d{1,5}$")&&Regex.IsMatch(parts[1],"^[a-f0-9]{64}$"));
   using(var rsa=new RSACryptoServiceProvider()){
    rsa.PersistKeyInCsp=false;rsa.FromXmlString(Key);
    var bytes=Encoding.ASCII.GetBytes("v2client/windows-x64 "+parts[0]+" "+parts[1]);
    Require(rsa.VerifyData(bytes,"SHA256",Convert.FromBase64String(parts[2])));
   }
   return new Update{Version=new Version(parts[0]+".0"),digest=parts[1]};
  }catch{throw new ApplicationException(Invalid);}
 }
 public const string ZipName="v2client-Windows-x64.zip";
 public string Download(string root){
  string file=Path.Combine(root,".v2-"+Guid.NewGuid().ToString("N")+".zip");
  try{
   using(var f=new FileStream(file,FileMode.CreateNew,FileAccess.Write,FileShare.None))
    Fetch(Root+"download/"+Tag+"/"+ZipName,f,100*1024*1024);
   Require(Hash(file)==digest);return file;
  }catch{Remove(file);throw;}
 }
 public static void Remove(string f){try{if(!string.IsNullOrEmpty(f))File.Delete(f);}catch{}}
 static void Safe(string path){
  if(Directory.Exists(path)||File.Exists(path))Require((File.GetAttributes(path)&FileAttributes.ReparsePoint)==0);
 }
 public void Install(string file,string root,Action launch){
  Require(Version>Current);
  string staging=Path.Combine(root,".stage-"+Guid.NewGuid().ToString("N"));
  var changes=new List<Tuple<string,string>>();
  var items=new List<string>();
  try{
   Directory.CreateDirectory(staging);Safe(staging);Safe(Path.Combine(root,"Source"));
   using(var f=File.OpenRead(file)){
    Require(Hash(f)==digest);f.Position=0;
    using(var zip=new ZipArchive(f,ZipArchiveMode.Read)){
     long left=160*1024*1024;
     foreach(var e in zip.Entries){
      if(e.FullName.StartsWith("v2client/Data/Geo/",StringComparison.Ordinal))continue;
      Require(Regex.IsMatch(e.FullName,@"\Av2client/(v2client\.exe|mihomo\.exe|Guide\.md|Mihomo-LICENSE\.txt|Twemoji-LICENSE\.txt|Source/[a-zA-Z0-9_-]+\.(cs|xaml|ico|ps1|manifest|zip))\z"));
      var name=e.FullName.Substring(9);
      Require(!items.Contains(name,StringComparer.OrdinalIgnoreCase)&&items.Count<100&&e.Length>0&&e.Length<=left);
      items.Add(name);left-=e.Length;
      string path=Path.Combine(staging,name);
      Directory.CreateDirectory(Path.GetDirectoryName(path));
      using(var src=e.Open())using(var dst=File.Create(path)){
       var buffer=new byte[65536];int n;long remaining=e.Length;
       while((n=src.Read(buffer,0,buffer.Length))>0){remaining-=n;Require(remaining>=0);dst.Write(buffer,0,n);}
       Require(remaining==0);
      }
     }
    }
   }
   Require(items.Contains("mihomo.exe")&&items.Contains("v2client.exe"));
   Require(AssemblyName.GetAssemblyName(Path.Combine(staging,"v2client.exe")).Version==Version);
   foreach(string item in items.OrderBy(n=>n=="v2client.exe"?1:0)){
    var src=Path.Combine(staging,item);var dst=Path.Combine(root,item);Safe(dst);
    Directory.CreateDirectory(Path.GetDirectoryName(dst));
    string backup=null;
    if(File.Exists(dst)){
     if(Hash(src)==Hash(dst))continue;
     backup=dst+".previous";Safe(backup);
     if(File.Exists(backup))File.Delete(backup);
     File.Move(dst,backup);
    }
    changes.Add(Tuple.Create(dst,backup));File.Move(src,dst);
   }
   launch();
  }catch{
   changes.Reverse();
   foreach(var change in changes){
    try{if(File.Exists(change.Item1))File.Delete(change.Item1);if(change.Item2!=null)File.Move(change.Item2,change.Item1);}catch{}
   }
   throw;
  }finally{
   foreach(string item in items)Remove(Path.Combine(staging,item));
   try{Directory.Delete(Path.Combine(staging,"Source"));}catch{}
   try{Directory.Delete(staging);}catch{}
  }
 }
}

partial class App {
 readonly DispatcherTimer updateTimer=new DispatcherTimer{Interval=TimeSpan.FromHours(12)};
 Update available;
 string downloaded,updateMessage="";
 bool checking,automaticInstall;
 void UpdateLabels(){
  Btn("CheckNow").Content=L(downloaded!=null?"Restart and install":available!=null?"Download and install":"Check for updates");
  Text("UpdateMessage",updateMessage==""?"Stable releases from GitHub":updateMessage);
  Text("BuildNumber","v2client "+Update.Current.ToString(3)+"   ·   Mihomo 1.19.35   ·   Windows x64");
 }
 void SayUpdate(string message){updateMessage=message;UpdateLabels();}
 void SetupUpdates(){
  Click("GitHub",()=>Process.Start(new ProcessStartInfo("https://github.com/lukian-akhunov/v2client"){UseShellExecute=true}));
  UpdateLabels();
  Check("AutoUpdate").IsChecked=s.AutoUpdate;
  Check("AutoUpdate").Click+=(o,e)=>{
   s.AutoUpdate=Check("AutoUpdate").IsChecked==true;
   try{s.Save();}catch(Exception ex){Error(ex);}
   if(!s.AutoUpdate){if(automaticInstall){Update.Remove(downloaded);downloaded=null;SayUpdate("Stable releases from GitHub");}automaticInstall=false;updateTimer.Stop();}
   else{updateTimer.Start();CheckUpdates(true);}
  };
  Click("CheckNow",()=>CheckUpdates(false));
  updateTimer.Tick+=(o,e)=>CheckUpdates(true);
  w.Closed+=(o,e)=>{updateTimer.Stop();Update.Remove(downloaded);};
 }
 async void UpdateStartup(){
  if(!s.AutoUpdate)return;
  await Task.Delay(15000);
  if(!closing&&s.AutoUpdate){updateTimer.Start();CheckUpdates(true);}
 }
 async void CheckUpdates(bool auto){
  if(closing||checking)return;
  if(downloaded!=null){ApplyWhenIdle();return;}
  checking=true;Btn("CheckNow").IsEnabled=false;
  try{
   if(available==null||auto){
    SayUpdate("Checking…");
    var next=await Task.Run(()=>Update.Latest());
    if(closing)return;
    if(next.Version<=Update.Current){available=null;SayUpdate("You have the latest version.");return;}
    available=next;SayUpdate(L("Update available")+"  ·  "+next.Tag);
    if(!auto||!s.AutoUpdate)return;
   }
   SayUpdate("Downloading and verifying…");
   var file=await Task.Run(()=>available.Download(AppDomain.CurrentDomain.BaseDirectory));
   if(closing||auto&&!s.AutoUpdate){Update.Remove(file);return;}
   downloaded=file;automaticInstall=auto;
  }catch(Exception e){available=null;SayUpdate(e is ApplicationException?e.Message:Update.Failed);}
  finally{checking=false;Btn("CheckNow").IsEnabled=true;}
  ApplyWhenIdle();
 }
 void ScheduleInstall(){if(!closing&&downloaded!=null)w.Dispatcher.BeginInvoke(new Action(ApplyWhenIdle),DispatcherPriority.Background);}
 void ApplyWhenIdle(){
  if(closing||checking||downloaded==null)return;
  if(engine!=null||busy||testing||autoRunning||sheet!=null||!Btn("UpdateGeo").IsEnabled||Get<FrameworkElement>("Editor").IsVisible){
   SayUpdate("Ready. Installation waits for disconnection and idle controls.");return;
  }
  if(automaticInstall&&!s.AutoUpdate)return;
  try{
   Flush();if(routeDirty||networkDirty){SayUpdate("Save valid settings before installing.");return;}
   string root=AppDomain.CurrentDomain.BaseDirectory;
   SayUpdate("Installing…");
   bool hidden=!w.IsVisible||w.WindowState==WindowState.Minimized;
   available.Install(downloaded,root,()=>{
    var info=new ProcessStartInfo(Path.Combine(root,"v2client.exe"),"--updated "+Process.GetCurrentProcess().Id+(hidden?" tray":"")){WorkingDirectory=root,UseShellExecute=false};
    using(var next=Process.Start(info)){if(next==null)throw new IOException();}
   });
   quit=true;w.Close();
  }catch(Exception e){
   Update.Remove(downloaded);downloaded=null;available=null;
   SayUpdate(e is ApplicationException?e.Message:Update.InstallError);
  }
 }
 static bool WaitAfterUpdate(int pid){
  try{using(var p=Process.GetProcessById(pid))return p.WaitForExit(20000);}
  catch(ArgumentException){return true;}catch{return false;}
 }
}

