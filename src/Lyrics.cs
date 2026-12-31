using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Text.RegularExpressions;

namespace Kusic {
 public sealed class LyricLine {
  public double Time;
  public string Text;
  internal string Original, Translation;
  internal string OriginalText {get{return Original??Text;}}
 }
 public sealed class LyricSheet {
  public readonly List<LyricLine> Lines=new List<LyricLine>();
  public double Offset;
  bool hasOffset;
  public static LyricSheet Load(string path) {
   return string.IsNullOrEmpty(path)||!DesktopPaths.Available(path)?new LyricSheet():Parse(File.ReadAllText(DesktopPaths.LocalFile(path)));
  }
  public static LyricSheet Parse(string lrc) {
   var sheet=new LyricSheet();
   var expression=new Regex(@"\[([0-9]{1,3}):([0-9]{2})(?:[.:]([0-9]{1,3}))?\]");
   foreach(string row in (lrc??"").Split('\n')) {
    var adjustment=Regex.Match(row,@"\[offset:([+-]?[0-9]+)\]",RegexOptions.IgnoreCase);
    int millis;
    if(adjustment.Success&&int.TryParse(adjustment.Groups[1].Value,out millis)){
     sheet.Offset=millis/1000.0;
     sheet.hasOffset=true;
    }
    var stamps=expression.Matches(row);if(stamps.Count==0)continue;
    string words=expression.Replace(row,"").Trim();
    foreach(Match stamp in stamps) {
     int seconds,minutes,decimalPart=0;
     if(!int.TryParse(stamp.Groups[2].Value,NumberStyles.None,CultureInfo.InvariantCulture,out seconds)||seconds>=60 ||
        !int.TryParse(stamp.Groups[1].Value,NumberStyles.None,CultureInfo.InvariantCulture,out minutes))continue;
     string fraction=stamp.Groups[3].Value;
     if(fraction.Length>0&&!int.TryParse(fraction,NumberStyles.None,CultureInfo.InvariantCulture,out decimalPart))continue;
     double time=minutes*60+seconds+decimalPart/Math.Pow(10,fraction.Length);
     sheet.Lines.Add(new LyricLine{Time=time,Text=words});
    }
   }
   var grouped=sheet.Lines.GroupBy(line=>line.Time).OrderBy(group=>group.Key).Select(group=>new LyricLine{Time=group.Key,Text=string.Join("\n",group.Select(line=>line.Text).Distinct())}).ToList();
   sheet.Lines.Clear();sheet.Lines.AddRange(grouped);return sheet;
  }
  internal static LyricSheet ParsePlayback(string original,string translation){
   var sheet=Parse(original);
   if(string.IsNullOrWhiteSpace(translation)){
    // Imported bilingual LRCs put both lines at the same timestamp.
    foreach(var line in sheet.Lines){
     var parts=line.Text.Split(new[]{'\n'},StringSplitOptions.RemoveEmptyEntries);
     if(parts.Length<2)continue;
     line.Original=parts[0];
     line.Translation=parts[1];
    }
    return sheet;
   }
   var translated=Parse(translation);
   if(sheet.Lines.Count==0)return translated;
   const double timingTolerance=.150;
   var distances=new double[sheet.Lines.Count];
   for(int i=0;i<distances.Length;i++)distances[i]=double.PositiveInfinity;
   foreach(var cue in translated.Lines){
    double time=cue.Time-(translated.hasOffset?translated.Offset:sheet.Offset);
    int index=sheet.At(time);
    if(index<0||(index+1<sheet.Lines.Count&&
       Math.Abs(sheet.Lines[index+1].Time-sheet.Offset-time)<Math.Abs(sheet.Lines[index].Time-sheet.Offset-time)))index++;
    double distance=Math.Abs(sheet.Lines[index].Time-sheet.Offset-time);
    var line=sheet.Lines[index];
    if(distance>timingTolerance+.000001||distance>=distances[index]||
       string.IsNullOrWhiteSpace(line.OriginalText)||string.IsNullOrWhiteSpace(cue.Text)||
       string.Equals(line.OriginalText,cue.Text,StringComparison.Ordinal))continue;
    distances[index]=distance;
    line.Original=line.OriginalText;
    line.Translation=cue.Text;
    line.Text=line.Original+"\n"+line.Translation;
   }
   return sheet;
  }
  public int At(double seconds) {
   int low=0,high=Lines.Count-1,result=-1;
   while(low<=high){int mid=low+(high-low)/2;if(Lines[mid].Time<=seconds+Offset){result=mid;low=mid+1;}else high=mid-1;}
   return result;
  }
 }
}
