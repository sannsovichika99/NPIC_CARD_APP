namespace NPIC_CARD_APP.Services
{
    /// <summary>
    /// The page a phone opens after scanning the Scan &amp; Send Photo QR code (GET /upload on <see cref="MobileLinkServer"/>).
    /// Plain HTML + JavaScript for any phone browser, no app to install. Its address carries the upload-only code and the
    /// student in the fragment (#t=CODE&amp;id=ID&amp;l=km), or in the query over the internet (ngrok); the page then uses the server's /api calls with that code:
    /// find a student, take or choose a photo (shrunk to 1600 px JPEG on the phone), PUT it to /api/students/{id}/photo.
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
.link{background:none;border:0;color:var(--accent);font:inherit;font-weight:600;padding:10px 0 0;cursor:pointer}
.row{display:flex;gap:10px}
.vh{position:absolute;width:1px;height:1px;opacity:0;overflow:hidden;pointer-events:none}
input[type=search]{width:100%;font:inherit;padding:12px 14px;border-radius:12px;border:1.5px solid var(--line);background:var(--bg);color:var(--text);outline:none}
input[type=search]:focus{border-color:var(--accent)}
.check{display:flex;gap:8px;align-items:center;color:var(--soft);font-size:14px;margin:10px 0 4px}
.hit{display:flex;gap:12px;align-items:center;width:100%;text-align:left;background:none;border:0;border-top:1px solid var(--line);padding:11px 2px;font:inherit;color:var(--text);cursor:pointer}
.hit:first-child{border-top:0}
.hit .t{flex:1;min-width:0}
.tag{font-size:12px;border-radius:99px;padding:2px 8px;white-space:nowrap;background:var(--line);color:var(--soft)}
.tag.ok{background:rgba(22,147,90,.14);color:var(--ok)}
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
    <button type='button' class='link' id='change'></button>
  </section>

  <section class='card hidden' id='search'>
    <input id='q' type='search' autocomplete='off' autocapitalize='off' spellcheck='false'>
    <label class='check'><input id='nophoto' type='checkbox'><span id='nophotoText'></span></label>
    <div id='results'></div>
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
  // Wi-Fi QR codes carry the code in the fragment, internet (ngrok) ones in the query.
  var P = new URLSearchParams(location.hash.length > 1 ? location.hash.slice(1) : location.search.slice(1));
  var token = P.get('t') || '';
  var id = P.get('id') || '';
  var km = P.get('l') === 'km';
  var T = km ? {
    title: 'ផ្ញើរូបថត', sub: 'Card Studio · រូបថតនឹងទៅដល់កុំព្យូទ័រភ្លាមៗ',
    change: 'ប្ដូរនិស្សិត', choose1: 'ជ្រើសនិស្សិត', search: 'ស្វែងរកតាមឈ្មោះ ឬអត្តលេខ', onlyNoPhoto: 'តែនិស្សិតដែលគ្មានរូបថត',
    none: 'មិនទាន់ជ្រើសនិស្សិតនៅឡើយ', pick: 'ស្វែងរកខាងក្រោម ហើយចុចលើនិស្សិតម្នាក់។',
    noPhoto: 'គ្មានរូបថត', hasPhoto: 'មានរូបថត', noResults: 'រកមិនឃើញនិស្សិតទេ។', more: 'និងនិស្សិតច្រើនទៀត៖ សូមវាយបន្ថែមដើម្បីស្វែងរក។',
    take: 'ថតរូប', choosePhoto: 'ជ្រើសរូបថត', send: 'ផ្ញើទៅកុំព្យូទ័រ', sending: 'កំពុងផ្ញើ…',
    sent: '✓ បានរក្សាទុករូបថតសម្រាប់ {0}។ អ្នកអាចថតរូបម្ដងទៀត ឬប្ដូរនិស្សិត។',
    replace: 'និស្សិតនេះមានរូបថតរួចហើយ៖ រូបថ្មីនឹងជំនួសវា (រូបចាស់នៅតែរក្សាទុកក្នុងកុំព្យូទ័រ)។',
    expired: 'កូដ QR នេះលែងប្រើបានហើយ។ នៅលើកុំព្យូទ័រ ចុច «ស្កេន និងផ្ញើរូបថត» ហើយស្កេនកូដ QR ថ្មី។',
    locked: 'ព្យាយាមច្រើនដងពេក។ សូមរង់ចាំមួយនាទី រួចស្កេនកូដ QR ម្ដងទៀត។',
    network: 'មិនអាចភ្ជាប់ទៅកុំព្យូទ័របានទេ។ សូមពិនិត្យថាទូរស័ព្ទប្រើ Wi-Fi តែមួយជាមួយកុំព្យូទ័រ ហើយផ្ទាំងនៅលើកុំព្យូទ័រនៅតែបើក។',
    networkNet: 'មិនអាចភ្ជាប់ទៅកុំព្យូទ័របានទេ។ សូមពិនិត្យថាផ្ទាំងកូដ QR នៅលើកុំព្យូទ័រនៅតែបើក ហើយកុំព្យូទ័រមានអ៊ីនធឺណិត។',
    failed: 'ការផ្ញើបរាជ័យ', notPicture: 'ឯកសារនេះមិនមែនជារូបភាពដែលអាចប្រើបានទេ។ សូមជ្រើសរូប JPEG ឬ PNG។',
    noToken: 'សូមបើកទំព័រនេះដោយស្កេនកូដ QR លើកុំព្យូទ័រ (Card Studio → ស្កេន និងផ្ញើរូបថត)។'
  } : {
    title: 'Send Photo', sub: 'Card Studio · the photo goes straight to the PC',
    change: 'Change student', choose1: 'Choose a student', search: 'Search by name or ID', onlyNoPhoto: 'Only students without a photo',
    none: 'No student chosen yet', pick: 'Search below and tap a student.',
    noPhoto: 'No photo', hasPhoto: 'Has photo', noResults: 'No student found.', more: 'And more: type to narrow the search.',
    take: 'Take Photo', choosePhoto: 'Choose Photo', send: 'Send to PC', sending: 'Sending…',
    sent: '✓ Photo saved for {0}. Take another one, or change the student.',
    replace: 'This student already has a photo: the new one replaces it (the old one is kept on the PC).',
    expired: 'This QR code is no longer valid. On the PC, click Scan & Send Photo and scan the new QR code.',
    locked: 'Too many tries. Wait a minute, then scan the QR code again.',
    network: 'Could not reach the PC. Check that the phone is on the same Wi-Fi as the PC and that the QR window is still open there.',
    networkNet: 'Could not reach the PC. Check that the QR window is still open on the PC and that the PC is on the internet.',
    failed: 'Sending failed', notPicture: 'This file is not a picture that can be used. Choose a JPEG or PNG photo.',
    noToken: 'Open this page by scanning the QR code on the PC (Card Studio → Scan & Send Photo).'
  };
  document.documentElement.lang = km ? 'km' : 'en';
  if (location.protocol === 'https:') T.network = T.networkNet;   // through ngrok, not the local Wi-Fi

  function $(x) { return document.getElementById(x); }
  function show(el, on) { el.classList.toggle('hidden', !on); }
  var ua = navigator.userAgent;
  var dev = /iPhone/.test(ua) ? 'iPhone' : /iPad/.test(ua) ? 'iPad' : /Android/.test(ua) ? 'Android phone' : 'Phone browser';
  var student = null, blob = null, busy = false, searchTimer = 0, searchSeq = 0;
  // ngrok's free plan answers browsers with a warning page unless this header is sent (ignored over Wi-Fi).
  var headers = { 'X-Device-Name': dev, 'ngrok-skip-browser-warning': '1' };

  $('title').textContent = T.title;
  $('sub').textContent = T.sub;
  $('q').placeholder = T.search;
  $('nophotoText').textContent = T.onlyNoPhoto;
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
    id = s ? s.studentId : '';
    var th = $('thumb');
    th.textContent = '';
    th.classList.remove('has');
    if (!s) {
      $('name').textContent = T.none;
      $('meta').textContent = T.pick;
      th.textContent = '?';
      $('change').textContent = T.choose1;
      show($('change'), false);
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
    $('change').textContent = T.change;
    show($('change'), true);
    show($('replaceNote'), !!s.hasPhoto && !!blob);
    show($('shoot'), true);
  }

  function openSearch() {
    show($('search'), true);
    show($('change'), false);
    runSearch();
    $('q').focus();
  }
  function runSearch() {
    var seq = ++searchSeq;
    var q = $('q').value.trim();
    var path = '/api/students?limit=40&q=' + encodeURIComponent(q) + ($('nophoto').checked ? '&filter=nophoto' : '');
    api(path).then(function (r) {
      if (seq !== searchSeq) return;   // an older answer that came in late
      var box = $('results');
      box.textContent = '';
      if (!r.items.length) { var e = document.createElement('div'); e.className = 'note'; e.textContent = T.noResults; box.appendChild(e); return; }
      r.items.forEach(function (s) {
        var b = document.createElement('button');
        b.type = 'button';
        b.className = 'hit';
        var t = document.createElement('div'); t.className = 't';
        var n = document.createElement('div'); n.className = 'name'; n.style.fontSize = '15px'; n.textContent = displayName(s);
        var m = document.createElement('div'); m.className = 'meta'; m.textContent = [s.studentId, s.faculty].filter(Boolean).join(' · ');
        t.appendChild(n); t.appendChild(m);
        var tag = document.createElement('span'); tag.className = 'tag' + (s.hasPhoto ? ' ok' : ''); tag.textContent = s.hasPhoto ? T.hasPhoto : T.noPhoto;
        b.appendChild(t); b.appendChild(tag);
        b.onclick = function () { show($('search'), false); msg(''); showStudent(s); window.scrollTo(0, 0); };
        box.appendChild(b);
      });
      if (r.total > r.items.length) { var more = document.createElement('div'); more.className = 'note'; more.textContent = T.more; box.appendChild(more); }
    }).catch(function (e) { if (seq === searchSeq) msg(e.message, 'bad'); });
  }
  $('q').addEventListener('input', function () { clearTimeout(searchTimer); searchTimer = setTimeout(runSearch, 250); });
  $('nophoto').addEventListener('change', runSearch);
  $('change').onclick = openSearch;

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
    x.setRequestHeader('ngrok-skip-browser-warning', '1');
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

  if (!token) {
    show($('who'), false);
    msg(T.noToken, 'bad');
  } else if (id) {
    showStudent(null);
    api('/api/students/' + encodeURIComponent(id)).then(showStudent).catch(function (e) {
      msg(e.message, 'bad');
      if (e.message !== T.expired && e.message !== T.network) openSearch();
    });
  } else {
    showStudent(null);
    openSearch();
  }
})();
</script>
</body>
</html>";
    }
}
