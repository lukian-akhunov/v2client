using System;
using System.IO;
using System.Reflection;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Interop;
using System.Windows.Media;
using System.Windows.Threading;
using System.Runtime.InteropServices;
using Microsoft.Win32;
using System.Linq;
using System.Threading;
using System.Diagnostics;
using Forms=System.Windows.Forms;

static class Login {
 internal static string Shortcut=Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.Startup),"v2client.lnk");
 public static void Set(bool enabled){
  if(!enabled){if(File.Exists(Shortcut))File.Delete(Shortcut);return;}
  string exe=Assembly.GetExecutingAssembly().Location;
  var shell=Activator.CreateInstance(Type.GetTypeFromProgID("WScript.Shell"));
  var link=shell.GetType().InvokeMember("CreateShortcut",BindingFlags.InvokeMethod,null,shell,new object[]{Shortcut});
  try{
   Action<string,string> set=(name,value)=>link.GetType().InvokeMember(name,BindingFlags.SetProperty,null,link,new object[]{value});
   set("TargetPath",exe);set("Arguments","--startup");set("WorkingDirectory",Path.GetDirectoryName(exe));set("IconLocation",exe+",0");set("Description","Start v2client at sign-in");
   link.GetType().InvokeMember("Save",BindingFlags.InvokeMethod,null,link,null);
   if(!File.Exists(Shortcut))throw new IOException();
  }finally{Marshal.FinalReleaseComObject(link);Marshal.FinalReleaseComObject(shell);}
 }
}

