using System;
using System.IO;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Media.Imaging;

namespace Kusic {
 public partial class Client {
  static string CoverFixture(byte blue,string ext){
   string name="cover-check-"+Guid.NewGuid().ToString("N")+ext;
   string file=DesktopPaths.SelectedFile(Path.Combine(AppDomain.CurrentDomain.BaseDirectory,name));
   var pixels=new byte[96*54*4];
   for(int i=0;i<pixels.Length;i+=4){pixels[i]=blue;pixels[i+1]=83;pixels[i+2]=154;pixels[i+3]=255;}
   BitmapEncoder encoder;
   if(ext==".jpg")encoder=new JpegBitmapEncoder();
   else if(ext==".bmp")encoder=new BmpBitmapEncoder();
   else encoder=new PngBitmapEncoder();
   encoder.Frames.Add(BitmapFrame.Create(BitmapSource.Create(96,54,96,96,PixelFormats.Bgra32,null,pixels,96*4)));
   using(var output=File.Open(file,FileMode.CreateNew,FileAccess.Write))encoder.Save(output);
   return file;
  }

  // Earlier checks need images which are already in the library.
  static string WriteCustomCover(string source,bool playlist){
   using(var staged=PrepareCover(source,playlist)){
    staged.Publish();return staged.Destination;
   }
  }

  static bool CoverRejected(string source){
   try{WriteCustomCover(source,false);return false;}
   catch(Exception e){
    if(e is InvalidDataException || e is IOException || e is FormatException || e is ArgumentException ||
       e is NotSupportedException || e is InvalidOperationException || e is System.Runtime.InteropServices.COMException)return true;
    throw;
   }
  }

  static bool HasCoverImage(FrameworkElement tile){
   var grid=tile as System.Windows.Controls.Primitives.UniformGrid;
   if(grid!=null)return grid.Children.Count==1 && HasCoverImage(grid.Children[0] as FrameworkElement);
   var art=tile as Border;
   return art!=null && art.Background is ImageBrush && ((ImageBrush)art.Background).ImageSource is BitmapSource;
  }

  static MenuItem CoverItem(ContextMenu menu,string title){
   return menu.Items.OfType<MenuItem>().SingleOrDefault(i=>string.Equals(i.Header as string,title,StringComparison.Ordinal));
  }

