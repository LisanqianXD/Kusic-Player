using System;
using System.Windows.Controls;
using System.Windows.Threading;

namespace Kusic {
 public partial class Client {
  sealed class NativeTimelineChange {
   public Track Track;
   public Uri Source;
   public double Target;
   public DateTime BeganUtc;
   public bool Scheduled,DecoderStarted;
  }

  readonly DispatcherTimer nativeTimelineTimer=new DispatcherTimer(DispatcherPriority.Background){
   Interval=TimeSpan.FromMilliseconds(50)
  };
  PointSlider nativeScrubSlider;
  NativeTimelineChange nativeSeek,nativeStartup;
  bool NativeTimelineHeld {get{return nativeScrubSlider!=null||nativeSeek!=null||nativeStartup!=null;}}

  void InitializeNativeTimeline() {
   nativeTimelineTimer.Tick+=delegate {
                if(closing || (!playing && !NativeTimelineHeld)){nativeTimelineTimer.Stop();return;}
    RenderNativeTimeline();
   };
   foreach(var slider in PlaybackSliders())AttachNativeTimelineSlider(slider);
  }

  void AttachNativeTimelineSlider(PointSlider slider) {
   slider.PointerStarted+=delegate{BeginNativeScrub(slider);};
   slider.PointerCommitted+=delegate{CommitNativeScrub(slider);};
   slider.PointerCanceled+=delegate{CancelNativeScrub(slider);};
   slider.ValueChanged+=delegate {
    if(updating||!CanRenderNativeTimeline())return;
    if(nativeScrubSlider==slider){
     Get<TextBlock>("ElapsedText").Text=Clock(slider.Value);
    }else if(!slider.PointerDragging&&!NativeTimelineHeld){
     SeekNativePlayback(slider.Value);
     RenderNativeTimeline();
    }
   };
  }

  bool CanRenderNativeTimeline() {
   return ready&&current!=null&&player.NaturalDuration.HasTimeSpan;
  }

  void BeginNativeScrub(PointSlider slider) {
   if(!CanRenderNativeTimeline())return;
   nativeScrubSlider=slider;
   nativeStartup=null;
   nativeSeek=null;
   ApplyNativeOutput();
   player.Pause();
   nativeTimelineTimer.Start();
  }

  void CommitNativeScrub(PointSlider slider) {
   if(nativeScrubSlider!=slider)return;
   nativeScrubSlider=null;
   if(!CanRenderNativeTimeline()){ApplyNativeOutput();return;}
   double duration=player.NaturalDuration.TimeSpan.TotalSeconds;
   double target=Math.Max(0,Math.Min(slider.Value,duration-.12));
   var seek=new NativeTimelineChange {
    Track=current,Source=player.Source,Target=target,BeganUtc=DateTime.UtcNow
   };
   nativeSeek=seek;
   ApplyNativeOutput();
   SeekNativePlayback(target);
   RenderNativeTimeline();
   if(playing)player.Play();
  }

  void CancelNativeScrub(PointSlider slider) {
   if(nativeScrubSlider!=slider)return;
   nativeScrubSlider=null;
   if(CanRenderNativeTimeline())StartNativeAfterPaint(player.Position.TotalSeconds);
   else ApplyNativeOutput();
  }

  void ResetNativeTimeline() {
   nativeScrubSlider=null;
   nativeSeek=null;
   nativeStartup=null;
   nativeTimelineTimer.Stop();
  }

  void StartNativeAtPreparedPosition(double position) {
   if(closing||!CanRenderNativeTimeline()||player.Source==null||double.IsNaN(position)||double.IsInfinity(position))return;
   double duration=player.NaturalDuration.TimeSpan.TotalSeconds;
   double target=Math.Max(0,Math.Min(position,duration-.12));
   StartNativeAfterPaint(target,true);
  }

