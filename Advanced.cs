using System;
using System.IO;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using System.Threading.Tasks;
partial class App {
 string order,strategy;
 string[] strategies={"AsIs","IPIfNonMatch","IPOnDemand"};
 string OrderLabel(string value){
  if(!ru)return value.Replace("-"," → ");
  return value.Replace("block","Блок").Replace("proxy","VPN").Replace("direct","Напрямую").Replace("-"," → ");
 }
 void SetPriority(string o,string strategyName){
  order=o;strategy=strategyName;
  Btn("Order").Content=OrderLabel(o);Btn("Strategy").Content=L(strategy);
  Text("StrategyHint",strategy=="AsIs"?"Only match IP rules against literal IP addresses.":strategy=="IPIfNonMatch"?"Try domain rules first. Resolve unmatched domains for IP rules.":"Resolve a hostname when the next rule needs an IP address.");
 }
 void LoadAdvanced(RouteSet r){
  SetPriority(r.Order,r.Strategy);
  Box("Remote").Text=r.Remote;Box("Domestic").Text=r.Domestic;Box("Hosts").Text=r.HostLines;
  Box("SiteUrl").Text=r.SiteUrl;Box("IpUrl").Text=r.IpUrl;
  Check("Fake").IsChecked=r.Fake;Check("Daily").IsChecked=r.Daily;
  if(page==2&&!Off)GeoSummary();
 }
 RouteSet ReadAdvanced(){
  var r=s.Routes[s.RouteIndex].Copy();
  r.Order=order;r.Strategy=strategy;r.SiteUrl=Box("SiteUrl").Text.Trim();r.IpUrl=Box("IpUrl").Text.Trim();
  r.Remote=Box("Remote").Text.Trim();r.Domestic=Box("Domestic").Text.Trim();r.HostLines=Box("Hosts").Text;
  r.Daily=Check("Daily").IsChecked==true;r.Fake=Check("Fake").IsChecked==true;return r;
 }
 int request;
 async void GeoSummary(){
  if(Off)return;
  int id=++request;var r=ReadAdvanced();var panel=Get<WrapPanel>("Tags");panel.Children.Clear();
  try{
   Text("GeoStatus",Geo.Status(r));
   var tags=await Task.Run(()=>Geo.Groups(r));if(id!=request||closing)return;
   foreach(string tag in tags.Split(new[]{' '},StringSplitOptions.RemoveEmptyEntries)){
    var b=new Button{Content=tag,FontSize=12,Padding=new Thickness(9,3,9,3),Margin=new Thickness(0,0,5,5)};
    b.Click+=(sender,e)=>{try{Clipboard.SetText(tag);Note("Copied "+tag+". Paste it under Rules.");}catch{Note("Clipboard unavailable.");}};
    panel.Children.Add(b);
   }
  }catch(Exception e){Error(e);}
 }
 async void Download(){
  try{
   Routing();var r=s.Routes[s.RouteIndex].Copy();Btn("UpdateGeo").IsEnabled=false;Note("Downloading both geo files…");
   await Task.Run(()=>Geo.Update(r));GeoSummary();Note("Geo files saved. New connections will use them.");
  }catch(Exception e){Error(e);}finally{Btn("UpdateGeo").IsEnabled=true;ScheduleInstall();}
 }
 void InitAdvanced(){
  Click("UpdateGeo",Download);
  Click("Order",()=>Menu(Btn("Order"),Geo.Orders.Select(OrderLabel).ToArray(),Array.IndexOf(Geo.Orders,order),i=>{SetPriority(Geo.Orders[i],strategy);DirtyRoute();}));
  Click("Strategy",()=>Menu(Btn("Strategy"),strategies.Select(L).ToArray(),Array.IndexOf(strategies,strategy),i=>{SetPriority(order,strategies[i]);DirtyRoute();}));
  foreach(string name in "SiteUrl IpUrl Remote Domestic Hosts".Split())Box(name).TextChanged+=(o,e)=>DirtyRoute();
  foreach(string name in "SiteUrl IpUrl".Split())Box(name).LostFocus+=(o,e)=>{if(page==2&&!Off)GeoSummary();};
  Check("Daily").Click+=(o,e)=>DirtyRoute();Check("Fake").Click+=(o,e)=>DirtyRoute();

 }
}
