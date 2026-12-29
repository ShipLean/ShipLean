using System.Text;
using ShipLean.Contracts.Blobs;

namespace ShipLean.LocalEnvironment.Blobs;

// The bytes behind db/seed/0010_attachments.sql, 0011_feature_editor_links.sql, 0016_ship_design.sql, 0017_ship_design_review.sql and
// 0019_ship_demo_media.sql (the seed writes rows only). A test that downloads a seeded attachment, or reads a seeded link's preview
// image, pins a blob store and puts these into it; the attachment lengths match the rows' size_bytes. The dashboard page, its styles,
// its pictures and its video are the files under Blobs/Files, embedded in this assembly.
public static class SeedAttachmentBlobs
{
    // The bytes behind db/seed/0016_ship_design.sql: SHIP-104's page and its stylesheet are text (in Contents, as text/html and text/css), the two
    // pictures show that page, light and dark, without the snapshot image the page holds.
    public const string DesignPageKey = "seed/design/dashboard.html";

    public const string DesignStylesKey = "seed/design/dashboard.css";

    public const string DesignLightKey = "seed/design/dashboard-light.png";

    public const string DesignDarkKey = "seed/design/dashboard-dark.png";

    // The bytes behind db/seed/0017_ship_design_review.sql: SHIP-104's design review.html, a copy of design/screens/design-assets/setup-choices.html without
    // its stand-in script and with each picture replaced by a small inline SVG of the same size. Its forms are D4, D5 and Q2.
    public const string ReviewDesignKey = "seed/design/review.html";

    // The bytes behind db/seed/0019_ship_demo_media.sql: SHIP-101's video, eight seconds of the same dashboard.
    public const string DemoVideoKey = "seed/demo/dashboard-tour.mp4";

    private static readonly byte[] DesignLight = FileBytes("design.dashboard-light.png");

    private static readonly byte[] DesignDark = FileBytes("design.dashboard-dark.png");

    private static readonly byte[] DemoVideo = FileBytes("demo.dashboard-tour.mp4");

