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
 bool Off{get{return s.Routes[s.RouteIndex].Disabled;}}
 string sheet;
 string[] processNames=new string[0];
 readonly HashSet<string> pickedApps=new HashSet<string>(StringComparer.OrdinalIgnoreCase);
 bool filtering;
 int destination;
 static readonly string[] actions={"Through VPN","Direct","Block"};
 static readonly string[] fields={"Tunnel","Direct","Block"};
 static readonly char[] separators={',','\r','\n'};
 static readonly HashSet<string> reserved=new HashSet<string>(new[]{"svchost.exe","services.exe","lsass.exe","dllhost.exe","rundll32.exe","conhost.exe","taskhostw.exe","system.exe","mihomo.exe","v2client.exe","wininit.exe","csrss.exe","smss.exe","winlogon.exe","explorer.exe","system idle process.exe","registry.exe","memory compression.exe","secure system.exe"},StringComparer.OrdinalIgnoreCase);
 static bool Allowed(string name){
  return !reserved.Contains(name)&&Regex.IsMatch(name,@"^[\w. ()+&@#\x27-]+\.exe$",RegexOptions.IgnoreCase);
 }
 void RouteMenu(string name){
  Menu(Btn(name),s.Routes.Select(x=>x.Name).ToArray(),s.RouteIndex,ChangeRoute);
 }
 void InitRoutingUI(){
  Box("RouteJson").TextChanged+=(o,e)=>Text("SheetStatus","");
  Click("ExportRoute",()=>OpenSheet("export"));
  Click("AppProfile",()=>RouteMenu("AppProfile"));Click("AppNew",()=>{MakeRoute(false);Page(2);Box("RouteName").Focus();Box("RouteName").SelectAll();});
  Click("Running",()=>OpenSheet("apps"));
  Click("Browse",()=>{
   var dlg=new OpenFileDialog{Filter="Windows (*.exe)|*.exe",Multiselect=true,CheckFileExists=true};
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
  Get<TextBlock>("AppName").Text=s.Routes[s.RouteIndex].Name;
  Text("AppTitle",Off?"Routing is disabled":"App rules");
  Text("AppHint",Off?"All traffic handled by v2client uses the selected VPN server. Choose or create a profile to apply rules.":"Rules match the executable name and take priority over site and IP rules. Use TUN for apps that ignore the system proxy.");
  Visible("AppCommands",!Off);
  var list=Get<StackPanel>("AppList");list.Children.Clear();
  Text("AppFoot",Off?"":engine!=null?"Changes apply after reconnecting.":"Other executables, including game launchers and helpers, follow normal routing until added separately.");
  if(Off)return;
  var seen=new HashSet<string>(StringComparer.OrdinalIgnoreCase);
  foreach(string part in order.Split('-')){
   int idx=part=="proxy"?0:part=="direct"?1:2;
   foreach(string raw in Box(fields[idx]).Text.Split(separators,StringSplitOptions.RemoveEmptyEntries)){
    var v=raw.Trim();if(!v.StartsWith("app:",StringComparison.OrdinalIgnoreCase))continue;
    var name=v.Substring(4);if(!seen.Add(name))continue;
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
  }
  if(seen.Count==0)list.Children.Add(new TextBlock{Text=L("No applications added"),Margin=new Thickness(0,10,0,8)});
 }
 void AssignApps(IEnumerable<string> names,int index){
  if(Off)return;
  if(routeDirty)Routing();
  string[] before=fields.Select(n=>Box(n).Text).ToArray();
  var targets=new HashSet<string>(names.Select(n=>"app:"+n),StringComparer.OrdinalIgnoreCase);
  if(index>=0&&targets.Any(v=>!Allowed(v.Substring(4))))throw new ApplicationException("Choose a supported EXE. Shared Windows hosts cannot be added here.");
  try{
   for(int i=0;i<3;i++){
    var items=before[i].Split(separators,StringSplitOptions.RemoveEmptyEntries).Select(v=>v.Trim()).Where(v=>v!=""&&!targets.Contains(v)).ToList();
    if(index==i)items.AddRange(targets.OrderBy(x=>x));
    Box(fields[i]).Text=string.Join("\r\n",items);
   }
   Routing();
  }catch{for(int i=0;i<3;i++)Box(fields[i]).Text=before[i];throw;}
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
  if(sheet!=null||Off&&kind!="import")return;
  if(routeDirty&&kind!="delete")Routing();
  bool apps=kind=="apps"||kind=="files",export=kind=="export",del=kind=="delete";
  if(apps){
   processNames=files==null?RunningNames():files.Distinct(StringComparer.OrdinalIgnoreCase).ToArray();
   if(processNames.Any(n=>!Allowed(n)))throw new ApplicationException("Choose a supported EXE. Shared Windows hosts cannot be added here.");
  }
  var json=Box("RouteJson");json.Text=export?ExportJson(s.Routes[s.RouteIndex]):"";json.IsReadOnly=export;
  sheet=kind;Text("SheetStatus","");
  Visible("AppSearch",apps);Visible("Processes",apps);Visible("Choices",apps);Visible("RouteJson",!apps&&!del);Visible("SheetFile",!apps&&!del);
  Text("SheetTitle",apps?"Select an application":export?"Export routing profile":del?"Delete this routing profile?":"Import routing profile");
  Text("SheetHint",apps?"Choose one or more executable names. Shared Windows hosts are excluded.":export?"Only routing rules, DNS, app names and geo settings are included. Check private addresses before sharing.":del?"The selected profile will be deleted. Other profiles will stay intact.":"Paste a v2client or Incy JSON profile, or open a file. Review DNS and geo URLs before use.");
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
  Visible("Sheet",false);VisibleOwner(true);sheet=null;ScheduleInstall();Box("RouteJson").Clear();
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
   if(sheet=="export"){Clipboard.SetText(Box("RouteJson").Text);Text("SheetStatus","Profile copied.");return;}
   if(sheet=="import"){
    var r=ParseRoute(Box("RouteJson").Text);string stem=r.Name.Substring(0,Math.Min(45,r.Name.Length));int i=2;
    while(s.Routes.Any(x=>x.Name.Equals(r.Name,StringComparison.OrdinalIgnoreCase)))r.Name=stem+" "+i++;
    s.Routes.Add(r);ChangeRoute(s.Routes.Count-1);Get<ScrollViewer>("P2").ScrollToTop();Note(engine==null?"Profile imported.":"Changes apply after reconnecting.");
   }else if(sheet=="delete"&&!Off){
    s.Routes.RemoveAt(s.RouteIndex);routeDirty=false;ChangeRoute(0);
   }else if(sheet=="apps"||sheet=="files"){
    if(pickedApps.Count==0)throw new ApplicationException("Select a process first.");
    AssignApps(pickedApps,destination);
   }
   CloseSheet();
  }catch(Exception e){Text("SheetStatus",e is ApplicationException?e.Message:sheet=="export"?"Clipboard unavailable.":"Invalid profile or file. Check its format and size.");}
 }
}

