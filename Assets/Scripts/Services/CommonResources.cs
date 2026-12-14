using System;
using System.IO;
namespace SonarTask.Services {
/// <summary>
/// Shared "Common Resources" library: a flat folder of sound, image and video files that any package's
/// experiment.json or Markdown can reference. A reference may use the "Resources/" prefix (or the legacy
/// "Sounds/" prefix, kept so FIXED36-43 packages still resolve). The package's own file always wins.
/// </summary>
public static class CommonResources {
 static readonly string[] Prefixes={"Resources/","Sounds/"};
 static readonly string[] AudioExt={".wav",".mp3"}, ImageExt={".png",".jpg",".jpeg"}, VideoExt={".mp4",".m4v",".webm",".mov"};
 public const string UploadAccept=".wav,.mp3,.png,.jpg,.jpeg,.mp4,.m4v,.webm,.mov";
 public static string Normalize(string name) {
  name=(name??"").Replace('\\','/');
  foreach(var p in Prefixes) if(name.StartsWith(p,StringComparison.OrdinalIgnoreCase)){name=name.Substring(p.Length);break;}
  if(string.IsNullOrWhiteSpace(name)||name.Contains("..")||name.IndexOfAny("/\\<>:\"|?*".ToCharArray())>=0||name.IndexOfAny(Path.GetInvalidFileNameChars())>=0||name.Trim()!=name||name.EndsWith(".")||Array.Exists(name.ToCharArray(),char.IsControl))throw new ArgumentException("Common resources require a flat file name.");
  return name;
 }
 /// <summary>Normalize without throwing; null when the reference cannot name a common resource.</summary>
 public static string TryNormalize(string name){try{return Normalize(name);}catch(ArgumentException){return null;}}
 static bool Has(string name,string[] ext)=>Array.Exists(ext,e=>string.Equals(Path.GetExtension(name??""),e,StringComparison.OrdinalIgnoreCase));
 public static bool IsAudio(string name)=>Has(name,AudioExt);
 public static bool IsImage(string name)=>Has(name,ImageExt);
 public static bool IsVideo(string name)=>Has(name,VideoExt);
 public static bool IsAllowed(string name)=>IsAudio(name)||IsImage(name)||IsVideo(name);
}
}