    public static readonly IReadOnlyDictionary<string, string> Contents = new Dictionary<string, string>
    {
        ["seed/attachments/wallet-scope.txt"] = "Card wallet scope notes.",
        ["seed/attachments/old-notes.txt"] = "Old notes: superseded",
        [DesignPageKey] = Encoding.UTF8.GetString(FileBytes("design.dashboard.html")),
        [DesignStylesKey] = Encoding.UTF8.GetString(FileBytes("design.dashboard.css")),
        [ReviewDesignKey] = """
<!doctype html>
<html lang="en">
<head>
<meta charset="utf-8"><meta http-equiv="Content-Security-Policy" content="form-action 'none'"><meta name="viewport" content="width=device-width, initial-scale=1">
<title>First-run setup: three things to settle</title>
<style>
:root { --g:#faf7f2; --p:#fff; --e:#e8e1d6; --i:#1d1a17; --m:#6b635a; --s:#c8401e; --si:#fff; --ok:#1c7a4d; }
:root[data-theme=dark] { --g:#151210; --p:#1e1a17; --e:#3d3530; --i:#f3eee7; --m:#a89f95; --s:#f0643f; --si:#1a0d08; --ok:#6fcf9b; }
* { box-sizing: border-box; } html { background: var(--g); } body { margin:0; padding: 26px 30px 120px; color: var(--i); font: 14px/1.5 "Noto Sans", system-ui, sans-serif; position: relative; }
h1 { margin:0 0 6px; font-size: 23px; line-height:1.25; } h2 { margin:0; font-size:16.5px; } p { margin:0; } .lede { color: var(--m); max-width: 620px; }
section { margin-top: 26px; display:grid; gap:12px; } .q { display:flex; gap:10px; align-items:baseline; } .b { font:700 11px/18px ui-monospace,monospace; border:1px solid var(--e); border-radius:5px; padding:0 6px; background:var(--p); }
form { display:grid; gap:12px; margin:0; } .opts { display:grid; grid-template-columns: repeat(2,minmax(0,1fr)); gap:14px; }
.opt { display:grid; grid-template-columns: 132px minmax(0,1fr); gap:14px; padding:14px; background:var(--p); border:1px solid var(--e); border-radius:10px; align-items:start; } .opt .n { cursor:pointer; } .opt:has(:checked) { border-color: var(--s); box-shadow: 0 0 0 1px var(--s); }
.opt img { width:100%; display:block; border-radius:12px; height: 232px; object-fit:cover; object-position:top; border:1px solid var(--e); } .opt .x { display:grid; gap:7px; font-size:13px; } .opt .n { font-weight:700; font-size:14px; display:flex; gap:7px; align-items:center; } .opt input { accent-color: var(--s); margin:0; }
.rec { justify-self:start; font-size:11px; font-weight:700; color:var(--ok); } .cost { color: var(--m); } .cost b { color: var(--i); }
.go { display:flex; align-items:center; gap:12px; min-height:34px; } .go button { border:0; border-radius:8px; background:var(--s); color:var(--si); font:600 13px/1 inherit; font-family:inherit; padding:10px 15px; cursor:pointer; } .state { font-weight:600; font-size:13px; } .state.wait { color: var(--s); } .state.done { color: var(--ok); } [hidden]{display:none!important}
.txt { width:100%; border:1px solid var(--e); border-radius:8px; background:var(--p); color:inherit; font:inherit; padding:9px 11px; }
@media (max-width:640px) { body { padding:18px 16px 140px; } h1 { font-size:20px; } .opts { grid-template-columns:minmax(0,1fr); } .opt { grid-template-columns: 96px minmax(0,1fr); } .opt img { height:168px; } }
</style>
<script>const q = new URLSearchParams(location.search); document.documentElement.dataset.theme = q.get('theme') || 'light'; const V4 = q.get('v') === '4';
function go(f, q) { event.preventDefault(); const i = f.querySelector('input:checked') || f.querySelector('input[type=text]'); if (i && i.value) window.lavish.queuePrompt(q + ': ' + i.value, { text: i.value, data: { question: q, answer: i.value } }); }</script>
</head>
<body>
<h1 id="title">First-run setup: three things to settle</h1>
<p class="lede" id="lede">A new person signs in on their phone and walks through five short steps. Every step can be skipped. <span id="lede-2">These choices change what they see first and what happens to the steps they skip.</span></p>
<section id="skipped"><div class="q"><span class="b">D4</span><h2 id="skipped-h">What happens to the steps someone skips?</h2></div>
<form data-lavish-question="D4" onsubmit="go(this,'D4')"><div class="opts">
  <div class="opt" id="opt-card" data-name="Option A card"><img id="shot-card" data-name="Finish setting up card" src="data:image/svg+xml,<svg xmlns='http://www.w3.org/2000/svg' width='132' height='232' viewBox='0 0 132 232'><rect width='132' height='232' fill='%23e8e1d6'/><rect x='10' y='14' width='112' height='16' rx='4' fill='%23c8401e'/><rect x='10' y='44' width='112' height='26' rx='5' fill='%23fff'/><rect x='10' y='78' width='112' height='26' rx='5' fill='%23fff'/><rect x='10' y='112' width='112' height='26' rx='5' fill='%23fff'/></svg>" alt="Recordings with a Finish setting up card"><span class="x"><label class="n"><input type="radio" name="o" value="recommended">A card on Recordings</label><span class="rec">Recommended</span><span id="why-card">The skipped steps wait where people already look, <span id="two-min">about 2 minutes each</span>.</span><span class="cost" id="cost-card"><b>Cost:</b> takes space above the first recordings until it’s done or closed.</span></span></div>
  <div class="opt" id="opt-settings" data-name="Option B card"><img id="shot-settings" data-name="Settings groups" src="data:image/svg+xml,<svg xmlns='http://www.w3.org/2000/svg' width='132' height='232' viewBox='0 0 132 232'><rect width='132' height='232' fill='%23e8e1d6'/><rect x='10' y='14' width='112' height='16' rx='4' fill='%231c7a4d'/><rect x='10' y='44' width='112' height='26' rx='5' fill='%23fff'/><rect x='10' y='78' width='112' height='26' rx='5' fill='%23fff'/><rect x='10' y='112' width='112' height='26' rx='5' fill='%23fff'/><rect x='10' y='146' width='112' height='26' rx='5' fill='%23fff'/><rect x='10' y='180' width='112' height='26' rx='5' fill='%23fff'/></svg>" alt="Settings, grouped"><span class="x"><label class="n"><input type="radio" name="o" value="alternative:1">Only in Settings</label><span id="why-settings">Nothing extra on Recordings. Each group says what isn’t set up yet.</span><span class="cost" id="cost-settings"><b>Cost:</b> most people won’t open Settings, so clean-up and speaker names stay off.</span></span></div>
</div><div class="go"><button type="submit">Use this answer</button><span class="state"></span></div></form></section>
<section id="first"><div class="q"><span class="b">D5</span><h2 id="first-h">What does the first step show?</h2></div>
<form data-lavish-question="D5" onsubmit="go(this,'D5')"><div class="opts">
  <div class="opt" id="opt-welcome" data-name="Option A card"><img id="shot-welcome" data-name="Welcome step" src="data:image/svg+xml,<svg xmlns='http://www.w3.org/2000/svg' width='132' height='232' viewBox='0 0 132 232'><rect width='132' height='232' fill='%23e8e1d6'/><rect x='10' y='14' width='112' height='16' rx='4' fill='%232563c9'/><rect x='10' y='44' width='112' height='26' rx='5' fill='%23fff'/><rect x='10' y='78' width='112' height='26' rx='5' fill='%23fff'/><rect x='10' y='112' width='112' height='26' rx='5' fill='%23fff'/><rect x='10' y='146' width='112' height='26' rx='5' fill='%23fff'/></svg>" alt="Welcome step"><span class="x"><label class="n"><input type="radio" name="o" value="recommended">A welcome with the list of steps</label><span class="rec">Recommended</span><span id="why-welcome">Says what’s coming and that each step can be skipped.</span><span class="cost"><b>Cost:</b> one more tap before anything is set.</span></span></div>
  <div class="opt" id="opt-lang" data-name="Option B card"><img id="shot-lang" data-name="Languages step" src="data:image/svg+xml,<svg xmlns='http://www.w3.org/2000/svg' width='132' height='232' viewBox='0 0 132 232'><rect width='132' height='232' fill='%23e8e1d6'/><rect x='10' y='14' width='112' height='16' rx='4' fill='%236b635a'/><rect x='10' y='44' width='112' height='26' rx='5' fill='%23fff'/><rect x='10' y='78' width='112' height='26' rx='5' fill='%23fff'/><rect x='10' y='112' width='112' height='26' rx='5' fill='%23fff'/><rect x='10' y='146' width='112' height='26' rx='5' fill='%23fff'/><rect x='10' y='180' width='112' height='26' rx='5' fill='%23fff'/><rect x='10' y='214' width='112' height='26' rx='5' fill='%23fff'/></svg>" alt="Languages step"><span class="x"><label class="n"><input type="radio" name="o" value="alternative:1">Straight to languages</label><span>The choice that matters most comes first.</span><span class="cost"><b>Cost:</b> people meet a question before they know why it’s asked.</span></span></div>
</div><div class="go"><button type="submit">Use this answer</button><span class="state"></span></div></form></section>
<section id="admin"><div class="q"><span class="b">Q2</span><h2 id="admin-h">What should an admin see at the end that other people don’t?</h2></div>
<form data-lavish-question="Q2" onsubmit="go(this,'Q2')"><input class="txt" type="text" name="t" placeholder="Your answer" aria-label="Your answer"><div class="go"><button type="submit">Use this answer</button><span class="state"></span></div></form></section>
<script>
if (V4) { document.getElementById('two-min').remove(); document.getElementById('why-card').textContent = 'The skipped steps wait where people already look. Closing the card asks first, and Settings › About brings it back.';
  document.getElementById('lede').textContent = 'A new person signs in on their phone and walks through five short steps. Every step can be skipped. D4 is settled: skipped steps wait on a card on Recordings.'; }
</script>
</body>
</html>
""",
    };