  void ExerciseCovers(Track track){
   string theme=library.ThemeMode,screen=section;
   var target=library.Playlists[0];
   var list=LocalPlaylistDetail(target);
   var songMenu=SongRowMenu(track);
   Assert(CoverItem(songMenu,"更换封面")!=null && CoverItem(songMenu,"恢复原封面")==null,"cover-song-entry");
   var card=HomeCard(list,false);
   Assert(CoverItem(card.ContextMenu,"更换封面")!=null && CoverItem(card.ContextMenu,"恢复原封面")==null,"cover-card-entry");
   string a=CoverFixture(26,".png"),b=CoverFixture(210,".png");
   string first=WriteCustomCover(a,false),second=WriteCustomCover(b,false);
   Assert(DesktopPaths.Pack(first).StartsWith("covers/") && first!=a && first!=second &&
    File.ReadAllBytes(a).SequenceEqual(File.ReadAllBytes(first)) && WriteCustomCover(a,false)==first,"cover-original-copy");
   var full=CoverBitmap(first,900);
   Assert(full.IsFrozen && full.PixelWidth==96 && full.PixelHeight==54,"cover-original-shape");
   foreach(string ext in new[]{".jpg",".bmp"}){
    string sample=CoverFixture(92,ext);
    var copied=WriteCustomCover(sample,false);
    Assert(CoverBitmap(copied,44).PixelHeight>0 && File.ReadAllBytes(sample).SequenceEqual(File.ReadAllBytes(copied)),"cover-decode-"+ext.Substring(1));
   }
   Assert(!CoverSizeAllowed(0,1) && !CoverSizeAllowed(8193,1) && !CoverSizeAllowed(5000,5000) &&
    CoverSizeAllowed(4096,4096),"cover-size-guard");
   Assert(CommitCover(new CoverEdit(library,track),first) && MediaDetails.Cover(track)==first,"cover-change-song");
   Assert(HasCoverImage(TrackArtwork(track,44)) && HasCoverImage(HomeArt(list,216)),"cover-tile-and-default-collage");
   if(current==track)Assert(HasCoverImage(Get<Border>("DockCoverArt").Child as FrameworkElement) &&
    HasCoverImage(Get<Border>("LargeArt").Child as FrameworkElement),"cover-dock-and-player");
   var stale=new CoverEdit(library,track);
   using(var occupied=File.Open(statePath,FileMode.Open,FileAccess.Read,FileShare.None)){
    Assert(!CommitCover(stale,second) && track.CustomCoverPath==first && unsaved,"cover-occupied-prior-kept");
   }
   Assert(LibraryStore.Read(statePath).Tracks.Single(t=>t.Id==track.Id).CustomCoverPath==first,"cover-prior-on-disk");
   Assert(CommitCover(new CoverEdit(library,track),second) && !unsaved && track.CustomCoverPath==second,"cover-retry");
   Assert(!CommitCover(stale,null) && track.CustomCoverPath==second && File.Exists(first),"cover-reject-late-song");
   Assert(!new CoverEdit(library,new Track{Id=track.Id,Source="local"}).Valid(library) &&
    !new CoverEdit(library,track).Valid(new Library()),"cover-other-owner");

   string broken=DesktopPaths.SelectedFile(a+".png");
   using(var output=File.Open(broken,FileMode.CreateNew,FileAccess.Write)){
    output.Write(new byte[]{137,80,78,71,13,10,26,10},0,8);
   }
   string fake=DesktopPaths.SelectedFile(a+".jpg");
   File.Copy(a,fake);
   Assert(CoverRejected(broken) && CoverRejected(fake) && CoverRejected("missing.png") &&
    CoverRejected(Path.Combine(Path.GetDirectoryName(a),"..",Path.GetFileName(a))) &&
    track.CustomCoverPath==second,"cover-invalid-unchanged");
   bool outside=false;
   try{CommitCover(new CoverEdit(library,track),a);}catch(InvalidDataException){outside=true;}
   Assert(outside && track.CustomCoverPath==second,"cover-external-binding-refused");
   var restore=CoverItem(SongRowMenu(track),"恢复原封面");
   Assert(restore!=null,"cover-song-reset-entry");
   restore.RaiseEvent(new RoutedEventArgs(MenuItem.ClickEvent));
   Assert(track.CustomCoverPath==null && File.Exists(second),"cover-song-reset");
   Assert(CommitCover(new CoverEdit(library,track),second),"cover-song-reselect");
   string personal=WriteCustomCover(a,true),replacement=WriteCustomCover(b,true);
   Assert(DesktopPaths.Pack(personal).StartsWith("playlist-covers/") && personal!=first &&
    CommitCover(PlaylistCoverEdit(list),personal) && HasCoverImage(HomeArt(list,216)),"cover-list-change");
   var obsolete=PlaylistCoverEdit(list);
   Assert(CommitCover(PlaylistCoverEdit(list),replacement) && !CommitCover(obsolete,null) &&
    PersonalCoverPath(library,target.Id)==replacement && track.CustomCoverPath==second,"cover-list-isolated");
   var fromCard=CoverItem(HomeCard(list,true).ContextMenu,"恢复原封面");
   Assert(fromCard!=null,"cover-list-restore-entry");
   fromCard.RaiseEvent(new RoutedEventArgs(MenuItem.ClickEvent));
   Assert(PersonalCoverPath(library,target.Id)==null && HasCoverImage(HomeArt(list,216)) &&
    File.Exists(personal) && File.Exists(replacement),"cover-list-restore-collage");
   Assert(CommitCover(PlaylistCoverEdit(list),personal),"cover-list-reselect");
   var loaded=LibraryStore.Read(statePath);
   Assert(PersonalCoverPath(loaded,target.Id)==personal &&
    MediaDetails.Cover(loaded.Tracks.Single(t=>t.Id==track.Id))==second &&
    DesktopPaths.Unpack(DesktopPaths.Pack(second))==second && DesktopPaths.Unpack(DesktopPaths.Pack(personal))==personal,
    "cover-readback-relocatable");
   ExerciseStagedCover(track,a,first,second,list);
   ExerciseLegacyCover(track,first,second);
   HideNotice();Render();UpdatePlayer();Layout();
   Assert(view!=null && section==screen && library.ThemeMode==theme && !playing && player==null,"cover-stay-local");
  }

