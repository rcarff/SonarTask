mergeInto(LibraryManager.library, {
  SonarInstallAudioUnlock: function() {
    if (typeof window === 'undefined' || window.__sonarAudioUnlockInstalled) return;
    window.__sonarAudioUnlockInstalled = true;

    var getContext = function() {
      try {
        if (typeof WEBAudio !== 'undefined' && WEBAudio && WEBAudio.audioContext) return WEBAudio.audioContext;
        if (typeof Module !== 'undefined' && Module) {
          if (Module.audioContext) return Module.audioContext;
          if (Module['audioContext']) return Module['audioContext'];
        }
      } catch (e) {}
      return null;
    };

    var cleanup = function() {
      document.removeEventListener('pointerdown', unlock, true);
      document.removeEventListener('touchstart', unlock, true);
      document.removeEventListener('keydown', unlock, true);
      window.removeEventListener('mousedown', unlock, true);
    };

    var unlock = function() {
      try {
        var ctx = getContext();
        if (!ctx) return;
        if (ctx.state === 'running') { cleanup(); return; }
        if (ctx.state === 'suspended') {
          var result = ctx.resume();
          if (result && result.then) {
            result.then(function() { if (ctx.state === 'running') cleanup(); }).catch(function() {});
          } else if (ctx.state === 'running') cleanup();
        }
      } catch (e) {}
    };

    document.addEventListener('pointerdown', unlock, true);
    document.addEventListener('touchstart', unlock, true);
    document.addEventListener('keydown', unlock, true);
    window.addEventListener('mousedown', unlock, true);
  },
  SonarDownloadText: function(namePtr, mimePtr, dataPtr) {
    var name=UTF8ToString(namePtr), mime=UTF8ToString(mimePtr), data=UTF8ToString(dataPtr);
    var a=document.createElement('a'); a.href=URL.createObjectURL(new Blob([data],{type:mime})); a.download=name; a.click(); setTimeout(function(){URL.revokeObjectURL(a.href);},1000);
  },
  SonarOpenUrl: function(urlPtr) { window.open(UTF8ToString(urlPtr),'_blank'); },
  // Markdown links: Unity sees the click a frame after the browser does, which some popup blockers reject.
  // Arm the URL on Unity pointer-down; the next DOM pointerup/click (a real user gesture) opens it.
  // SonarFireArmedUrl covers a click whose DOM events were already delivered before Unity armed it.
  SonarArmOpenUrl: function(urlPtr) {
    var url = UTF8ToString(urlPtr);
    var st = window.__sonarArmedLink || (window.__sonarArmedLink = {});
    var clear = function() {
      if (st.handler) { document.removeEventListener('pointerup', st.handler, true); document.removeEventListener('click', st.handler, true); }
      if (st.timer) clearTimeout(st.timer);
      st.handler = null; st.timer = null; st.url = null;
    };
    clear();
    st.url = url;
    st.clear = clear;
    st.handler = function() { var u = st.url; clear(); if (u) window.open(u, '_blank', 'noopener'); };
    document.addEventListener('pointerup', st.handler, true);
    document.addEventListener('click', st.handler, true);
    st.timer = setTimeout(clear, 1500);
  },
  SonarFireArmedUrl: function(urlPtr) {
    var url = UTF8ToString(urlPtr), st = window.__sonarArmedLink;
    if (!st || st.url !== url) return;
    st.clear();
    window.open(url, '_blank', 'noopener');
  },
  // Reads a small text file chosen by the user and returns it: "OK|fileName|text" or "ERR|message".
  SonarPickTextFile: function(goPtr, methodPtr, acceptPtr, maxBytes) {
    var go = UTF8ToString(goPtr), method = UTF8ToString(methodPtr);
    var send = function(m) { try { SendMessage(go, method, m); } catch (e) {} };
    var i = document.createElement('input');
    i.type = 'file'; i.accept = UTF8ToString(acceptPtr); i.style.display = 'none';
    document.body.appendChild(i);
    i.onchange = function() {
      var f = i.files && i.files[0];
      try { i.remove(); } catch (e) {}
      if (!f) return;
      if (f.size > maxBytes) { send('ERR|The file is larger than ' + Math.round(maxBytes / 1024) + ' KB.'); return; }
      var r = new FileReader();
      r.onload = function() { send('OK|' + f.name.replace(/\|/g, '_') + '|' + (r.result || '')); };
      r.onerror = function() { send('ERR|The browser could not read the file.'); };
      r.readAsText(f);
    };
    i.click();
  },
  // Local web development only: stores a chosen file as a data URL in browser localStorage under key.
  // Replies "OK|fileName|size" or "ERR|message".
  SonarPickFileToLocal: function(goPtr, methodPtr, keyPtr, acceptPtr, maxBytes) {
    var go = UTF8ToString(goPtr), method = UTF8ToString(methodPtr), key = UTF8ToString(keyPtr);
    var send = function(m) { try { SendMessage(go, method, m); } catch (e) {} };
    var i = document.createElement('input');
    i.type = 'file'; i.accept = UTF8ToString(acceptPtr); i.style.display = 'none';
    document.body.appendChild(i);
    i.onchange = function() {
      var f = i.files && i.files[0];
      try { i.remove(); } catch (e) {}
      if (!f) return;
      if (f.size > maxBytes) { send('ERR|Local web test storage is limited to ' + Math.round(maxBytes / (1024 * 1024)) + ' MB.'); return; }
      var r = new FileReader();
      r.onload = function() {
        try { localStorage.setItem(key, r.result); send('OK|' + f.name.replace(/\|/g, '_') + '|' + f.size); }
        catch (e) { send('ERR|The browser refused to store the file locally (storage quota).'); }
      };
      r.onerror = function() { send('ERR|The browser could not read the file.'); };
      r.readAsDataURL(f);
    };
    i.click();
  },
  SonarLocalFileRemove: function(keyPtr) { try { localStorage.removeItem(UTF8ToString(keyPtr)); } catch (e) {} },
  SonarLocalFileDownload: function(keyPtr, namePtr) {
    var data = null; try { data = localStorage.getItem(UTF8ToString(keyPtr)); } catch (e) {}
    if (!data) return;
    var a = document.createElement('a'); a.href = data; a.download = UTF8ToString(namePtr) || 'file'; a.style.display = 'none';
    document.body.appendChild(a); a.click(); a.remove();
  },
  // Full-window HTML consent overlay over the Unity canvas. The PDF is shown by the browser's own viewer.
  // src is a same-origin URL, or empty with localKey naming a localStorage data URL (local web development).
  // "I Consent" replies "CONSENT"; the click is a real user gesture, which also unlocks media autoplay.
  SonarShowConsent: function(goPtr, methodPtr, titlePtr, srcPtr, downloadPtr, namePtr, localKeyPtr) {
    var go = UTF8ToString(goPtr), method = UTF8ToString(methodPtr), title = UTF8ToString(titlePtr);
    var src = UTF8ToString(srcPtr), download = UTF8ToString(downloadPtr), name = UTF8ToString(namePtr) || 'ConsentForm.pdf', localKey = UTF8ToString(localKeyPtr);
    var blobUrl = null;
    if (localKey) {
      try {
        var data = localStorage.getItem(localKey) || '';
        var comma = data.indexOf(','), bin = atob(data.substring(comma + 1)), bytes = new Uint8Array(bin.length);
        for (var k = 0; k < bin.length; k++) bytes[k] = bin.charCodeAt(k);
        blobUrl = URL.createObjectURL(new Blob([bytes], { type: 'application/pdf' }));
        src = blobUrl; download = blobUrl;
      } catch (e) { console.error('SONAR consent form could not be loaded from local storage:', e); }
    }
    var old = document.getElementById('sonar-consent'); if (old) old.remove();
    var o = document.createElement('div');
    o.id = 'sonar-consent';
    o.style.cssText = 'position:fixed;inset:0;z-index:2147483000;background:#0b0e12;color:#e8ecf0;display:flex;flex-direction:column;font-family:Segoe UI,Arial,sans-serif;';
    var h = document.createElement('div');
    h.style.cssText = 'padding:14px 20px;font-size:22px;font-weight:600;border-bottom:1px solid #2a3038;';
    h.textContent = title || 'Consent Form';
    var p = document.createElement('div');
    p.style.cssText = 'padding:8px 20px;font-size:15px;color:#c3cad2;';
    p.textContent = 'Please read the consent form below. You can download a copy for your records. Select "I Consent" to continue to the study.';
    var f = document.createElement('iframe');
    f.src = src; f.title = 'Consent form';
    f.style.cssText = 'flex:1;border:0;margin:0 20px;background:#fff;border-radius:4px;';
    var bar = document.createElement('div');
    bar.style.cssText = 'display:flex;gap:16px;justify-content:center;padding:14px;border-top:1px solid #2a3038;';
    var btn = 'font-size:17px;padding:10px 26px;border-radius:6px;cursor:pointer;border:2px solid #8fd0ff;text-decoration:none;font-family:inherit;';
    var dl = document.createElement('a');
    dl.href = download; dl.download = name; dl.textContent = 'Download Consent Form';
    dl.style.cssText = btn + 'background:#151b22;color:#e8ecf0;';
    var ok = document.createElement('button');
    ok.type = 'button'; ok.textContent = 'I Consent';
    ok.style.cssText = btn + 'background:#2f7d4f;border-color:#6fd39a;color:#fff;font-weight:600;';
    ok.onclick = function() {
      o.remove();
      if (blobUrl) setTimeout(function() { URL.revokeObjectURL(blobUrl); }, 1000);
      try { SendMessage(go, method, 'CONSENT'); } catch (e) {}
    };
    bar.appendChild(dl); bar.appendChild(ok);
    o.appendChild(h); o.appendChild(p); o.appendChild(f); o.appendChild(bar);
    document.body.appendChild(o);
  },
  // Same-origin download through an <a download> link: the session cookie is sent and no blank tab is left open.
  SonarDownloadUrl: function(urlPtr, namePtr) {
    var a = document.createElement('a');
    a.href = UTF8ToString(urlPtr);
    a.download = UTF8ToString(namePtr) || '';
    a.style.display = 'none';
    document.body.appendChild(a); a.click(); a.remove();
  },
  // Settings audio preview. One shared <audio> element; replies "PLAYING|key", "PAUSED|key", "ENDED|key" or "ERR|key|message".
  SonarAudioPreviewPlay: function(goPtr, methodPtr, urlPtr, keyPtr) {
    var go = UTF8ToString(goPtr), method = UTF8ToString(methodPtr), url = UTF8ToString(urlPtr), key = UTF8ToString(keyPtr);
    var send = function(m) { try { SendMessage(go, method, m); } catch (e) {} };
    var p = window.__sonarAudioPreview;
    if (p && p.key !== key) { p.silent = true; try { p.audio.pause(); } catch (e) {} if (p.go && p.key) { try { SendMessage(p.go, p.method, 'PAUSED|' + p.key); } catch (e) {} } p = null; }
    if (!p) {
      var audio = new Audio();
      audio.preload = 'auto';
      p = window.__sonarAudioPreview = { audio: audio, key: key, go: go, method: method, silent: false };
      audio.onplaying = function() { if (!p.silent) send('PLAYING|' + p.key); };
      audio.onpause = function() { if (!p.silent && !audio.ended) send('PAUSED|' + p.key); };
      audio.onended = function() { if (!p.silent) send('ENDED|' + p.key); };
      audio.onerror = function() { if (!p.silent) send('ERR|' + p.key + '|The browser could not load or decode this audio file.'); };
      audio.src = url;
    }
    p.go = go; p.method = method; p.silent = false;
    var r = p.audio.play();
    if (r && r.catch) r.catch(function(e) { if (!p.silent) send('ERR|' + p.key + '|' + (e && e.message ? e.message : 'Playback was blocked.')); });
  },
  SonarAudioPreviewPause: function() {
    var p = window.__sonarAudioPreview;
    if (p) try { p.audio.pause(); } catch (e) {}
  },
  SonarAudioPreviewStop: function() {
    var p = window.__sonarAudioPreview;
    if (!p) return;
    p.silent = true;
    try { p.audio.pause(); p.audio.removeAttribute('src'); p.audio.load(); } catch (e) {}
    window.__sonarAudioPreview = null;
  },
  SonarNavigateUrl: function(urlPtr) { window.location.href = UTF8ToString(urlPtr); },
  SonarCopyText: function(textPtr) {
    var text = UTF8ToString(textPtr);
    try {
      if (navigator.clipboard && navigator.clipboard.writeText) {
        navigator.clipboard.writeText(text).catch(function() {});
        return;
      }
    } catch (e) {}
    try {
      var ta = document.createElement('textarea');
      ta.value = text; ta.style.position='fixed'; ta.style.left='-9999px';
      document.body.appendChild(ta); ta.focus(); ta.select();
      document.execCommand('copy'); ta.remove();
    } catch (e) {}
  },
  SonarPickZip__deps: ['SonarPickFile'],
  SonarPickZip: function(goPtr, methodPtr) {
    // Allocate the extra arguments for the generalized picker for this call only.
    var strings = ['/api/admin/experiments/upload', '.zip,application/zip', 'experiment ZIP'];
    var ptrs = strings.map(function(s) { var p = _malloc(lengthBytesUTF8(s) + 1); stringToUTF8(s, p, lengthBytesUTF8(s) + 1); return p; });
    try { _SonarPickFile(goPtr, methodPtr, ptrs[0], ptrs[1], 64 * 1024 * 1024, ptrs[2]); }
    finally { ptrs.forEach(function(p) { _free(p); }); }
  },
  SonarPickFile: function(goPtr, methodPtr, urlPtr, acceptPtr, maxBytes, labelPtr) {
    var go = UTF8ToString(goPtr), method = UTF8ToString(methodPtr);
    var i = document.createElement('input');
    i.type = 'file';
    i.accept = UTF8ToString(acceptPtr);
    var url = UTF8ToString(urlPtr), label = UTF8ToString(labelPtr);
    i.style.display = 'none';
    document.body.appendChild(i);

    var send = function(message) {
      try { SendMessage(go, method, message); } catch (e) { console.error('SONAR upload UI callback failed:', e); }
    };
    var cleanup = function() { try { i.remove(); } catch (e) {} };

    i.onchange = function() {
      var f = i.files && i.files[0];
      if (!f) { cleanup(); return; }
      var maxZipBytes = maxBytes;
      if (f.size > maxZipBytes) {
        send('ERR|413|Upload exceeds 64 MiB limit.');
        cleanup();
        return;
      }
      send('START|' + f.name + '|' + f.size);

      try {
        var fd = new FormData();
        fd.append('file', f, f.name);
        var xhr = new XMLHttpRequest();
        xhr.open('POST', url, true);
        xhr.withCredentials = true;
        xhr.upload.onprogress = function(ev) {
          if (ev.lengthComputable && ev.total > 0) {
            var pct = Math.max(0, Math.min(100, Math.round((ev.loaded / ev.total) * 100)));
            send('PROGRESS|' + pct + '|' + ev.loaded + '|' + ev.total);
          }
        };
        xhr.upload.onload = function() { send('PROCESSING|Upload complete. Installing ' + label + '...'); };
        xhr.onload = function() {
          var body = xhr.responseText || '';
          if (xhr.status >= 200 && xhr.status < 300) send('OK|' + body);
          else if (xhr.status === 413 && !body) send('ERR|413|Upload exceeds 64 MiB limit.');
          else send('ERR|' + xhr.status + '|' + body);
          cleanup();
        };
        xhr.onerror = function() { send('ERR|0|Network error while uploading file.'); cleanup(); };
        xhr.onabort = function() { send('ERR|0|Upload cancelled.'); cleanup(); };
        xhr.send(fd);
      } catch (e) {
        send('ERR|0|' + e.toString());
        cleanup();
      }
    };
    i.click();
  }});
