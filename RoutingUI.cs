using System;
using System.IO;
using System.Linq;
using System.Text;
using System.Text.RegularExpressions;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Diagnostics;
using System.Collections.Generic;
using Microsoft.Win32;

partial class App {
 bool Locked{get{return s.RouteIndex<2;}}
 bool AppsOff{get{return s.AppIndex==0;}}
 ApplicationProfile Apps{get{return s.AppProfiles[s.AppIndex];}}
 void SelectApps(int index){
  s.AppIndex=index;s.Save();Labels();Get<ScrollViewer>("P4").ScrollToTop();
  Note(engine==null?"Profile saved.":"Changes apply after reconnecting.");
 }
 void MoreActions(bool apps){
  var labels=new List<string>();
  var kinds=new List<string>();
  if(!apps){
   labels.Add(L("Import"));kinds.Add("import");
   if(!Off){labels.Add(L("Export"));kinds.Add("export");}
  }
  if(apps?!AppsOff:!Locked){labels.Add(L("Delete profile"));kinds.Add(apps?"deleteApps":"delete");}
  Menu(Btn(apps?"AppMore":"RouteMore"),labels.ToArray(),-1,i=>OpenSheet(kinds[i]));
 }
 bool namingApps;
 string nameAction;
 bool NameTaken(string name){
  if(!namingApps&&(name.Equals("Россия по умолчанию",StringComparison.OrdinalIgnoreCase)||name.Equals("Default",StringComparison.OrdinalIgnoreCase)))return true;
  if(name.Equals("Disabled",StringComparison.OrdinalIgnoreCase)||name.Equals("Отключено",StringComparison.OrdinalIgnoreCase))return true;
  return namingApps?s.AppProfiles.Any(p=>(nameAction!="rename"||p!=Apps)&&p.Name.Equals(name,StringComparison.OrdinalIgnoreCase)):
   s.Routes.Any(p=>(nameAction!="rename"||p!=s.Routes[s.RouteIndex])&&p.Name.Equals(name,StringComparison.OrdinalIgnoreCase));
 }
 void EditName(bool apps,string action){
  if(sheet!=null||action=="rename"&&(apps?AppsOff:Locked))return;
  if(!apps&&routeDirty)Routing();
  namingApps=apps;nameAction=action;
  string name=action=="new"?L("New profile"):apps?Apps.Name:s.Routes[s.RouteIndex].Name;
  if(!apps&&action=="copy"&&s.RouteIndex==1)name=RouteLabel(1);
  string stem=name.Substring(0,Math.Min(48,name.Length));
  int id=2;
  if(action!="rename")while(NameTaken(name))name=stem+" "+id++;
  sheet="name";
  foreach(string key in "AppSearch Processes Choices RouteJson SheetFile".Split())Visible(key,false);
  Text("SheetTitle",action=="new"?"New profile":action=="copy"?"Duplicate profile":"Rename profile");
  Text("SheetHint","Profile name");Text("SheetStatus","");
  Btn("SheetGo").Content=L("Save");Btn("SheetCancel").Content=L("Cancel");
  var input=Box("ProfileNameInput");input.Text=name;
  Visible("ProfileNameInput",true);VisibleOwner(false);Visible("Sheet",true);input.Focus();input.SelectAll();
 }
 void CommitName(){
  string name=Box("ProfileNameInput").Text.Trim();
  if(name==""||NameTaken(name))throw new ApplicationException(namingApps?"Enter a unique application profile name.":"Enter a unique routing profile name.");
  if(nameAction=="rename"){
   if(namingApps)Apps.Name=name;else s.Routes[s.RouteIndex].Name=name;
   s.Save();Labels();Note("Profile saved.");
  }else if(namingApps){
   var p=nameAction=="copy"?Apps.Copy():new ApplicationProfile();
   p.Name=name;s.AddApplications(p,true);SelectApps(s.AppIndex);
  }else{
   var r=nameAction=="copy"?s.Routes[s.RouteIndex].Copy():new RouteSet();
   r.Name=name;r.Disabled=false;s.Routes.Add(r);ChangeRoute(s.Routes.Count-1);
  }
 }
 bool Off{get{return s.Routes[s.RouteIndex].Disabled;}}
 string sheet;
 string[] processNames=new string[0];
 readonly HashSet<string> pickedApps=new HashSet<string>(StringComparer.OrdinalIgnoreCase);
 bool filtering;
 int destination;
 static readonly string[] actions={"Through VPN","Direct","Block"};

