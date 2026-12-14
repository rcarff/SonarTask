using System;
using SonarTask.Services;
using UnityEngine;
using UnityEngine.UI;

namespace SonarTask.UI {
/// <summary>
/// External-study end screen used when the study has a Debriefing Message. Renders Markdown (debriefing, then
/// optional results, then the completion code) in a scrolling panel. Media and links in the debriefing resolve
/// from the shared Common Resources library, because the participant no longer has an assigned package.
/// "Copy Code" copies without closing; the primary button returns to the provider or closes the panel.
/// </summary>
public sealed class CompletionOverlay : MonoBehaviour {
 public static CompletionOverlay Show(Transform parent,string title,string markdown,string completionCode,string completionUrl,bool testMode){
  var shade=UIFactory.Panel("CompletionShade",parent,new Color(0,0,0,.8f));var r=shade.rectTransform;r.anchorMin=Vector2.zero;r.anchorMax=Vector2.one;r.offsetMin=r.offsetMax=Vector2.zero;shade.transform.SetAsLastSibling();
  var overlay=shade.gameObject.AddComponent<CompletionOverlay>();
  var box=UIFactory.Rect("CompletionOverlay",shade.transform,new Vector2(.12f,.08f),new Vector2(.88f,.92f),Vector2.zero,Vector2.zero);var bg=UIFactory.Panel("BG",box);bg.rectTransform.anchorMin=Vector2.zero;bg.rectTransform.anchorMax=Vector2.one;bg.rectTransform.offsetMin=bg.rectTransform.offsetMax=Vector2.zero;bg.gameObject.AddComponent<LayoutElement>().ignoreLayout=true;UIFactory.VLayout(box,8,16);
  UIFactory.Size(UIFactory.Text(title,box,27,TextAnchor.MiddleCenter),48);
  var scroll=UIFactory.GO("Scroll",box);UIFactory.Size(scroll.transform as RectTransform,300,-1,1);var sr=scroll.AddComponent<ScrollRect>();
  var vp=UIFactory.Panel("Viewport",scroll.transform,new Color(.035f,.045f,.055f,1));vp.rectTransform.anchorMin=Vector2.zero;vp.rectTransform.anchorMax=Vector2.one;vp.rectTransform.offsetMin=vp.rectTransform.offsetMax=Vector2.zero;vp.gameObject.AddComponent<Mask>().showMaskGraphic=false;
  var content=UIFactory.GO("Content",vp.transform);var cr=(RectTransform)content.transform;cr.anchorMin=new Vector2(0,1);cr.anchorMax=Vector2.one;cr.pivot=new Vector2(.5f,1);cr.sizeDelta=Vector2.zero;content.AddComponent<ContentSizeFitter>().verticalFit=ContentSizeFitter.FitMode.PreferredSize;sr.viewport=vp.rectTransform;sr.content=cr;UIFactory.VerticalScroll(sr);
  content.AddComponent<MarkdownRenderer>().Render(null,markdown);
  var row=UIFactory.GO("Buttons",box);UIFactory.Size(row.transform as RectTransform,52);var h=UIFactory.HLayout(row.transform,12,0);h.childAlignment=TextAnchor.MiddleCenter;h.childForceExpandHeight=false;
  if(!string.IsNullOrEmpty(completionCode)){Button copy=null;copy=UIFactory.Button("Copy Code",row.transform,()=>{WebBrowserBridge.CopyText(completionCode);var t=copy.GetComponentInChildren<Text>();if(t)t.text="Code Copied";});UIFactory.Size(copy,48,170);}
  bool hasUrl=!string.IsNullOrWhiteSpace(completionUrl);
  var primary=UIFactory.Button(hasUrl?"Complete Study":"OK",row.transform,()=>{if(hasUrl)ExternalStudyService.CompleteStudy(parent,completionUrl,testMode);else Destroy(shade.gameObject);});UIFactory.Size(primary,48,170);
  return overlay;
 }

 /// <summary>Debriefing Markdown, then optional results Markdown, then the completion code block and the closing line.</summary>
 public static string BuildMarkdown(string debriefing,string resultsMarkdown,string completionCode,string completionUrl,bool testMode){
  var sb=new System.Text.StringBuilder();
  sb.Append((debriefing??"").Replace("\r\n","\n").TrimEnd());
  if(!string.IsNullOrWhiteSpace(resultsMarkdown))sb.Append("\n\n---\n\n").Append(resultsMarkdown.Trim());
  if(!string.IsNullOrEmpty(completionCode))sb.Append("\n\n---\n\n## Completion Code\n\n**<size=28>").Append(completionCode).Append("</size>**\n\nPlease write it down or press Copy Code before continuing.");
  sb.Append("\n\n").Append(ExternalStudyService.CompletionClosingLine(completionUrl,testMode,true));
  return sb.ToString();
 }
}
}