  void ExerciseStagedCover(Track track,string source,string oldImage,string selected,HomePlaylist list){
   var directory=Path.GetDirectoryName(selected);
   var original=File.ReadAllBytes(statePath);
   var backup=File.ReadAllBytes(statePath+".bak");
   var retained=File.ReadAllBytes(selected);
   var unshared=CoverFixture(96,".png");
   string final;
   using(var staged=PrepareCover(unshared,false)){
    final=staged.Destination;
    Assert(!File.Exists(final)&&Directory.GetFiles(directory,"*.part").Length==1,"stage-exclusive-only");
    using(var reader=File.Open(statePath,FileMode.Open,FileAccess.Read,FileShare.Read))
     Assert(!CommitCover(new CoverEdit(library,track),final,staged)&&!staged.Promoted&&track.CustomCoverPath==selected,"stage-occupied-rollback");
   }
   Assert(!File.Exists(final)&&Directory.GetFiles(directory,"*.part").Length==0,"stage-no-unused-copy");
   using(var sentinel=new FileStream(DesktopPaths.LocalFile(statePath+".pending"),FileMode.CreateNew,FileAccess.ReadWrite,
         FileShare.None,4096,FileOptions.DeleteOnClose)){
    sentinel.WriteByte(42);
    using(var staged=PrepareCover(unshared,false))
     Assert(!CommitCover(new CoverEdit(library,track),final,staged)&&!staged.Promoted,"stage-pending-blocked");
    sentinel.Position=0;
    Assert(sentinel.ReadByte()==42&&!File.Exists(final)&&Directory.GetFiles(directory,"*.part").Length==0,"stage-pending-intact");
   }
   using(var staged=PrepareCover(source,false))
   using(var reader=File.Open(statePath,FileMode.Open,FileAccess.Read,FileShare.Read)){
    Assert(staged.Destination==oldImage&&!CommitCover(new CoverEdit(library,track),oldImage,staged),"stage-existing-rollback");
   }
   Assert(File.ReadAllBytes(oldImage).SequenceEqual(File.ReadAllBytes(source))&&File.ReadAllBytes(selected).SequenceEqual(retained),"stage-existing-preserved");
   using(var staged=PrepareCover(unshared,false)){
    closing=true;
    try{Assert(!CommitCover(new CoverEdit(library,track),final,staged),"stage-closing-blocked");}
    finally{closing=false;}
   }
   Assert(!File.Exists(final)&&Directory.GetFiles(directory,"*.part").Length==0&&File.Exists(unshared),"stage-close-original-preserved");
   using(var staged=PrepareCover(unshared,true)){
    var old=PersonalCoverPath(library,list.Id);
    using(var reader=File.Open(statePath,FileMode.Open,FileAccess.Read,FileShare.Read))
     Assert(!CommitCover(PlaylistCoverEdit(list),staged.Destination,staged)&&PersonalCoverPath(library,list.Id)==old&&
       !File.Exists(staged.Destination)&&File.Exists(old),"stage-list-rollback");
   }
   Assert(File.ReadAllBytes(statePath).SequenceEqual(original)&&File.ReadAllBytes(statePath+".bak").SequenceEqual(backup),"stage-no-rotation");
   using(var staged=PrepareCover(unshared,false)){
    Assert(CommitCover(new CoverEdit(library,track),final,staged)&&staged.Promoted,"stage-release-retry");
   }
   Assert(File.ReadAllBytes(final).SequenceEqual(File.ReadAllBytes(unshared))&&LibraryStore.Read(statePath).Tracks.Single().CustomCoverPath==final,"stage-promoted-readable");
   Assert(CommitCover(new CoverEdit(library,track),selected)&&File.Exists(final),"stage-previous-retained");
  }

