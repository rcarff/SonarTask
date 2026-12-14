using System;
using System.Collections.Generic;
using SonarTask.Services;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace SonarTask.UI
{
    /// <summary>
    /// Makes Markdown <c>[text](url)</c> links inside one legacy uGUI <see cref="Text"/> clickable.
    /// The renderer records each link's character range twice: in the raw rich-text string and in the
    /// visible (tag-stripped) string, because the legacy TextGenerator's character list has used either
    /// indexing depending on the Unity version. Whichever matches the generator's character count is used.
    /// On WebGL the URL is "armed" on pointer-down and opened by a one-shot DOM pointerup/click listener,
    /// so window.open runs inside a real browser gesture and is not stopped by popup blockers.
    /// </summary>
    [RequireComponent(typeof(Text))]
    public sealed class MarkdownLinks : MonoBehaviour, IPointerDownHandler, IPointerClickHandler
    {
        public struct Link { public int RawStart, RawEnd, VisibleStart, VisibleEnd; public string Url; }

        public readonly List<Link> Links = new List<Link>();
        public int VisibleLength;
        public event Action<string> LinkOpened;

        Text text;
        string armedUrl;

        void Awake() { text = GetComponent<Text>(); text.raycastTarget = true; }

        public void OnPointerDown(PointerEventData eventData)
        {
            armedUrl = LinkAt(eventData);
            if (armedUrl != null) WebBrowserBridge.ArmOpenUrl(armedUrl);
        }

        public void OnPointerClick(PointerEventData eventData)
        {
            var url = LinkAt(eventData);
            if (url == null || url != armedUrl) { armedUrl = null; return; }
            armedUrl = null;
            WebBrowserBridge.FireArmedUrl(url);
            LinkOpened?.Invoke(url);
        }

        string LinkAt(PointerEventData e)
        {
            if (Links.Count == 0 || !text) return null;
            if (!RectTransformUtility.ScreenPointToLocalPointInRectangle(text.rectTransform, e.position, e.pressEventCamera, out var local)) return null;
            var gen = text.cachedTextGenerator;
            if (gen == null || gen.characterCount == 0) return null;
            float ppu = text.pixelsPerUnit;
            var p = local * ppu;
            var lines = gen.lines; var chars = gen.characters;
            int lineIndex = -1;
            for (int i = 0; i < lines.Count; i++)
            {
                float top = lines[i].topY, bottom = lines[i].topY - lines[i].height;
                if (p.y <= top && p.y >= bottom) { lineIndex = i; break; }
            }
            if (lineIndex < 0) return null;
            int start = lines[lineIndex].startCharIdx;
            int end = lineIndex + 1 < lines.Count ? lines[lineIndex + 1].startCharIdx : chars.Count;
            int hit = -1;
            for (int i = start; i < end && i < chars.Count; i++)
            {
                var c = chars[i];
                if (c.charWidth <= 0f) continue;
                if (p.x >= c.cursorPos.x && p.x < c.cursorPos.x + c.charWidth) { hit = i; break; }
            }
            if (hit < 0) return null;
            // Generator characters include tags when the count tracks the raw string; otherwise they are visible-only.
            bool raw = Mathf.Abs(chars.Count - text.text.Length) <= Mathf.Abs(chars.Count - VisibleLength) && text.text.Length != VisibleLength;
            foreach (var l in Links)
            {
                int s = raw ? l.RawStart : l.VisibleStart, en = raw ? l.RawEnd : l.VisibleEnd;
                if (hit >= s && hit < en) return l.Url;
            }
            return null;
        }
    }
}
