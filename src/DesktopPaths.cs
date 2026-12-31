using System;
using System.IO;
using System.Collections.Generic;

namespace Kusic {
    public static class DesktopPaths {
        // The executable directory is the only storage anchor, including for isolated tests.
        public static string Data {
            get { return SelectedFile(Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "Kusic.LocalEdition.Data")); }
        }

        public static string SelectedFile(string path) {
            if (String.IsNullOrWhiteSpace(path) || path.Length < 3 || path[1] != ':' ||
                (path[2] != '\\' && path[2] != '/') || path.IndexOf(':', 2) >= 0)
                throw new IOException("请选择本机文件。");
            string full = Path.GetFullPath(path);
            var type = new DriveInfo(Path.GetPathRoot(full)).DriveType;
            if (type != DriveType.Fixed && type != DriveType.Removable)
                throw new IOException("请选择本机文件。");
            var chain = new Stack<string>();
            for (var item = new DirectoryInfo(full); item != null; item = item.Parent)
                chain.Push(item.FullName);
            while (chain.Count > 0) {
                try {
                    if ((File.GetAttributes(chain.Pop()) & FileAttributes.ReparsePoint) != 0)
                        throw new IOException("资料路径不能经过链接。");
                } catch (FileNotFoundException) { break; }
                catch (DirectoryNotFoundException) { break; }
            }
            return full;
        }

        public static string LocalFile(string path) {
            if (String.IsNullOrWhiteSpace(path) || !Path.GetFullPath(path).StartsWith(Data + Path.DirectorySeparatorChar, StringComparison.OrdinalIgnoreCase))
                throw new IOException("资料路径超出本地资料库。");
            return SelectedFile(path);
        }

        internal static FileStream OpenLease() {
            var folder = Data;
            Directory.CreateDirectory(folder);
            string guard = LocalFile(Path.Combine(folder, "library.lock"));
            return new FileStream(guard, FileMode.OpenOrCreate, FileAccess.ReadWrite, FileShare.None);
        }

        internal static string Pack(string path) {
            if (String.IsNullOrEmpty(path)) return path;
            return LocalFile(path).Substring(Data.Length + 1).Replace('\\','/');
        }

        internal static string Unpack(string path) {
            if (String.IsNullOrEmpty(path)) return path;
            // An early local build stored absolute names. Never inspect its previous location.
            if (Path.IsPathRooted(path)) {
                if (!path.StartsWith(Data + Path.DirectorySeparatorChar, StringComparison.OrdinalIgnoreCase))
                    throw new InvalidDataException("请将旧版资料库放回原位置再打开。");
                return LocalFile(path);
            }
            if (path.IndexOf(':') >= 0) throw new InvalidDataException("资料路径无效。");
            foreach (string part in path.Split('/', '\\'))
                if (part.Length == 0 || part == "." || part == ".." || part.TrimEnd(' ','.') != part)
                    throw new InvalidDataException("资料路径无效。");
            return LocalFile(Path.Combine(Data, path));
        }

        public static bool Available(string path) {
            if (String.IsNullOrEmpty(path)) return false;
            try { return File.Exists(LocalFile(path)); }
            catch (IOException) { return false; }
            catch (UnauthorizedAccessException) { return false; }
            catch (ArgumentException) { return false; }
            catch (NotSupportedException) { return false; }
        }

        internal static string State(string path) {
            string expected = Path.Combine(Data, "library.json");
            if (!String.Equals(LocalFile(path), expected, StringComparison.OrdinalIgnoreCase))
                throw new IOException("请使用独立资料库。");
            LocalFile(expected + ".pending");
            LocalFile(expected + ".bak");
            return expected;
        }
    }
}
