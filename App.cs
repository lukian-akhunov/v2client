using System;
using System.IO;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Windows.Threading;
using System.Windows.Markup;
using System.Linq;
using System.Net;
using System.Net.Sockets;
using System.Security.Principal;
using System.Diagnostics;
using System.Reflection;
using System.Threading;
using System.Threading.Tasks;
using System.Collections.Generic;
using Microsoft.Win32;
using Forms=System.Windows.Forms;

partial class App {
 Window w;
 Settings s;
 Engine engine;
 DateTime since;
 bool busy,updating,closing,disconnecting;
 Task<bool> pendingStop;
 TunnelClient startingTunnel;
 int mode,policy;
 Profile edit;
 Forms.NotifyIcon tray;
 Dictionary<string,int> delays=new Dictionary<string,int>();
 // Keep only the live node in memory when the saved connection is removed.
 Profile detached;
 Profile Current{get{return detached??(s.Active>=0&&s.Active<s.Profiles.Count?s.Profiles[s.Active]:null);}}
 void EndSession(){
  engine=null;sessionLinks=null;MeterState();duration.Reset();
  if(detached==null){Rows();return;}
  Forget(detached.Links[0]);detached=null;
  updating=true;ProfileRows();List("Profiles").SelectedIndex=Current==null||detached!=null?-1:s.Active;
  Get<TextBlock>("Active").Text=Current==null?L("Add a connection"):Current.Name;
  updating=false;Rows(true);
 }
 // The running engine keeps its original node IDs across subscription refreshes.
 List<string> sessionLinks;
 int liveIndex;
 bool importing;
 string Link{get{return engine!=null?sessionLinks[liveIndex]:Current==null?null:Current.Links[Current.Selected];}}
 static int LiveMatch(List<string> links,string link){
  int i=links.IndexOf(link);
  if(i>=0)return i;
  string raw=link.Split('#')[0];
  return links.FindIndex(x=>x.Split('#')[0]==raw);
 }
 int Highlight{get{return engine!=null?LiveMatch(Current.Links,Link):Current==null?-1:Current.Selected;}}
 T Get<T>(string n)where T:class{return w.FindName(n) as T;}
 Button Btn(string n){return Get<Button>(n);}
 TextBox Box(string n){return Get<TextBox>(n);}
 CheckBox Check(string n){return Get<CheckBox>(n);}
 ListBox List(string n){return Get<ListBox>(n);}
 void Text(string n,string v){var label=Get<TextBlock>(n);if(label.Text!=L(v))label.Text=L(v);}
 Brush Brush(string key){return (Brush)w.Resources[key];}
 void Note(string v){Text("Notice",v);}
 void Error(Exception ex){Note(ex is ApplicationException?ex.Message:ex is WebException?"Network request failed. Check the URL, certificate and connection.":"Operation failed ("+ex.GetType().Name+"). Check your settings and folder permissions.");}
 void Click(string n,Action a){Btn(n).Click+=(o,e)=>{try{a();}catch(Exception ex){Error(ex);}};}
 void Toggle(string n,bool on){Btn(n).Background=on?Brush("Tint"):Brush("Raised");Btn(n).BorderBrush=on?Brush("Accent"):Brush("Line");}
 void Theme(bool dark){
  string[] names="Base Surface Ink Muted Card Raised Field Line Accent OnAccent Tint Good".Split();
  string[] colors=(dark?"202020 272727 F7F7F7 B9B9B9 303030 393939 252525 474747 75C6FF 002C47 243F52 78DFAC":"F3F4F7 F9F9FA 1A1B1E 60646D FFFFFF FDFDFD F9FAFC E1E3E8 0067B8 FFFFFF E6F2FC 08794E").Split();
  for(int i=0;i<names.Length;i++)w.Resources[names[i]]=new BrushConverter().ConvertFromString("#"+colors[i]);
 }
 void Page(int n){
  EnterPage(n);page=n;MeterState();
  for(int i=0;i<5;i++){Get<FrameworkElement>("P"+i).Visibility=n==i?Visibility.Visible:Visibility.Collapsed;Btn("N"+i).Background=n==i?Brush("Raised"):Brushes.Transparent;Btn("N"+i).Foreground=Brush("Ink");Btn("N"+i).Tag=n==i?"current":"";}
  Text("Heading",new[]{"Home","Connections","Routing","Settings","Applications"}[n]);
  Btn("Add").Visibility=n<2?Visibility.Visible:Visibility.Collapsed;
  if(n!=1)CloseEditor();
  if(n==2&&ready&&!Off)GeoSummary();if(n==4)AppRows();
  if(n==3)ServicePanel(mode);
  if(!busy)Note((n==2||n==4)&&engine!=null?"Changes apply after reconnecting.":Current==null&&n==0?"Add a connection to get started.":engine!=null?"You can add connections and refresh subscriptions while connected.":n==0?(s.Mode==2?"Local proxy only. Choose Settings to route Windows traffic.":"Select a server or choose Fastest to test the list."):n==1?"Manage subscriptions and individual server links here.":n==2?"Valid routing changes save automatically.":"Changes save automatically.");
 }
 void Lock(bool b){
  b=b||importing||disconnecting;busy=b;bool unlocked=!b&&engine==null;
  foreach(string n in "Choose Fast Network".Split())Get<FrameworkElement>(n).IsEnabled=unlocked;
  Get<Border>("Editor").IsEnabled=!b;
  List("Profiles").IsEnabled=!b;
  Btn("Import").IsEnabled=!b;
  ProfileActions();
  List("Servers").Focusable=!b;
  Btn("Last").IsEnabled=unlocked;Btn("Fast").IsEnabled=unlocked&&!testing&&Current!=null;
  Btn("Test").IsEnabled=!b&&!testing&&Current!=null;
  Btn("Connect").IsEnabled=(!b||engine!=null)&&Current!=null;
  if(!b){navigating=false;Spinner(false);Status();ScheduleInstall();}
 }
 string[] modes={"System proxy","TUN","Local proxy"};
 void Status(){
  bool on=engine!=null;if(ready)Labels();
  Text("Action",on?"Disconnect":"Connect");Text("State",on?"Connected":"Disconnected");
  Get<System.Windows.Shapes.Ellipse>("Dot").Fill=Brush(on?"Good":"Muted");
  UpdateEndpoint();CardDelay();
  MeterState();
  if(tray!=null&&tray.Visible&&tray.Icon!=(on?onlineIcon:idleIcon))tray.Icon=on?onlineIcon:idleIcon;
  if(tray!=null)tray.Text="v2client • "+L(on?"Connected":"Disconnected");
  if(!on){Text("Time","00:00:00");Text("Down",Rate(0));Text("Up",Rate(0));}
 }
 void Reload(){
  updating=true;Btn("Last").Visibility=s.LastServer==""?Visibility.Collapsed:Visibility.Visible;Box("Search").Clear();
  ProfileRows();
  List("Profiles").SelectedIndex=Current==null||detached!=null?-1:s.Active;
  Get<TextBlock>("Active").Text=Current==null?L("Add a connection"):Current.Name;
  updating=false;Rows(true);Lock(false);
 }
 string ProfileDetails(Profile p){
  var parts=new List<string>{L(p.Url==""?"Manual":"Subscription"),L("Servers")+": "+p.Links.Count};
  if(!string.IsNullOrWhiteSpace(p.Updated))parts.Add(p.Updated);
  string usage=(p.Usage??"").Trim();
  if(ru){
   usage=usage.Replace(" GB"," ГБ");
   int pos=usage.IndexOf("Expires ",StringComparison.Ordinal);
   if(pos>=0){
    string date=usage.Substring(pos+8);
    DateTime parsed;
    if(DateTime.TryParse(date,System.Globalization.CultureInfo.InvariantCulture,System.Globalization.DateTimeStyles.None,out parsed))
     date=parsed.ToString("d MMM yyyy",System.Globalization.CultureInfo.GetCultureInfo("ru-RU"));
    usage=usage.Substring(0,pos).TrimEnd()+(pos>0?"   ·   ":"")+"До "+date;
   }
  }
  if(usage!="")parts.Add(usage);
  if(p.Skipped>0)parts.Add(L("Skipped")+": "+p.Skipped);
  return string.Join("   ·   ",parts);
 }
 void ProfileRows(){
  List("Profiles").ItemsSource=s.Profiles.Select((p,i)=>new{Title=(detached==null&&i==s.Active?"✓   ":"")+p.Name,Details=ProfileDetails(p)}).ToArray();
 }
 void Rows(bool reveal=false){
  updating=true;
  var list=List("Servers");var before=Child<ScrollViewer>(list);double offset=before==null?0:before.VerticalOffset;string search=Box("Search").Text.Trim();
  var data=ServerRows().Where(row=>search.Length==0||row.Name.IndexOf(search,StringComparison.OrdinalIgnoreCase)>=0||row.Type.IndexOf(search,StringComparison.OrdinalIgnoreCase)>=0||row.Address.IndexOf(search,StringComparison.OrdinalIgnoreCase)>=0).ToArray();
  var good=Brush("Good");var muted=Brush("Muted");
  foreach(var row in data){
   int ms;bool known=delays.TryGetValue(Current.Links[row.Index],out ms);
   row.Tip=known?When(Current.Links[row.Index]):null;row.Delay=known?(ms>0?ms+(ru?" мс":" ms"):L("Failed")):"—";row.Color=known&&ms>0?good:muted;
  }
  int highlight=Highlight;list.ItemsSource=data;list.SelectedIndex=Array.FindIndex(data,r=>r.Index==highlight);
  Text("Count",L("Servers")+"  ·  "+data.Length);updating=false;
  if(reveal&&list.SelectedItem!=null)list.ScrollIntoView(list.SelectedItem);
  else if(before!=null)before.ScrollToVerticalOffset(reveal?0:offset);
 }
 void ProfileActions(){
  bool available=!busy&&Get<Border>("Editor").Visibility!=Visibility.Visible;
  Btn("Add").IsEnabled=available;
  var p=Pick();bool can=p!=null&&available;
  Btn("Use").IsEnabled=can&&engine==null;
  Btn("Edit").IsEnabled=Btn("Remove").IsEnabled=can;
  Btn("Refresh").IsEnabled=can&&p.Url!="";
 }
 void SelectProfile(int i){
  if(i<0||i>=s.Profiles.Count||busy||engine!=null)return;
  s.Active=i;s.Save();CancelProbes();Reload();Page(0);Note("Connection selected.");
 }
 void Editor(Profile p){
  if(busy)return;Page(1);edit=p;
  Box("Label").Text=p==null?L("Connection")+" "+(s.Profiles.Count+1):p.Name;
  Box("Input").Text=p==null?"":p.Url==""?string.Join(Environment.NewLine,p.Links):p.Url;
  Check("Manual").IsChecked=p!=null&&p.Url=="";
  Get<Border>("Editor").Visibility=Visibility.Visible;ProfileActions();Box("Input").Focus();
  Note("Paste an HTTPS subscription, or select individual links and paste one per line.");
 }
 void CloseEditor(){Box("Input").Clear();edit=null;Get<Border>("Editor").Visibility=Visibility.Collapsed;ProfileActions();}
 async Task<bool> Import(Profile old,string label,string input,bool subscription,bool defer=false){
  if(busy||closing)return false;
  bool keepActive=engine!=null;
  importing=true;CancelProbes();Lock(true);Note("Loading servers…");
  try{
   var p=await Task.Run(()=>Profile.Import(label,input,subscription));
   if(closing)return false;
   int active=s.Active,slot=old==null?s.Profiles.Count:s.Profiles.IndexOf(old);
   string lastServer=s.LastServer;
   if(old!=null){
    if(slot<0)return false;
    string previous=old.Links[old.Selected];
    int i=MatchLink(p.Links,previous);
    p.Selected=i<0?0:i;
    if(old.Links.Contains(s.LastServer)){
     int last=MatchLink(p.Links,s.LastServer);
     s.LastServer=last>=0?p.Links[last]:"";
    }
    if(engine!=null&&Current==old){
     int live=LiveMatch(p.Links,Link);
     if(live>=0){p.Selected=live;s.LastServer=p.Links[live];}
     else s.LastServer="";
    }
    s.Profiles[slot]=p;
   }else{s.Profiles.Add(p);if(!keepActive)s.Active=slot;}
   try{s.Save();}catch{
    if(old==null)s.Profiles.RemoveAt(slot);else s.Profiles[slot]=old;
    s.Active=active;s.LastServer=lastServer;throw;
   }
   if(old!=null)foreach(var item in old.Links)Forget(item);
   CloseEditor();Reload();
   if(keepActive){List("Profiles").SelectedIndex=slot;List("Profiles").ScrollIntoView(List("Profiles").SelectedItem);}
   else Page(0);
   if(subscription&&old!=null&&!defer)StartAuto(p);
   if(engine!=null&&Highlight<0)Note("Current server changed or disappeared. This session stays connected until you switch or disconnect.");
   else if(engine!=null&&old==null)Note("Connection saved. Your current session is unchanged.");
   else Note(p.Links.Count+" servers saved."+(p.Skipped>0?" Skipped "+p.Skipped+" unsupported or malformed entries.":""));
   return true;
  }catch(Exception ex){Error(ex);return false;}finally{importing=false;if(!closing)Lock(false);}
 }
 void RemoveProfile(Profile p){
  int slot=s.Profiles.IndexOf(p);
  if(slot<0||busy||closing)return;
  int active=s.Active;
  string last=s.LastServer;
  bool live=engine!=null&&p==Current;
  s.Profiles.RemoveAt(slot);
  if(slot<active)s.Active--;
  else if(slot==active)s.Active=Math.Max(0,Math.Min(slot,s.Profiles.Count-1));
  if(!s.Profiles.Any(profile=>profile.Links.Contains(last)))s.LastServer="";
  try{s.Save();}catch{
   s.Profiles.Insert(slot,p);s.Active=active;s.LastServer=last;throw;
  }
  CancelProbes();
  if(live)detached=new Profile{Name=L("Removed connection"),Links=new List<string>{Link}};
  foreach(var item in p.Links)Forget(item);
  Reload();
  if(s.Profiles.Count>0)List("Profiles").SelectedIndex=Math.Min(slot,s.Profiles.Count-1);
  Note(live?"Connection removed. The session will continue until you disconnect.":"Connection removed.");
 }
 Profile Pick(){int i=List("Profiles").SelectedIndex;return i<0||i>=s.Profiles.Count?null:s.Profiles[i];}
 void Choose(){
  if(Current==null){Editor(null);return;}
  Menu(Btn("Choose"),s.Profiles.Select(p=>p.Name).ToArray(),s.Active,SelectProfile);
 }
 static string ServerKey(string link){
  var m=Profile.Parse(link);return m["type"]+"|"+m["server"]+"|"+m["port"];
 }
 void ShowLast(){
  if(engine!=null||busy)return;
  for(int n=0;n<s.Profiles.Count;n++){
   int idx=s.Profiles[n].Links.FindIndex(l=>l==s.LastServer);
   if(idx>=0){s.Profiles[n].Selected=idx;SelectProfile(n);return;}
  }
  Note("The last connected server is no longer available.");
 }
 async void Test(bool fastest){
  if(Current==null||busy||testing||fastest&&engine!=null)return;
  if(autoRunning&&!fastest){Note("Automatic latency check in progress…");return;}
  CancelProbes();int generation=probeGeneration;testing=true;
  Btn("Fast").IsEnabled=Btn("Test").IsEnabled=false;Note("Testing HTTPS through each server…");
  try{
   var links=Current.Links.ToArray();var times=new int[links.Length];var timestamps=new DateTime[links.Length];int count=0;
   var session=engine;bool reuse=session!=null&&sessionLinks.SequenceEqual(links);
   var config=new Settings();config.Profiles.Add(new Profile{Links=links.ToList()});
   await Task.Run(()=>{
    using(var batch=!reuse?new Engine():null){
     if(generation!=Volatile.Read(ref probeGeneration))return;
     if(batch!=null){Engine.Verify();batch.Start(config,links[0],true,false,true);}
     var shared=batch??session;
     Parallel.For(0,links.Length,new ParallelOptions{MaxDegreeOfParallelism=4},(i,loop)=>{
      if(closing||generation!=Volatile.Read(ref probeGeneration)||session!=null&&engine!=session){loop.Stop();return;}
      try{times[i]=shared.Delay(Engine.Node(i));}catch{}
      timestamps[i]=DateTime.Now;
      int n=Interlocked.Increment(ref count);
      if(n%Math.Max(1,links.Length/50)==0)w.Dispatcher.BeginInvoke(new Action(()=>{if(testing&&generation==probeGeneration)Note("Tested "+n+" of "+links.Length+" servers…");}));
     });
    }
   });
   if(closing||generation!=probeGeneration||session!=engine)return;
   for(int i=0;i<links.Length;i++){delays[links[i]]=times[i];samples[links[i]]=timestamps[i];}
   int passed=times.Count(x=>x>0);
   if(fastest&&passed>0){Current.Selected=Array.IndexOf(times,times.Where(x=>x>0).Min());s.Save();Box("Search").Clear();}
   Rows(fastest);
   Note(passed+" of "+links.Length+" passed HTTPS checks."+(fastest&&passed>0?" Fastest server selected.":""));
  }catch(Exception ex){if(!closing&&generation==probeGeneration)Error(ex);}
  finally{
   if(!closing&&generation==probeGeneration){
    testing=false;
    if(!busy)Lock(false);
   }
  }
 }
 static bool Admin(){return new WindowsPrincipal(WindowsIdentity.GetCurrent()).IsInRole(WindowsBuiltInRole.Administrator);}
 async void SwitchServer(int index){
  if(engine==null||busy||closing)return;
  var live=engine;var profile=Current;
  int old=liveIndex;var link=profile.Links[index];
  int node=LiveMatch(sessionLinks,link);
  if(node<0){Note("Disconnect first to use a new or changed server.");return;}
  CancelProbes();Lock(true);Working("Switching…");Note("Checking the new server. Your current server is still active.");
  try{
   int ms;
   try{ms=await Task.Run(()=>live.Delay(Engine.Node(node)));}
   catch{
    if(live==engine){Record(link,0);Rows();Note("This server failed the HTTPS check. Your previous server is still selected.");}
    return;
   }
   if(closing||engine!=live)return;
   bool changed=false;
   try{await Task.Run(()=>live.Select(node));changed=true;}catch{}
   if(!changed){
    if(engine!=live||closing)return;
    try{await Task.Run(()=>live.Select(old));if(live==engine)Note("Switch failed. The previous server was restored.");}
    catch{if(engine==live){Stop();Note("Server selection could not be verified. Disconnected.");}}
    return;
   }
   if(closing||engine!=live)return;
   liveIndex=node;profile.Selected=index;s.LastServer=link;Record(link,ms);
   bool saved=true;try{s.Save();}catch{saved=false;}
   Rows();Status();
   Note("Switched servers. Refreshing connections that used the previous server…");
   bool closed=await Task.Run(()=>live.CloseOldStreams(old));
   if(live==engine)Note(!saved?"Switched, but the new selection could not be saved.":closed?"Server switched. Your routing profile is unchanged.":"Server switched. Some existing connections may use the previous server until reopened.");
  }catch(Exception e){if(live==engine)Error(e);}
  finally{if(!closing&&engine==live)Lock(false);}
 }
 async void Connect(){await ConnectCore();}
 async Task ConnectCore(){
  if((busy&&engine==null)||Current==null)return;
  if(engine!=null){
   if(engine.Session==null){Stop();Note("Disconnected.");return;}
   var previous=engine;
   CancelProbes();EndSession();disconnecting=true;
   Lock(true);Working("Disconnecting…");
   try{
    pendingStop=Task.Run(()=>{previous.Dispose();return previous.ShutdownConfirmed;});
    bool confirmed=await pendingStop;
    if(!closing)Note(confirmed?"Disconnected.":"Could not confirm engine shutdown. Check Task Manager.");
   }finally{
    pendingStop=null;disconnecting=false;
    if(!closing){Lock(false);if(busy)Status();}
   }
   return;
  }
  try{if(networkDirty)SaveSettings();if(routeDirty)Routing();}catch(Exception ex){Error(ex);return;}
  bool service=s.Mode==1&&TunnelSetup.Running;
  if(s.Mode==1&&!service&&!elevated){Show();ServicePanel(1);Page(3);Get<ScrollViewer>("P3").ScrollToTop();Note(TunnelSetup.Installed?"Check the TUN service in Settings.":"Install the TUN service or restart as administrator.");return;}
  CancelProbes();Lock(true);Working("Connecting…");Note("Loading routing data and checking the selected server…");
  Engine next=new Engine();string link=Link;
  var config=new Settings{Port=s.Port,Mode=s.Mode,Dns=s.Dns};
  config.Profiles.Add(new Profile{Links=new List<string>(Current.Links),Selected=Current.Selected});
  config.Routes.Add(s.Routes[s.RouteIndex].Copy());config.UseRoute(0);
  if(s.AppIndex!=0){
   config.AppProfiles.Add(new ApplicationProfile{Name="Disabled"});
   config.AddApplications(s.AppProfiles[s.AppIndex].Copy(),true);
  }
  sessionRoute=config.Routes[0].Name;
  sessionRules=Profile.Json.Serialize(config.Routes[0]);
  sessionApps=Profile.Json.Serialize(Apps);
  try{
   if(service){startingTunnel=new TunnelClient();next.Session=startingTunnel;}
   int ms=await Task.Run(()=>{
    if(!service){
     if(Engine.Rules(config).Any(v=>v.StartsWith("PROCESS-NAME,")))Engine.CheckDetection();
     else Engine.Verify();
    }
    Engine.WaitForPort(config.Port);
    next.Start(config,link,false,false);
    if(!service&&next.Selected()!=Engine.Node(config.Profiles[config.Active].Selected))next.Select(config.Profiles[config.Active].Selected);
    return next.Delay();
   });
   if(closing||!next.Alive)throw new ApplicationException("The engine stopped.");
   WatchEngine(next);
   if(s.Mode==0)SystemProxy.Enable(s.Port);
   s.LastServer=link;s.Save();Btn("Last").Visibility=Visibility.Visible;sessionLinks=config.Profiles[0].Links;liveIndex=config.Profiles[0].Selected;engine=next;since=DateTime.UtcNow;duration.Restart();Record(link,ms);Rows();
   Note(next.SkippedCount>0?next.SkippedCount+" unsupported server(s) skipped. Other servers remain available.":s.Mode==2?"HTTP / SOCKS5 listening on 127.0.0.1:"+s.Port:s.Mode==0?"Windows proxy enabled for apps that follow system proxy settings.":"TUN session started. Routing rules are active.");
  }catch(Exception ex){EndSession();next.Dispose();SystemProxy.Restore();if(!closing)Error(ex);}finally{startingTunnel=null;if(!closing)Lock(false);}
 }
 void FinishTunnel(){
  if(startingTunnel!=null)startingTunnel.AbortStartup();
  var pending=pendingStop;
  if(pending!=null){
   bool clean=false;
   try{clean=pending.Wait(10000)&&pending.Result;}catch(AggregateException){}
   if(!clean)MessageBox.Show(w,L("Could not confirm engine shutdown. Check Task Manager."),"v2client");
  }
 }
 void Stop(){
  CancelProbes();navigating=false;Spinner(false);var old=engine;EndSession();
  try{SystemProxy.Restore();}finally{if(old!=null){old.Dispose();if(!old.ShutdownConfirmed)MessageBox.Show(w,L("Could not confirm engine shutdown. Check Task Manager."),"v2client");}Lock(false);if(busy)Status();}
 }
 void Mode(int i){
  ServicePanel(i);
  mode=i;for(int j=0;j<3;j++)Toggle("M"+j,i==j);
  Text("ModeHint",new[]{"Route apps that use the Windows proxy. Other apps and UDP may connect directly.","Route device traffic through a virtual adapter. This changes Windows routes and DNS handling.","Listen on 127.0.0.1 only. Configure your app to use the HTTP or SOCKS5 port below."}[i]);
 }
 void Policy(int n){policy=n;Toggle("All",n==0);Toggle("Split",n==1);}
 void SaveSettings(){
  int n;Uri dns;
  if(!int.TryParse(Box("Port").Text,out n)||n<1024||n>65535)throw new ApplicationException("Use a port between 1024 and 65535.");
  if(!Uri.TryCreate(Box("Dns").Text.Trim(),UriKind.Absolute,out dns)||dns.Scheme!="https"||dns.Fragment!=""||dns.UserInfo!="")throw new ApplicationException("Enter a valid HTTPS DNS endpoint.");
  s.Dns=dns.AbsoluteUri;s.Mode=mode;s.Port=n;networkDirty=false;
  s.Tray=Check("Tray").IsChecked==true;s.AutoConnect=Check("AutoConnect").IsChecked==true;s.AutoRefresh=Check("AutoRefresh").IsChecked==true;
  s.Save();Status();Note("Settings saved.");
 }
 void Show(){
  w.Show();if(w.WindowState==WindowState.Minimized)w.WindowState=s.Maximized?WindowState.Maximized:WindowState.Normal;w.Activate();
 }
 void Setup(){
  w=(Window)XamlReader.Load(Assembly.GetExecutingAssembly().GetManifestResourceStream("Layout.xaml"));
  InitLanguage();LoadBrand();ObserveWindow();Polish();SetupUpdates();InitRoutingUI();Click("Detect",DetectApps);
  Theme((int)Registry.GetValue(@"HKEY_CURRENT_USER\Software\Microsoft\Windows\CurrentVersion\Themes\Personalize","AppsUseLightTheme",1)==0);
  for(int i=0;i<5;i++){int n=i;Click("N"+i,()=>Page(n));if(i<3)Click("M"+i,()=>{Mode(n);s.Mode=n;s.Save();Status();Note("Connection mode saved.");});}
  Click("Connect",Connect);Click("Last",ShowLast);
  Btn("Last").Visibility=s.LastServer==""?Visibility.Collapsed:Visibility.Visible;Click("Choose",Choose);Click("Test",()=>Test(false));Click("Fast",()=>Test(true));
  Click("Add",()=>Editor(null));Click("Cancel",CloseEditor);
  Click("Import",async()=>await Import(edit,Box("Label").Text,Box("Input").Text,Check("Manual").IsChecked!=true));
  List("Profiles").SelectionChanged+=(o,e)=>ProfileActions();
  Click("Use",()=>SelectProfile(List("Profiles").SelectedIndex));
  Click("Edit",()=>{if(Pick()!=null)Editor(Pick());});
  Click("Refresh",async()=>{var p=Pick();if(p==null||p.Url==""){Note("Select a subscription to refresh.");return;}await Import(p,p.Name,p.Url,true);});
  Click("Remove",()=>{
   var p=Pick();if(p==null||busy)return;
   string prompt=engine!=null&&p==Current?"Remove this connection? The current session will continue until you disconnect.":"Remove this connection and its servers?";
   if(MessageBox.Show(w,L(prompt),L("Remove connection"),MessageBoxButton.YesNo,MessageBoxImage.Question,MessageBoxResult.No)==MessageBoxResult.Yes)RemoveProfile(p);
  });
  Box("Search").TextChanged+=(o,e)=>{if(!updating)Rows(true);};
  List("Servers").SelectionChanged+=(o,e)=>{
   if(updating||Current==null)return;
   var row=List("Servers").SelectedItem as ServerRow;
   if(busy||engine!=null){
    var l=List("Servers");updating=true;
    int highlight=Highlight;l.SelectedItem=l.Items.Cast<ServerRow>().FirstOrDefault(t=>t.Index==highlight);
    updating=false;
    if(!busy&&engine!=null&&row!=null&&row.Index!=highlight)SwitchServer(row.Index);
    return;
   }
   if(row==null)return;if(testing){CancelProbes();Lock(false);}Current.Selected=row.Index;Status();try{s.Save();}catch(Exception ex){Error(ex);}
  };
  Click("All",()=>{Policy(0);DirtyRoute();});Click("Split",()=>{Policy(1);DirtyRoute();});Click("Save",SaveSettings);
  Box("Block").Text=s.Block;Box("Tunnel").Text=s.Tunnel;Box("Direct").Text=s.Direct;Check("Lan").IsChecked=s.Lan;
  Box("Port").Text=s.Port.ToString();Box("Dns").Text=s.Dns;Check("AutoConnect").IsChecked=s.AutoConnect;Check("AutoRefresh").IsChecked=s.AutoRefresh;Check("Tray").IsChecked=s.Tray;
  Mode(s.Mode);Policy(s.Policy);Reload();Page(0);InitDesktop();InitView();Note(Current==null?"Add a connection to get started.":s.Mode==2?"Local proxy only. Choose Settings to route Windows traffic.":"Select a server or choose Fastest to test the list.");
 }
 void Render(string dir){
  w.Width=974;w.Height=738;
  for(int i=0;i<5;i++){
   Page(i);
   var panel=(FrameworkElement)w.Content;
   panel.Measure(new Size(960,700));panel.Arrange(new Rect(0,0,960,700));panel.UpdateLayout();
   var bmp=new RenderTargetBitmap(960,700,96,96,PixelFormats.Pbgra32);bmp.Render(panel);
   var png=new PngBitmapEncoder();png.Frames.Add(BitmapFrame.Create(bmp));using(var f=File.Create(Path.Combine(dir,"screen"+i+".png")))png.Save(f);
  }
 }
 void Run(string[] args){
  Job.Init();s=Settings.Load();var app=new Application();Setup();
  if(args.Length==2&&args[0]=="--preview"){Render(args[1]);return;}
  SystemProxy.Restore();TraySetup();
  app.SessionEnding+=(o,e)=>{quit=true;};
  SystemEvents.UserPreferenceChanged+=(o,e)=>{if(!closing)w.Dispatcher.BeginInvoke(new Action(()=>{if(!closing)Appearance();}));};

  bool updated=args.Contains("--updated");bool login=args.Contains("--startup");
  app.Startup+=async(o,e)=>{
   UpdateStartup();if(updated?!args.Contains("tray"):!login||!s.StartHidden||s.Mode==1&&!elevated&&s.AutoConnect&&!TunnelSetup.Running)w.Show();else new System.Windows.Interop.WindowInteropHelper(w).EnsureHandle();
   if(updated){SayUpdate("Update installed.");return;}
   if(Current==null)return;
   if(login&&(s.AutoConnect||s.AutoRefresh))await Task.Delay(3500);
   if(closing||busy||engine!=null||Current==null)return;
   bool synced=false;
   if(s.AutoRefresh&&Current.Url!=""){
    synced=await Import(Current,Current.Name,Current.Url,true,true);
    if(!synced)Note("Refresh failed. Using the saved server list.");
   }
   if(s.AutoConnect&&!closing&&engine==null&&!busy)await ConnectCore();
   if(synced&&!closing)StartAuto(Current);
  };
  app.Run();
 }
 [System.Runtime.InteropServices.DllImport("dwmapi.dll")]static extern int DwmSetWindowAttribute(IntPtr handle,int attribute,ref int value,int size);
 static string StartupText(string key){
  bool russian=System.Globalization.CultureInfo.CurrentUICulture.TwoLetterISOLanguageName=="ru";
  try{int lang=Settings.Load().Language;if(lang!=0)russian=lang==2;}catch{}
  return russian?translations[key]:key;
 }
 [STAThread]static void Main(string[] args){
  if(args.Length==2&&(args[0]=="--install-tunnel"||args[0]=="--remove-tunnel"||args[0]=="--upgrade-tunnel"||args[0]=="--start-tunnel")){Environment.ExitCode=TunnelSetup.Execute(args[0],args[1]);return;}
  int pid;
  if(args.Length>=2&&args[0]=="--updated"&&(!int.TryParse(args[1],out pid)||!WaitAfterUpdate(pid)))return;
  if(args.Length==2&&args[0]=="--watch"&&int.TryParse(args[1],out pid)){try{SystemProxy.Watch(pid);}catch{}return;}
  if(args.Length==2&&args[0]=="--resume"&&(!int.TryParse(args[1],out pid)||!WaitForRestart(pid)))return;
  ServicePointManager.SecurityProtocol=SecurityProtocolType.Tls12;
  bool owner;using(var mutex=new Mutex(true,@"Local\Lumen_764603B0",out owner)){
   if(!owner){
    if(args.Length==0){try{using(var signal=EventWaitHandle.OpenExisting(@"Local\v2client_Activate"))signal.Set();}catch{MessageBox.Show(StartupText("Close the previous VPN client before starting v2client."));}}
    return;
   }
   wake=new EventWaitHandle(false,EventResetMode.AutoReset,@"Local\v2client_Activate");
   try{new App().Run(args);}
   catch(Exception ex){
    if(args.Length==2&&args[0]=="--preview")File.WriteAllText(Path.Combine(args[1],"failure.txt"),ex.ToString());
    else MessageBox.Show("v2client ("+ex.GetType().Name+")\n"+StartupText("Check folder permissions and use the Windows account that saved these settings."),"v2client");
   }finally{if(args.Length==0||args[0]=="--startup")SystemProxy.Restore();}
  }
 }
}
