using System;
using System.Globalization;
using System.IO;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;

namespace Kusic {
 public partial class Client {
  Track qualityTrack;
  string qualityPath,localQualityDetails;
  double qualitySeconds;
  Task<string> qualityRead;

  void RefreshLocalQuality(){
   var button=Get<Button>("DockQualityButton");
   button.Visibility=current==null?Visibility.Collapsed:Visibility.Visible;
   if(current==null){qualityTrack=null;qualityRead=null;return;}
   double seconds=ready&&player!=null&&player.NaturalDuration.HasTimeSpan?player.NaturalDuration.TimeSpan.TotalSeconds:0;
   if(qualityTrack==current&&qualityPath==current.FilePath&&seconds==qualitySeconds)return;
   qualityTrack=current;qualitySeconds=seconds;
   string path=qualityPath=current.FilePath;
   SetLocalQuality(null);
   var request=qualityRead=Task.Run(()=>ReadLocalQuality(path,seconds));
   var dispatcher=view.Dispatcher;
   request.ContinueWith(result=>{
    if(!dispatcher.HasShutdownStarted)dispatcher.BeginInvoke(new Action(delegate{
     if(!closing&&request==qualityRead&&current==qualityTrack&&current!=null&&current.FilePath==path)
      SetLocalQuality(result.Status==TaskStatus.RanToCompletion?result.Result:null);
    }));
   });
  }

  void SetLocalQuality(string label){
   var button=Get<Button>("DockQualityButton");
   localQualityDetails=label==null?"未能读取这首歌的音质信息。":"本地文件 · "+label;
   if(label!=null&&label.StartsWith("约 "))localQualityDetails+="（按文件大小和时长估算，含封面等附加信息）";
   button.Content=label??"音质未知";
   button.ToolTip=localQualityDetails;
   AutomationProperties.SetName(button,"当前音质 · "+button.Content);
   QueueDockWidthRefresh();
  }

  // Only the current local file. Do not infer quality from a file name.
  static string ReadLocalQuality(string path,double seconds){
   try{
    using(var stream=File.Open(DesktopPaths.LocalFile(path),FileMode.Open,FileAccess.Read,FileShare.Read))
    using(var reader=new BinaryReader(stream)){
     uint magic=reader.ReadUInt32();
     if(magic==0x46464952){
      long end=8L+reader.ReadUInt32();
      if(end>stream.Length||reader.ReadUInt32()!=0x45564157)return null;
      string label=null;
      while(stream.Position+8<=Math.Min(end,65536)){
       uint chunk=reader.ReadUInt32(),length=reader.ReadUInt32();
       long until=stream.Position+length;
       if(until>end)return null;
       if(chunk==0x20746d66&&length>=16){
        int format=reader.ReadUInt16(),channels=reader.ReadUInt16(),hz=reader.ReadInt32(),bps=reader.ReadInt32();
        int align=reader.ReadUInt16(),bits=reader.ReadUInt16();
        if(format!=1||channels<1||channels>32||bits%8!=0||bits<8||bits>32||align!=channels*bits/8||bps!=hz*align)return null;
        label=SampleQuality("PCM",hz,bits);
       }else if(chunk==0x61746164&&length>0)return label;
       stream.Position=until+(length&1);
      }
      return null;
     }
     if(magic==0x43614c66){
      if(stream.Length<=42||(reader.ReadByte()&127)!=0||reader.ReadByte()!=0||reader.ReadByte()!=0||reader.ReadByte()!=34)return null;
      stream.Position=18;
      int hz=reader.ReadByte()<<12|reader.ReadByte()<<4;
      int packed=reader.ReadByte();
      hz|=packed>>4;
      int bits=1+(((packed&1)<<4)|(reader.ReadByte()>>4));
      return SampleQuality("FLAC",hz,bits);
     }
     if(seconds>0&&stream.Length>0){
      double rate=Math.Round(stream.Length*.008/seconds);
      if(rate>=1&&rate<100000)return "约 "+rate.ToString(CultureInfo.InvariantCulture)+" kbps";
     }
    }
   }catch(IOException){}catch(UnauthorizedAccessException){}catch(ArgumentException){}catch(NotSupportedException){}
   return null;
  }

  static string SampleQuality(string type,int hz,int bits){
   if(hz<1000||hz>768000||bits<4||bits>32)return null;
   return type+" · "+bits+" bit / "+(hz/1000.0).ToString("0.###",CultureInfo.InvariantCulture)+" kHz";
  }
 }
}