    // The seeded link's preview image (a 1x1 PNG) and favicon (an ICO header: the link image endpoint serves raster types only),
    // under the keys the link row names.
    public const string LinkPreviewImageKey = "seed/links/preview.png";

    public const string LinkFaviconKey = "seed/links/favicon.svg";

    private static readonly byte[] PreviewImage = Convert.FromBase64String(
        "iVBORw0KGgoAAAANSUhEUgAAAAEAAAABCAYAAAAfFcSJAAAADUlEQVR4nGNgYGD4DwABBAEAfbLI3wAAAABJRU5ErkJggg==");

    private static readonly byte[] Favicon = [0x00, 0x00, 0x01, 0x00, 0x01, 0x00, 0x10, 0x10, 0x00, 0x00, 0x01, 0x00, 0x20, 0x00];

    public static async Task PutAllAsync(IBlobStore store, CancellationToken cancellationToken = default)
    {
        foreach (var (key, text) in Contents)
        {
            await PutAsync(store, key, Encoding.UTF8.GetBytes(text), ContentTypeOf(key), cancellationToken);
        }

        await PutAsync(store, DesignLightKey, DesignLight, "image/png", cancellationToken);
        await PutAsync(store, DesignDarkKey, DesignDark, "image/png", cancellationToken);
        await PutAsync(store, DemoVideoKey, DemoVideo, "video/mp4", cancellationToken);
        await PutAsync(store, LinkPreviewImageKey, PreviewImage, "image/png", cancellationToken);
        await PutAsync(store, LinkFaviconKey, Favicon, "image/x-icon", cancellationToken);
    }

    // The length of one of the two seeded pictures, by its storage key.
    public static long PictureLength(string key) => key == DesignLightKey ? DesignLight.Length : DesignDark.Length;

    private static string ContentTypeOf(string key) => Path.GetExtension(key) switch
    {
        ".html" => "text/html",
        ".css" => "text/css",
        _ => "text/plain",
    };

    private static byte[] FileBytes(string name)
    {
        using var resource = typeof(SeedAttachmentBlobs).Assembly.GetManifestResourceStream($"ShipLean.LocalEnvironment.Blobs.Files.{name}")
            ?? throw new InvalidOperationException($"The seed file {name} is not embedded.");
        using var bytes = new MemoryStream();
        resource.CopyTo(bytes);
        return bytes.ToArray();
    }

    private static async Task PutAsync(IBlobStore store, string key, byte[] bytes, string contentType, CancellationToken cancellationToken)
    {
        await using var content = new MemoryStream(bytes);
        await store.PutAsync(key, content, contentType, cancellationToken);
    }
}
