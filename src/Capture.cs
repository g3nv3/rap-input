using System;
using System.Runtime.InteropServices;
using System.Collections.Generic;

class Capture : IDisposable {
 [StructLayout(LayoutKind.Sequential, Pack=2)]
 struct Format {public ushort tag,channels; public uint rate,bytes; public ushort align,bits,extra;}
 [StructLayout(LayoutKind.Sequential)]
 struct Header {public IntPtr data; public uint size,used; public UIntPtr user; public uint flags,loops; public IntPtr next,reserved;}
 [DllImport("winmm.dll")] static extern int waveInOpen(out IntPtr h,uint device,ref Format format,IntPtr callback,IntPtr instance,uint flags);
 [DllImport("winmm.dll")] static extern int waveInPrepareHeader(IntPtr h,IntPtr p,int size);
 [DllImport("winmm.dll")] static extern int waveInUnprepareHeader(IntPtr h,IntPtr p,int size);
 [DllImport("winmm.dll")] static extern int waveInAddBuffer(IntPtr h,IntPtr p,int size);
 [DllImport("winmm.dll")] static extern int waveInStart(IntPtr h);
 [DllImport("winmm.dll")] static extern int waveInReset(IntPtr h);
 [DllImport("winmm.dll")] static extern int waveInClose(IntPtr h);
 static readonly int size=Marshal.SizeOf(typeof(Header));
 readonly List<IntPtr> buffers=new List<IntPtr>();
 IntPtr handle;
 int index;
 static void Check(int status){if(status!=0)throw new Exception("Ошибка микрофона Windows "+status);}
 public void Start(){
  var f=new Format{tag=1,channels=1,rate=16000,bytes=32000,align=2,bits=16};
  Check(waveInOpen(out handle,uint.MaxValue,ref f,IntPtr.Zero,IntPtr.Zero,0));
  for(int i=0;i<32;i++){
   IntPtr p=Marshal.AllocHGlobal(size+2048);
   buffers.Add(p);
   Marshal.StructureToPtr(new Header{data=IntPtr.Add(p,size),size=2048},p,false);
   Check(waveInPrepareHeader(handle,p,size));
   Check(waveInAddBuffer(handle,p,size));
  }
  Check(waveInStart(handle));
 }
 public void Read(Action<byte[]> consume,bool finish){
  if(finish)Check(waveInReset(handle));
  for(int n=0;n<buffers.Count;n++){
   IntPtr p=buffers[index];
   var h=(Header)Marshal.PtrToStructure(p,typeof(Header));
   if((h.flags&1)==0)break;
   if(h.used>0){
    var a=new byte[h.used];
    Marshal.Copy(h.data,a,0,a.Length);
    consume(a);
   }
   if(!finish)Check(waveInAddBuffer(handle,p,size));
   index=(index+1)%buffers.Count;
  }
 }
 public void Dispose(){
  if(handle==IntPtr.Zero)return;
  waveInReset(handle);
  foreach(var p in buffers){
   if(waveInUnprepareHeader(handle,p,size)!=33)Marshal.FreeHGlobal(p);
  }
  waveInClose(handle);handle=IntPtr.Zero;buffers.Clear();
 }
}
