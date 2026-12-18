using HidSharp;
using System.Diagnostics;
using System.Runtime.InteropServices;
using System.Security.Cryptography;
using System.Globalization;
using System.Collections.Concurrent;
class PanelIO : IDisposable {
 HidStream s; int sensor;
 public string Status=>"Connected  /  "+(sensor==1?"CPU":"GPU");
 public void Open(){
  if(Process.GetProcessesByName("ZEUS CAST").Length>0)throw new IOException("Quit ZEUS CAST from the tray first");
  var d=DeviceList.Local.GetHidDevices(0x1b80,0xb538).SingleOrDefault(x=>x.GetMaxInputReportLength()==65&&x.GetMaxOutputReportLength()==65);
  if(d==null)throw new IOException("ATLAS M1 unavailable. Close Atlas Deck 0.4 and check USB.");
  s=d.Open();s.ReadTimeout=s.WriteTimeout=2200;
  sensor=0;Write(null);Thread.Sleep(400);
 }
 public void Write(string text){
  s.Write(Core.Frame(text));var r=s.Read();sensor=Core.Check(r,sensor);
 }
 public void Dispose(){s?.Dispose();s=null;}
}
static class GPU {
 [DefaultDllImportSearchPaths(DllImportSearchPath.System32)] [DllImport("nvml.dll")] static extern int nvmlInit_v2();
 [DefaultDllImportSearchPaths(DllImportSearchPath.System32)] [DllImport("nvml.dll")] static extern int nvmlDeviceGetHandleByIndex_v2(uint i,out IntPtr p);
 [DefaultDllImportSearchPaths(DllImportSearchPath.System32)] [DllImport("nvml.dll")] static extern int nvmlDeviceGetPowerUsage(IntPtr p,out uint mw);
 [DefaultDllImportSearchPaths(DllImportSearchPath.System32)] [DllImport("nvml.dll")] static extern int nvmlDeviceGetTemperature(IntPtr p,uint kind,out uint temp);
 [DefaultDllImportSearchPaths(DllImportSearchPath.System32)] [DllImport("nvml.dll")] static extern int nvmlDeviceGetUtilizationRates(IntPtr p,out ulong util);
 static IntPtr handle;
 public static int Temp=-1,Watts=-1,Load=-1;
 public static void Read(){
  Temp=Watts=Load=-1;
  try{
   if(handle==IntPtr.Zero&&(nvmlInit_v2()!=0||nvmlDeviceGetHandleByIndex_v2(0,out handle)!=0))return;
   if(nvmlDeviceGetTemperature(handle,0,out var t)==0)Temp=(int)t;
   if(nvmlDeviceGetPowerUsage(handle,out var w)==0)Watts=(int)Math.Round(w/1000.0);
   if(nvmlDeviceGetUtilizationRates(handle,out var u)==0)Load=(int)(u&0xffffffff);
  }catch{}
 }
}
class Frames : IDisposable {
 Process p;int target;DateTime retry;
 readonly object gate=new();FpsRows rows=new(0);
 string error="",warning="",note="Waiting for the game";
 int? code;
 const string Session="AtlasDeckM1";
 static string path=Path.Combine(AppContext.BaseDirectory,"PresentMon.exe");
 static FileStream VerifiedHelper(){
  var file=File.Open(path,FileMode.Open,FileAccess.Read,FileShare.Read);
  try{
   if(Convert.ToHexString(SHA256.HashData(file))!="809C339627136CB618B1C702A330045614D90BED42A9A4C74F0D817D8142845A")
    throw new InvalidDataException("Unexpected PresentMon build. See Guide for the required SHA-256.");
   return file;
  }catch{file.Dispose();throw;}
 }
 static ProcessStartInfo Start(string args)=>new(path,"--session_name "+Session+" "+args){CreateNoWindow=true,UseShellExecute=false,RedirectStandardOutput=true,RedirectStandardError=true};
 public string Note{get{lock(gate){
  if(error.Contains("access denied",StringComparison.OrdinalIgnoreCase))return "Windows denied FPS capture. See FPS details.";
  if(error.Length>0)return error;
  if(code!=null)return "Capture ended (exit "+code+"). See FPS details.";
  return note;
 }}}
 public string Details{get{lock(gate)return $"Process ID   {target}\r\nHelper   {(p==null?"Stopped":code==null?"Started":"Exited "+code)}\r\nCSV timing column   {(rows.Header?"Found":"Waiting")}\r\nValid frame samples   {rows.Count}\r\nStatus   {note}\r\nError   {error}\r\nWarning   {warning}\r\n\r\nIf access is denied, the Windows account needs permission to trace performance. See Guide. A warning alone does not mean the capture failed.";}}
 public void Run(int id){
  if(id<=0){Dispose();note="Game not found. Use Lock game, then switch to the game.";return;}
  if(p!=null&&target==id&&!p.HasExited)return;
  if(target==id&&DateTime.Now<retry)return;
  Dispose();target=id;retry=DateTime.Now.AddSeconds(25);
  try{
   if(!File.Exists(path)){note="Add PresentMon 2.6.1 x64 for FPS. See Guide.";return;}
   using var verified=VerifiedHelper();
   var proc=new Process{StartInfo=Start($"--process_id {id} --output_stdout --v1_metrics --no_console_stats --no_track_gpu --no_track_display --no_track_input --terminate_on_proc_exit --stop_existing_session"),EnableRaisingEvents=true};
   lock(gate){rows=new(id);p=proc;note="Waiting for frames from PID "+id;}
   proc.OutputDataReceived+=(o,e)=>{if(e.Data==null)return;lock(gate){if(p==proc)rows.Add(e.Data,Environment.TickCount64);}};
   proc.ErrorDataReceived+=(o,e)=>{
    if(string.IsNullOrWhiteSpace(e.Data))return;
    lock(gate){if(p!=proc)return;
     string line=e.Data.Replace("\0","").Trim();
     if(line.Contains("access denied",StringComparison.OrdinalIgnoreCase)||line.StartsWith("error",StringComparison.OrdinalIgnoreCase)&&error=="")error=line;
     else if(warning=="")warning=line;
    }
   };
   proc.Exited+=(o,e)=>{lock(gate){if(p==proc)code=proc.ExitCode;}};
   proc.Start();proc.BeginOutputReadLine();proc.BeginErrorReadLine();
  }catch(Exception ex){Dispose();target=id;retry=DateTime.Now.AddSeconds(25);error=ex.Message;}
 }
 public double Value(){lock(gate)return rows.Value(Environment.TickCount64);}
 public void Dispose(){
  Process old;
  lock(gate){old=p;p=null;target=0;code=null;error=warning="";note="Capture idle";rows=new(0);}
  if(old!=null){
   try{if(!old.HasExited){using var verified=VerifiedHelper();using var stop=Process.Start(Start("--terminate_existing_session"));stop.WaitForExit(800);if(!old.WaitForExit(600))old.Kill();}}catch{try{if(!old.HasExited)old.Kill();}catch(InvalidOperationException){}catch(System.ComponentModel.Win32Exception){}}
   old.Dispose();
  }
 }
}
class Flight : IDisposable {
 const string Lib="SimConnect.dll"; IntPtr h;DateTime retry,last;
 [DefaultDllImportSearchPaths(DllImportSearchPath.ApplicationDirectory | DllImportSearchPath.System32)] [DllImport(Lib)]static extern int SimConnect_Open(out IntPtr h,string name,IntPtr win,uint msg,IntPtr evt,uint index);
 [DefaultDllImportSearchPaths(DllImportSearchPath.ApplicationDirectory | DllImportSearchPath.System32)] [DllImport(Lib)]static extern int SimConnect_AddToDataDefinition(IntPtr h,uint id,string name,string unit,int type,float eps,uint datum);
 [DefaultDllImportSearchPaths(DllImportSearchPath.ApplicationDirectory | DllImportSearchPath.System32)] [DllImport(Lib)]static extern int SimConnect_RequestDataOnSimObject(IntPtr h,uint req,uint def,uint obj,uint period,uint flags,uint origin,uint interval,uint limit);
 [DefaultDllImportSearchPaths(DllImportSearchPath.ApplicationDirectory | DllImportSearchPath.System32)] [DllImport(Lib)]static extern int SimConnect_GetNextDispatch(IntPtr h,out IntPtr data,out uint len);
 [DefaultDllImportSearchPaths(DllImportSearchPath.ApplicationDirectory | DllImportSearchPath.System32)] [DllImport(Lib)]static extern int SimConnect_Close(IntPtr h);
 public double[] V={-1,-1,-1};
 public void Read(){
  try{
   if(h==IntPtr.Zero){
    if(DateTime.Now<retry)return;
    retry=DateTime.Now.AddSeconds(8);
    if(SimConnect_Open(out h,"Atlas Deck",IntPtr.Zero,0,IntPtr.Zero,0)!=0){h=IntPtr.Zero;return;}
    foreach(var (n,u) in new[]{("PLANE HEADING DEGREES MAGNETIC","degrees"),("AIRSPEED INDICATED","knots"),("INDICATED ALTITUDE","feet")})
     if(SimConnect_AddToDataDefinition(h,1,n,u,4,0,uint.MaxValue)!=0)throw new IOException();
    if(SimConnect_RequestDataOnSimObject(h,1,1,0,2,0,0,0,0)!=0)throw new IOException();
    last=DateTime.Now;
   }
   for(int i=0;i<40&&SimConnect_GetNextDispatch(h,out var data,out var len)==0;i++){
    int type=Marshal.ReadInt32(data,8);if(type==3||type==1){Dispose();return;}
    if(type==8&&len>=64&&Marshal.ReadInt32(data,12)==1){
     Marshal.Copy(data+40,V,0,3);last=DateTime.Now;
    }
   }
   if(DateTime.Now-last>TimeSpan.FromSeconds(6))Dispose();
  }catch{Dispose();}
 }
 public void Dispose(){if(h!=IntPtr.Zero)SimConnect_Close(h);h=IntPtr.Zero;Array.Fill(V,-1);}
}
