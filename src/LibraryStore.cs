using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Runtime.Serialization;
using System.Runtime.Serialization.Json;

namespace Kusic {
    [DataContract] public sealed partial class KusicPlaylist {
        [DataMember] public string Id;
        [DataMember] public string Name;
        [DataMember] public List<string> TrackIds=new List<string>();
    }
    [DataContract] public partial class Track {
        [DataMember] public string Id;
        [DataMember] public string Title;
        [DataMember] public string Artist;
        [DataMember] public string Source;
        [DataMember] public string ContentHash;
        [DataMember(EmitDefaultValue=false)] public string Edition;
        [DataMember] public string Album;
        [DataMember] public int Bitrate;
        [DataMember] public string FilePath;
        [DataMember] public int Artwork;
        [DataMember] public bool Favorite;
        [DataMember] public long FavoriteAt;
        [DataMember] public long AddedAt;
        [DataMember] public string CoverPath;
        [DataMember] public string CoverSource;
        [DataMember] public string LyricsPath;
        [DataMember] public double LyricsOffset;
        [DataMember] public string LyricsLanguage;
        internal Track MapPaths(Func<string,string> map) {
            Track copy = (Track)MemberwiseClone();
            copy.FilePath = map(FilePath);
            copy.CoverPath = map(CoverPath);
            copy.CustomCoverPath = map(CustomCoverPath);
            copy.LyricsPath = map(LyricsPath);
            return copy;
        }
    }
    [DataContract] public partial class Library {
        [DataMember(EmitDefaultValue=false)] public Dictionary<string,string> PlaylistCovers;
        [DataMember] public string ThemeMode;
        [DataMember(EmitDefaultValue=false)] public bool SidebarOnRight;
        [DataMember] public List<Track> Tracks = new List<Track>();
        [DataMember] public string LastId;
        [DataMember] public double Position;
        [DataMember] public int Mode;
        [DataMember] public int Sort;
        [DataMember(EmitDefaultValue=false)] public int FavoriteSort;
        [DataMember] public double Volume = 0.6;
        [DataMember] public double VolumeBeforeMute = 0.6;
        [DataMember] public string NextOverride;
        [DataMember] public List<string> Queue = new List<string>();
        [DataMember] public List<KusicPlaylist> Playlists = new List<KusicPlaylist>();
        // Never serialized. Each read has its own baseline, including in the same process.
        internal string Revision;
        internal Library MapPaths(Func<string,string> map) {
            var copy = (Library)MemberwiseClone();
            copy.Tracks = Tracks.Select(t => t == null ? null : t.MapPaths(map)).ToList();
            if (PlaylistCovers != null)
                copy.PlaylistCovers = PlaylistCovers.ToDictionary(pair => pair.Key, pair => map(pair.Value));
            return copy;
        }
    }
    internal sealed class LibraryChangedException : IOException { }
    public static class LibraryStore {
        static string Revision(Stream input) {
            input.Position = 0;
            using (var hash = System.Security.Cryptography.SHA256.Create())
                return BitConverter.ToString(hash.ComputeHash(input));
        }

        static void RequireOriginal(string path, string expected, bool exclusive = false) {
            string actual;
            try { using (var file = File.Open(path,FileMode.Open,FileAccess.Read,exclusive?FileShare.None:FileShare.Read)) actual = Revision(file); }
            catch (FileNotFoundException) { actual = null; }
            if (actual != expected) throw new LibraryChangedException();
        }

