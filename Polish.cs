using System;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Animation;
using System.Threading;
using System.Threading.Tasks;
using System.Diagnostics;
using System.Reflection;
using System.Collections.Generic;
using System.Runtime.InteropServices;
[assembly:AssemblyVersion("2.9.4.0")]
[assembly:AssemblyFileVersion("2.9.4.0")]
[assembly:AssemblyProduct("v2client")]

partial class App {
 readonly Dictionary<string,DateTime> samples=new Dictionary<string,DateTime>();
 bool navigating,spinning;
 readonly bool elevated=Admin();
 static bool Motion {get{return SystemParameters.ClientAreaAnimation&&!SystemParameters.HighContrast;}}
 void EnterPage(int n){
  if(page!=n&&w.IsVisible&&Motion)
   Get<FrameworkElement>("P"+n).BeginAnimation(UIElement.OpacityProperty,new DoubleAnimation(.68,1,TimeSpan.FromMilliseconds(125)){FillBehavior=FillBehavior.Stop});
 }
 void Spinner(bool show){
  var ring=Get<FrameworkElement>("Ring");
  bool active=show&&w.IsVisible&&page==0&&w.WindowState!=WindowState.Minimized&&Motion;
  if(spinning!=active){
   spinning=active;
   var turn=(RotateTransform)ring.RenderTransform;
   turn.BeginAnimation(RotateTransform.AngleProperty,active?new DoubleAnimation(0,360,TimeSpan.FromMilliseconds(920)){RepeatBehavior=RepeatBehavior.Forever}:null);
  }
  ring.Visibility=active?Visibility.Visible:Visibility.Collapsed;
  Get<FrameworkElement>("Dot").Visibility=active?Visibility.Collapsed:Visibility.Visible;
 }
 void Working(string caption){
  navigating=true;Text("State",caption);Spinner(true);
 }
 void Record(string link,int ms){
  delays[link]=ms;samples[link]=DateTime.Now;
 }
 void Forget(string link){delays.Remove(link);samples.Remove(link);}
 string When(string link){
  DateTime at;
  return samples.TryGetValue(link,out at)?L("Last HTTPS check")+"  ·  "+at.ToString("G"):L("No checks yet");
 }
 void CardDelay(){
  var label=Get<TextBlock>("Latency");int ms;
  if(Link==null||!delays.TryGetValue(Link,out ms)){
   label.Visibility=Visibility.Collapsed;return;
  }
  label.Visibility=Visibility.Visible;label.Text=ms>0?ms+(ru?" мс":" ms"):L("Check failed");
  label.ToolTip=When(Link);label.Foreground=Brush(ms>0?"Good":"Muted");
 }
 void CopyHost(string link){
  if(string.IsNullOrEmpty(link))return;
  try{
   string host=Profile.Parse(link)["server"].ToString();
   Clipboard.SetText(host);Note("Copied  ·  "+host);
  }catch{Note("Clipboard unavailable. Try again.");}
 }
 void RowButton(object sender,RoutedEventArgs e){
  var b=e.OriginalSource as Button;if(b==null)return;
  var row=b.DataContext as ServerRow;
  if(row==null||Current==null||row.Index>=Current.Links.Count)return;
  e.Handled=true;
  if((string)b.Tag=="copy")CopyHost(Current.Links[row.Index]);
 }
 void Polish(){
  List("Servers").AddHandler(Button.ClickEvent,new RoutedEventHandler(RowButton));
  Click("CopyAddress",()=>CopyHost(Link));Click("Elevate",Elevate);Click("ServiceAction",()=>ChangeService(false));Click("RemoveService",()=>ChangeService(true));
  w.LocationChanged+=(o,e)=>RequestSave();
 }
 void Elevate(){
  if(elevated||engine!=null||busy||closing)return;
  try{
   if(networkDirty)SaveSettings();if(routeDirty)Routing();Flush();
   using(var parent=Process.GetCurrentProcess()){
    var start=new ProcessStartInfo(Assembly.GetExecutingAssembly().Location,"--resume "+parent.Id){Verb="runas",UseShellExecute=true,WorkingDirectory=AppDomain.CurrentDomain.BaseDirectory};
    using(var child=Process.Start(start)){if(child==null)return;}
   }
   quit=true;w.Close();
  }catch(System.ComponentModel.Win32Exception ex){Note(ex.NativeErrorCode==1223?"Restart cancelled.":"Windows could not restart v2client.");}
 }
 static bool WaitForRestart(int id){
  if(!Admin())return false;
  try{
   using(var prior=Process.GetProcessById(id)){
    if(prior.ProcessName!=Process.GetCurrentProcess().ProcessName)return false;
    return prior.WaitForExit(12000);
   }
  }catch(ArgumentException){return true;}catch{return false;}
 }
 [DllImport("user32.dll")]static extern bool GetWindowRect(IntPtr h,out Bounds rect);
 [DllImport("user32.dll")]static extern bool SetWindowPos(IntPtr h,IntPtr after,int x,int y,int cx,int cy,uint flags);
 [StructLayout(LayoutKind.Sequential)]struct Bounds{public int left,top,right,bottom;}
 void SavePosition(){
  if(w.WindowState!=WindowState.Normal||!w.IsVisible)return;
  Bounds r;
  if(GetWindowRect(new System.Windows.Interop.WindowInteropHelper(w).Handle,out r)&&r.right>r.left&&r.bottom>r.top){
   s.WindowX=r.left;s.WindowY=r.top;
  }
 }
 void PlaceWindow(){
  if(!s.WindowX.HasValue||!s.WindowY.HasValue)return;
  var h=new System.Windows.Interop.WindowInteropHelper(w).Handle;
  var area=System.Windows.Forms.Screen.FromPoint(new System.Drawing.Point(s.WindowX.Value,s.WindowY.Value)).WorkingArea;
  Bounds r;if(!GetWindowRect(h,out r))return;
  int x=Math.Max(area.Left,Math.Min(s.WindowX.Value,area.Right-(r.right-r.left)));
  int y=Math.Max(area.Top,Math.Min(s.WindowY.Value,area.Bottom-(r.bottom-r.top)));
  SetWindowPos(h,IntPtr.Zero,x,y,0,0,0x15);
 }
 // Background checks never select a server or hold the connection controls.
 bool autoRunning;
 int probeGeneration;
 void CancelProbes(){
  Interlocked.Increment(ref probeGeneration);autoRunning=false;testing=false;
 }
 async void StartAuto(Profile p){await AfterRefresh(p);}
 async Task AfterRefresh(Profile p){
  if(closing||p==null||p.Links.Count==0)return;
  int generation=Interlocked.Increment(ref probeGeneration);
  autoRunning=true;
  var links=p.Links.ToArray();
  var session=engine!=null&&p==Current&&sessionLinks.SequenceEqual(links)?engine:null;
  try{
   var results=new int[links.Length];
   var stamps=new DateTime[links.Length];
   await Task.Run(()=>{
    using(var temp=session==null?new Engine():null){
     if(generation!=Volatile.Read(ref probeGeneration))return;
     if(temp!=null){
      var cfg=new Settings();cfg.Profiles.Add(new Profile{Links=links.ToList()});
      Engine.Verify();temp.Start(cfg,links[0],true,false,true);
     }
     Parallel.For(0,links.Length,new ParallelOptions{MaxDegreeOfParallelism=3},(i,loop)=>{
      if(generation!=Volatile.Read(ref probeGeneration)){loop.Stop();return;}
      try{results[i]=(session??temp).Delay(Engine.Node(i));}catch{}
      stamps[i]=DateTime.Now;
     });
    }
   });
   if(closing||generation!=probeGeneration||!s.Profiles.Contains(p))return;
   for(int i=0;i<links.Length;i++){
    DateTime last;if(samples.TryGetValue(links[i],out last)&&last>stamps[i])continue;
    delays[links[i]]=results[i];samples[links[i]]=stamps[i];
   }
  }catch{if(generation==probeGeneration&&!closing)Note("Subscription saved. Automatic latency check unavailable.");}
  finally{
   if(generation==probeGeneration){
    autoRunning=false;ScheduleInstall();
    if(!closing&&Current==p){Rows();CardDelay();}
   }
  }
 }
}
