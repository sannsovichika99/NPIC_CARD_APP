namespace NPIC_CARD_APP.Services
{
    /// <summary>
    /// The page a phone opens after scanning the Scan &amp; Send Photo QR code (GET /upload on <see cref="MobileLinkServer"/>).
    /// Plain HTML + JavaScript for any phone browser, no app to install. Its address carries the upload-only code and the
    /// student in the fragment (#t=CODE&amp;id=ID&amp;l=km); the code works for that one student only. The page shows the
    /// student, then takes or chooses a photo (shrunk to 1600 px JPEG on the phone) and PUTs it to /api/students/{id}/photo.
    /// <para>Kept free of double quotes so it fits in a verbatim string; student data is only ever set as textContent.</para>
    /// </summary>
    internal static class PhoneUploadPage
    {
        public const string Html = @"<!DOCTYPE html>
<html lang='en'>
<head>
<meta charset='utf-8'>
<meta name='viewport' content='width=device-width, initial-scale=1, viewport-fit=cover'>
<meta name='robots' content='noindex'>
<title>Card Studio · Send Photo</title>
<style>
:root{--accent:#6C63F5;--bg:#F3F4FA;--card:#FFFFFF;--text:#1D1F2C;--soft:#6A6E84;--line:#E2E4EE;--ok:#16935A;--bad:#D23F3F}
@media (prefers-color-scheme:dark){:root{--bg:#121319;--card:#1D1E27;--text:#ECEDF3;--soft:#9A9DB2;--line:#2D2F3B}}
*{box-sizing:border-box}
html{-webkit-text-size-adjust:100%}
body{margin:0;background:var(--bg);color:var(--text);font:16px/1.45 system-ui,-apple-system,'Segoe UI',Roboto,'Noto Sans Khmer','Khmer OS Battambang',sans-serif}
header{padding:20px 18px 8px;max-width:520px;margin:0 auto}
h1{font-size:21px;margin:0}
header p{margin:2px 0 0;color:var(--soft);font-size:14px}
main{padding:8px 14px 40px;max-width:520px;margin:0 auto}
.card{background:var(--card);border-radius:16px;padding:16px;margin-bottom:12px;box-shadow:0 1px 3px rgba(0,0,0,.07)}
.student{display:flex;gap:14px;align-items:center}
.thumb{width:72px;height:90px;border-radius:10px;background:var(--line);flex:none;overflow:hidden;display:flex;align-items:center;justify-content:center;color:var(--soft);font-size:12px;text-align:center;padding:4px}
.thumb img{width:100%;height:100%;object-fit:cover;display:block}
.thumb.has{padding:0}
.name{font-weight:700;font-size:17px;word-break:break-word}
.meta{color:var(--soft);font-size:14px;word-break:break-word}
.btn{display:flex;align-items:center;justify-content:center;gap:8px;font:inherit;font-weight:600;border:0;border-radius:12px;padding:14px 10px;width:100%;cursor:pointer;text-align:center;-webkit-tap-highlight-color:transparent}
.btn:disabled{opacity:.55}
.primary{background:var(--accent);color:#fff}
.secondary{background:transparent;color:var(--accent);box-shadow:inset 0 0 0 1.5px var(--accent)}
.row{display:flex;gap:10px}
.vh{position:absolute;width:1px;height:1px;opacity:0;overflow:hidden;pointer-events:none}
.preview{display:block;width:100%;max-height:60vh;object-fit:contain;border-radius:12px;margin-top:12px;background:var(--line)}
.bar{height:6px;border-radius:3px;background:var(--line);overflow:hidden;margin-top:12px}
.bar i{display:block;height:100%;width:0;background:var(--accent);transition:width .15s}
.msg{margin-top:12px;font-size:15px}
.msg.ok{color:var(--ok);font-weight:600}
.msg.bad{color:var(--bad)}
.note{color:var(--soft);font-size:13px;margin-top:10px}
.hidden{display:none!important}
.mt{margin-top:12px}
</style>
</head>
<body>
<header><h1 id='title'></h1><p id='sub'></p></header>
<main>
  <section class='card' id='who'>
    <div class='student'>
      <div id='thumb' class='thumb'></div>
      <div><div id='name' class='name'></div><div id='meta' class='meta'></div></div>
    </div>
  </section>

  <section class='card hidden' id='shoot'>
    <div class='row'>
      <label class='btn primary' for='cam'><span>📷</span><span id='takeText'></span></label>
      <label class='btn secondary' for='pick'><span>🖼️</span><span id='chooseText'></span></label>
    </div>
    <input id='cam' class='vh' type='file' accept='image/*' capture='environment'>
    <input id='pick' class='vh' type='file' accept='image/*'>
    <img id='preview' class='preview hidden' alt=''>
    <div id='bar' class='bar hidden'><i></i></div>
    <button type='button' id='send' class='btn primary mt hidden'></button>
    <div id='replaceNote' class='note hidden'></div>
  </section>

  <div id='msg' class='msg'></div>
</main>
<script>
(function () {
  // The QR code carries the code in the fragment, so it is never sent in the page request itself.
  var P = new URLSearchParams(location.hash.slice(1));
  var token = P.get('t') || '';
  var id = P.get('id') || '';
  var km = P.get('l') === 'km';
  var T = km ? {
    title: 'ផ្ញើរូបថត', sub: 'Card Studio · រូបថតនឹងទៅដល់កុំព្យូទ័រភ្លាមៗ',
    loading: 'កំពុងផ្ទុក…', noPhoto: 'គ្មានរូបថត',
    take: 'ថតរូប', choosePhoto: 'ជ្រើសរូបថត', send: 'ផ្ញើទៅកុំព្យូទ័រ', sending: 'កំពុងផ្ញើ…',
    sent: '✓ បានរក្សាទុករូបថតសម្រាប់ {0}។ ថតរូបម្ដងទៀត ប្រសិនបើចង់ជំនួសវា។',
    replace: 'និស្សិតនេះមានរូបថតរួចហើយ៖ រូបថ្មីនឹងជំនួសវា (រូបចាស់នៅតែរក្សាទុកក្នុងកុំព្យូទ័រ)។',
    expired: 'កូដ QR នេះលែងប្រើបានហើយ។ សូមស្កេនកូដ QR ដែលបង្ហាញនៅលើកុំព្យូទ័រម្ដងទៀត។',
    locked: 'ព្យាយាមច្រើនដងពេក។ សូមរង់ចាំមួយនាទី រួចស្កេនកូដ QR ម្ដងទៀត។',
    network: 'មិនអាចភ្ជាប់ទៅកុំព្យូទ័របានទេ។ សូមពិនិត្យថាទូរស័ព្ទប្រើ Wi-Fi តែមួយជាមួយកុំព្យូទ័រ ហើយផ្ទាំងនៅលើកុំព្យូទ័រនៅតែបើក។',
    failed: 'ការផ្ញើបរាជ័យ', notPicture: 'ឯកសារនេះមិនមែនជារូបភាពដែលអាចប្រើបានទេ។ សូមជ្រើសរូប JPEG ឬ PNG។',
    noToken: 'សូមបើកទំព័រនេះដោយស្កេនកូដ QR លើកុំព្យូទ័រ (Card Studio → ស្កេន និងផ្ញើរូបថត)។'
  } : {
    title: 'Send Photo', sub: 'Card Studio · the photo goes straight to the PC',
    loading: 'Loading…', noPhoto: 'No photo',
    take: 'Take Photo', choosePhoto: 'Choose Photo', send: 'Send to PC', sending: 'Sending…',
    sent: '✓ Photo saved for {0}. Take another one if you want to replace it.',
    replace: 'This student already has a photo: the new one replaces it (the old one is kept on the PC).',
    expired: 'This QR code is no longer valid. Scan the QR code shown on the PC again.',
    locked: 'Too many tries. Wait a minute, then scan the QR code again.',
    network: 'Could not reach the PC. Check that the phone is on the same Wi-Fi as the PC and that the QR window is still open there.',
    failed: 'Sending failed', notPicture: 'This file is not a picture that can be used. Choose a JPEG or PNG photo.',
    noToken: 'Open this page by scanning the QR code on the PC (Card Studio → Scan & Send Photo).'
  };
  document.documentElement.lang = km ? 'km' : 'en';

  function $(x) { return document.getElementById(x); }
  function show(el, on) { el.classList.toggle('hidden', !on); }
  var ua = navigator.userAgent;
  var dev = /iPhone/.test(ua) ? 'iPhone' : /iPad/.test(ua) ? 'iPad' : /Android/.test(ua) ? 'Android phone' : 'Phone browser';
  var student = null, blob = null, busy = false;
  var headers = { 'X-Device-Name': dev };

  $('title').textContent = T.title;
  $('sub').textContent = T.sub;
  $('takeText').textContent = T.take;
  $('chooseText').textContent = T.choosePhoto;
  $('send').textContent = T.send;
  $('replaceNote').textContent = T.replace;

  function msg(text, kind) { var m = $('msg'); m.textContent = text || ''; m.className = 'msg' + (kind ? ' ' + kind : ''); }
  function withToken(path) { return path + (path.indexOf('?') < 0 ? '?' : '&') + 'token=' + encodeURIComponent(token); }
  function problem(status, body) {
    if (status === 401) return T.expired;
    if (status === 429) return T.locked;
    return (body && body.error) || (T.failed + ' (' + status + ')');
  }
  function api(path) {
    return fetch(withToken(path), { headers: headers, cache: 'no-store' }).then(function (r) {
      return r.json().catch(function () { return null; }).then(function (j) {
        if (!r.ok) throw new Error(problem(r.status, j));
        return j;
      });
    }, function () { throw new Error(T.network); });
  }
  function displayName(s) { return s.nameKh && s.nameEn ? s.nameKh + ' · ' + s.nameEn : (s.nameKh || s.nameEn || s.studentId); }
  function photoUrl(s) { return withToken('/api/students/' + encodeURIComponent(s.studentId) + '/photo') + '&v=' + encodeURIComponent(s.photoVersion || ''); }

  function showStudent(s) {
    student = s;
    var th = $('thumb');
    th.textContent = '';
    th.classList.remove('has');
    if (!s) {
      $('name').textContent = T.loading;
      $('meta').textContent = '';
      th.textContent = '…';
      show($('shoot'), false);
      return;
    }
    $('name').textContent = displayName(s);
    $('meta').textContent = [s.studentId, s.faculty, s.generation].filter(Boolean).join(' · ');
    if (s.hasPhoto) {
      var img = new Image();
      img.alt = '';
      img.src = photoUrl(s);
      th.appendChild(img);
      th.classList.add('has');
    } else {
      th.textContent = T.noPhoto;
    }
    show($('replaceNote'), !!s.hasPhoto && !!blob);
    show($('shoot'), true);
  }

  // Phone photos are 3–8 MB: a 1600 px JPEG is plenty for an ID card photo and uploads in a moment over Wi-Fi.
  // Drawing the picture also turns it upright (EXIF orientation) and turns HEIC from iPhones into JPEG.
  function shrink(file) {
    return new Promise(function (ok, fail) {
      var url = URL.createObjectURL(file);
      var img = new Image();
      img.onload = function () {
        URL.revokeObjectURL(url);
        var w = img.naturalWidth, h = img.naturalHeight, k = Math.min(1, 1600 / Math.max(w, h));
        var c = document.createElement('canvas');
        c.width = Math.round(w * k); c.height = Math.round(h * k);
        var g = c.getContext('2d');
        g.fillStyle = '#fff'; g.fillRect(0, 0, c.width, c.height);
        g.drawImage(img, 0, 0, c.width, c.height);
        c.toBlob(function (b) { if (b) ok(b); else fail(new Error(T.notPicture)); }, 'image/jpeg', 0.9);
      };
      img.onerror = function () { URL.revokeObjectURL(url); fail(new Error(T.notPicture)); };
      img.src = url;
    });
  }
  function picked(input) {
    var file = input.files && input.files[0];
    input.value = '';   // choosing the same file again still fires change
    if (!file || busy) return;
    msg('');
    shrink(file).catch(function (e) {
      if (/^image\/(jpeg|png)$/.test(file.type)) return file;   // the browser cannot draw it, the PC may still read it
      throw e;
    }).then(function (b) {
      blob = b;
      var p = $('preview');
      if (p.src) URL.revokeObjectURL(p.src);
      p.src = URL.createObjectURL(b);
      show(p, true);
      show($('send'), true);
      show($('replaceNote'), !!(student && student.hasPhoto));
      $('send').scrollIntoView({ behavior: 'smooth', block: 'nearest' });
    }).catch(function (e) { msg(e.message, 'bad'); });
  }
  $('cam').addEventListener('change', function () { picked(this); });
  $('pick').addEventListener('change', function () { picked(this); });

  $('send').onclick = function () {
    if (!student || !blob || busy) return;
    busy = true;
    var btn = $('send'), bar = $('bar'), fill = bar.firstElementChild;
    btn.disabled = true; btn.textContent = T.sending;
    fill.style.width = '0'; show(bar, true); msg('');
    var x = new XMLHttpRequest();
    x.open('PUT', withToken('/api/students/' + encodeURIComponent(student.studentId) + '/photo'));
    x.setRequestHeader('Content-Type', blob.type || 'image/jpeg');
    x.setRequestHeader('X-Device-Name', dev);
    x.timeout = 90000;
    x.upload.onprogress = function (e) { if (e.lengthComputable) fill.style.width = Math.round(e.loaded / e.total * 100) + '%'; };
    function finish() { busy = false; btn.disabled = false; btn.textContent = T.send; show(bar, false); }
    x.onload = function () {
      var j = null;
      try { j = JSON.parse(x.responseText); } catch (e) { }
      finish();
      if (x.status >= 200 && x.status < 300) {
        var p = $('preview');
        if (p.src) URL.revokeObjectURL(p.src);
        p.removeAttribute('src');
        show(p, false); show(btn, false); show($('replaceNote'), false);
        blob = null;
        msg(T.sent.replace('{0}', displayName(student)), 'ok');
        if (j && j.student) showStudent(j.student);
      } else {
        msg(problem(x.status, j), 'bad');
      }
    };
    x.onerror = x.ontimeout = function () { finish(); msg(T.network, 'bad'); };
    x.send(blob);
  };

  if (!token || !id) {
    show($('who'), false);
    msg(T.noToken, 'bad');
  } else {
    showStudent(null);
    api('/api/students/' + encodeURIComponent(id)).then(showStudent).catch(function (e) {
      show($('who'), false);
      msg(e.message, 'bad');
    });
  }
})();
</script>
</body>
</html>";
    }
}