  void ExerciseLegacyCover(Track track,string oldImage,string replacement){
   var item=new Track{Id="legacy",Title="旧格式",Artist="样本",Source="local",FilePath=track.FilePath,
       CoverPath=oldImage,CoverSource="自选封面"};
   library.Tracks.Add(item);
   Assert(Save(),"legacy-seed");
   item=LibraryStore.Read(statePath).Tracks.Single(x=>x.Id=="legacy");
   library.Tracks[1]=item;
   Assert(CommitCover(new CoverEdit(library,item),replacement)&&CommitCover(new CoverEdit(library,item),null),"legacy-replace-and-restore");
   bool before=string.IsNullOrEmpty(item.CustomCoverPath);
   MediaDetails.Text(item);
   Console.WriteLine("LEGACY restore-empty="+before+" after-text-reclassified="+(item.CustomCoverPath==oldImage)+" reset-menu="+(CoverItem(SongRowMenu(item),"恢复原封面")!=null));
   Assert(before&&item.CustomCoverPath==null,"legacy-no-reclassify");
   Assert(MediaDetails.Cover(item)==null&&Get<TextBlock>("NoticeText").Text.Contains("暂无原图")&&
    CoverItem(SongRowMenu(item),"恢复原封面")==null,"legacy-note-no-reset");
   Assert(CommitCover(new CoverEdit(library,item),null)&&Save(),"legacy-repeat");
   var read=LibraryStore.Read(statePath).Tracks.Single(x=>x.Id=="legacy");
   MediaDetails.Text(read);
   Assert(read.CustomCoverPath==null&&read.CoverPath==null&&read.CoverSource==null,"legacy-reset-readback");
   item.CoverSource="自选封面";item.CoverPath=oldImage;item.MediaText=null;
   Assert(Save(),"legacy-second-seed");
   item=LibraryStore.Read(statePath).Tracks.Single(x=>x.Id=="legacy");library.Tracks[1]=item;
   Assert(item.CustomCoverPath==oldImage&&item.CoverPath==null&&item.MediaText==null,"legacy-read-before-lyrics");
   MediaDetails.Text(item);
   Assert(item.CustomCoverPath==oldImage&&CommitCover(new CoverEdit(library,item),replacement)
     &&CommitCover(new CoverEdit(library,item),null)&&MediaDetails.Cover(item)==null,"legacy-lyrics-first-reset");
   item.CoverSource="自选封面";item.CoverPath=oldImage;item.CustomCoverPath=replacement;
   Assert(Save(),"legacy-two-images");
   item=LibraryStore.Read(statePath).Tracks.Single(x=>x.Id=="legacy");library.Tracks[1]=item;
   Assert(item.CustomCoverPath==replacement&&item.CoverPath==oldImage&&item.CoverSource==null,"legacy-two-paths-preserved");
   Assert(CommitCover(new CoverEdit(library,item),null),"legacy-dual-reset");
   read=LibraryStore.Read(statePath).Tracks.Single(x=>x.Id=="legacy");
   MediaDetails.Text(read);
   Assert(read.CustomCoverPath==null&&read.CoverPath==oldImage&&File.Exists(oldImage)&&File.Exists(replacement)&&
    CoverItem(SongRowMenu(read),"恢复原封面")==null,"legacy-dual-fallback-stable");
   library.Tracks.Remove(item);
   Assert(Save(),"legacy-finish");
  }
 }
}
