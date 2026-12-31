using System;
using System.Windows.Controls;

namespace Kusic {
 public partial class Client {
  readonly string[] volumeControls = { "InlineVolumeSlider", "LargeVolume" };
  bool reflectingVolume;

  static double Level(double value) {
   if (double.IsNaN(value) || double.IsInfinity(value)) return 0;
   return Math.Round(Math.Max(0, Math.Min(1, value)) * 100, MidpointRounding.AwayFromZero) / 100;
  }

  void InitializeAudioOutput() {
   foreach (string name in volumeControls) {
    var slider = Get<PointSlider>(name);
    slider.ValueChanged += delegate { if (!reflectingVolume) SetOutputVolume(slider.Value); };
    slider.PointerCommitted += delegate { Save(); };
    slider.PreviewKeyUp += delegate { Save(); };
   }
   foreach (string name in new[] { "MuteButton", "LargeMute" })
    Get<Button>(name).Click += delegate { ToggleMute(); };
   SetOutputVolume(library.Volume);
  }

  void SetOutputVolume(double value) {
   double level = Level(value);
   if (level > 0) library.VolumeBeforeMute = level;
   library.Volume = level;
   ApplyNativeOutput();
   reflectingVolume = true;
   try {
    foreach (string name in volumeControls) Get<PointSlider>(name).Value = level;
   } finally { reflectingVolume = false; }
   UpdateVolumeRefined();
  }

  void ToggleMute() {
   double previous = Level(library.VolumeBeforeMute);
   SetOutputVolume(library.Volume > 0 ? 0 : previous > 0 ? previous : .6);
   Save();
  }
  void ApplyNativeOutput() {
   bool silent = library.Volume == 0 || NativeTimelineHeld;
   if (silent) player.IsMuted = true;
   player.Volume = library.Volume;
   if (!silent) player.IsMuted = false;
  }

  void OpenNativeFile(string path) {
   // MediaPlayer.Close resets both gain and mute. Restore them on each new decoder.
            ApplyNativeOutput();
   player.Open(new Uri(path, UriKind.Absolute));
  }

  void PlayNative() {
   if (nativeScrubSlider!=null ||
       nativeStartup!=null&&!nativeStartup.DecoderStarted) return;
   ApplyNativeOutput();
   player.Play();
            nativeTimelineTimer.Start();
  }
        void UpdateVolumeRefined(){
            foreach(string name in new[]{"MuteButton","LargeMute"}){
                var button=Get<Button>(name);
                button.Content=FluentIcons.Create(library.Volume>0?"volume":"mute","#68636D",20);
                var label=library.Volume>0?"静音":"恢复音量";
                button.ToolTip=label;
                System.Windows.Automation.AutomationProperties.SetName(button,label);
            }
        }
    }
}