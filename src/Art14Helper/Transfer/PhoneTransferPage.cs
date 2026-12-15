using System.Net;
using System.Text;
using System.Text.Json;

namespace Art14Helper;

/// <summary>
/// The page the phone opens from the QR code: one timeline of everything that went either
/// way (sent from the phone with progress, offered by the laptop with a Save button) and one
/// button to send photos or files. One self-contained HTML file, nothing loaded from the
/// internet; in the app's language.
/// </summary>
internal static class PhoneTransferPage
{
    internal static string Html()
    {
        var strings = new Dictionary<string, string>
        {
            ["sent"] = T("Sent"),
            ["failed"] = T("Didn't arrive. Try again."),
            ["waiting"] = T("Waiting…"),
            ["fromLaptop"] = T("From the laptop"),
            ["connected"] = T("Connected over Wi-Fi"),
            ["closed"] = T("The laptop closed the transfer. Scan the code again to start a new one."),
            ["save"] = T("Save")
        };
        using var buffer = new MemoryStream();
        using (var json = new Utf8JsonWriter(buffer))   // escapes <, > and & too: safe inside <script>
        {
            json.WriteStartObject();
            foreach (var (key, value) in strings)
                json.WriteString(key, value);
            json.WriteEndObject();
        }
        string H(string text) => WebUtility.HtmlEncode(text);
        var laptop = MachineProfile.BiosValue("SystemFamily")?.Trim() is { Length: > 0 } family ? family : AppInfo.Name;

        return Template
            .Replace("{{lang}}", H(L10n.Code(L10n.Current) ?? "en"))
            .Replace("{{title}}", H(AppInfo.Name))
            .Replace("{{laptop}}", H(laptop))
            .Replace("{{connected}}", H(T("Connected over Wi-Fi")))
            .Replace("{{emptyTitle}}", H(T("Nothing sent yet")))
            .Replace("{{emptyText}}", H(T("Send photos or files below. Files added on the laptop appear here to save.")))
            .Replace("{{send}}", H(T("Send photos or files")))
            .Replace("{{private}}", H(T("Files go straight to the laptop over this Wi-Fi, not through the internet. The link stops working when the laptop's window closes.")))
            .Replace("{{strings}}", Encoding.UTF8.GetString(buffer.ToArray()));
    }