 static readonly HashSet<string> reserved=new HashSet<string>(new[]{"svchost.exe","services.exe","lsass.exe","dllhost.exe","rundll32.exe","conhost.exe","taskhostw.exe","system.exe","mihomo.exe","v2client.exe","wininit.exe","csrss.exe","smss.exe","winlogon.exe","explorer.exe","system idle process.exe","registry.exe","memory compression.exe","secure system.exe"},StringComparer.OrdinalIgnoreCase);
 static bool Allowed(string name){
  return !reserved.Contains(name)&&Regex.IsMatch(name,@"^[\w. ()+&@#\x27-]+\.exe$",RegexOptions.IgnoreCase);
 }
 void RouteMenu(string name){
  Menu(Btn(name),s.Routes.Select((x,i)=>RouteLabel(i)).ToArray(),s.RouteIndex,ChangeRoute);
 }
 void InitRoutingUI(){
  Box("RouteJson").TextChanged+=(o,e)=>Text("SheetStatus","");
  Click("AppProfile",()=>Menu(Btn("AppProfile"),s.AppProfiles.Select((p,i)=>AppLabel(i)).ToArray(),s.AppIndex,SelectApps));
  Click("AppNew",()=>EditName(true,"new"));Click("AppCopy",()=>EditName(true,"copy"));
  Click("EditApps",()=>EditName(true,"rename"));Click("AppMore",()=>MoreActions(true));
  Box("ProfileNameInput").KeyDown+=(o,e)=>{if(e.Key==Key.Enter){e.Handled=true;SheetGo();}};
  Click("Running",()=>OpenSheet("apps"));
  Click("Browse",()=>{
   var dlg=new OpenFileDialog{Filter="EXE (*.exe)|*.exe",Multiselect=true,CheckFileExists=true};
   if(dlg.ShowDialog(w)==true)OpenSheet("files",dlg.SafeFileNames);
  });
  Click("SheetCancel",CloseSheet);Click("SheetGo",SheetGo);Click("SheetFile",SheetFile);
  w.PreviewKeyDown+=(o,e)=>{if(e.Key==Key.Escape&&sheet!=null){e.Handled=true;CloseSheet();}};
  for(int j=0;j<3;j++){int n=j;Click(new[]{"Via","Bypass","Deny"}[j],()=>ChooseAction(n));}
  Box("AppSearch").TextChanged+=(o,e)=>FilterApps();
  List("Processes").SelectionChanged+=(o,e)=>{
   if(filtering)return;
   foreach(string item in e.AddedItems)pickedApps.Add(item);
   foreach(string item in e.RemovedItems)pickedApps.Remove(item);
   SelectedCount();
  };
 }
 void ChooseAction(int n){
  destination=n;Toggle("Via",n==0);Toggle("Bypass",n==1);Toggle("Deny",n==2);
 }
 static string[] RunningNames(){
  var names=new HashSet<string>(StringComparer.OrdinalIgnoreCase);
  foreach(var proc in Process.GetProcesses())using(proc){
   try{if(proc.Id>4&&proc.SessionId!=0){string name=proc.ProcessName+".exe";if(Allowed(name))names.Add(name);}}catch{}
  }
  return names.OrderBy(n=>n,StringComparer.OrdinalIgnoreCase).ToArray();
 }
 void FilterApps(){
  var list=List("Processes");string query=Box("AppSearch").Text.Trim();
  filtering=true;
  list.ItemsSource=processNames.Where(n=>n.IndexOf(query,StringComparison.OrdinalIgnoreCase)>=0).ToArray();
  foreach(string name in list.Items)if(pickedApps.Contains(name))list.SelectedItems.Add(name);
  filtering=false;SelectedCount();
 }
 void SelectedCount(){
  if(sheet=="apps"||sheet=="files")Btn("SheetGo").Content=L("Add")+(pickedApps.Count>0?"  ·  "+pickedApps.Count:"");
 }
 void AppRows(){
  if(page!=4)return;
  var title=Get<TextBlock>("AppName");title.Text=AppLabel(s.AppIndex);title.ToolTip=title.Text;
  Visible("EditApps",!AppsOff);Visible("AppCopy",!AppsOff);Visible("AppMore",!AppsOff);
  Btn("AppMore").ToolTip=L("More actions");
  Text("AppTitle",AppsOff?"Application rules are disabled":"App rules");
  Text("AppHint",AppsOff?"Apps follow Routing. Choose New to set rules for individual apps.":"App rules take priority over rules in Routing.");
  Get<TextBlock>("AppHint").ToolTip=AppsOff?null:L("Rules match the executable name. Use TUN for apps that ignore the system proxy.");
  Visible("AppCommands",!AppsOff);
  var list=Get<StackPanel>("AppList");list.Children.Clear();
  Text("AppFoot",engine!=null?"Changes apply after reconnecting.":AppsOff?"":"Other executables, including game launchers and helpers, follow normal routing until added separately.");
  if(AppsOff)return;
  foreach(var pair in Apps.Rules.OrderBy(p=>p.Key,StringComparer.OrdinalIgnoreCase)){
    int idx=pair.Value;
    string name=pair.Key;
    var line=new DockPanel();
    var remove=new Button{Content=L("Remove"),Margin=new Thickness(8,0,0,0)};
    remove.Click+=(o,e)=>{try{AssignApps(new[]{name},-1);}catch(Exception ex){Error(ex);}};
    DockPanel.SetDock(remove,Dock.Right);line.Children.Add(remove);
    var choice=new Button{Content=L(actions[idx])+"   ▾",MinWidth=138};
    choice.Click+=(o,e)=>Menu(choice,actions.Select(L).ToArray(),idx,n=>AssignApps(new[]{name},n));
    DockPanel.SetDock(choice,Dock.Right);line.Children.Add(choice);
    line.Children.Add(new TextBlock{Text=name,ToolTip=name,FontWeight=FontWeights.SemiBold,Margin=new Thickness(0,0,8,0)});
    list.Children.Add(new Border{Style=(Style)w.FindResource("CardStyle"),Child=line,Padding=new Thickness(14,9,10,9)});
  }
  if(Apps.Rules.Count==0)list.Children.Add(new TextBlock{Text=L("No applications added"),Margin=new Thickness(0,10,0,8)});
 }
 void AssignApps(IEnumerable<string> names,int index){
  if(AppsOff)return;
  var next=Apps.Copy();
  foreach(var name in names){
   if(index<0)next.Rules.Remove(name);
   else{
    if(!Allowed(name))throw new ApplicationException("Choose a supported EXE. Shared Windows hosts cannot be added here.");
    next.Rules[name]=index;
   }
  }
  var previous=Apps;
  s.AppProfiles[s.AppIndex]=next;
  try{s.Save();}catch{s.AppProfiles[s.AppIndex]=previous;throw;}
  Labels();Note(engine==null?"Profile saved.":"Changes apply after reconnecting.");
 }
 void Visible(string name,bool value){Get<FrameworkElement>(name).Visibility=value?Visibility.Visible:Visibility.Collapsed;}
 public class RouteFile {public string Format;public RouteSet Route;}
 static string ExportJson(RouteSet r){
  if(r.Disabled)throw new ApplicationException("Routing is disabled");
  Geo.Validate(r);
  return Profile.Json.Serialize(new RouteFile{Format="v2client.routing.1",Route=r});
 }
 static RouteSet ParseRoute(string data){
  if(string.IsNullOrWhiteSpace(data)||data.Length>1000000)throw new FormatException();
  var value=data.Trim().TrimStart('\uFEFF');
  if(!value.Contains("\"Format\""))return IncyRoute.Parse(value);
  var doc=Profile.Json.Deserialize<RouteFile>(value);
  if(doc==null||doc.Format!="v2client.routing.1"||doc.Route==null||doc.Route.Disabled)throw new FormatException();
  var r=doc.Route;if(string.IsNullOrWhiteSpace(r.Name)||r.Name.Length>55||r.Policy<0||r.Policy>1||
   new[]{r.Order,r.Strategy,r.Direct,r.Tunnel,r.Block,r.HostLines,r.SiteUrl,r.IpUrl,r.Remote,r.Domestic}.Any(t=>t==null))throw new FormatException();
  r.Name=r.Name.Trim();Geo.Validate(r);return r;
 }
 void OpenSheet(string kind,string[] files=null){
  bool appPage=kind=="apps"||kind=="files"||kind=="deleteApps";
  if(sheet!=null||(appPage?AppsOff:kind=="delete"?Locked:Off&&kind!="import"))return;
  if(!appPage&&routeDirty&&kind!="delete")Routing();
  bool apps=kind=="apps"||kind=="files",export=kind=="export",del=kind=="delete"||kind=="deleteApps";
  if(apps){
   processNames=files==null?RunningNames():files.Distinct(StringComparer.OrdinalIgnoreCase).ToArray();
   if(processNames.Any(n=>!Allowed(n)))throw new ApplicationException("Choose a supported EXE. Shared Windows hosts cannot be added here.");
  }
  var json=Box("RouteJson");json.Text=export?ExportJson(s.Routes[s.RouteIndex]):"";json.IsReadOnly=export;
  sheet=kind;Text("SheetStatus","");
  Visible("AppSearch",apps);Visible("Processes",apps);Visible("Choices",apps);Visible("RouteJson",!apps&&!del);Visible("SheetFile",!apps&&!del);
  Text("SheetTitle",apps?"Select an application":export?"Export routing profile":kind=="deleteApps"?"Delete this application profile?":del?"Delete this routing profile?":"Import routing profile");
  Text("SheetHint",apps?"Choose one or more executable names. Shared Windows hosts are excluded.":export?"Includes routing, DNS and geo settings. Application profiles are separate.":del?"The selected profile will be deleted. Other profiles will stay intact.":"Paste a v2client or Incy JSON profile, or open a file. Review DNS and geo URLs before use.");
  Btn("SheetGo").Content=L(apps?"Add":export?"Copy JSON":del?"Delete profile":"Import profile");
  Btn("SheetCancel").Content=L(export?"Close":"Cancel");Btn("SheetFile").Content=L(export?"Save file":"Open file");
  if(apps){
   pickedApps.Clear();if(files!=null)foreach(var name in files)pickedApps.Add(name);
   ChooseAction(s.Policy==0?1:0);Box("AppSearch").Clear();FilterApps();
  }
  Visible("Sheet",true);VisibleOwner(false);
  if(apps)Box("AppSearch").Focus();else if(del)Btn("SheetCancel").Focus();else{json.Focus();if(export)json.SelectAll();}
 }
 void VisibleOwner(bool on){Get<FrameworkElement>("Rail").IsEnabled=Get<FrameworkElement>("MainPane").IsEnabled=on;}
 void CloseSheet(){
  Visible("ProfileNameInput",false);Visible("Sheet",false);VisibleOwner(true);sheet=null;ScheduleInstall();Box("RouteJson").Clear();
  processNames=new string[0];pickedApps.Clear();FilterApps();Btn("N"+page).Focus();
 }
 void SheetFile(){
  try{
   if(sheet=="export"){
    var save=new SaveFileDialog{FileName="routing.json",Filter="JSON (*.json)|*.json",OverwritePrompt=true};
    if(save.ShowDialog(w)==true){File.WriteAllText(save.FileName,Box("RouteJson").Text,new UTF8Encoding(false));Text("SheetStatus","Profile saved.");}
   }else{
    var open=new OpenFileDialog{Filter="JSON (*.json)|*.json",CheckFileExists=true};
    if(open.ShowDialog(w)==true){
     if(new FileInfo(open.FileName).Length>4000000)throw new FormatException();
     var data=File.ReadAllText(open.FileName);if(data.Length>1000000)throw new FormatException();
     Box("RouteJson").Text=data;Text("SheetStatus","");
    }
   }
  }catch{Text("SheetStatus","Invalid profile or file. Check its format and size.");}
 }
 void SheetGo(){
  try{
   if(sheet=="name"){CommitName();CloseSheet();return;}
   if(sheet=="export"){Clipboard.SetText(Box("RouteJson").Text);Text("SheetStatus","Profile copied.");return;}
   if(sheet=="import"){
    var r=ParseRoute(Box("RouteJson").Text);string stem=r.Name.Substring(0,Math.Min(45,r.Name.Length));int i=2;
    while(s.Routes.Any(x=>x.Name.Equals(r.Name,StringComparison.OrdinalIgnoreCase)))r.Name=stem+" "+i++;
    var apps=ApplicationProfile.Extract(r);
    if(apps!=null)s.AddApplications(apps,false);
    s.Routes.Add(r);ChangeRoute(s.Routes.Count-1);Get<ScrollViewer>("P2").ScrollToTop();Note(apps!=null?"App rules imported separately. Select them in Applications.":engine==null?"Profile imported.":"Changes apply after reconnecting.");
   }else if(sheet=="deleteApps"&&!AppsOff){
    s.AppProfiles.RemoveAt(s.AppIndex);SelectApps(0);
   }else if(sheet=="delete"&&!Locked){
    s.Routes.RemoveAt(s.RouteIndex);routeDirty=false;ChangeRoute(0);
   }else if(sheet=="apps"||sheet=="files"){
    if(pickedApps.Count==0)throw new ApplicationException("Select a process first.");
    AssignApps(pickedApps,destination);
   }
   CloseSheet();
  }catch(Exception e){Text("SheetStatus",e is ApplicationException?e.Message:sheet=="export"?"Clipboard unavailable.":"Invalid profile or file. Check its format and size.");}
 }
}

