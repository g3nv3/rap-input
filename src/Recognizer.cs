using System;
using System.Diagnostics;
using System.Collections.Concurrent;
using System.IO;
using System.Threading;
using System.Text;
class Recognizer:IDisposable {
 readonly BlockingCollection<byte[]> queue=new BlockingCollection<byte[]>(512);
 readonly Process process=new Process();
 volatile bool stopped;
 public readonly ConcurrentQueue<string> Results=new ConcurrentQueue<string>();
 public void Start(){
  var dir=AppDomain.CurrentDomain.BaseDirectory;
  process.StartInfo=new ProcessStartInfo(@"C:\Program Files\nodejs\node.exe","voice.cjs"){
    UseShellExecute=false,CreateNoWindow=true,WorkingDirectory=dir,RedirectStandardInput=true,RedirectStandardOutput=true
  };
  process.OutputDataReceived+=(o,e)=>{if(!stopped)Results.Enqueue(e.Data??"E");};
  process.Start();
  process.BeginOutputReadLine();
  var thread=new Thread(Write){IsBackground=true};
  thread.Start();
 }
 void Write(){
  try{
   using(var stream=process.StandardInput.BaseStream){
    foreach(byte[] a in queue.GetConsumingEnumerable()){
     if(stopped)return;
     stream.Write(a,0,a.Length);
    }
   }
  }catch{if(!stopped)Results.Enqueue("E");}
 }
 public void Push(byte[] a){if(!queue.TryAdd(a))throw new Exception("Распознавание не успевает за записью.");}
 public void Finish(){queue.CompleteAdding();}
 public void Dispose(){
  stopped=true;queue.CompleteAdding();
  try{if(!process.HasExited)process.Kill();}catch{}
  process.Dispose();
 }
}