    private const string Template = """
<!doctype html>
<html lang="{{lang}}">
<head>
<meta charset="utf-8">
<meta name="viewport" content="width=device-width, initial-scale=1, viewport-fit=cover">
<meta name="color-scheme" content="light dark">
<title>{{title}}</title>
<style>
  :root { --bg: #f4f4f4; --card: #ffffff; --text: #1a1a1a; --dim: #666; --faint: #8f8f8f; --line: #e9e9e9;
          --accent: #0f7b6c; --on-accent: #fff; --soft: #e7f3f1; --ok: #0f7b0f; --bad: #c42b1c; }
  @media (prefers-color-scheme: dark) {
    :root { --bg: #1b1b1b; --card: #262626; --text: #f2f2f2; --dim: #bdbdbd; --faint: #8c8c8c; --line: #343434;
            --accent: #3ccdb5; --on-accent: #00201b; --soft: #193430; --ok: #6ccb5f; --bad: #ff99a4; }
  }
  * { box-sizing: border-box; -webkit-tap-highlight-color: transparent; }
  html, body { margin: 0; background: var(--bg); color: var(--text); font: 16px/1.45 -apple-system, BlinkMacSystemFont, "Segoe UI", Roboto, sans-serif; }
  main { max-width: 560px; margin: 0 auto; padding: max(20px, env(safe-area-inset-top)) 16px 140px; }
  header { text-align: center; margin: 8px 0 20px; }
  header .laptop { width: 56px; height: 56px; margin: 0 auto 10px; border-radius: 16px; background: var(--soft); color: var(--accent); display: grid; place-items: center; }
  header b { display: block; font-size: 19px; }
  header .state { display: inline-flex; align-items: center; gap: 6px; color: var(--dim); font-size: 14px; margin-top: 2px; }
  header .dot { width: 8px; height: 8px; border-radius: 50%; background: var(--ok); }
  header.off .dot { background: var(--bad); }
  ul { list-style: none; margin: 0; padding: 0; background: var(--card); border-radius: 16px; border: 1px solid var(--line); overflow: hidden; }
  ul:empty { display: none; }
  li { display: flex; align-items: center; gap: 12px; padding: 12px 14px; border-top: 1px solid var(--line); }
  li:first-child { border-top: none; }
  .icon { width: 44px; height: 44px; border-radius: 12px; flex: none; background: var(--soft); color: var(--accent);
          display: grid; place-items: center; overflow: hidden; position: relative; }
  .icon img { width: 100%; height: 100%; object-fit: cover; }
  .icon .dir { position: absolute; right: 2px; bottom: 2px; width: 18px; height: 18px; border-radius: 50%;
               background: var(--card); color: var(--accent); display: grid; place-items: center; }
  .info { flex: 1; min-width: 0; }
  .name { font-weight: 600; font-size: 15px; white-space: nowrap; overflow: hidden; text-overflow: ellipsis; }
  .meta { color: var(--dim); font-size: 13px; }
  .meta.ok { color: var(--ok); } .meta.bad { color: var(--bad); }
  .bar { height: 3px; background: var(--line); border-radius: 2px; margin-top: 6px; overflow: hidden; }
  .bar > div { height: 100%; width: 0; background: var(--accent); transition: width .15s; }
  a.save { flex: none; padding: 8px 14px; border-radius: 999px; background: var(--soft); color: var(--accent);
           font-weight: 600; font-size: 14px; text-decoration: none; }
  .empty { text-align: center; color: var(--dim); padding: 36px 20px; background: var(--card); border-radius: 16px; border: 1px solid var(--line); }
  .empty b { display: block; color: var(--text); margin-bottom: 4px; }
  footer { color: var(--faint); font-size: 12px; text-align: center; margin-top: 16px; }
  .bottom { position: fixed; left: 0; right: 0; bottom: 0; padding: 12px 16px max(16px, env(safe-area-inset-bottom));
            background: linear-gradient(to top, var(--bg) 70%, transparent); }
  .bottom label { display: flex; align-items: center; justify-content: center; gap: 8px; max-width: 528px; margin: 0 auto;
                  height: 56px; border-radius: 16px; background: var(--accent); color: var(--on-accent); font-weight: 600; font-size: 16px; cursor: pointer; }
  .bottom label:active { transform: scale(.98); }
  input[type=file] { display: none; }
</style>
</head>
<body>
<main>
  <header id="header">
    <div class="laptop" aria-hidden="true">
      <svg width="30" height="30" viewBox="0 0 24 24" fill="none" stroke="currentColor" stroke-width="1.7" stroke-linecap="round" stroke-linejoin="round"><rect x="3" y="4" width="18" height="12" rx="2"/><path d="M1.5 19.5h21"/></svg>
    </div>
    <b>{{laptop}}</b>
    <span class="state"><span class="dot"></span><span id="state">{{connected}}</span></span>
  </header>

  <ul id="timeline"></ul>
  <div class="empty" id="empty"><b>{{emptyTitle}}</b>{{emptyText}}</div>
  <footer>{{private}}</footer>
</main>

<div class="bottom">
  <label for="pick">
    <svg width="22" height="22" viewBox="0 0 24 24" fill="none" stroke="currentColor" stroke-width="2.2" stroke-linecap="round" stroke-linejoin="round"><path d="M12 5v14M5 12h14"/></svg>
    {{send}}
  </label>
  <input id="pick" type="file" multiple>
</div>

<script>
const t = {{strings}};
const $ = id => document.getElementById(id);
const timeline = $('timeline');
const up = '<svg width="12" height="12" viewBox="0 0 24 24" fill="none" stroke="currentColor" stroke-width="3" stroke-linecap="round" stroke-linejoin="round"><path d="M12 19V5M6 11l6-6 6 6"/></svg>';
const down = '<svg width="12" height="12" viewBox="0 0 24 24" fill="none" stroke="currentColor" stroke-width="3" stroke-linecap="round" stroke-linejoin="round"><path d="M12 5v14M6 13l6 6 6-6"/></svg>';
const fileIcon = '<svg width="22" height="22" viewBox="0 0 24 24" fill="none" stroke="currentColor" stroke-width="1.8" stroke-linecap="round" stroke-linejoin="round"><path d="M14 3H6a2 2 0 0 0-2 2v14a2 2 0 0 0 2 2h12a2 2 0 0 0 2-2V9z"/><path d="M14 3v6h6"/></svg>';
const images = ['jpg', 'jpeg', 'png', 'gif', 'webp', 'bmp', 'avif'];
let clockOffset = 0;   // phone time minus laptop time

function size(bytes) {
  if (bytes < 1024) return bytes + ' B';
  if (bytes < 1048576) return Math.round(bytes / 1024) + ' KB';
  if (bytes < 1073741824) return (bytes / 1048576).toFixed(1) + ' MB';
  return (bytes / 1073741824).toFixed(2) + ' GB';
}
function isImage(name) { const m = /\.([a-z0-9]+)$/i.exec(name); return !!m && images.includes(m[1].toLowerCase()); }
function icon(name, preview, direction) {
  const box = document.createElement('div'); box.className = 'icon';
  if (preview && isImage(name)) {
    const img = document.createElement('img'); img.alt = ''; img.loading = 'lazy'; img.src = preview;
    img.onerror = () => { img.remove(); box.insertAdjacentHTML('afterbegin', fileIcon); };
    box.appendChild(img);
  } else box.innerHTML = fileIcon;
  const dir = document.createElement('span'); dir.className = 'dir'; dir.innerHTML = direction === 'up' ? up : down;
  box.appendChild(dir);
  return box;
}
function place(row, time) {
  row.dataset.time = time;
  const after = Array.from(timeline.children).find(other => Number(other.dataset.time) < time);
  timeline.insertBefore(row, after || null);   // newest first
  $('empty').style.display = 'none';
}
function online(ok) {
  $('header').classList.toggle('off', !ok);
  $('state').textContent = ok ? t.connected : t.closed;
}

function upload(file) {
  return new Promise(done => {
    const row = document.createElement('li');
    const info = document.createElement('div'); info.className = 'info';
    const name = document.createElement('div'); name.className = 'name'; name.textContent = file.name;
    const meta = document.createElement('div'); meta.className = 'meta'; meta.textContent = size(file.size) + ' · ' + t.waiting;
    const bar = document.createElement('div'); bar.className = 'bar';
    const fill = document.createElement('div'); bar.appendChild(fill);
    info.append(name, meta, bar);
    row.append(icon(file.name, file.type.startsWith('image/') ? URL.createObjectURL(file) : null, 'up'), info);
    place(row, Date.now());
    const request = new XMLHttpRequest();
    request.open('PUT', 'up?name=' + encodeURIComponent(file.name));
    request.upload.onprogress = e => {
      if (!e.lengthComputable) return;
      const percent = Math.round(e.loaded * 100 / e.total);
      fill.style.width = percent + '%'; meta.textContent = size(file.size) + ' · ' + percent + '%';
    };
    request.onload = () => {
      const ok = request.status === 200;
      meta.textContent = size(file.size) + ' · ' + (ok ? '✓ ' + t.sent : t.failed);
      meta.className = 'meta ' + (ok ? 'ok' : 'bad'); bar.remove(); online(ok); done();
    };
    request.onerror = () => { meta.textContent = t.failed; meta.className = 'meta bad'; bar.remove(); online(false); done(); };
    request.send(file);
  });
}
$('pick').addEventListener('change', async () => {
  const files = Array.from($('pick').files); $('pick').value = '';
  for (const file of files) await upload(file);   // one at a time: steady on a phone
});

const shown = new Set();
async function refresh() {
  try {
    const response = await fetch('list', { cache: 'no-store' });
    if (!response.ok) throw new Error();
    const list = await response.json();
    clockOffset = Date.now() - list.now;
    online(true);
    for (const file of list.files) {
      if (shown.has(file.id)) continue;
      shown.add(file.id);
      const url = 'f/' + encodeURIComponent(file.id);
      const row = document.createElement('li');
      const info = document.createElement('div'); info.className = 'info';
      const name = document.createElement('div'); name.className = 'name'; name.textContent = file.name;
      const meta = document.createElement('div'); meta.className = 'meta'; meta.textContent = t.fromLaptop + ' · ' + size(file.size);
      info.append(name, meta);
      const save = document.createElement('a'); save.className = 'save'; save.href = url; save.download = file.name; save.textContent = t.save;
      row.append(icon(file.name, file.size < 15728640 ? url + '?view' : null, 'down'), info, save);
      place(row, file.t + clockOffset);
    }
  } catch {
    online(false);
  }
}
refresh();
setInterval(refresh, 3000);
</script>
</body>
</html>
""";
}
