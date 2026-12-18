using System.Text.Json;
void Check(bool pass){if(!pass)throw new Exception("test failure");}
var rx=new byte[65];Convert.FromHexString("38b5010102020102020501fe0000000000").CopyTo(rx,1);
Check(Core.Check(rx)==2);rx[6]=1;Check(Core.Check(rx)==1);
foreach(byte b in new byte[]{0,2,3,255}){rx[6]=b;try{Core.Check(rx,1);throw new Exception();}catch(IOException){}}
Check(Core.Digits(99.99,true)=="100"&&Core.Digits(7.4,true)=="07.4"&&Core.Digits(125.3,true)=="125");
Check(Core.Digits(1000)==null&&Core.Digits(-1)==null);
Check(Core.Time(1500)=="025"&&Core.Time(599)=="959"&&Core.Time(0)=="000");
Check(Core.Auto(true,true,true,true,true)=="Game FPS"&&Core.Auto(false,true,true,true,true)=="Heading"&&Core.Auto(false,false,true,true,true)=="3D print"&&Core.Auto(false,false,false,true,true)=="Spotify"&&Core.Auto(false,false,false,false,true)=="GPU temp");
Check(Core.Clock(new DateTime(2026,12,17,14,35,0))=="114"&&Core.Clock(new DateTime(2026,12,17,14,35,4))=="235");
Check(Core.Mmr(JsonDocument.Parse("""{"data":{"current":{"rr":75}}}""").RootElement)==75);
Check(Core.Fps(new double[]{5,5,5})==200);
foreach(string bad in new[]{"-1","1234","aa","1.22","3.","","0.0\n"}){try{Core.Frame(bad);throw new Exception();}catch(ArgumentException){}}
Console.WriteLine("Core checks passed");
using var digest=System.Security.Cryptography.IncrementalHash.CreateHash(System.Security.Cryptography.HashAlgorithmName.SHA256);
foreach(var s in new string[]{null}.Concat(Enumerable.Range(0,1000).SelectMany(i=>new[]{i.ToString("000"),(i/10d).ToString("00.0",System.Globalization.CultureInfo.InvariantCulture)}))){
 var packet=Core.Frame(s);
 digest.AppendData(packet,1,64);
 Check(packet.Length==65&&packet[0]==0&&packet[17]==(packet.Take(17).Sum(x=>(int)x)&255));
 Check(packet.Skip(5).Take(4).SequenceEqual(packet.Skip(10).Take(4)));
 Check(packet[8]==(s?.Contains('.')==true?1:0));
 Check(string.Concat(packet.Skip(5).Take(3))==(s??"000").Replace(".",""));
 Check(packet[3]==(s==null?255:1)&&packet[15]==(s==null?0:1));
}
Check(Convert.ToHexString(digest.GetHashAndReset())=="87529D3D66E5F91E18DBAF0690C77A340F32C324826C2315E62C75A153EEFB84");
Check(Core.PrinterAllowed("https://printer.local/printer","test"));
Check(Core.PrinterAllowed("http://printer.local:7125",""));
Check(!Core.PrinterAllowed("http://printer.local","test"));
foreach(var url in new[]{"ftp://example.org","https://user@example.org","https://example.org/?query","https://example.org/#frag","invalid"})
 Check(!Core.PrinterAllowed(url,""));
var rows=new FpsRows(75);
rows.Add("Application,ProcessID,SwapChainAddress,Runtime,SyncInterval,PresentFlags,Dropped,TimeInSeconds,msInPresentAPI,msBetweenPresents",100);
rows.Add("game.exe,74,0x1,DXGI,0,0,0,1,0,2.5",101);
Check(rows.Count==0);
foreach(var time in new[]{110,120,130,140})rows.Add("game.exe,75,0x2,DXGI,0,0,0,1,0,5.0",time);
rows.Add("game.exe,75,0x1,DXGI,0,0,0,1,0,33.33",140);
Check(rows.Count==5&&rows.Value(200)==200&&rows.Value(2000)<0);
var second=new FpsRows(5);
second.Add("Application,ProcessID,FrameTime",0);
second.Add("x,5,10.0",1);Check(second.Value(5)==100);
Console.WriteLine("2,001 frames, printer policy and FPS checks passed");
