using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Security.Cryptography;
using System.Threading.Tasks;
using System.Windows.Controls;
using System.Windows.Media.Imaging;
using Microsoft.Win32;

namespace Kusic {
 public partial class Client {
  const int MaxCoverSide=8192;
  const long MaxCoverPixels=16L*1024*1024, MaxCoverBytes=32L*1024*1024;

  static bool CoverSizeAllowed(int width,int height){
   return width>0 && height>0 && width<=MaxCoverSide && height<=MaxCoverSide &&
    (long)width*height<=MaxCoverPixels;
  }

  static BitmapFrame InspectCover(Stream input,string extension) {
   if(input.Length<8 || input.Length>MaxCoverBytes)throw new InvalidDataException("图片文件大小超出限制。");
   byte[] signature=new byte[8];
   if(input.Read(signature,0,8)!=8)throw new InvalidDataException("图片不完整。");
   input.Position=0;
   const BitmapCreateOptions options=BitmapCreateOptions.DelayCreation|BitmapCreateOptions.IgnoreColorProfile;
   BitmapDecoder decoder;
   if(extension==".png" && signature.SequenceEqual(new byte[]{137,80,78,71,13,10,26,10}))
    decoder=new PngBitmapDecoder(input,options,BitmapCacheOption.None);
   else if((extension==".jpg" || extension==".jpeg") && signature[0]==255 && signature[1]==216 && signature[2]==255)
    decoder=new JpegBitmapDecoder(input,options,BitmapCacheOption.None);
   else if(extension==".bmp" && signature[0]==66 && signature[1]==77)
    decoder=new BmpBitmapDecoder(input,options,BitmapCacheOption.None);
   else throw new InvalidDataException("请选择 PNG、JPEG 或 BMP 图片。");
   if(decoder.Frames.Count!=1)throw new InvalidDataException("请选择单张图片。");
   var frame=decoder.Frames[0];
   if(!CoverSizeAllowed(frame.PixelWidth,frame.PixelHeight) || frame.Format.BitsPerPixel>64)
    throw new InvalidDataException("图片尺寸超出限制。");
   return frame;
  }

  // Keep the selected bytes intact. Only the in-memory artwork used for display is resized.
  static PreparedCover PrepareCover(string source,bool playlist){
   if(string.IsNullOrWhiteSpace(source) || source.Split('\\','/').Any(s=>s=="." || s==".." || s.TrimEnd(' ','.')!=s))
    throw new InvalidDataException("请选择本机图片。");
   string path=DesktopPaths.SelectedFile(source);
   string ext=Path.GetExtension(path).ToLowerInvariant();
   byte[] bytes;
   using(var input=File.OpenRead(path)){
    if(input.Length<8 || input.Length>MaxCoverBytes)throw new InvalidDataException("图片文件大小超出限制。");
    bytes=new byte[(int)input.Length];
    int offset=0;
    while(offset<bytes.Length){
     int count=input.Read(bytes,offset,bytes.Length-offset);
     if(count<=0)throw new InvalidDataException("图片不完整。");
     offset+=count;
    }
   }
   using(var data=new MemoryStream(bytes,false)){
    var frame=InspectCover(data,ext);
    // Decode every row before committing. A valid header alone does not establish a valid image.
    int stride=checked((frame.PixelWidth*frame.Format.BitsPerPixel+7)/8);
    if(stride<=0)throw new InvalidDataException("不支持此图片。");
    byte[] rows=new byte[stride*Math.Min(64,frame.PixelHeight)];
    for(int row=0;row<frame.PixelHeight;row+=64)
     frame.CopyPixels(new System.Windows.Int32Rect(0,row,frame.PixelWidth,Math.Min(64,frame.PixelHeight-row)),rows,stride,0);
   }
   string name;
   using(var hash=SHA256.Create())
    name=BitConverter.ToString(hash.ComputeHash(bytes)).Replace("-","").ToLowerInvariant()+ext;
   string dir=DesktopPaths.LocalFile(Path.Combine(DesktopPaths.Data,playlist?"playlist-covers":"covers"));
   Directory.CreateDirectory(dir);
   string dest=DesktopPaths.LocalFile(Path.Combine(dir,name));
   var staged=new PreparedCover(dest);
   try{
    staged.Prepare(bytes);
    return staged;
   }catch{staged.Dispose();throw;}
  }

  // A reuse lease is read-only. Only an exclusive, newly-created .part belongs
  // to this operation. Never remove the last named copy, even on commit failure.
  sealed class PreparedCover : IDisposable {
   internal readonly string Destination;
   FileStream lease;
   string pending;
   internal bool Promoted {get; private set;}
   internal PreparedCover(string destination){Destination=destination;}
   internal void Prepare(byte[] bytes){
    if(File.Exists(Destination)){
     lease=File.OpenRead(Destination);
     if(lease.Length!=bytes.Length)throw new IOException("已有图片与原图不一致。");
     using(var hash=SHA256.Create()){
      string key=BitConverter.ToString(hash.ComputeHash(lease)).Replace("-","").ToLowerInvariant();
      if(key!=Path.GetFileNameWithoutExtension(Destination))
       throw new IOException("已有图片与原图不一致。");
     }
     return;
    }
    string temp=DesktopPaths.LocalFile(Path.Combine(Path.GetDirectoryName(Destination),Guid.NewGuid().ToString("N")+".part"));
    lease=new FileStream(temp,FileMode.CreateNew,FileAccess.Write,FileShare.None);
    pending=temp;
    lease.Write(bytes,0,bytes.Length);lease.Flush(true);
   }
   internal void Publish(){
    if(lease==null)throw new IOException("封面已失效。");
    if(pending==null)return;
    string own=DesktopPaths.LocalFile(pending);
    string target=DesktopPaths.LocalFile(Destination);
    lease.Dispose();lease=null;pending=null;
    File.Move(own,target);
    Promoted=true;
   }
   public void Dispose(){
    if(lease!=null){lease.Dispose();lease=null;}
    string own=pending;pending=null;
    if(own==null)return;
    try{File.Delete(DesktopPaths.LocalFile(own));}
    catch(IOException){}catch(UnauthorizedAccessException){}
   }
  }

