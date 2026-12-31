using System;
using System.Collections.Generic;
using System.IO;
using System.Security.Cryptography;
using System.Threading.Tasks;
using System.Windows.Controls;
using Microsoft.Win32;

namespace Kusic {
    public static class LocalImport {
        static string CopyAudio(string source, string dest) {
            bool created = false;
            try {
                using (var input = File.OpenRead(DesktopPaths.SelectedFile(source)))
                using (var output = new FileStream(DesktopPaths.LocalFile(dest), FileMode.CreateNew, FileAccess.ReadWrite, FileShare.None)) {
                    created = true;
                    input.CopyTo(output);
                    output.Flush(true);
                    if (output.Length == 0) throw new IOException("文件为空。");
                    output.Position = 0;
                    using (var hash = SHA256.Create())
                        return BitConverter.ToString(hash.ComputeHash(output)).Replace("-", "").ToLowerInvariant();
                }
            } catch {
                if (created) {
                    try { File.Delete(DesktopPaths.LocalFile(dest)); }
                    catch (IOException) { }
                    catch (UnauthorizedAccessException) { }
                }
                throw;
            }
        }

        public static async Task<List<string>> AddAsync(Library library, string[] selected) {
            var failures = new List<string>();
            string dir = DesktopPaths.LocalFile(Path.Combine(DesktopPaths.Data, "media"));
            Directory.CreateDirectory(dir);
            foreach (string source in selected) {
                try {
                    DesktopPaths.SelectedFile(source);
                    if (!LibraryStore.IsAudio(source)) { failures.Add(System.IO.Path.GetFileName(source) + "：不支持的扩展名"); continue; }
                    if (new FileInfo(source).Length == 0) { failures.Add(System.IO.Path.GetFileName(source) + "：文件为空"); continue; }
                    string id = Guid.NewGuid().ToString("N"); string dest = System.IO.Path.Combine(dir, id + System.IO.Path.GetExtension(source));
                    string sourceId = await Task.Run(delegate { return CopyAudio(source, dest); });
                    string name = System.IO.Path.GetFileNameWithoutExtension(source); string[] parts = name.Split(new[] { " - " }, 2, StringSplitOptions.None);
                    library.Tracks.Add(new Track { Id = id, Source = "local", ContentHash = sourceId, Title = parts.Length == 2 ? parts[1] : name, Artist = parts.Length == 2 ? parts[0] : "本地音乐", FilePath = dest, Artwork = library.Tracks.Count % 4, AddedAt = DateTimeOffset.UtcNow.ToUnixTimeMilliseconds() }); library.Queue.Add(id);
                } catch (Exception ex) {
                    if (!(ex is IOException || ex is UnauthorizedAccessException || ex is ArgumentException || ex is NotSupportedException))
                        throw;
                    failures.Add("无法复制所选音频，请检查文件和目录。");
                }
            }
            return failures;
        }
    }

    public partial class Client {
        async Task Import() {
            var dialog = new OpenFileDialog { Title = "导入音乐 · 文件将复制到Kusic资料库", Multiselect = true, Filter = "音频文件|*.mp3;*.wav;*.m4a;*.aac;*.flac;*.wma|所有文件|*.*" };
            if (dialog.ShowDialog(window) != true) return;
            var importButton = Get<Button>("ImportButton"); importButton.IsEnabled = false; importButton.Content = "正在导入…";
            try {
                var failures = await LocalImport.AddAsync(library, dialog.FileNames);
                int count = dialog.FileNames.Length - failures.Count;
                if (count > 0) {
                    Save(); UpdatePlayer(); Navigate("资料库");
                }
                if (failures.Count > 0) System.Windows.MessageBox.Show(window,"已导入 " + count + " 首。\n" + string.Join("\n", failures), "导入结果");
            } catch (IOException) { Notice("导入未完成，请检查资料库目录。"); }
            catch (UnauthorizedAccessException) { Notice("导入未完成，请检查资料库的写入权限。"); }
            finally { importButton.IsEnabled = true; importButton.Content = "＋ 导入音乐"; }
        }
    }
}
