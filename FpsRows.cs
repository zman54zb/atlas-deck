using System.Globalization;
class FpsRows(int pid){
 readonly Queue<(long stamp,double ms,string chain)> frames=new();
 int col=-1,process=-1,swap=-1;
 public int Count{get;private set;}
 public bool Header=>col>=0;
 public void Add(string line,long now){
  var a=line.Replace("\0","").Split(',');
  static string Clean(string s)=>s.Trim(' ','"','\ufeff');
  int Field(string key)=>Array.FindIndex(a,x=>Clean(x).Equals(key,StringComparison.OrdinalIgnoreCase));
  if(col<0||line.StartsWith("Application,",StringComparison.OrdinalIgnoreCase)){
   col=Field("msBetweenPresents");process=Field("ProcessID");swap=Field("SwapChainAddress");
   if(col<0)col=Field("FrameTime");
   return;
  }
  if(a.Length<=Math.Max(col,Math.Max(process,swap))||process<0||!int.TryParse(Clean(a[process]),out int id)||id!=pid)return;
  if(!double.TryParse(Clean(a[col]),NumberStyles.Float,CultureInfo.InvariantCulture,out var ms)||!(ms>0&&ms<2000))return;
  frames.Enqueue((now,ms,swap<0?"":a[swap]));Count++;
  while(frames.Count>5000)frames.Dequeue();
 }
 public double Value(long now){
  while(frames.Count>0&&now-frames.Peek().stamp>1800)frames.Dequeue();
  if(frames.Count==0)return -1;
  var main=frames.GroupBy(x=>x.chain).OrderByDescending(g=>g.Count()).First();
  return Core.Fps(main.Select(x=>x.ms));
 }
}