  static string PersonalCoverPath(Library owner,string id){
   string path;
   return owner.PlaylistCovers!=null && owner.PlaylistCovers.TryGetValue("Kusic|"+id,out path)?path:null;
  }

  // Bind the operation to the original object, not to the now-playing item or row number.
  sealed class CoverEdit {
   internal readonly Library Owner;
   internal readonly Track Song;
   internal readonly KusicPlaylist List;
   internal readonly string Id,Old,File,Hash;
   internal CoverEdit(Library owner,Track track){
    Owner=owner;Song=track;Id=track.Id;Old=track.CustomCoverPath;File=track.FilePath;Hash=track.ContentHash;
   }
   internal CoverEdit(Library owner,KusicPlaylist list){
    Owner=owner;List=list;Id=list.Id;Old=PersonalCoverPath(owner,Id);
   }
   internal bool Valid(Library owner){
    if(Owner!=owner || string.IsNullOrEmpty(Id))return false;
    if(Song!=null)return Song.Id==Id && Song.Source=="local" && Song.ContentHash==Hash &&
     Song.FilePath==File && Song.CustomCoverPath==Old && owner.Tracks.Contains(Song);
    return List.Id==Id && owner.Playlists.Contains(List) && PersonalCoverPath(owner,Id)==Old;
   }
   internal void Assign(string path){
    if(Song!=null){Song.CustomCoverPath=path;return;}
    string key="Kusic|"+Id;
    if(path==null){if(Owner.PlaylistCovers!=null)Owner.PlaylistCovers.Remove(key);return;}
    if(Owner.PlaylistCovers==null)Owner.PlaylistCovers=new Dictionary<string,string>();
    Owner.PlaylistCovers[key]=path;
   }
  }

  CoverEdit PlaylistCoverEdit(HomePlaylist list){
   if(!list.Personal || list.Source!="Kusic")return null;
   var target=library.Playlists.FirstOrDefault(p=>p.Id==list.Id);
   return target==null?null:new CoverEdit(library,target);
  }

  bool CommitCover(CoverEdit edit,string path,PreparedCover staged=null){
   if(closing)return false;
   if(!edit.Valid(library)){Notice("资料已变化，请重新选择封面。");return false;}
   if(path!=null){
    string folder=Path.Combine(DesktopPaths.Data,edit.Song!=null?"covers":"playlist-covers");
    if((staged==null?!DesktopPaths.Available(path):staged.Destination!=path) ||
       !string.Equals(Path.GetDirectoryName(DesktopPaths.LocalFile(path)),folder,StringComparison.OrdinalIgnoreCase))
     throw new InvalidDataException("找不到资料库里的封面。");
   }
   if(edit.Old==path&&(staged==null||DesktopPaths.Available(path)))return true;
   var prior=library.PlaylistCovers;
   edit.Assign(path);
   bool saved=false;
   try{
    saved=staged==null?Save():SaveWithCover(staged.Publish);
   }finally{
    if(!saved){
     edit.Assign(edit.Old);
     if(prior==null)library.PlaylistCovers=null;
    }
   }
   if(!saved){
    if(staged!=null&&staged.Promoted){
     saveError+=" 图片副本已保留，封面未更换。";Notice("");
    }
    return false;
   }
   Render();
   if(edit.Song!=null && current==edit.Song){renderedArtKey=null;UpdatePlayer();}
   bool fallback=path==null&&edit.Song!=null&&MediaDetails.Cover(edit.Song)==null;
   Notice(fallback?"已移除自选封面，暂无原图，显示音符。":path==null?"已恢复原封面":"封面已更换");
   return true;
  }

  bool choosingCover;
  async void SelectCover(CoverEdit edit){
   if(choosingCover || closing || !edit.Valid(library))return;
   var dialog=new OpenFileDialog{Title=edit.Song==null?"选择歌单封面":"选择歌曲封面",
    Filter="封面图片|*.png;*.jpg;*.jpeg;*.bmp",CheckFileExists=true,DereferenceLinks=false};
   choosingCover=true;
   try{
    if(dialog.ShowDialog(window)!=true || closing || !edit.Valid(library))return;
    string source=dialog.FileName;
    using(var staged=await Task.Run(()=>PrepareCover(source,edit.Song==null)))
     CommitCover(edit,staged.Destination,staged);
   }catch(Exception ex){
    if(!(ex is IOException || ex is InvalidDataException || ex is UnauthorizedAccessException ||
         ex is ArgumentException || ex is FormatException || ex is InvalidOperationException ||
         ex is NotSupportedException || ex is OverflowException || ex is System.Runtime.InteropServices.COMException))throw;
    if(!closing)Notice("无法保存这张封面。请选择本地 PNG、JPEG 或 BMP 图片，最大 32 MB、单边 8192 像素、共 1600 万像素。");
   }finally{choosingCover=false;}
  }

  void CoverMenu(ContextMenu menu,CoverEdit edit){
   if(edit==null)return;
   AddMenu(menu,"更换封面",()=>SelectCover(edit));
   if(!string.IsNullOrEmpty(edit.Old))AddMenu(menu,"恢复原封面",()=>CommitCover(edit,null));
  }
 }
}

