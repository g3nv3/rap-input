using System;
using System.Windows.Automation;
using System.Windows.Forms;
using System.Runtime.InteropServices;
using System.Linq;

class Destination {
 [DllImport("user32.dll")] public static extern IntPtr GetForegroundWindow();
 [DllImport("user32.dll")] static extern short GetAsyncKeyState(int key);
 [DllImport("user32.dll")] static extern uint SendInput(uint count,Input[] data,int size);
 [StructLayout(LayoutKind.Sequential)] struct Input{public uint type;public Keyboard key;public ulong padding;}
 [StructLayout(LayoutKind.Sequential)] struct Keyboard{public ushort vk,scan;public uint flags,time; public UIntPtr extra;}
 public readonly IntPtr Window=GetForegroundWindow();
 [StructLayout(LayoutKind.Sequential)] struct GuiInfo{
  public int size,flags;public IntPtr active,focus,capture,menu,move,caret;
  public int left,top,right,bottom;
 }
 [DllImport("user32.dll")] static extern bool GetGUIThreadInfo(uint thread,ref GuiInfo info);
 static IntPtr Focus(){
  var info=new GuiInfo{size=Marshal.SizeOf(typeof(GuiInfo))};
  return GetGUIThreadInfo(0,ref info)?info.focus:IntPtr.Zero;
 }
 readonly IntPtr focus=Focus();
 readonly int[] identity;
 public readonly bool Password;
 public Destination(){
  try{
   var el=AutomationElement.FocusedElement;
   if(el!=null){Password=el.Current.IsPassword;identity=el.GetRuntimeId();}
  }catch{}
 }
 public bool Matches(){
  if(Password||Window==IntPtr.Zero||Window!=GetForegroundWindow()||focus!=Focus()||identity==null)return false;
  try{
   var el=AutomationElement.FocusedElement;
   if(el!=null&&el.Current.IsPassword)return false;
   if(identity!=null&&(el==null||!identity.SequenceEqual(el.GetRuntimeId())))return false;
  }catch{if(identity!=null)return false;}
  return Window==GetForegroundWindow();
 }
 public bool Type(string s){
  if(!Matches())return false;
  foreach(int key in new[]{16,17,18,91,92})if(GetAsyncKeyState(key)<0)return false;
  var data=new Input[2*s.Length];
  for(int i=0;i<data.Length;i++){
   data[i].type=1; data[i].key.scan=s[i/2];data[i].key.flags=(uint)(4+2*(i%2));
  }
  return Window==GetForegroundWindow()&&focus==Focus()&&SendInput((uint)data.Length,data,Marshal.SizeOf(typeof(Input)))==data.Length;
 }
}
