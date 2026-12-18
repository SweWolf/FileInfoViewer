namespace FileInfoViewer.Services;

/// <summary>
/// The page that opens in a new browser tab from the "open as structured view" button next to a JSON block in the report.
/// It is an inert HTML template inside the report (HtmlReportGenerator puts it in a &lt;template&gt; element); the button's script
/// fills in the JSON text and shows the result as a Blob page, so no file is written and nothing is sent anywhere.
/// The page shows the JSON as a tree: objects and lists fold open and closed, a long text is a paragraph of its own (wrapped, with
/// its line breaks, web addresses clickable) instead of breaking the indentation, a ComfyUI link ["8", 0] is a jump to that node,
/// and a search box finds keys and values. History:
///   2026-12-12  First version.
/// </summary>
internal static class JsonViewerPage
{
    public const string Template = """
<!DOCTYPE html>
<html><head><meta charset="utf-8"><title>JSON</title>
<style>
body { font-family: 'Segoe UI', system-ui, sans-serif; margin: 0; background: #f4f6fb; color: #222; }
.bar { position: sticky; top: 0; z-index: 2; background: #1a1a2e; color: #fff; padding: .55rem 1.2rem; display: flex; gap: .6rem; align-items: center; flex-wrap: wrap; }
.bar h1 { font-size: 1rem; margin: 0 1rem 0 0; font-weight: 600; }
.bar button, .bar input { font: inherit; font-size: .85rem; border-radius: 5px; border: 1px solid #5a6a9a; padding: .2rem .6rem; }
.bar button { background: #2b3a67; color: #fff; cursor: pointer; }
.bar button:hover { background: #3a4d85; }
.bar input { width: 18rem; background: #fff; color: #222; }
#count { font-size: .82rem; opacity: .8; }
#tree { max-width: 1100px; margin: 1rem auto; background: #fff; border: 1px solid #e0e4ef; border-radius: 8px; padding: .8rem 1rem 1rem; font-family: 'Consolas','Courier New',monospace; font-size: .86rem; line-height: 1.5; }
details { margin: 0; }
details > summary { cursor: pointer; padding: 1px 0; list-style-position: outside; }
details > summary:hover { background: #f0f4ff; }
.kids { margin-left: 1.3rem; border-left: 1px solid #e3e7f2; padding-left: .8rem; }
.row { padding: 1px 0; overflow-wrap: anywhere; }
.k { color: #7b2fbe; } .s { color: #1a5276; } .n { color: #c0392b; } .b { color: #1565c0; } .z { color: #999; }
.meta { color: #888; font-size: .8rem; margin-left: .5rem; }
.lbl { color: #0b6b3a; margin-left: .5rem; font-weight: 600; }
.txt { white-space: pre-wrap; overflow-wrap: anywhere; background: #f8f9fc; border: 1px solid #e0e4ef; border-radius: 6px; padding: .5rem .8rem;
       margin: .25rem 0 .4rem; font-family: 'Segoe UI', system-ui, sans-serif; font-size: .92rem; line-height: 1.55; color: #1a3a52; }
.cp { font-size: .72rem; margin-left: .6rem; cursor: pointer; border: 1px solid #ccd; background: #fff; border-radius: 4px; color: #668; }
a { color: #1a73e8; }
.hit { background: #fff3a0; }
.flash { animation: fl 1.6s; }
@keyframes fl { from { background: #ffd54f; } to { background: transparent; } }
/*THEME*/
</style></head>
<body>
<div class="bar"><h1 id="ttl">JSON</h1>
<button onclick="setAll(true)">Expand all</button><button onclick="setAll(false)">Collapse all</button>
<input id="q" type="search" placeholder="Search keys and values" oninput="search(this.value)"><span id="count"></span></div>
<div id="tree"></div>
<script>
/*DATA*/
document.title = TITLE; document.getElementById('ttl').textContent = TITLE;
var root, ids = {};
function el(t, c, x) { var e = document.createElement(t); if (c) e.className = c; if (x != null) e.textContent = x; return e; }
function labelOf(v) {
  if (v && typeof v === 'object' && !Array.isArray(v)) {
    var m = v._meta && v._meta.title;
    var r = m || v.title || v.class_type || v.type || v.name;
    return typeof r === 'string' ? r : '';
  }
  return '';
}
function kindOf(v) { return Array.isArray(v) ? '[' + v.length + ']' : '{' + Object.keys(v).length + '}'; }
function isLong(s) { return s.length > 90 || s.indexOf('\n') >= 0; }
function isPrim(v) { return v === null || typeof v !== 'object'; }
function primSpan(v) {
  if (v === null) return el('span', 'z', 'null');
  if (typeof v === 'string') return linkify('"' + v + '"', 's');
  if (typeof v === 'boolean') return el('span', 'b', String(v));
  return el('span', 'n', String(v));
}
function linkify(text, cls) {
  var sp = el('span', cls), re = /https?:\/\/[^\s"'<>]+/g, last = 0, m;
  while ((m = re.exec(text)) !== null) {
    var u = m[0].replace(/[.,;:)\]]+$/, '');
    sp.appendChild(document.createTextNode(text.slice(last, m.index)));
    var a = el('a', null, u); a.href = u; a.target = '_blank'; a.rel = 'noopener noreferrer'; sp.appendChild(a);
    last = m.index + u.length; re.lastIndex = last;
  }
  sp.appendChild(document.createTextNode(text.slice(last)));
  return sp;
}
function isLink(v) { return Array.isArray(v) && v.length === 2 && typeof v[0] === 'string' && typeof v[1] === 'number' && ids[v[0]] !== undefined; }
function keyText(k) { return k === null ? '' : (typeof k === 'number' ? '[' + k + ']' : k); }
function keySpan(k) { var s = el('span', 'k', keyText(k)); if (k !== null) s.textContent += ': '; return s; }
function copyText(t, btn) {
  var ta = document.createElement('textarea'); ta.value = t; document.body.appendChild(ta); ta.select();
  try { document.execCommand('copy'); btn.textContent = 'Copied'; setTimeout(function () { btn.textContent = 'Copy'; }, 1500); } catch (e) { }
  document.body.removeChild(ta);
}
function build(k, v, depth, parentKey) {
  var hay = (keyText(k) + ' ').toLowerCase();
  if (isLink(v)) {
    var row = el('div', 'row'); row.appendChild(keySpan(k));
    var a = el('a', null, '\u2192 node ' + v[0] + (labelOf(ids[v[0]]) ? ' (' + labelOf(ids[v[0]]) + ')' : '') + (v[1] ? ' \u00b7 output ' + v[1] : ''));
    a.href = '#n-' + v[0]; a.onclick = function (e) { e.preventDefault(); jump(v[0]); };
    row.appendChild(a); row.dataset.t = hay + 'node ' + v[0]; return row;
  }
  if (typeof v === 'string' && isLong(v)) {
    var wrap = el('div', 'row'); wrap.appendChild(keySpan(k));
    wrap.appendChild(el('span', 'meta', v.length + ' characters'));
    var cp = el('button', 'cp', 'Copy'); cp.onclick = function () { copyText(v, cp); }; wrap.appendChild(cp);
    var t = el('div', 'txt'); t.appendChild(linkify(v, 's')); wrap.appendChild(t);
    wrap.dataset.t = hay + v.toLowerCase(); return wrap;
  }
  if (isPrim(v)) {
    var r = el('div', 'row'); r.appendChild(keySpan(k)); r.appendChild(primSpan(v));
    r.dataset.t = hay + String(v).toLowerCase(); return r;
  }
  if (Array.isArray(v) && v.length <= 10 && v.every(function (x) { return isPrim(x) && !(typeof x === 'string' && isLong(x)); })) {
    var r2 = el('div', 'row'); r2.appendChild(keySpan(k)); r2.appendChild(document.createTextNode('['));
    v.forEach(function (x, i) { if (i) r2.appendChild(document.createTextNode(', ')); r2.appendChild(primSpan(x)); });
    r2.appendChild(document.createTextNode(']')); r2.dataset.t = hay + JSON.stringify(v).toLowerCase(); return r2;
  }
  var d = el('details'); var sm = el('summary'); sm.appendChild(keySpan(k));
  sm.appendChild(el('span', 'meta', kindOf(v)));
  var lb = labelOf(v); if (lb) sm.appendChild(el('span', 'lbl', lb));
  sm.dataset.t = hay + lb.toLowerCase(); d.appendChild(sm);
  var kids = el('div', 'kids');
  if (Array.isArray(v)) v.forEach(function (x, i) { kids.appendChild(build(i, x, depth + 1, k)); });
  else Object.keys(v).forEach(function (kk) { kids.appendChild(build(kk, v[kk], depth + 1, k)); });
  d.appendChild(kids);
  d.open = depth === 0 || k === 'inputs';
  if (depth === 1 && root && !Array.isArray(root) && ids[k] !== undefined) d.id = 'n-' + k;
  return d;
}
function openUp(e) { for (var p = e.parentElement; p; p = p.parentElement) if (p.tagName === 'DETAILS') p.open = true; }
function jump(id) {
  var d = document.getElementById('n-' + id); if (!d) return;
  openUp(d); d.open = true; d.scrollIntoView({ behavior: 'smooth', block: 'start' });
  d.classList.remove('flash'); void d.offsetWidth; d.classList.add('flash');
}
function setAll(open) {
  document.querySelectorAll('#tree details').forEach(function (d) { d.open = open; });
  if (!open) { var f = document.querySelector('#tree > details'); if (f) f.open = true; }
}
function search(q) {
  q = q.trim().toLowerCase();
  document.querySelectorAll('.hit').forEach(function (e) { e.classList.remove('hit'); });
  var n = 0;
  if (q.length > 1) document.querySelectorAll('[data-t]').forEach(function (e) {
    if (e.dataset.t.indexOf(q) >= 0) { e.classList.add('hit'); openUp(e); n++; }
  });
  document.getElementById('count').textContent = q.length > 1 ? n + ' found' : '';
}
try {
  root = JSON.parse(DATA_TEXT);
  if (root && typeof root === 'object' && !Array.isArray(root)) Object.keys(root).forEach(function (k) { ids[k] = root[k]; });
  document.getElementById('tree').appendChild(build(null, root, 0, null));
} catch (e) { document.getElementById('tree').textContent = 'The text is not valid JSON: ' + e.message; }
</script></body></html>
""";

    /// <summary>Dark color scheme for the viewer page (put in place of the /*THEME*/ marker when the report style is Dark).</summary>
    public const string DarkCss = """
body { background: #14161c; color: #d8dce6; color-scheme: dark; }
.bar { background: #0d0f14; }
#tree { background: #1d2029; border-color: #343a4a; }
details > summary:hover { background: #242938; }
.kids { border-left-color: #343a4a; }
.k { color: #c792ea; } .s { color: #8fc7e8; } .n { color: #f28b82; } .b { color: #82aaff; } .z { color: #8a92a8; }
.meta { color: #8a92a8; }
.lbl { color: #6fd39b; }
.txt { background: #181b23; border-color: #343a4a; color: #cfe3f2; }
.cp { background: #232733; border-color: #444b5e; color: #9aa3b8; }
a { color: #8ab4f8; }
.hit { background: #6b5a10; color: #fff; }
""";
}