partial class App {
 bool dark,quit,loadingRoute,ready,routeDirty,networkDirty,testing;
 int page;
 string sessionRoute="";
 DispatcherTimer persist=new DispatcherTimer{Interval=TimeSpan.FromMilliseconds(550)};
 static EventWaitHandle wake;
 [StructLayout(LayoutKind.Sequential)]struct Margins{public int left,right,top,bottom;}
 [DllImport("dwmapi.dll")]static extern int DwmExtendFrameIntoClientArea(IntPtr h,ref Margins m);
 static bool Pref(string name,bool def){
  return (int)Registry.GetValue(@"HKEY_CURRENT_USER\Software\Microsoft\Windows\CurrentVersion\Themes\Personalize",name,def?1:0)!=0;
 }
 void Appearance(){
  dark=s.Theme==2||s.Theme==0&&!Pref("AppsUseLightTheme",true);
  Theme(dark);
  var palette=Registry.GetValue(@"HKEY_CURRENT_USER\Software\Microsoft\Windows\CurrentVersion\Explorer\Accent","AccentPalette",null) as byte[];
  if(palette!=null&&palette.Length>=24){
   int k=dark?4:20;var c=Color.FromRgb(palette[k],palette[k+1],palette[k+2]);
   double y=.2126*c.R+.7152*c.G+.0722*c.B;
   double mix=dark&&y<175?(175-y)/(255-y):!dark&&y>111?1-111/y:0;
   Func<byte,byte> adjust=v=>(byte)(v*(1-mix)+(dark?255:0)*mix);
   var a=Color.FromRgb(adjust(c.R),adjust(c.G),adjust(c.B));
   w.Resources["Accent"]=new SolidColorBrush(a);
   w.Resources["Tint"]=new SolidColorBrush(Color.FromArgb(dark?(byte)47:(byte)33,a.R,a.G,a.B));
   w.Resources["OnAccent"]=dark?Brushes.Black:Brushes.White;
  }
  bool glass=Pref("EnableTransparency",true)&&!SystemParameters.HighContrast;
  var h=new WindowInteropHelper(w).Handle;
  if(h!=IntPtr.Zero){
   int d=dark?1:0;
   DwmSetWindowAttribute(h,20,ref d,4);
   int kind=glass?2:1;
   var m=new Margins{left=glass?-1:0,right=glass?-1:0,top=glass?-1:0,bottom=glass?-1:0};
   int result=DwmSetWindowAttribute(h,38,ref kind,4);
   glass=glass&&result==0;
   if(DwmExtendFrameIntoClientArea(h,ref m)!=0)glass=false;
   var source=HwndSource.FromHwnd(h);
   if(source!=null&&source.CompositionTarget!=null)source.CompositionTarget.BackgroundColor=glass?Colors.Transparent:((SolidColorBrush)Brush("Base")).Color;
  }else glass=false;
  w.Background=glass?Brushes.Transparent:Brush("Base");
  w.Resources["Backdrop"]=glass?Brushes.Transparent:Brush("Base");
  if(glass){
   w.Resources["Surface"]=new SolidColorBrush(dark?Color.FromArgb(12,255,255,255):Color.FromArgb(36,255,255,255));
   w.Resources["Card"]=new SolidColorBrush(dark?Color.FromArgb(16,255,255,255):Color.FromArgb(132,255,255,255));
   w.Resources["Raised"]=new SolidColorBrush(dark?Color.FromArgb(22,255,255,255):Color.FromArgb(206,255,255,255));
   w.Resources["Line"]=new SolidColorBrush(dark?Color.FromArgb(24,255,255,255):Color.FromArgb(25,0,0,0));
  }
  for(int j=0;j<3;j++){Toggle("Theme"+j,j==s.Theme);Toggle("Lang"+j,j==s.Language);}
  for(int i=0;i<5;i++){Btn("N"+i).Background=page==i?Brush("Raised"):Brushes.Transparent;Btn("N"+i).Foreground=Brush("Ink");Btn("N"+i).Tag=page==i?"current":"";}
  PaintTray();Mode(mode);Policy(policy);Rows();if(!busy)Status();
 }
 void BackdropRefresh(){
  var h=new WindowInteropHelper(w).Handle;
  if(h==IntPtr.Zero||!Pref("EnableTransparency",true)||SystemParameters.HighContrast)return;
  var source=HwndSource.FromHwnd(h);
  if(source!=null&&source.CompositionTarget!=null)source.CompositionTarget.BackgroundColor=Colors.Transparent;
  var m=new Margins{left=-1,right=-1,top=-1,bottom=-1};DwmExtendFrameIntoClientArea(h,ref m);int kind=2;
  DwmSetWindowAttribute(h,38,ref kind,4);
 }
 void StoreWindow(){
  if(!ready)return;
  SavePosition();var r=w.RestoreBounds;
  if(w.WindowState!=WindowState.Minimized)s.Maximized=w.WindowState==WindowState.Maximized;
  if(!r.IsEmpty&&r.Width>=w.MinWidth&&r.Height>=w.MinHeight){s.Width=r.Width;s.Height=r.Height;}
 }
 void RequestSave(){
  if(!ready||loadingRoute)return;
  persist.Stop();persist.Start();
 }
 void Flush(){
  persist.Stop();
  if(!ready)return;
  StoreWindow();
  try{if(routeDirty)Routing();}catch(Exception e){Error(e);}
  try{if(networkDirty&&engine==null&&!busy)SaveSettings();}catch(Exception e){Error(e);}
  s.Save();
 }
 void Labels(){
  Get<TextBlock>("RouteTitle").Text=s.Routes[s.RouteIndex].Name;
  Text("SideRoute",L("Routing")+"  ·  "+(engine!=null?sessionRoute:s.Routes[s.RouteIndex].Name));
  Btn("DeleteRoute").IsEnabled=!Locked;
  Visible("PresetHint",s.RouteIndex==1);
  Text("PresetHint","Built-in profile. Choose Duplicate to edit a copy.");
  foreach(string key in "RouteName Direct Block Tunnel SiteUrl IpUrl Remote Domestic Hosts".Split())Box(key).IsReadOnly=Locked;
  foreach(string key in "Apply All Split Order Strategy Lan Fake Daily".Split())Get<FrameworkElement>(key).IsEnabled=!Locked;
  Btn("ExportRoute").IsEnabled=!Off;
  Get<FrameworkElement>("EditRules").Visibility=Off?Visibility.Collapsed:Visibility.Visible;
  Get<FrameworkElement>("OffMessage").Visibility=Off?Visibility.Visible:Visibility.Collapsed;
  if(page==4)AppRows();
 }
 void LoadRoute(int idx){
  loadingRoute=true;
  s.UseRoute(idx);Box("RouteName").Text=s.Routes[idx].Name;Policy(s.Policy);
  Box("Direct").Text=s.Direct;Box("Block").Text=s.Block;Box("Tunnel").Text=s.Tunnel;Check("Lan").IsChecked=s.Lan;
  LoadAdvanced(s.Routes[idx]);Labels();loadingRoute=false;routeDirty=false;
 }
 void Routing(){
  if(Locked){routeDirty=false;return;}
  string name=Box("RouteName").Text.Trim();
  if(name.Length==0||name.Equals("Disabled",StringComparison.OrdinalIgnoreCase)||s.Routes.Where((item,i)=>i!=s.RouteIndex).Any(item=>String.Equals(item.Name,name,StringComparison.OrdinalIgnoreCase)))throw new ApplicationException("Enter a unique routing profile name.");
  var r=ReadAdvanced();r.Name=name;r.Block=Box("Block").Text;r.Direct=Box("Direct").Text;r.Tunnel=Box("Tunnel").Text;
  r.Lan=Check("Lan").IsChecked==true;r.Policy=policy;
  if(ApplicationProfile.ContainsApps(r))throw new ApplicationException("Add EXE rules under Applications.");
  Geo.Validate(r);s.Routes[s.RouteIndex]=r;
  s.UseRoute(s.RouteIndex);s.Save();Labels();routeDirty=false;
  Note(engine==null?"Routing saved.":"Routing saved. Reconnect to apply your changes.");
 }
 void ChangeRoute(int idx){
  if(routeDirty)Routing();
  LoadRoute(idx);Get<ScrollViewer>("P2").ScrollToTop();Get<ScrollViewer>("P4").ScrollToTop();s.Save();Note(engine==null?"Routing profile selected.":"Profile selected. Reconnect to apply it.");
 }
 void MakeRoute(bool copy){
  if(routeDirty)Routing();
  string stem=copy?s.Routes[s.RouteIndex].Name:"Profile";if(stem.Length>44)stem=stem.Substring(0,44);
  int id=1;string name;do{name=stem+" "+id++;}while(s.Routes.Any(r=>r.Name.Equals(name,StringComparison.OrdinalIgnoreCase)));
  while(s.Routes.Any(r=>r.Name.Equals(name,StringComparison.OrdinalIgnoreCase)))name=stem+" "+id++;
  var route=copy?s.Routes[s.RouteIndex].Copy():new RouteSet();
  route.Disabled=false;route.Name=name;s.Routes.Add(route);ChangeRoute(s.Routes.Count-1);Box("RouteName").Focus();Box("RouteName").SelectAll();
 }
 void Menu(Button anchor,string[] options,int selected,Action<int> choose){
  var popup=new ContextMenu{Style=(Style)w.FindResource(typeof(ContextMenu)),PlacementTarget=anchor,Placement=System.Windows.Controls.Primitives.PlacementMode.Bottom,Background=Brush("Base"),Foreground=Brush("Ink"),BorderBrush=Brush("Line"),MinWidth=anchor.ActualWidth};
  for(int i=0;i<options.Length;i++){
   int idx=i;var item=new MenuItem{Style=(Style)w.FindResource(typeof(MenuItem)),Tag=Brush("Raised"),Header=options[i],IsChecked=selected==idx,Foreground=Brush("Ink"),Background=Brush("Base"),Padding=new Thickness(10,6,10,6)};
   item.Click+=(o,e)=>{try{choose(idx);}catch(Exception ex){Error(ex);}};popup.Items.Add(item);
  }popup.IsOpen=true;
 }
 void DirtyRoute(){
  if(!ready||loadingRoute||Locked)return;
  routeDirty=true;RequestSave();
 }
 void Preferences(){
  s.StartHidden=Check("StartHidden").IsChecked==true;s.Tray=Check("Tray").IsChecked==true;s.CloseToTray=Check("CloseTray").IsChecked==true;
  s.AutoConnect=Check("AutoConnect").IsChecked==true;s.AutoRefresh=Check("AutoRefresh").IsChecked==true;
  s.Save();Note("Preferences saved.");
 }
 void InitDesktop(){
  w.Width=Math.Max(w.MinWidth,Math.Min(SystemParameters.WorkArea.Width,s.Width));w.Height=Math.Max(w.MinHeight,Math.Min(SystemParameters.WorkArea.Height,s.Height));
  if(s.WindowX.HasValue&&s.WindowY.HasValue){
   w.WindowStartupLocation=WindowStartupLocation.Manual;
   w.SourceInitialized+=(o,e)=>{PlaceWindow();if(s.Maximized)w.WindowState=WindowState.Maximized;};
  }else if(s.Maximized)w.WindowState=WindowState.Maximized;
  InitAdvanced();LoadRoute(s.RouteIndex);
  Check("StartHidden").IsChecked=s.StartHidden;Check("CloseTray").IsChecked=s.CloseToTray;Check("Startup").IsChecked=File.Exists(Login.Shortcut);
  foreach(string n in "StartHidden Tray AutoRefresh AutoConnect CloseTray".Split())Check(n).Click+=(o,e)=>Preferences();
  Check("Startup").Click+=(o,e)=>{
   try{Login.Set(Check("Startup").IsChecked==true);Note("Windows sign-in preference saved.");}
   catch{Check("Startup").IsChecked=File.Exists(Login.Shortcut);Note("Windows could not update the Startup shortcut.");}
  };
  Click("Routes",()=>RouteMenu("Routes"));
  Click("NewRoute",()=>MakeRoute(false));Click("CopyRoute",()=>MakeRoute(true));
  Click("DeleteRoute",()=>{
   if(!Locked)OpenSheet("delete");
  });
  foreach(string n in "Direct Tunnel Block RouteName".Split())Box(n).TextChanged+=(o,e)=>DirtyRoute();
  Check("Lan").Click+=(o,e)=>DirtyRoute();
  foreach(string n in "Port Dns".Split())Box(n).TextChanged+=(o,e)=>{networkDirty=true;RequestSave();};
  for(int j=0;j<3;j++){
   int i=j;Click("Theme"+j,()=>{s.Theme=i;Appearance();s.Save();});

  }
  persist.Tick+=(o,e)=>{try{Flush();}catch(Exception ex){Error(ex);}};
  w.SizeChanged+=(o,e)=>RequestSave();w.StateChanged+=(o,e)=>{if(w.WindowState!=WindowState.Minimized)s.Maximized=w.WindowState==WindowState.Maximized;RequestSave();};
  w.SourceInitialized+=(o,e)=>Appearance();
  w.ContentRendered+=(o,e)=>BackdropRefresh();
  w.Activated+=(o,e)=>{if(ready&&!closing)BackdropRefresh();};
  ready=true;Appearance();
 }
 void PaintTray(){
  if(tray==null||tray.ContextMenuStrip==null)return;
  var menu=tray.ContextMenuStrip;
  menu.BackColor=dark?System.Drawing.Color.FromArgb(43,43,43):System.Drawing.Color.FromArgb(249,249,249);
  menu.ForeColor=dark?System.Drawing.Color.White:System.Drawing.Color.Black;
  menu.Renderer=new MenuRenderer(dark);
 }
 class MenuRenderer:Forms.ToolStripProfessionalRenderer{
  bool dark;
  public MenuRenderer(bool isDark){dark=isDark;RoundedEdges=true;}
  protected override void OnRenderMenuItemBackground(Forms.ToolStripItemRenderEventArgs e){
   if(e.Item.Selected){using(var b=new System.Drawing.SolidBrush(dark?System.Drawing.Color.FromArgb(62,62,62):System.Drawing.Color.FromArgb(228,228,228)))e.Graphics.FillRectangle(b,2,1,e.Item.Width-4,e.Item.Height-2);}
  }
 }
 System.Drawing.Icon idleIcon,onlineIcon;
 static System.Drawing.Icon TrayIcon(string asset){
  using(var stream=Assembly.GetExecutingAssembly().GetManifestResourceStream(asset))
  using(var icon=new System.Drawing.Icon(stream,Forms.SystemInformation.SmallIconSize))
   return (System.Drawing.Icon)icon.Clone();
 }
 void LoadBrand(){
  using(var stream=Assembly.GetExecutingAssembly().GetManifestResourceStream("app.ico")){
   var decoder=new System.Windows.Media.Imaging.IconBitmapDecoder(stream,System.Windows.Media.Imaging.BitmapCreateOptions.PreservePixelFormat,System.Windows.Media.Imaging.BitmapCacheOption.OnLoad);
   Get<Image>("Brand").Source=decoder.Frames.Last();
   w.Icon=decoder.Frames.Last();
  }
 }
 void TraySetup(){
  idleIcon=TrayIcon("app.ico");onlineIcon=TrayIcon("online.ico");
  tray=new Forms.NotifyIcon{Icon=idleIcon,Text="v2client",Visible=true};
  tray.MouseClick+=(o,e)=>{if(e.Button==Forms.MouseButtons.Left)Show();};
  var menu=new Forms.ContextMenuStrip();
  menu.Items.Add(L("Open v2client"),null,(o,e)=>Show());
  var action=menu.Items.Add("Connect",null,(o,e)=>Connect());
  menu.Opening+=(o,e)=>{action.Text=L(engine==null?"Connect":"Disconnect");action.Enabled=Current!=null&&(!busy||engine!=null);};
  menu.Items.Add(new Forms.ToolStripSeparator());
  menu.Items.Add(L("Quit"),null,(o,e)=>{quit=true;w.Close();});menu.ShowImageMargin=false;menu.Padding=new Forms.Padding(4);
  foreach(Forms.ToolStripItem item in menu.Items)item.Padding=new Forms.Padding(10,6,10,6);
  tray.ContextMenuStrip=menu;PaintTray();
  w.StateChanged+=(o,e)=>{if(s.Tray&&w.WindowState==WindowState.Minimized)w.Hide();};
  w.Closing+=(o,e)=>{
   try{Flush();}catch(Exception ex){Error(ex);}
   if(!quit&&s.CloseToTray){e.Cancel=true;w.Hide();return;}
   closing=true;if(wakeListener!=null)wakeListener.Unregister(null);persist.Stop();tray.Visible=false;Stop();tray.Dispose();idleIcon.Dispose();onlineIcon.Dispose();
  };
 }
}

