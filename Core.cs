using System.Globalization;
using System.Text.RegularExpressions;
using System.Text.Json;
static class Core {
 public static bool PrinterAllowed(string address,string key){
  if(!Uri.TryCreate(address,UriKind.Absolute,out var uri)||uri.Host==""||uri.UserInfo!=""||uri.Query!=""||uri.Fragment!="")return false;
  return uri.Scheme=="https"||uri.Scheme=="http"&&key=="";
 }
 public static byte[] Frame(string text=null){
  if(text!=null&&!Regex.IsMatch(text,@"\A(?:[0-9]{1,3}|[0-9]{1,2}\.[0-9])\z"))throw new ArgumentException("Three digits maximum");
  var d=(text??"000").Replace(".","").PadLeft(3,'0');
  byte[] b=new byte[65]; // Windows includes an extra report ID
  b[1]=56;b[2]=181;b[3]=(byte)(text==null?255:1);b[4]=1;b[9]=2;
  for(int i=0;i<3;i++) b[5+i]=b[10+i]=(byte)(d[i]-48);
  b[8]=b[13]=(byte)(text?.Contains('.')==true?1:0);
  b[15]=(byte)(text==null?0:1);b[16]=255;
  b[17]=(byte)(b.Sum(x=>(int)x)&255);return b;
 }
 public static int Check(byte[] r,int expected=0){
  if(r.Length!=65||r[0]!=0||r[1]!=56||r[2]!=181)throw new IOException("Invalid case reply");
  if(r[6]!=1&&r[6]!=2||expected!=0&&r[6]!=expected)throw new IOException("Select CPU or GPU on the case and reconnect");
  return r[6];
 }
 public static string Digits(double v,bool precision=false){
  if(!double.IsFinite(v)||v<0||v>999.49)return null;
  return v.ToString(precision&&v<99.95?"00.0":"000",CultureInfo.InvariantCulture);
 }
 public static string Clock(DateTime t)=>t.Second%6<2?"1"+t.ToString("HH"):"2"+t.ToString("mm");
 public static string Time(int seconds)=>seconds<600?$"{seconds/60}{seconds%60:00}":Digits(Math.Ceiling(seconds/60d));
 public static double Mmr(JsonElement j)=>j.GetProperty("data").GetProperty("current").GetProperty("rr").GetDouble();
 public static double Fps(IEnumerable<double> ms)=>1000/ms.Average();
 public static string Auto(bool game,bool sim,bool printing,bool music,bool gpu)=>game?"Game FPS":sim?"Heading":printing?"3D print":music?"Spotify":gpu?"GPU temp":"Download";
}
