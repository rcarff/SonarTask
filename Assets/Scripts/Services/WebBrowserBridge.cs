using System;
using System.Runtime.InteropServices;
using UnityEngine;

namespace SonarTask.Services {
public static class WebBrowserBridge {
#if UNITY_WEBGL && !UNITY_EDITOR
 [DllImport("__Internal")] static extern void SonarOpenUrl(string url);
 [DllImport("__Internal")] static extern void SonarNavigateUrl(string url);
 [DllImport("__Internal")] static extern void SonarPickFile(string go,string method,string url,string accept,int maxBytes,string label);
 [DllImport("__Internal")] static extern void SonarPickZip(string go,string method);
 [DllImport("__Internal")] static extern void SonarCopyText(string text);
 [DllImport("__Internal")] static extern void SonarDownloadUrl(string url,string fileName);
 [DllImport("__Internal")] static extern void SonarAudioPreviewPlay(string go,string method,string url,string key);
 [DllImport("__Internal")] static extern void SonarAudioPreviewPause();
 [DllImport("__Internal")] static extern void SonarAudioPreviewStop();
 [DllImport("__Internal")] static extern void SonarArmOpenUrl(string url);
 [DllImport("__Internal")] static extern void SonarFireArmedUrl(string url);
 [DllImport("__Internal")] static extern void SonarDownloadText(string name,string mime,string data);
 [DllImport("__Internal")] static extern void SonarPickTextFile(string go,string method,string accept,int maxBytes);
 [DllImport("__Internal")] static extern void SonarPickFileToLocal(string go,string method,string key,string accept,int maxBytes);
 [DllImport("__Internal")] static extern void SonarLocalFileRemove(string key);
 [DllImport("__Internal")] static extern void SonarLocalFileDownload(string key,string name);
 [DllImport("__Internal")] static extern void SonarShowConsent(string go,string method,string title,string src,string download,string name,string localKey);
#endif
 // Link opening for Markdown: arm on pointer-down, fire on click. Web opens inside the DOM gesture (popup-safe).
 public static void ArmOpenUrl(string url){
#if UNITY_WEBGL && !UNITY_EDITOR
  SonarArmOpenUrl(url);
#endif
 }
 public static void FireArmedUrl(string url){
#if UNITY_WEBGL && !UNITY_EDITOR
  SonarFireArmedUrl(url);
#else
  Application.OpenURL(url);
#endif
 }
 public static void DownloadText(string fileName,string mime,string data){
#if UNITY_WEBGL && !UNITY_EDITOR
  SonarDownloadText(fileName,mime,data??"");
#else
  Debug.LogWarning("Text download is Web-only in runtime.");
#endif
 }
 // receiver.method gets "OK|fileName|text" or "ERR|message".
 public static void PickTextFile(GameObject receiver,string method,string accept,int maxBytes){
#if UNITY_WEBGL && !UNITY_EDITOR
  SonarPickTextFile(receiver.name,method,accept,maxBytes);
#else
  receiver.SendMessage(method,"ERR|Text file upload is available only in the Web build.",SendMessageOptions.DontRequireReceiver);
#endif
 }
 // Local web development: stores the chosen file in browser localStorage. receiver.method gets "OK|fileName|size" or "ERR|message".
 public static void PickFileToLocal(GameObject receiver,string method,string key,string accept,int maxBytes){
#if UNITY_WEBGL && !UNITY_EDITOR
  SonarPickFileToLocal(receiver.name,method,key,accept,maxBytes);
#else
  receiver.SendMessage(method,"ERR|Local file storage is available only in the Web build.",SendMessageOptions.DontRequireReceiver);
#endif
 }
 public static void LocalFileRemove(string key){
#if UNITY_WEBGL && !UNITY_EDITOR
  SonarLocalFileRemove(key);
#endif
 }
 public static void LocalFileDownload(string key,string name){
#if UNITY_WEBGL && !UNITY_EDITOR
  SonarLocalFileDownload(key,name);
#endif
 }
 // Full-window HTML consent overlay with the browser's PDF viewer; receiver.method gets "CONSENT" when accepted.
 public static void ShowConsent(GameObject receiver,string method,string title,string src,string download,string name,string localKey){
#if UNITY_WEBGL && !UNITY_EDITOR
  SonarShowConsent(receiver.name,method,title??"",src??"",download??"",name??"",localKey??"");
#else
  Debug.LogWarning("Consent form display is Web-only in runtime; treating as accepted.");
  receiver.SendMessage(method,"CONSENT",SendMessageOptions.DontRequireReceiver);
#endif
 }
 // Downloads a same-origin URL as a file (the server's Content-Disposition name wins when fileName is empty).
 public static void DownloadUrl(string url,string fileName=""){
#if UNITY_WEBGL && !UNITY_EDITOR
  SonarDownloadUrl(url,fileName ?? "");
#else
  Application.OpenURL(url);
#endif
 }
 // Browser-side audio preview. receiver.method gets "PLAYING|key", "PAUSED|key", "ENDED|key" or "ERR|key|message".
 // Playing again with the same key resumes from the paused position; a different key stops the previous sound.
 public static void AudioPreviewPlay(GameObject receiver,string method,string url,string key){
#if UNITY_WEBGL && !UNITY_EDITOR
  SonarAudioPreviewPlay(receiver.name,method,url,key);
#else
  Debug.LogWarning("Audio preview is Web-only in runtime.");
  receiver.SendMessage(method,"ERR|"+key+"|Audio preview is available only in the Web build.",SendMessageOptions.DontRequireReceiver);
#endif
 }
 public static void AudioPreviewPause(){
#if UNITY_WEBGL && !UNITY_EDITOR
  SonarAudioPreviewPause();
#endif
 }
 public static void AudioPreviewStop(){
#if UNITY_WEBGL && !UNITY_EDITOR
  SonarAudioPreviewStop();
#endif
 }
 public static void OpenUrl(string url){
#if UNITY_WEBGL && !UNITY_EDITOR
  SonarOpenUrl(url);
#else
  Application.OpenURL(url);
#endif
 }
 public static void NavigateUrl(string url){
#if UNITY_WEBGL && !UNITY_EDITOR
  SonarNavigateUrl(url);
#else
  Application.OpenURL(url);
#endif
 }
 public static void CopyText(string text){
#if UNITY_WEBGL && !UNITY_EDITOR
  SonarCopyText(text ?? "");
#else
  GUIUtility.systemCopyBuffer = text ?? "";
#endif
 }
 public static void PickFile(GameObject receiver,string method,string url,string accept,int maxBytes,string label){
#if UNITY_WEBGL && !UNITY_EDITOR
  SonarPickFile(receiver.name,method,url,accept,maxBytes,label);
#else
  Debug.LogWarning("File picker is Web-only in runtime.");
#endif
 }
 public static void PickZip(GameObject receiver,string method){
#if UNITY_WEBGL && !UNITY_EDITOR
  SonarPickZip(receiver.name,method);
#else
  Debug.LogWarning("ZIP picker is Web-only in runtime; use server filesystem or Web settings.");
#endif
 }
}
}
