using System;
using System.Collections.Generic;
using System.IO.Compression;
using System.Linq;
using System.Reflection;
using System.Text;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Documents;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Windows.Threading;

// Match whole Unicode sequences first, so a flag, skin tone or joined emoji
// consumes one visual position. No server name is sent to an image service.
static class Emoji {
 static readonly ZipArchive images=new ZipArchive(Assembly.GetExecutingAssembly().GetManifestResourceStream("Emoji.zip"),ZipArchiveMode.Read);
 static readonly Dictionary<string,BitmapSource> decoded=new Dictionary<string,BitmapSource>();
 static readonly HashSet<int> starts=new HashSet<int>();
 static Emoji(){
  foreach(var entry in images.Entries)starts.Add(Convert.ToInt32(entry.Name.Split('-','.')[0],16));
 }
 static BitmapSource Decode(ZipArchiveEntry entry){
  BitmapSource bmp;
  if(decoded.TryGetValue(entry.Name,out bmp))return bmp;
  using(var data=entry.Open())using(var stream=new System.IO.MemoryStream()){
   data.CopyTo(stream);stream.Position=0;
   var image=new BitmapImage();image.BeginInit();image.StreamSource=stream;image.CacheOption=BitmapCacheOption.OnLoad;image.EndInit();image.Freeze();
   decoded.Add(entry.Name,image);return image;
  }
 }
 public static void Write(TextBlock label,string value,int size){
  label.Inlines.Clear();
  
  int plain=0;
  for(int i=0;i<value.Length;){
   if(char.IsSurrogate(value[i])&&!char.IsSurrogatePair(value,i)){i++;continue;}int first=char.ConvertToUtf32(value,i);
   if(!starts.Contains(first)||first<128&&(i+1>=value.Length||value[i+1]!='\uFE0F'&&value[i+1]!='\u20E3')){
    i+=first>65535?2:1;continue;
   }
   int end=i,at=i;
   ZipArchiveEntry match=null;
   var key=new StringBuilder();
   for(int k=0;k<12&&at<value.Length;k++){
    if(char.IsSurrogate(value[at])&&!char.IsSurrogatePair(value,at))break;int c=char.ConvertToUtf32(value,at);
    if(k>0&&c<128)break;
    at+=c>65535?2:1;
    if(c==0xfe0f&&match!=null)end=at;
    if(key.Length>0)key.Append('-');
    key.Append(c.ToString("x"));
    string name=key.ToString();
    var entry=images.GetEntry(name+".png")??images.GetEntry(name.Replace("-fe0f","")+".png");
    if(entry!=null){end=at;match=entry;}
   }
   if(match==null){i+=first>65535?2:1;continue;}
   if(i>plain)label.Inlines.Add(new Run(value.Substring(plain,i-plain)));
   var icon=new Image{Source=Decode(match),Width=size,Height=size,Margin=new Thickness(0,0,3,0)};
   RenderOptions.SetBitmapScalingMode(icon,BitmapScalingMode.HighQuality);
   label.Inlines.Add(new InlineUIContainer(icon){BaselineAlignment=BaselineAlignment.Center});
   i=end;plain=i;
  }
  if(plain<value.Length)label.Inlines.Add(new Run(value.Substring(plain)));
 }
}

class ServerRow {
 public int Index{get;set;}
 public string Name{get;set;}
 public string Type{get;set;}
 public string Address{get;set;}
 public string Tip{get;set;}
 public string Delay{get;set;}
 public Brush Color{get;set;}
 public TextBlock Display{
  get{
   var label=new TextBlock{VerticalAlignment=VerticalAlignment.Center,TextTrimming=TextTrimming.CharacterEllipsis,FontWeight=FontWeights.SemiBold,ToolTip=Name};
   Emoji.Write(label,Name,21);return label;
  }
 }
}

partial class App {
 static T Child<T>(DependencyObject root) where T:DependencyObject{
  for(int i=0;i<VisualTreeHelper.GetChildrenCount(root);i++){
   var v=VisualTreeHelper.GetChild(root,i);var match=v as T??Child<T>(v);
   if(match!=null)return match;
  }
  return null;
 }
 static bool Wheel(ScrollViewer view,int delta,double step){
  if(view==null||view.ScrollableHeight<=0||delta==0)return false;
  double from=view.VerticalOffset;
  if(delta>0&&from<=0||delta<0&&from>=view.ScrollableHeight-0.1)return false;
  double amount=Math.Sign(delta)*Math.Max(1,Math.Abs((double)delta)*step/120);
  double to=Math.Max(0,Math.Min(view.ScrollableHeight,from-amount));
  view.ScrollToVerticalOffset(to);return true;
 }
 void Scroll(object sender,MouseWheelEventArgs e){
  var parent=(FrameworkElement)sender;
  var view=parent as ScrollViewer??Child<ScrollViewer>(parent);
  if(view==null)return;
  // Editing a multiline field scrolls the text first. At its edge the
  // same wheel action continues moving the outer page.
  for(var v=e.OriginalSource as DependencyObject;v!=null&&v!=parent;){
   var box=v as TextBox;
   if(box!=null&&box.AcceptsReturn&&box.IsKeyboardFocusWithin&&Wheel(Child<ScrollViewer>(box),e.Delta,26)){e.Handled=true;return;}
   if(!(v is Visual))break;
   v=VisualTreeHelper.GetParent(v);
  }
  Wheel(view,e.Delta,parent is ListBox?30:42);e.Handled=true;
 }
 void SetBoxHeight(string name,double value){
  var box=Box(name);
  box.Height=Math.Max(box.MinHeight,Math.Min(box.MaxHeight,Math.Round(value)));
  s.FieldHeights[name]=box.Height;
 }
 void ResizeField(string name,double initial){
  var handle=Get<Thumb>(name+"Grip");
  var box=Box(name);
  double height;
  if(!s.FieldHeights.TryGetValue(name,out height)||double.IsNaN(height))height=initial;
  SetBoxHeight(name,height);
  handle.DragDelta+=(o,e)=>SetBoxHeight(name,box.Height+e.VerticalChange);
  handle.DragCompleted+=(o,e)=>RequestSave();
  handle.MouseDoubleClick+=(o,e)=>{SetBoxHeight(name,initial);RequestSave();e.Handled=true;};
  handle.KeyDown+=(o,e)=>{
   if(e.Key!=Key.Up&&e.Key!=Key.Down)return;
   SetBoxHeight(name,box.Height+(e.Key==Key.Up?-20:20));RequestSave();e.Handled=true;
  };
 }
 void InitView(){
  Get<FrameworkElement>("P1").SizeChanged+=(o,e)=>Get<ScrollViewer>("EditScroll").MaxHeight=Math.Max(170,e.NewSize.Height-130);
  foreach(string name in new[]{"Servers","Profiles","P2","P3","P4","EditScroll"})Get<FrameworkElement>(name).PreviewMouseWheel+=Scroll;
  foreach(string name in new[]{"Block","Tunnel","Direct","Hosts","Input"})ResizeField(name,name=="Hosts"||name=="Input"?116:148);
 }
}



