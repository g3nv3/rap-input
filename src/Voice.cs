using System;
using System.IO;
using System.Text;
using System.Drawing;
using System.Diagnostics;
using System.Windows.Forms;
using System.Runtime.InteropServices;
using Microsoft.Win32;

class Voice : NativeWindow, IDisposable {
 [DllImport("user32.dll",SetLastError=true)] static extern bool RegisterHotKey(IntPtr hwnd,int id,uint mods,uint key);
 [DllImport("user32.dll")] static extern bool UnregisterHotKey(IntPtr hwnd,int id);
 [DllImport("user32.dll")] static extern bool SetProcessDPIAware();
 readonly NotifyIcon tray=new NotifyIcon();
 readonly Overlay panel=new Overlay();
 readonly Timer timer=new Timer{Interval=35};
 readonly Stopwatch watch=new Stopwatch();
 readonly string[] labels={"F7","Ctrl + Alt + D","Ctrl + Shift + F7","F8"};
 readonly uint[] mods={0,3,6,0}, keys={118,68,118,119};
 readonly string settings=Path.Combine(AppDomain.CurrentDomain.BaseDirectory,"key.txt");
 readonly ToolStripMenuItem[] choices=new ToolStripMenuItem[4];
 readonly ToolStripMenuItem recover=new ToolStripMenuItem("Скопировать последнюю диктовку");
 readonly ToolStripMenuItem cancel=new ToolStripMenuItem("Отменить запись");
 int selected=-1,elapsed;
 bool finishing,escape,limit;
 string preview="",last="";
 Capture mic;
 Recognizer engine;
 Destination target;
 float level;
 public Voice(){
  CreateHandle(new CreateParams{Caption="Echo Voice",Parent=new IntPtr(-3)});
  var menu=new ContextMenuStrip();
  var title=menu.Items.Add("Echo Voice  ·  Русский");title.Enabled=false;
  menu.Items.Add(new ToolStripSeparator());
  var choose=new ToolStripMenuItem("Клавиша диктовки");
  for(int n=0;n<choices.Length;n++){
   int i=n;choices[i]=new ToolStripMenuItem(labels[i],null,(o,e)=>Bind(i));choose.DropDownItems.Add(choices[i]);
  }
  menu.Items.Add(choose);
  cancel.Enabled=false;cancel.Click+=(o,e)=>Stop();menu.Items.Add(cancel);
  recover.Enabled=false;recover.Click+=(o,e)=>{try{Clipboard.SetText(last);}catch{Notify("Буфер обмена занят.");}};
  menu.Items.Add(recover);
  menu.Items.Add(new ToolStripSeparator());
  menu.Items.Add("Выход",null,(o,e)=>Application.ExitThread());
  tray.Icon=Overlay.MakeIcon();tray.ContextMenuStrip=menu;tray.Visible=true;
  panel.Cancelled+=Stop;panel.Confirmed+=Finish;
  timer.Tick+=(o,e)=>Tick();
  int key=0;
  try{if(File.Exists(settings))int.TryParse(File.ReadAllText(settings),out key);}catch{}
  if(key<0||key>=labels.Length)key=0;
  Bind(key);
  if(selected<0)for(int i=0;i<4&&selected<0;i++)if(i!=key)Bind(i);
  if(selected<0)Notify("Все сочетания заняты. Выберите клавишу в меню.");
  else if(selected!=key)Notify("Для диктовки назначено "+labels[selected]);
  SystemEvents.SessionSwitch+=SessionChanged;
 }
 void SessionChanged(object o,SessionSwitchEventArgs e){
  if(e.Reason==SessionSwitchReason.SessionLock||e.Reason==SessionSwitchReason.ConsoleDisconnect)PostMessage(Handle,0x8002,IntPtr.Zero,IntPtr.Zero);
 }
 [DllImport("user32.dll")] static extern bool PostMessage(IntPtr h,int msg,IntPtr a,IntPtr b);
 void Notify(string msg){tray.ShowBalloonTip(4000,"Echo Voice",msg,ToolTipIcon.Info);}
 void Bind(int i){
  if(i==selected)return;
  if(!RegisterHotKey(Handle,10+i,mods[i]|0x4000,keys[i])){if(selected>=0)Notify("Клавиша уже занята.");return;}
  if(selected>=0){UnregisterHotKey(Handle,10+selected);choices[selected].Checked=false;}
  selected=i;choices[i].Checked=true;tray.Text="Echo Voice  ·  "+labels[i];
  try{File.WriteAllText(settings,i.ToString());}catch{}
 }
 protected override void WndProc(ref Message msg){
  if(msg.Msg==0x8002){Stop();last="";recover.Enabled=false;return;}
  if(msg.Msg==0x312){
   if(msg.WParam.ToInt32()==1)Stop();
   else if(msg.WParam.ToInt32()==10+selected){if(engine==null)Start();else Finish();}
   return;
  }
  base.WndProc(ref msg);
 }
 void Start(){
  try{
   target=new Destination();
   if(target.Password){Notify("В поле пароля диктовка отключена.");return;}
   if(target.Window==IntPtr.Zero)return;
   preview="";level=0;elapsed=0;finishing=false;limit=false;
   engine=new Recognizer();engine.Start();
   mic=new Capture();mic.Start();
   watch.Restart();
   escape=RegisterHotKey(Handle,1,0x4000,27);
   panel.OpenAt(Screen.FromHandle(target.Window).WorkingArea);
   panel.UpdateState("",0,0,false);
   cancel.Enabled=true;timer.Start();
  }catch(Exception e){Stop();Notify("Не удалось начать диктовку. "+e.Message);}
 }
 void Feed(byte[] a){
  double power=0;
  for(int i=0;i+1<a.Length;i+=2){double x=BitConverter.ToInt16(a,i)/32768.0;power+=x*x;}
  level=(float)Math.Min(1,Math.Sqrt(power*2/a.Length)*7);
  engine.Push(a);
 }
 void Finish(){
  if(engine==null||finishing)return;
  try{
   finishing=true;elapsed=(int)watch.Elapsed.TotalSeconds;
   mic.Read(Feed,true);mic.Dispose();mic=null;
   engine.Finish();watch.Restart();
   panel.UpdateState(preview,elapsed,0,true);
  }catch{Stop();Notify("Не удалось завершить запись.");}
 }
 void Tick(){
  try{
   if(engine==null)return;
   if(!finishing){
    mic.Read(Feed,false);elapsed=(int)watch.Elapsed.TotalSeconds;
    if(elapsed>=600){limit=true;Finish();}
    if(engine==null)return;
   }else if(watch.Elapsed.TotalSeconds>60)throw new TimeoutException();
   string line;
   while(engine.Results.TryDequeue(out line)){
    if(line=="E"||line.Length==0)throw new IOException();
    preview=Encoding.UTF8.GetString(Convert.FromBase64String(line.Substring(1)));
    if(line[0]=='F'){
     string text=preview.Replace('\r',' ').Replace('\n',' ').Trim();
     var dest=target;Stop();
     if(text.Length==0){Notify("Речь не обнаружена.");return;}
     last=text;recover.Enabled=true;
     if(limit)Notify("Прошло 10 минут. Скопируйте текст из меню Echo Voice в трее.");
     else if(!dest.Type(text))Notify("Вставка отменена. Текст доступен в меню Echo Voice в трее.");
     return;
    }
   }
   panel.UpdateState(preview,elapsed,level,finishing);
  }catch{Stop();Notify("Ошибка распознавания. Проверьте микрофон и файлы Echo Voice.");}
 }
 void Stop(){
  timer.Stop();watch.Stop();
  if(escape){UnregisterHotKey(Handle,1);escape=false;}
  if(mic!=null){mic.Dispose();mic=null;}
  if(engine!=null){engine.Dispose();engine=null;}
  panel.Dismiss();cancel.Enabled=false;preview="";target=null;
 }
 public void Dispose(){
  SystemEvents.SessionSwitch-=SessionChanged;Stop();
  if(selected>=0)UnregisterHotKey(Handle,10+selected);
  tray.Visible=false;tray.Dispose();panel.Dispose();timer.Dispose();DestroyHandle();
 }
 [STAThread] static void Main(){
  bool created;
  using(var mutex=new System.Threading.Mutex(true,@"Local\ProtocolEchoVoiceWin",out created)){
   if(!created)return;
   SetProcessDPIAware();Application.EnableVisualStyles();
   using(var app=new Voice())Application.Run();
  }
 }
}
