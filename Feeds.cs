using System.Diagnostics;
using System.Net.NetworkInformation;
using System.Net.Http;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using System.Text.RegularExpressions;
using NAudio.CoreAudioApi;
#if LOCAL_MEDIA
using Windows.Media.Control;
#endif
class Config {
 public string Mode="Number",Game="VALORANT-Win64-Shipping",Host="1.1.1.1",Ticker="NVDA",Region="na",Riot="",Printer="",StockKey="",RankKey="",PrintKey="",Custom="42.0";
 public bool Overlay=true,Heat=true,Animate=true,Connect=false,Start=false,AutoMusic=true;
 public int Limit=85;
 public static readonly string Dir=Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),"AtlasDeckCommunity");
 static string FileName=>Path.Combine(Dir,"profile.bin");
 static JsonSerializerOptions opts=new(){IncludeFields=true};
 public static Config Get(){
  Directory.CreateDirectory(Dir);
  try{return JsonSerializer.Deserialize<Config>(ProtectedData.Unprotect(File.ReadAllBytes(FileName),null,DataProtectionScope.CurrentUser),opts)??new();}catch{return new();}
 }
 public void Save(){
  File.WriteAllBytes(FileName+".new",ProtectedData.Protect(JsonSerializer.SerializeToUtf8Bytes(this,opts),null,DataProtectionScope.CurrentUser));File.Move(FileName+".new",FileName,true);
 }
}
record Reading(string Digits,string Caption){
 public static Reading Miss(string msg)=>new(null,msg);
 public static Reading Num(double v,string msg,bool dp=false)=>new(Core.Digits(v,dp),v>999.49?"Above 999  /  "+msg:msg);
}
class Feeds:IDisposable {
 static readonly HttpClient http=new(new HttpClientHandler{AllowAutoRedirect=false}){Timeout=TimeSpan.FromSeconds(6),MaxResponseContentBufferSize=1024*1024};
 readonly Dictionary<string,(DateTime next,Reading value)> cache=new();
 public Config C;public Feeds(Config c){C=c;}
 int version;public void Clear(){version++;cache.Clear();}
 readonly Frames fps=new();readonly Flight sim=new();
 public int Volume=-1;public DateTime OverlayEnd;
 int volume=-1;long before; DateTime netTime;
#if LOCAL_MEDIA
 GlobalSystemMediaTransportControlsSessionManager manager;
 DateTime nextMedia;
#endif
 public bool Music;Reading track=Reading.Miss("Start Spotify playback first");
 public string Actual;public bool Hot;
 public bool Break;public DateTime? Deadline;public int Left=1500;
 public int Remaining=>Deadline.HasValue?Math.Max(0,(int)Math.Ceiling((Deadline.Value-DateTime.Now).TotalSeconds)):Left;
 public void Pause(){if(Deadline.HasValue){Left=Remaining;Deadline=null;}else Deadline=DateTime.Now.AddSeconds(Left);}
 public void Reset(){Deadline=null;Left=1500;Break=false;}
 public Stopwatch Watch=new(),Down=new();
 public int Seconds=300;
 public void ResetSources(){pinned=0;fps.Dispose();sim.Dispose();Clear();}
 Task<Reading> Cached(string key,int sec,Func<Task<Reading>> get){
  if(cache.TryGetValue(key,out var old)&&old.next>DateTime.Now)return Task.FromResult(old.value);
  var pending=old.value?.Digits!=null?old.value:Reading.Miss("Refreshing "+key+"…");
  cache[key]=(DateTime.Now.AddSeconds(12),pending);
  _=Refresh(key,sec,get,version);
  return Task.FromResult(cache[key].value);
 }
 async Task Refresh(string key,int sec,Func<Task<Reading>> get,int epoch){
  Reading r;
  try{r=await get();}
  catch(HttpRequestException ex){r=Reading.Miss(key+" unavailable  /  "+(ex.StatusCode?.ToString()??"check network"));}
  catch{r=Reading.Miss(key+" unavailable  /  check setup or data source");}
  if(epoch==version)cache[key]=(DateTime.Now.AddSeconds(sec),r);
 }
 static async Task<JsonElement> Json(string url,string header,string key){
  using var req=new HttpRequestMessage(HttpMethod.Get,url);
  if(key!="")req.Headers.Add(header,key);
  using var reply=await http.SendAsync(req);reply.EnsureSuccessStatusCode();
  using var doc=JsonDocument.Parse(await reply.Content.ReadAsStringAsync());return doc.RootElement.Clone();
 }
 async Task<Reading> Print(){
  if(!Core.PrinterAllowed(C.Printer,C.PrintKey))return Reading.Miss("Check printer URL. Keys require HTTPS.");
  var addr=new Uri(C.Printer);
  var url=C.Printer.TrimEnd('/');
  if(addr.Port==7125||url.EndsWith("/printer")){
   var j=await Json((url.EndsWith("/printer")?url:url+"/printer")+"/objects/query?virtual_sdcard&print_stats","X-Api-Key",C.PrintKey);
   var s=j.GetProperty("result").GetProperty("status");
   if(s.GetProperty("print_stats").GetProperty("state").GetString() is not ("printing" or "paused"))return Reading.Miss("Printer idle");
   return Reading.Num(s.GetProperty("virtual_sdcard").GetProperty("progress").GetDouble()*100,"Moonraker  /  % complete");
  }else{
   var j=await Json(url+"/api/job","X-Api-Key",C.PrintKey);
   if(j.GetProperty("state").GetString() is not ("Printing" or "Paused" or "Pausing"))return Reading.Miss("Printer idle");
   return Reading.Num(j.GetProperty("progress").GetProperty("completion").GetDouble(),"OctoPrint  /  % complete");
  }
 }
 async Task<Reading> Rank(){
  var id=C.Riot.Split('#');
  if(id.Length!=2||C.RankKey==""||!Regex.IsMatch(C.Region,"^(na|eu|ap|kr|br|latam)$"))return Local("rr","Set Riot ID and HenrikDev key in Setup");
  var j=await Json($"https://api.henrikdev.xyz/valorant/v3/mmr/{C.Region}/pc/{Uri.EscapeDataString(id[0])}/{Uri.EscapeDataString(id[1])}","Authorization",C.RankKey);
  var current=j.GetProperty("data").GetProperty("current");
  string tier=current.TryGetProperty("tier",out var t)&&t.TryGetProperty("name",out var n)?n.GetString():"Valorant";
  return Reading.Num(Core.Mmr(j),tier+"  /  RR  •  3 min refresh");
 }
 async Task<Reading> Quote(){
  if(C.StockKey==""||!Regex.IsMatch(C.Ticker,@"^[A-Z0-9.\-]{1,12}$"))return Reading.Miss("Set a US ticker and Finnhub key in Setup");
  var j=await Json("https://finnhub.io/api/v1/quote?symbol="+C.Ticker,"X-Finnhub-Token",C.StockKey);
  var price=j.GetProperty("c").GetDouble();if(price<=0)return Reading.Miss("No quote for "+C.Ticker);
  var stamp=DateTimeOffset.FromUnixTimeSeconds(j.GetProperty("t").GetInt64()).LocalDateTime;
  return Reading.Num(price,$"{C.Ticker}  /  ${price:0.00}  •  {stamp:MMM d HH:mm}",true);
 }
 static Reading Local(string key,string msg){
  try{
   var f=Path.Combine(Config.Dir,key+".txt");
   var v=File.ReadAllText(f).Trim();Core.Frame(v);
   return new(v,"File  /  "+key+".txt  •  "+File.GetLastWriteTime(f).ToString("MMM d HH:mm"));
  }catch{return Reading.Miss(msg);}
 }
 static Reading Discord(){
  foreach(var p in Process.GetProcessesByName("Discord"))using(p){
   var m=Regex.Match(p.MainWindowTitle,@"^\((\d{1,3})\+?\)");
   if(m.Success)return new(m.Groups[1].Value,"Discord  /  window badge");
  }
  return Local("discord","No numeric badge in Discord title  /  see guide");
 }
 [System.Runtime.InteropServices.DllImport("user32.dll")]static extern IntPtr GetForegroundWindow();
 [System.Runtime.InteropServices.DllImport("user32.dll")]static extern uint GetWindowThreadProcessId(IntPtr h,out uint pid);
 static int Foreground(){GetWindowThreadProcessId(GetForegroundWindow(),out var pid);return (int)pid;}
 int pinned;
 public string Diagnostics=>"Configured game   "+C.Game+"\r\n"+fps.Details;
 public string Pin(){
  int id=Foreground();
  if(id<=0||id==Environment.ProcessId)return "Switch to the game before the countdown ends.";
  using var game=Process.GetProcessById(id);
  string n=game.ProcessName;
  if(new[]{"explorer","dwm","StartMenuExperienceHost","ShellExperienceHost","RiotClientServices","RiotClientUx","VALORANT"}.Contains(n,StringComparer.OrdinalIgnoreCase))return "That window looks like a launcher or desktop. Retry in the actual game.";
  fps.Dispose();C.Game=n;pinned=id;return "";
 }
 int Game(){
  try{
   var all=Process.GetProcessesByName(C.Game);
   try{
    if(all.Any(a=>a.Id==pinned))return pinned;
    int fg=Foreground();
    return (all.FirstOrDefault(a=>a.Id==fg)??all.FirstOrDefault(a=>a.MainWindowHandle!=IntPtr.Zero)??all.FirstOrDefault())?.Id??0;
   }finally{foreach(var a in all)a.Dispose();}
  }catch{return 0;}
 }
 static int Find(string name){
  try{var all=Process.GetProcessesByName(name);int id=all.FirstOrDefault()?.Id??0;foreach(var p in all)p.Dispose();return id;}catch{return 0;}
 }
 Reading Rate(){
  long now=0;
  foreach(var nic in NetworkInterface.GetAllNetworkInterfaces())
   if(nic.OperationalStatus==OperationalStatus.Up&&nic.NetworkInterfaceType is NetworkInterfaceType.Ethernet or NetworkInterfaceType.Wireless80211)
   try{now+=nic.GetIPv4Statistics().BytesReceived;}catch{}
  var dt=(DateTime.UtcNow-netTime).TotalSeconds;var mb=(now-before)/1e6/Math.Max(.01,dt);bool first=netTime==default;netTime=DateTime.UtcNow;before=now;
  return first||mb<0?Reading.Miss("Sampling network…"):Reading.Num(mb,$"Receive  /  {mb:0.0} MB/s  •  {mb*8:0} Mbps",true);
 }
 void Audio(){
  try{
   using var devices=new MMDeviceEnumerator();using var dev=devices.GetDefaultAudioEndpoint(DataFlow.Render,Role.Multimedia);
   var ep=dev.AudioEndpointVolume;Volume=ep.Mute?0:(int)Math.Round(ep.MasterVolumeLevelScalar*100);
   if(volume>=0&&volume!=Volume&&C.Overlay)OverlayEnd=DateTime.Now.AddSeconds(3);volume=Volume;
  }catch{Volume=-1;}
 }
#if LOCAL_MEDIA
 async Task Media(){
  if(DateTime.Now<nextMedia)return;
  nextMedia=DateTime.Now.AddSeconds(1);Music=false;track=Reading.Miss("Start Spotify  /  enable Windows media controls");
  try{
   manager??=await GlobalSystemMediaTransportControlsSessionManager.RequestAsync();
   var s=manager.GetSessions().FirstOrDefault(x=>x.SourceAppUserModelId.Contains("spotify",StringComparison.OrdinalIgnoreCase));
   if(s==null)return;
   var t=s.GetTimelineProperties();var state=s.GetPlaybackInfo();
   bool playing=state.PlaybackStatus==GlobalSystemMediaTransportControlsSessionPlaybackStatus.Playing;
   double duration=(t.EndTime-t.StartTime).TotalSeconds;if(duration<=0)return;
   double pos=(t.Position-t.StartTime).TotalSeconds;
   if(playing&&t.LastUpdatedTime.Year>2000)pos+=Math.Max(0,(DateTimeOffset.Now-t.LastUpdatedTime).TotalSeconds)*(state.PlaybackRate??1);
   Music=playing;track=Reading.Num(Math.Clamp(100*pos/duration,0,100),playing?"Spotify  /  % played":"Spotify  /  paused");
  }catch{manager=null;}
 }
#else
 Task Media(){
  Music=false;
  track=Reading.Miss("Spotify requires a local media build. See Guide.");
  return Task.CompletedTask;
 }
#endif
 public async Task<Reading> Sample(){
  string mode=C.Mode;GPU.Read();Audio();var rate=Rate();
  if(Deadline.HasValue&&Remaining==0){Break=!Break;Left=Break?300:1500;Deadline=DateTime.Now.AddSeconds(Left);}
  int game=mode is "Auto" or "Game FPS"?Game():0;
  bool flying=mode=="Auto"&&(Find("FlightSimulator")!=0||Find("FlightSimulator2024")!=0);
  if(mode=="Spotify"||mode=="Auto"&&C.AutoMusic&&!flying&&game==0)await Media();
  Reading printing=null;
  if(mode=="3D print"||mode=="Auto"&&C.Printer!="")printing=await Cached("Printer",5,Print);
  if(mode=="Auto")mode=Core.Auto(game!=0,flying,printing?.Digits!=null,C.AutoMusic&&Music,GPU.Temp>=0);
  if(mode!="Game FPS")fps.Dispose();
  if(mode is not ("Heading" or "Airspeed" or "Altitude"))sim.Dispose();
  Hot=C.Heat&&GPU.Temp>=C.Limit;
  if(Hot){Actual="Heat alert";return Reading.Num(DateTime.Now.Second%2==0?GPU.Temp:999,$"GPU {GPU.Temp} °C  /  alert threshold {C.Limit} °C");}
  if(C.Overlay&&DateTime.Now<OverlayEnd&&Volume>=0)mode="Volume";
  Actual=mode;
  switch(mode){
   case "GPU temp":return GPU.Temp<0?Reading.Miss("NVIDIA temperature unavailable"):Reading.Num(GPU.Temp,"NVIDIA  /  °C");
   case "GPU watts":return GPU.Watts<0?Reading.Miss("GPU board power unavailable"):Reading.Num(GPU.Watts,"NVIDIA  /  board watts");
   case "GPU load":return GPU.Load<0?Reading.Miss("GPU load unavailable"):Reading.Num(GPU.Load,"NVIDIA  /  % utilization");
   case "Volume":return Volume<0?Reading.Miss("No output device"):Reading.Num(Volume,"Windows  /  % volume");
   case "Download":return rate;
   case "Spotify":return track;
   case "Game FPS":fps.Run(game);var f=fps.Value();return f<0?Reading.Miss(fps.Note):Reading.Num(f,$"{C.Game}  /  {f:0} FPS");
   case "Ping":return await Cached("Ping",2,async()=>{using var ping=new Ping();var r=await ping.SendPingAsync(C.Host,1100);return r.Status==IPStatus.Success?Reading.Num(r.RoundtripTime,C.Host+"  /  ms"):Reading.Miss("Ping timed out");});
   case "Rank RR":return await Cached("Rank",180,Rank);
   case "Stock":return await Cached("Stock",60,Quote);
   case "3D print":return printing;
   case "Discord":return Discord();
   case "Heading":case "Altitude":case "Airspeed":
    sim.Read();var v=sim.V;if(v[0]<0)return Reading.Miss("Waiting for MSFS and SimConnect.dll  /  see guide");
    return mode=="Heading"?Reading.Num(Math.Round(v[0])%360,"MSFS  /  magnetic degrees"):mode=="Altitude"?Reading.Num(v[2]/100,"MSFS  /  hundreds of feet"):Reading.Num(v[1],"MSFS  /  indicated knots");
   case "Local clock":case "Zulu clock":var t=mode=="Local clock"?DateTime.Now:DateTime.UtcNow;return new(Core.Clock(t),$"{t:HH:mm}  /  1 = hours   2 = minutes");
   case "Pomodoro":return new(Core.Time(Remaining),$"{(Break?"Break":"Focus")}  /  {Remaining/60:00}:{Remaining%60:00}  •  {(Remaining>=600?"minutes":"MSS")}");
   case "Countdown":
    int left=Math.Max(0,Seconds-(int)Down.Elapsed.TotalSeconds);
    if(left==0)Down.Stop();
    return new(Core.Time(left),left==0?"Time up":$"{left/60:00}:{left%60:00} remaining  /  {(left>=600?"minutes":"MSS")}");
   case "Stopwatch":return Reading.Num((int)Watch.Elapsed.TotalSeconds%1000,"Seconds  /  wraps at 1,000");
   case "Digit sweep":return new(new string((char)(48+DateTime.Now.Second%10),3),"Segment test");
   case "File input":return Local("value","Put 000–999 or 00.0–99.9 in value.txt");
   default:return new(C.Custom,"Custom digits");
  }
 }
 public void Dispose(){fps.Dispose();sim.Dispose();}
}
