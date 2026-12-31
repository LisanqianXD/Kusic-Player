using System;
using System.IO;
using System.Runtime.Serialization;

namespace Kusic {
    public sealed class VersionText {
        public string original,translation,draft;
        public double offset;
        public bool editedTags;
    }
    public partial class Track {
        [DataMember(EmitDefaultValue=false)] public VersionText MediaText;
        [DataMember(EmitDefaultValue=false)] public string CustomCoverPath;
    }
    public static class MediaDetails {
        // Older local libraries kept a chosen image in the single cover slot.
        // If both slots already have values, preserve both and retire only the old tag.
        internal static void NormalizeCover(Track t) {
            if(t.CoverSource!="自选封面")return;
            if(string.IsNullOrEmpty(t.CustomCoverPath)){
                t.CustomCoverPath=t.CoverPath;
                t.CoverPath=null;
            }
            t.CoverSource=null;
        }
        public static VersionText Text(Track t) {
            if(t.MediaText==null){
                t.MediaText=new VersionText();
                if(DesktopPaths.Available(t.LyricsPath)&&new FileInfo(t.LyricsPath).Length<=256*1024){
                    var value=File.ReadAllText(t.LyricsPath);
                    if(t.LyricsPath.EndsWith("-import.lrc",StringComparison.OrdinalIgnoreCase))t.MediaText.draft=value;
                    else t.MediaText.original=value;
                }
            }
            return t.MediaText;
        }
        public static string Cover(Track t){
            if(t==null)return null;
            if(DesktopPaths.Available(t.CustomCoverPath))return t.CustomCoverPath;
            if(DesktopPaths.Available(t.CoverPath))return t.CoverPath;
            return null;
        }
        public static bool Missing(Track t){return t!=null&&!DesktopPaths.Available(t.FilePath);}
        public static string SourceLrc(VersionText text){return (text.original??"")+"\n"+(text.translation??"");}
        public static string EffectiveLrc(Track t){var text=Text(t);return text.draft??SourceLrc(text);}
        public static void SetDraft(Track t,string lrc){
            if(lrc==null||lrc.Length>256*1024||LyricSheet.Parse(lrc).Lines.Count==0)throw new InvalidDataException("请填写带有 [分:秒] 时间标记的 LRC 歌词（最多 256K 字）");
            Text(t).draft=lrc;t.LyricsOffset=0;
        }
    }
}
