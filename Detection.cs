using System;
using System.IO;
using System.Net;
using System.Net.Sockets;
using System.Diagnostics;
using System.Text;
using System.Threading;
using System.Threading.Tasks;

partial class Engine {
 public const string DetectionError="Could not verify EXE detection. Check permissions or choose a profile without app rules.";
 bool detection;
 string DetectionConfig(){
  string name=Path.GetFileName(System.Reflection.Assembly.GetExecutingAssembly().Location);
  if(name.IndexOfAny(new[]{',','\n','\r'})>=0)throw new ApplicationException(DetectionError);
  return Profile.Json.Serialize(Profile.M("mixed-port",Port,"allow-lan",false,"bind-address","127.0.0.1",
   "external-controller","127.0.0.1:"+Control,"secret",key,"mode","rule","log-level","warning",
   "find-process-mode","strict","rules",new[]{"PROCESS-NAME,"+name+",DIRECT","MATCH,REJECT"}));
 }
 // Verify process lookup with a local-only connection. No active proxy, TUN or system settings are touched.
 public static void CheckDetection(){
  Verify();
  var listener=new TcpListener(IPAddress.Loopback,0);
  try{
   listener.Start();
   string dest="127.0.0.1:"+((IPEndPoint)listener.LocalEndpoint).Port;
   using(var probe=new Engine{detection=true}){
    probe.Start(new Settings(),"",true,false);
    using(var sock=new TcpClient("127.0.0.1",probe.Port)){
     sock.ReceiveTimeout=sock.SendTimeout=1800;
     using(var stream=sock.GetStream()){
      string test=Guid.NewGuid().ToString("N");
      var bytes=Encoding.ASCII.GetBytes("CONNECT "+dest+" HTTP/1.1\r\nHost: "+dest+"\r\n\r\n");
      stream.Write(bytes,0,bytes.Length);
      var buffer=new byte[2048];int count=0;
      while(count<buffer.Length){
       int n=stream.Read(buffer,count,buffer.Length-count);if(n==0)throw new IOException();
       count+=n;if(Encoding.ASCII.GetString(buffer,0,count).Contains("\r\n\r\n"))break;
      }
      bytes=Encoding.ASCII.GetBytes(test);stream.Write(bytes,0,bytes.Length);
      if(!listener.Server.Poll(1800000,SelectMode.SelectRead))throw new IOException();
      using(var client=listener.AcceptTcpClient()){
       client.ReceiveTimeout=1800;
       using(var rd=new BinaryReader(client.GetStream())){
        if(Encoding.ASCII.GetString(rd.ReadBytes(bytes.Length))!=test)throw new IOException();
       }
      }
     }
    }
   }
  }catch{throw new ApplicationException(DetectionError);}finally{listener.Stop();}
 }
}
#if !CHECKS && !SERVICE
partial class App {
 async void DetectApps(){
  Btn("Detect").IsEnabled=false;Text("DetectionStatus","Checking…");
  try{await Task.Run(()=>Engine.CheckDetection());Text("DetectionStatus","Test passed. The engine recognized v2client.");}
  catch(Exception e){Text("DetectionStatus",e is ApplicationException?e.Message:Engine.DetectionError);}
  finally{Btn("Detect").IsEnabled=true;}
 }
}

#endif