  void StartNativeAfterPaint(double position,bool preparePosition=false) {
   var start=new NativeTimelineChange{Track=current,Source=player.Source,Target=position};
   nativeStartup=start;
   ApplyNativeOutput();
   if(preparePosition){
    player.Pause();
    SeekNativePlayback(position);
   }
   RenderNativeTimeline();
   nativeTimelineTimer.Start();
   window.Dispatcher.BeginInvoke(DispatcherPriority.Background,new Action(delegate {
    if(nativeStartup!=start)return;
    if(!SameNativeTimeline(start)||!playing){
     nativeStartup=null;
     ApplyNativeOutput();
     return;
    }
    if(preparePosition){
     // The paused decoder is already at the rendered position. Restore gain before playback begins.
     nativeStartup=null;
     PlayNative();
     return;
    }
    // Keep gain gated until the native clock advances and the UI paints that sample.
    start.DecoderStarted=true;
    start.BeganUtc=DateTime.UtcNow;
    player.Play();
   }));
  }

  bool SameNativeTimeline(NativeTimelineChange operation) {
   return !closing&&CanRenderNativeTimeline()&&current==operation.Track&&player.Source==operation.Source;
  }

  void RenderNativeTimeline() {
   if(!CanRenderNativeTimeline())return;
   double position=player.Position.TotalSeconds;
   double duration=player.NaturalDuration.TimeSpan.TotalSeconds;
   var seek=nativeSeek;
   var start=nativeStartup;
   bool clockStarted=start!=null&&start.DecoderStarted&&position>start.Target+.015;
   bool waiting=seek!=null&&!NativeSeekAtTarget(seek,position)&&
    (DateTime.UtcNow-seek.BeganUtc).TotalSeconds<1.5;
   if(start!=null&&!clockStarted)position=start.Target;
   else if(waiting)position=seek.Target;
   updating=true;
   try {
    foreach(var slider in PlaybackSliders()){
     slider.Maximum=Math.Max(1,duration);
     if(!slider.PointerDragging)slider.Value=position;
    }
    if(nativeScrubSlider==null)Get<TextBlock>("ElapsedText").Text=Clock(position);
    Get<TextBlock>("DurationText").Text=Clock(duration);
    UpdateLyricPosition(position);
   }finally{updating=false;}
   if(start!=null&&start.DecoderStarted)SettleNativeStartup(start,clockStarted);
   if(seek!=null)SettleNativeSeek(seek,player.Position.TotalSeconds);
  }

  void SettleNativeStartup(NativeTimelineChange start,bool clockStarted) {
   if(start.Scheduled||!SameNativeTimeline(start))return;
   if(playing&&!clockStarted){
    if((DateTime.UtcNow-start.BeganUtc).TotalSeconds<2)return;
    player.Pause();
    playing=wanted=false;
    UpdatePlayer();
   }
   start.Scheduled=true;
   window.Dispatcher.BeginInvoke(DispatcherPriority.Background,new Action(delegate {
    if(nativeStartup!=start)return;
    nativeStartup=null;
    if(SameNativeTimeline(start))ApplyNativeOutput();
   }));
  }

  void SettleNativeSeek(NativeTimelineChange seek,double position) {
   if(seek.Scheduled||!SameNativeTimeline(seek))return;
   bool reached=NativeSeekAtTarget(seek,position);
   if(!reached&&(DateTime.UtcNow-seek.BeganUtc).TotalSeconds<1.5)return;
   if(!reached&&playing){
    player.Pause();
    playing=wanted=false;
   }
   seek.Scheduled=true;
   window.Dispatcher.BeginInvoke(DispatcherPriority.Background,new Action(delegate {
    if(nativeSeek!=seek)return;
    nativeSeek=null;
    if(!SameNativeTimeline(seek))return;
    ApplyNativeOutput();
    RenderNativeTimeline();
    UpdatePlayer();Save();
   }));
  }

  bool NativeSeekAtTarget(NativeTimelineChange seek,double position) {
   double difference=position-seek.Target;
   if(!playing)return Math.Abs(difference)<=.1;
   double elapsed=(DateTime.UtcNow-seek.BeganUtc).TotalSeconds;
   return elapsed>=.07&&difference>=.04&&difference<=elapsed+.2;
  }
 }
}