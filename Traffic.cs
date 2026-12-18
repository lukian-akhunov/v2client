using System;
using System.IO;
using System.Net;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;


using System.Collections.Generic;
using System.Diagnostics;
using Map=System.Collections.Generic.Dictionary<string,object>;

partial class Engine {
 // Mihomo streams one small JSON record per second. It already calculates bytes per second.
 public async Task Traffic(CancellationToken token,Action<long,long> publish){
  if(Session!=null){await Session.Traffic(token,publish).ConfigureAwait(false);return;}
  while(!token.IsCancellationRequested){
   try{
    CheckController();
   var req=(HttpWebRequest)WebRequest.Create("http://127.0.0.1:"+Control+"/traffic");
   req.Proxy=null;req.KeepAlive=false;req.AllowAutoRedirect=false;
   req.Headers["Authorization"]="Bearer "+key;req.ServicePoint.ConnectionLimit=16;
    using(var timeout=CancellationTokenSource.CreateLinkedTokenSource(token))
    using(timeout.Token.Register(req.Abort)){
     timeout.CancelAfter(6000);
     using(var resp=await req.GetResponseAsync().ConfigureAwait(false))
     using(var reader=new StreamReader(resp.GetResponseStream())){
      var json=Profile.Json;
      while(!token.IsCancellationRequested){
       string line=await reader.ReadLineAsync().ConfigureAwait(false);
       if(line==null)break;
       timeout.CancelAfter(6000);
       var data=json.Deserialize<Map>(line);
       publish(Convert.ToInt64(data["down"]),Convert.ToInt64(data["up"]));
      }
     }
    }
   }catch(Exception){if(token.IsCancellationRequested)return;}
   if(token.IsCancellationRequested)return;
   publish(-1,-1);
   await Task.Delay(1500,token).ConfigureAwait(false);
  }
 }
}