        static void Validate(Library value) {
            if (value == null || value.Tracks == null || value.Playlists == null)
                throw new InvalidDataException("资料库不完整。");
            var ids = new HashSet<string>(StringComparer.Ordinal);
            foreach (Track t in value.Tracks) {
                if (t == null || String.IsNullOrEmpty(t.Id) || !ids.Add(t.Id) || t.Source != "local")
                    throw new InvalidDataException("本地曲目记录不完整。");
                DesktopPaths.LocalFile(t.FilePath);
                if (!String.IsNullOrEmpty(t.LyricsPath)) DesktopPaths.LocalFile(t.LyricsPath);
                if (!String.IsNullOrEmpty(t.CustomCoverPath)) DesktopPaths.LocalFile(t.CustomCoverPath);
                if (!String.IsNullOrEmpty(t.CoverPath)) DesktopPaths.LocalFile(t.CoverPath);
            }
            if (value.PlaylistCovers != null)
                foreach (string path in value.PlaylistCovers.Values)
                    if (!String.IsNullOrEmpty(path)) DesktopPaths.LocalFile(path);
            if (value.Playlists.Any(p => p == null || String.IsNullOrEmpty(p.Id)))
                throw new InvalidDataException("歌单记录不完整。");
        }
        public static Library Read(string path) {
            path = DesktopPaths.State(path);
            if (!File.Exists(path)) {
                if (File.Exists(path + ".pending") || File.Exists(path + ".bak") || Directory.Exists(path))
                    throw new InvalidDataException("资料库上次未能完整保存，已保留现有资料。");
                return new Library();
            }
            using (var input = File.OpenRead(path)) {
                var value = (Library)new DataContractJsonSerializer(typeof(Library)).ReadObject(input);
                if (value == null || value.Tracks == null) throw new InvalidDataException("资料库为空");
                if(value.Playlists==null)value.Playlists=new List<KusicPlaylist>();
                value = value.MapPaths(DesktopPaths.Unpack);
                value.Revision = Revision(input);
                Validate(value);
                foreach (Track track in value.Tracks) MediaDetails.NormalizeCover(track);
                foreach(var p in value.Playlists){if(p.TrackIds==null)p.TrackIds=new List<string>();}
                if (value.Queue == null) value.Queue = value.Tracks.Select(t => t.Id).ToList();
                value.Mode = Math.Max(0, Math.Min(3, value.Mode));
                value.Sort = Math.Max(0, Math.Min(2, value.Sort));
                value.FavoriteSort = Math.Max(0, Math.Min(2, value.FavoriteSort));
                value.Queue = value.Queue.Where(id => value.Tracks.Any(t => t.Id == id)).ToList();
                return value;
            }
        }
        public static void Write(string path, Library value) {
            WriteWithCover(path,value,null);
        }
        internal static void WriteWithCover(string path, Library value, Action publishCover) {
            path = DesktopPaths.State(path);
            Validate(value);
            Directory.CreateDirectory(System.IO.Path.GetDirectoryName(path));
            RequireOriginal(path, value.Revision);
            string pending = path + ".pending";
            if (!File.Exists(path) && File.Exists(path + ".bak"))
                throw new InvalidDataException("未找到资料库，已保留备份。");
            bool created = false;
            try {
                string committed;
                using (var output = new FileStream(pending, FileMode.CreateNew, FileAccess.ReadWrite, FileShare.None)) {
                    created = true;
                    new DataContractJsonSerializer(typeof(Library)).WriteObject(output, value.MapPaths(DesktopPaths.Pack));
                    output.Flush(true);
                    committed = Revision(output);
                }
                DesktopPaths.State(path);
                RequireOriginal(path, value.Revision, publishCover!=null);
                // Expose the artwork only after the database is staged and the original is still current.
                if (publishCover!=null) publishCover();
                if (value.Revision != null) File.Replace(pending, path, path + ".bak"); else File.Move(pending, path);
                value.Revision = committed;
            } catch {
                if (created) {
                    try { File.Delete(DesktopPaths.LocalFile(pending)); }
                    catch (IOException) { }
                    catch (UnauthorizedAccessException) { }
                }
                throw;
            }
        }
        public static bool IsAudio(string path) {
            return new[] { ".mp3", ".wav", ".m4a", ".aac", ".flac", ".wma" }.Contains(System.IO.Path.GetExtension(path).ToLowerInvariant());
        }
    }
}
