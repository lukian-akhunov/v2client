using System;
using System.IO;
using System.Net;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Controls;
using System.Collections.Generic;
using System.Diagnostics;
using Map=System.Collections.Generic.Dictionary<string,object>;

partial class App {
 RegisteredWaitHandle wakeListener;
 CancellationTokenSource meter;
 Engine meterEngine;
 readonly Stopwatch duration=new Stopwatch();
 Profile cachedProfile;
 ServerRow[] rowCache;
 string Rate(long bytes){
  if(bytes<0)return "—";
  if(bytes<1000)return bytes+(ru?" Б/с":" B/s");
  double n=bytes;int i=0;
  while(n>=1000&&i<4){i++;n/=1000;}
  return n.ToString(n<10?"0.##":n<100?"0.#":"0")+" "+(ru?new[]{"Б/с","КБ/с","МБ/с","ГБ/с","ТБ/с"}:new[]{"B/s","KB/s","MB/s","GB/s","TB/s"})[i];
 }
 void Frame(long down,long up){
  var elapsed=duration.Elapsed;
  Text("Time",((long)elapsed.TotalHours).ToString("00")+elapsed.ToString(@"\:mm\:ss"));
  Text("Down",Rate(down));Text("Up",Rate(up));
 }
 void MeterState(){
  Spinner(navigating&&!closing);
  var target=!closing&&page==0&&w.IsVisible&&w.WindowState!=WindowState.Minimized?engine:null;
  if(meterEngine==target)return;
  var old=meter;meter=null;meterEngine=target;
  if(old!=null)old.Cancel();
  if(target==null)return;
  Frame(-1,-1);
  var source=new CancellationTokenSource();
  meter=source;
  RunMeter(target,source);
 }
 async void RunMeter(Engine watched,CancellationTokenSource source){
  try{
   await Task.Run(()=>watched.Traffic(source.Token,(down,up)=>{
    if(!source.IsCancellationRequested&&!w.Dispatcher.HasShutdownStarted)
     w.Dispatcher.BeginInvoke(new Action(()=>{if(meter==source&&engine==watched)Frame(down,up);}));
   }));
  }catch(OperationCanceledException){}catch(Exception){if(meter==source)Frame(-1,-1);}
  finally{if(meter==source){meter=null;meterEngine=null;}source.Dispose();}
 }
 void WatchEngine(Engine watched){
  Action lost=()=>{
   if(!w.Dispatcher.HasShutdownStarted)w.Dispatcher.BeginInvoke(new Action(()=>{
    if(engine==watched&&!closing){Stop();Note("Engine exited. Disconnected.");}
   }));
  };
  if(watched.Session!=null)watched.Session.Lost+=lost;
  else{watched.Child.Exited+=(o,args)=>lost();watched.Child.EnableRaisingEvents=true;}
  if(!watched.Alive)throw new ApplicationException("The engine stopped during startup.");
 }
 void ObserveWindow(){
  w.IsVisibleChanged+=(o,e)=>MeterState();
  w.StateChanged+=(o,e)=>MeterState();
  if(wake!=null)wakeListener=ThreadPool.RegisterWaitForSingleObject(wake,(o,expired)=>{
   if(!w.Dispatcher.HasShutdownStarted)w.Dispatcher.BeginInvoke(new Action(()=>{if(!closing)Show();}));
  },null,Timeout.Infinite,false);
 }
 static string Address(Map node){
  var host=(string)node["server"];
  return (host.Contains(":")?"["+host+"]":host)+":"+node["port"];
 }
 static string TypeName(string type){
  switch(type){case "vmess":return "VMess";case "wireguard":return "WireGuard";case "anytls":return "AnyTLS";case "ss":return "Shadowsocks";case "hysteria2":return "Hysteria2";case "trojan":return "Trojan";default:return type.ToUpperInvariant();}
 }
 void UpdateEndpoint(){
  var address=Get<TextBlock>("Address");
  Btn("CopyAddress").Visibility=Link==null?Visibility.Collapsed:Visibility.Visible;
  if(Link==null){
   address.Text="";address.ToolTip=null;
   Emoji.Write(Get<TextBlock>("Endpoint"),L("Add a subscription or server to get started."),17);return;
  }
  var m=Profile.Parse(Link,ru);var protocol=TypeName((string)m["type"]);
  string label=(string)m["name"];
  Emoji.Write(Get<TextBlock>("Endpoint"),L(modes[s.Mode])+"   ·   "+label,17);
  string compact=label.Replace(" ","").ToUpperInvariant();
  bool named=compact.Contains(protocol.ToUpperInvariant());
  address.Text=(named?"":protocol+"   ·   ")+Address(m);
  Btn("CopyAddress").ToolTip=L("Copy address")+"\n"+Address(m);
 }
 ServerRow[] ServerRows(){
  if(cachedProfile!=Current||rowCache==null){
   cachedProfile=Current;
   rowCache=Current==null?new ServerRow[0]:Current.Links.Select((link,i)=>{
    var m=Profile.Parse(link,ru);
    return new ServerRow{Index=i,Name=(string)m["name"],Type=TypeName((string)m["type"]),Address=Address(m)};
   }).ToArray();
  }
  return rowCache;
 }
 // Only fall back to a changed protocol/port when both label and host still identify a single entry.
 static int MatchLink(List<string> links,string previous){
  int i=links.IndexOf(previous);
  if(i>=0)return i;
  string raw=previous.Split('#')[0];
  i=links.FindIndex(x=>x.Split('#')[0]==raw);
  if(i>=0)return i;
  var old=Profile.Parse(previous);string key=ServerKey(previous);
  int same=-1,named=-1;
  for(i=0;i<links.Count;i++){
   var m=Profile.Parse(links[i]);
   if(m["type"]+"|"+m["server"]+"|"+m["port"]==key)same=same==-1?i:-2;
   if(Equals(m["server"],old["server"])&&Equals(m["name"],old["name"]))named=named==-1?i:-2;
  }
  return same>=0?same:named>=0?named:-1;
 }
}

