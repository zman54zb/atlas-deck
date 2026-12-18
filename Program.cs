using Microsoft.Win32;
using System.Diagnostics;
using System.Drawing.Drawing2D;
using System.Text.RegularExpressions;
static class Program{
 [STAThread]static void Main(string[] args){
  if(args.SequenceEqual(new[]{"--preview-test"})){
   ApplicationConfiguration.Initialize();
   using var demo=new Deck(false,true);
   demo.RenderPreview();
   return;
  }
  using var m=new Mutex(true,@"Local\AtlasDeckM1User",out var first);
  ApplicationConfiguration.Initialize();
  if(!first){MessageBox.Show("Atlas Deck is already running. Click its tray icon to open it.");return;}
  Application.Run(new Deck(args.Contains("--tray")));
 }
}
class Deck:Form{
 static Color Bg=Color.FromArgb(15,18,23),Card=Color.FromArgb(26,31,39),Edge=Color.FromArgb(44,51,62),TextC=Color.FromArgb(240,245,250),Muted=Color.FromArgb(166,181,199),Lime=Color.FromArgb(190,249,113),Aqua=Color.FromArgb(108,242,213),Warn=Color.FromArgb(255,151,106);
 Config c;Feeds feeds;PanelIO io;
 readonly NotifyIcon tray=new();readonly System.Windows.Forms.Timer timer=new(){Interval=500};
 readonly Dictionary<string,Button> tiles=new();
 readonly string[] modes={"Auto","Game FPS","Rank RR","Ping","Spotify","Stock","Download","Discord","GPU temp","GPU watts","GPU load","Volume","Heading","Airspeed","Altitude","3D print","Pomodoro","Stopwatch","Local clock","Zulu clock","Number","Digit sweep","File input","Countdown"};
 Button pin,details;bool picking;
 Label name,caption,status,footer;Button connect,run,reset,setup,apply;TextBox number;Display display;
 bool busy,exit,settings,want,opening;int animation;string lastMode;DateTime waitUntil;
 static Font F(float size,bool bold=false)=>new("Segoe UI",size,bold?FontStyle.Bold:FontStyle.Regular,GraphicsUnit.Pixel);
 static T Put<T>(Control parent,T child,int x,int y,int w,int h)where T:Control{child.SetBounds(x,y,w,h);parent.Controls.Add(child);return child;}
 static Label L(Control parent,string s,int x,int y,int w,int h,int size=14,Color? color=null,bool bold=false)=>Put(parent,new Label{Text=s,AutoEllipsis=true,TextAlign=ContentAlignment.MiddleLeft,Font=F(size,bold),ForeColor=color??TextC,UseMnemonic=false},x,y,w,h);
 static Button B(Control p,string text,int x,int y,int w,int h,Action f,bool accent=false){
  var b=Put(p,new Button{Text=text,BackColor=accent?Lime:Card,ForeColor=accent?Bg:TextC,FlatStyle=FlatStyle.Flat,Cursor=Cursors.Hand,Font=F(14,true)},x,y,w,h);
  b.FlatAppearance.BorderSize=0;b.Click+=(s,e)=>f();return b;
 }
 static TextBox Box(Control p,string v,int x,int y,int w,bool pass=false)=>Put(p,new TextBox{Text=v,Font=F(16),BorderStyle=BorderStyle.FixedSingle,BackColor=Edge,ForeColor=TextC,UseSystemPasswordChar=pass},x,y,w,28);
 public void RenderPreview(){
  StartPosition=FormStartPosition.Manual;
  Location=new Point(-30000,-30000);
  ShowInTaskbar=false;
  Show();
  Update();
  name.Text=c.Mode;
  caption.Text="Custom digits";
  display.ShowValue(c.Custom,false);
  using var bmp=new Bitmap(Width,Height);
  DrawToBitmap(bmp,new Rectangle(Point.Empty,Size));
  int bright=0;
  for(int y=60;y<Height-20;y+=3)
   for(int x=30;x<Width-30;x+=3)
    if(bmp.GetPixel(x,y).G>180)bright++;
  if(bright<200)throw new InvalidOperationException("Preview was blank");
  if(File.Exists("preview.png")){Environment.ExitCode=2;return;}
  using var output=new FileStream("preview.png",FileMode.CreateNew);
  bmp.Save(output,System.Drawing.Imaging.ImageFormat.Png);
  feeds.Dispose();tray.Dispose();timer.Dispose();
 }
 public Deck(bool hidden,bool demo=false){
  c=demo?new Config{Mode="Number"}:Config.Get();
  feeds=new(c);Text="Atlas Deck   /   M1";AutoScaleMode=AutoScaleMode.Dpi;AutoScaleDimensions=new SizeF(96,96);
  ClientSize=new Size(930,646);FormBorderStyle=FormBorderStyle.FixedSingle;MaximizeBox=false;StartPosition=FormStartPosition.CenterScreen;BackColor=Bg;ForeColor=TextC;Font=F(14);
  Icon=Icon.ExtractAssociatedIcon(Application.ExecutablePath);
  L(this,"ATLAS",26,13,104,46,24,Lime,true);L(this,"DECK",130,13,84,46,24,TextC,true);
  L(this,"M1    /    WINDOWS     1.1.1 RC1",215,19,250,36,12,Muted,true);
  setup=B(this,"Setup",574,16,100,39,Settings);connect=B(this,"Connect case",685,16,219,39,Toggle,true);
  var face=Put(this,new Panel{BackColor=Card},26,78,390,312);
  name=L(face,"Preview",20,12,350,45,22,TextC,true);
  display=Put(face,new Display(),19,66,352,166);
  caption=L(face,"Waiting for data",19,236,350,65,15,Muted);
  L(this,"DISPLAY MODE",444,70,270,30,12,Muted,true);
  for(int i=0;i<modes.Length;i++){var key=modes[i];tiles[key]=B(this,key,444+156*(i%3),108+51*(i/3),148,43,()=>SelectMode(key));}
  B(this,"Guide",471,16,93,39,()=>Launch(Path.Combine(AppContext.BaseDirectory,"Guide.txt")));
  run=B(this,"Start",26,402,191,46,()=>{if(c.Mode=="Pomodoro")feeds.Pause();else if(c.Mode=="Countdown"){
   if(feeds.Down.IsRunning)feeds.Down.Stop();
   else{if(feeds.Down.Elapsed.TotalSeconds>=feeds.Seconds)feeds.Down.Reset();feeds.Down.Start();}
  }else if(feeds.Watch.IsRunning)feeds.Watch.Stop();else feeds.Watch.Start();RefreshButtons();});
  reset=B(this,"Reset",225,402,191,46,()=>{if(c.Mode=="Pomodoro")feeds.Reset();else if(c.Mode=="Countdown"){
   feeds.Down.Reset();
   using var dialog=new Form{Text="Countdown • seconds",ClientSize=new Size(290,105),StartPosition=FormStartPosition.CenterParent,BackColor=Bg,FormBorderStyle=FormBorderStyle.FixedDialog};
   var input=Put(dialog,new NumericUpDown{Minimum=1,Maximum=5940,Value=feeds.Seconds,Font=F(20)},20,30,119,38);
   B(dialog,"Set",156,26,110,42,()=>{feeds.Seconds=(int)input.Value;dialog.Close();},true);
   dialog.ShowDialog(this);
  }else feeds.Watch.Reset();RefreshButtons();});
  number=Box(this,c.Custom,26,410,180);apply=B(this,"Set number",225,402,191,46,()=>{try{Core.Frame(number.Text.Trim());c.Custom=number.Text.Trim();Save();}catch{MessageBox.Show("Use 0–999 or 0.0–99.9");}});
  pin=B(this,"Lock game  •  5 sec",26,402,191,46,Pick,true);
  details=B(this,"FPS details",225,402,191,46,()=>MessageBox.Show(this,feeds.Diagnostics,"Atlas Deck 1.1.1 RC1   /   FPS details"));
  footer=L(this,"",26,454,390,64,13,Muted);
  Put(this,new Panel{BackColor=Edge},26,536,878,1);
  status=L(this,"Preview only  /  Quit ZEUS CAST before connecting.",26,550,680,43,15,Aqua,true);
  B(this,"Hide to tray",751,550,153,42,Hide);
  L(this,"Case digits can represent any selected source. The fixed CPU, GPU and unit lights may stay on.",26,597,880,34,13,Muted);
  var menu=new ContextMenuStrip();menu.Items.Add("Open Atlas Deck",null,(_,_)=>Reveal());
  var sub=new ToolStripMenuItem("Display mode");foreach(var k in modes)sub.DropDownItems.Add(k,null,(_,_)=>SelectMode(k));menu.Items.Add(sub);
  menu.Items.Add("Connect / disconnect",null,(_,_)=>Toggle());menu.Items.Add("Exit Atlas Deck",null,(_,_)=>{exit=true;Close();});
#if !LOCAL_MEDIA
  tiles["Spotify"].Text="Spotify (local)";
#endif
  tray.Icon=Icon;tray.Text="Atlas Deck";tray.ContextMenuStrip=menu;tray.Visible=!demo;tray.MouseClick+=(_,e)=>{if(e.Button==MouseButtons.Left)Reveal();};
  FormClosing+=(_,e)=>{if(!exit&&e.CloseReason==CloseReason.UserClosing){e.Cancel=true;Hide();return;}exit=true;timer.Stop();tray.Visible=false;tray.Dispose();io?.Dispose();feeds.Dispose();};
  Resize+=(_,_)=>{if(WindowState==FormWindowState.Minimized)Hide();};
  if(!demo)Shown+=(_,_)=>{if(hidden)Hide();if(c.Connect)Toggle();timer.Start();Tick();};
  timer.Tick+=(_,_)=>Tick();RefreshButtons();
 }
 async void Pick(){
  if(picking)return;
  picking=true;pin.Enabled=false;setup.Enabled=false;
  try{
   for(int i=5;i>0;i--){pin.Text="Switch to game  •  "+i;await Task.Delay(1000);if(exit||c.Mode!="Game FPS")return;}
   var msg=feeds.Pin();
   if(msg==""){Save();footer.Text="Locked to "+c.Game+". Return to the game to measure FPS.";Tick();}
   else footer.Text=msg;
  }catch(Exception ex){footer.Text="Could not select the game. "+ex.Message;}
  finally{if(!exit){pin.Text="Lock game  •  5 sec";pin.Enabled=setup.Enabled=true;}picking=false;}
 }
 void Reveal(){Show();WindowState=FormWindowState.Normal;Activate();}
 void Launch(string path){try{Process.Start(new ProcessStartInfo(path){UseShellExecute=true});}catch{MessageBox.Show("Could not open "+path);}}
 void Save(){try{c.Save();}catch{status.Text="Could not save the profile. Check LocalAppData.";}}
 void SelectMode(string k){if(settings)return;c.Mode=k;Save();RefreshButtons();Tick();}
 void RefreshButtons(){
  foreach(var t in tiles){bool on=t.Key==c.Mode;t.Value.BackColor=on?Lime:Card;t.Value.ForeColor=on?Bg:TextC;}
  run.Visible=reset.Visible=c.Mode is "Stopwatch" or "Pomodoro" or "Countdown";reset.Text=c.Mode=="Countdown"?"Reset / set seconds":"Reset";run.Text=(c.Mode=="Pomodoro"?feeds.Deadline.HasValue:c.Mode=="Countdown"?feeds.Down.IsRunning:feeds.Watch.IsRunning)?"Pause":"Start";
  pin.Visible=details.Visible=c.Mode=="Game FPS";
  number.Visible=apply.Visible=c.Mode=="Number";
  footer.Text=c.Mode switch{
   "Auto"=>"Priority    Game → MSFS → active print → Spotify → GPU temperature or network speed.",
   "Pomodoro"=>"25 min focus  /  5 min break. Under 10 min shows M:SS without the colon.",
   "Number"=>"Up to three digits, with an optional decimal before the last digit.",
   "Stock"=>"Latest quoted USD price. Panel rounds to fit. Check the timestamp in the preview.",
   "File input"=>"Edit value.txt in the profile folder. Open it from Setup.",
   "Game FPS"=>"Target  /  "+c.Game+". Click Lock game and switch to the game within 5 seconds.",
   _=>"Changing modes applies immediately. Open Setup for sources, alerts and startup."};
 }
 void Toggle(){
  if(opening||settings)return;
  if(want){want=false;status.Text="Stopping output…";Tick();return;}
  want=true;animation=c.Animate?3:0;status.Text="Opening ATLAS M1…";Tick();
 }
 void Release(string msg){
  io?.Dispose();io=null;want=false;connect.Text="Connect case";status.ForeColor=Muted;status.Text=msg;
 }
 async void Tick(){
  if(busy||settings||exit)return;busy=true;
  try{
   if(!want&&io!=null)Release("Disconnected  /  Reopen ZEUS CAST for factory temperatures.");
   if(want&&io==null){
    opening=true;connect.Enabled=false;var dev=new PanelIO();
    try{await Task.Run(dev.Open);if(exit){dev.Dispose();return;}io=dev;connect.Text="Disconnect";status.ForeColor=Aqua;}
    catch(Exception ex){dev.Dispose();Release(ex.Message);return;}
    finally{opening=false;connect.Enabled=true;}
   }
   var current=c.Mode;
   Reading r;
   try{r=await feeds.Sample();}catch{r=Reading.Miss("Source unavailable. Check Setup.");}
   if(exit||current!=c.Mode||settings)return;
   if(current=="Countdown"&&!feeds.Down.IsRunning)run.Text="Start";
   if(!want&&io!=null){Release("Disconnected  /  Reopen ZEUS CAST for factory temperatures.");}
   var title=feeds.Actual??current;
   if(want&&animation>0&&!feeds.Hot){title="Starting";r=new(new string((char)('0'+animation*2),3),"Atlas Deck  /  startup");animation--;}
   name.Text=title;caption.Text=r.Caption;display.ShowValue(r.Digits,feeds.Hot);
   if(!want&&status.Text.StartsWith("Connected"))status.Text="Preview only";
   tray.Text=("Atlas Deck • "+title+"  "+(r.Digits??"—")+(io==null?"  (preview)":""));
   if(io!=null&&want){
    if(DateTime.UtcNow<waitUntil&&lastMode==title&&title!="Starting"&&title!="Volume")return;
    var dev=io;string data=r.Digits??"000";
    await Task.Run(()=>dev.Write(data));lastMode=title;waitUntil=DateTime.UtcNow.AddMilliseconds(440);
    status.ForeColor=r.Digits==null||feeds.Hot?Warn:Aqua;
    status.Text=dev.Status+(r.Digits==null?"   •   No data. Case placeholder 000":"   •   Sending "+data);
   }
  }catch(Exception ex){if(!exit)Release("USB stopped  /  "+ex.Message);}
  finally{busy=false;}
 }
 void Settings(){
  if(settings||opening)return;
  settings=true;if(io!=null)status.Text="Setup open  /  Output paused.";
  try{
   using var f=new Form{Text="Atlas Deck   /   Setup",ClientSize=new Size(754,638),BackColor=Bg,ForeColor=TextC,Font=F(14),StartPosition=FormStartPosition.CenterParent,FormBorderStyle=FormBorderStyle.FixedDialog,MaximizeBox=false,MinimizeBox=false,AutoScaleDimensions=new SizeF(96,96),AutoScaleMode=AutoScaleMode.Dpi};
   L(f,"Sources & preferences",22,10,560,42,23,Lime,true);
   TextBox Field(string key,string value,int col,int row,bool secret=false){int x=22+col*363,y=61+row*66;L(f,key,x,y,346,22,13,Muted,true);return Box(f,value,x,y+25,345,secret);}
   var game=Field("Game process  /  without .exe",c.Game,0,0);var host=Field("Ping host  /  not in-game latency",c.Host,1,0);
   var symbol=Field("Stock ticker  /  US dollars",c.Ticker,0,1);var stock=Field("Finnhub API key",c.StockKey,1,1,true);
   var id=Field("Riot ID  /  name#tag",c.Riot,0,2);var region=Field("Region  /  na, eu, ap, kr, br, latam",c.Region,1,2);
   var rank=Field("HenrikDev API key",c.RankKey,0,3,true);var heat=Field("GPU alert threshold  /  60–100 °C",c.Limit.ToString(),1,3);
   var printer=Field("Printer URL  /  trusted LAN or HTTPS",c.Printer,0,4);var pkey=Field("Printer API key",c.PrintKey,1,4,true);
   CheckBox Check(string text,bool state,int col,int row)=>Put(f,new CheckBox{Text=text,Checked=state,ForeColor=TextC},22+col*363,398+row*33,345,30);
   var startup=Check("Start in tray at Windows sign-in",c.Start,0,0);var auto=Check("Connect automatically on launch",c.Connect,1,0);
   var vol=Check("Show volume changes for 3 seconds",c.Overlay,0,1);var alarm=Check("GPU alert  /  alternate temp and 999",c.Heat,1,1);
   var intro=Check("Startup digit animation",c.Animate,0,2);var music=Check("Switch to Spotify in Auto",c.AutoMusic,1,2);
#if !LOCAL_MEDIA
   music.Enabled=false;
   music.Text="Spotify needs a local media build";
#endif
   L(f,"Keys are protected by your Windows account. Setup pauses case updates. See the guide for API links.",22,507,710,44,13,Muted);
   B(f,"Profile folder",22,568,145,44,()=>Launch(Config.Dir));B(f,"Guide",177,568,106,44,()=>Launch(Path.Combine(AppContext.BaseDirectory,"Guide.txt")));
   B(f,"Cancel",461,568,117,44,f.Close);
   B(f,"Save",588,568,143,44,()=>{
    if(!int.TryParse(heat.Text,out var lim)||lim<60||lim>100){MessageBox.Show("Choose 60–100 °C.");return;}
    if(printer.Text.Trim()!=""&&!Core.PrinterAllowed(printer.Text.Trim(),pkey.Text.Trim())){MessageBox.Show("Use HTTPS for printer keys. No URL credentials, queries or fragments. Keyless HTTP is allowed.");return;}
    if(printer.Text.Trim()!=c.Printer&&pkey.Text!=""&&pkey.Text.Trim()==c.PrintKey){MessageBox.Show("Clear the old printer key before changing the printer address.");return;}
    try{
     using var k=Registry.CurrentUser.CreateSubKey(@"Software\Microsoft\Windows\CurrentVersion\Run");
     if(startup.Checked)k.SetValue("AtlasDeckCommunity","\""+Application.ExecutablePath+"\" --tray");else k.DeleteValue("AtlasDeckCommunity",false);
    }catch{MessageBox.Show("Could not update Windows startup.");return;}
    c.Start=startup.Checked;c.Connect=auto.Checked;c.Heat=alarm.Checked;c.Overlay=vol.Checked;c.Animate=intro.Checked;c.AutoMusic=music.Checked;c.Limit=lim;
    c.Game=Regex.Replace(game.Text.Trim(),@"(?i)\.exe$","");c.Host=host.Text.Trim();c.Riot=id.Text.Trim();c.Region=region.Text.Trim().ToLowerInvariant();
    c.Ticker=symbol.Text.Trim().ToUpperInvariant();c.StockKey=stock.Text.Trim();c.RankKey=rank.Text.Trim();c.Printer=printer.Text.Trim();c.PrintKey=pkey.Text.Trim();
    Save();feeds.ResetSources();f.Close();
   },true);
   f.ShowDialog(this);
  }finally{settings=false;Tick();}
 }
 class Display:Control{
  string data;bool hot;
  public Display(){DoubleBuffered=true;BackColor=Color.FromArgb(9,15,19);}
  public void ShowValue(string s,bool h){data=s;hot=h;Invalidate();}
  protected override void OnPaint(PaintEventArgs e){
   var g=e.Graphics;g.SmoothingMode=SmoothingMode.AntiAlias;g.ScaleTransform(Width/352f,Height/166f);
   var s=(data??"---").Replace(".","").PadLeft(3,'0');
   int[] masks={63,6,91,79,102,109,125,7,127,111};
   using var lit=new SolidBrush(hot?Warn:Aqua);using var dim=new SolidBrush(Color.FromArgb(23,40,45));
   for(int i=0;i<3;i++){
    int m=s[i]=='-'?64:masks[s[i]-48];int x=46+i*99;
    for(int j=0;j<7;j++){
     bool h=j==0||j==3||j==6;int a=x+(h?5:j==1||j==2?58:0),b=22+(j==3?116:j==6?58:j==0?0:j==1||j==5?5:63);
     Point[] pts={new(0,0),new(6,-5),new(42,-5),new(48,0),new(42,5),new(6,5)};
     g.FillPolygon((m&(1<<j))>0?lit:dim,pts.Select(p=>new Point(a+(h?p.X:p.Y),b+(h?p.Y:p.X))).ToArray());
    }
   }
   if(data?.Contains('.')==true)g.FillEllipse(lit,217,130,12,12);
  }
 }
}
