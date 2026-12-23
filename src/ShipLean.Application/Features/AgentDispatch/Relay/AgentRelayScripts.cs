namespace ShipLean.Application.Features.AgentDispatch.Relay;

// The stdio relay a self-hosted pool runs: JSON-RPC lines on stdin go to ShipLean over HTTPS, answers come back on stdout.
// It reads SHIPLEAN_MCP_URL and SHIPLEAN_TOKEN from its environment, honours HTTPS_PROXY, NO_PROXY and SSL_CERT_FILE, accepts only an
// https URL without credentials in it and never follows a redirect. Through an HTTPS_PROXY with user:pass in it the Node relay sends
// Proxy-Authorization (Basic) on CONNECT. SHIPLEAN_RELAY_CONNECT_TIMEOUT_MS (a positive integer, default 30000, which AgentRelayLaunch
// sets) is how long Node waits for the proxy to answer CONNECT. When SSL_CERT_FILE is set but cannot be read, Python and Node answer
// each request with a JSON-RPC error instead of exiting. The Python and Node bodies sit inside single quotes in the launcher,
// so they must not contain one.
public static class AgentRelayScripts
{
    public const string NoRuntimeMessage =
        "ShipLean relay needs python3 (with ssl), node or curl on the worker. Add one of them to the repo devcontainer image.";

    public const string RefusedUrlMessage = "ShipLean relay refused the URL: only an https ShipLean agent endpoint is allowed.";

    public const string Python = """
import json, os, ssl, sys, urllib.error, urllib.parse, urllib.request
URL = os.environ.get("SHIPLEAN_MCP_URL", "")
TOKEN = os.environ.get("SHIPLEAN_TOKEN", "")
REFUSED = "ShipLean relay refused the URL: only an https ShipLean agent endpoint is allowed."
class NoRedirect(urllib.request.HTTPRedirectHandler):
    def redirect_request(self, *args, **kwargs):
        return None
CAFAIL = "ShipLean relay could not read SSL_CERT_FILE."
openers = []
def opener():
    if not openers:
        ctx = ssl.create_default_context()
        cafile = os.environ.get("SSL_CERT_FILE")
        if cafile:
            try:
                ctx.load_verify_locations(cafile)
            except Exception:
                return None
        openers.append(urllib.request.build_opener(urllib.request.HTTPSHandler(context=ctx), NoRedirect))
    return openers[0]
session = [None]
def out(text):
    sys.stdout.buffer.write((text + "\n").encode("utf-8"))
    sys.stdout.buffer.flush()
def fail(rid, message):
    if rid is not None:
        out(json.dumps({"jsonrpc": "2.0", "id": rid, "error": {"code": -32000, "message": message}}))
def allowed(url):
    parts = urllib.parse.urlsplit(url)
    return parts.scheme == "https" and bool(parts.hostname) and parts.username is None and parts.password is None
for line in sys.stdin:
    line = line.strip()
    if not line:
        continue
    try:
        rid = json.loads(line).get("id")
    except Exception:
        rid = None
    if not allowed(URL):
        fail(rid, REFUSED)
        continue
    client = opener()
    if client is None:
        fail(rid, CAFAIL)
        continue
    headers = {"Authorization": "Bearer " + TOKEN, "Content-Type": "application/json", "Accept": "application/json, text/event-stream"}
    if session[0]:
        headers["Mcp-Session-Id"] = session[0]
    try:
        with client.open(urllib.request.Request(URL, data=line.encode("utf-8"), headers=headers, method="POST"), timeout=120) as res:
            body = res.read().decode("utf-8")
            sid = res.headers.get("Mcp-Session-Id")
            if sid:
                session[0] = sid
            if "text/event-stream" in (res.headers.get("Content-Type") or ""):
                for row in body.splitlines():
                    if row.startswith("data:"):
                        out(row[5:].strip())
            elif body.strip():
                out("".join(body.splitlines()))
    except urllib.error.HTTPError as e:
        fail(rid, "ShipLean answered HTTP " + str(e.code) + ".")
    except Exception:
        fail(rid, "ShipLean could not be reached.")
""";

    public const string Node = """
const https = require("https"), http = require("http"), tls = require("tls"), net = require("net"), fs = require("fs"), stream = require("stream"), readline = require("readline");
const URL_TEXT = process.env.SHIPLEAN_MCP_URL || "";
const TOKEN = process.env.SHIPLEAN_TOKEN || "";
const REFUSED = "ShipLean relay refused the URL: only an https ShipLean agent endpoint is allowed.";
const CAFAIL = "ShipLean relay could not read SSL_CERT_FILE.";
const CONNECT_RAW = Number(process.env.SHIPLEAN_RELAY_CONNECT_TIMEOUT_MS);
const CONNECT_MS = Number.isInteger(CONNECT_RAW) && CONNECT_RAW > 0 ? CONNECT_RAW : 30000;
let CA = undefined, CA_LOADED = false;
function loadCa() { if (!CA_LOADED) { CA = process.env.SSL_CERT_FILE ? fs.readFileSync(process.env.SSL_CERT_FILE) : undefined; CA_LOADED = true; } }
let session = null;
function out(text) { process.stdout.write(text + "\n"); }
function fail(id, message) { if (id !== undefined && id !== null) out(JSON.stringify({ jsonrpc: "2.0", id: id, error: { code: -32000, message: message } })); }
function parse() { try { const u = new URL(URL_TEXT); return u.protocol === "https:" && u.hostname && !u.username && !u.password ? u : null; } catch (e) { return null; } }
function bypass(host) {
  const list = (process.env.NO_PROXY || process.env.no_proxy || "").split(",").map((s) => s.trim().toLowerCase()).filter(Boolean);
  const h = host.toLowerCase();
  return list.some((e) => e === "*" || h === e.replace(/^\./, "") || h.endsWith("." + e.replace(/^\./, "")));
}
function proxyOf(host) {
  const raw = process.env.HTTPS_PROXY || process.env.https_proxy;
  if (!raw || bypass(host)) return null;
  return new URL(raw);
}
function send(url, body) {
  return new Promise((resolve, reject) => {
    const headers = { "Authorization": "Bearer " + TOKEN, "Content-Type": "application/json", "Accept": "application/json, text/event-stream", "Content-Length": Buffer.byteLength(body) };
    if (session) headers["Mcp-Session-Id"] = session;
    const port = url.port || 443;
    const proxy = proxyOf(url.hostname);
    const run = (socket) => {
      const options = { method: "POST", hostname: url.hostname, port: port, path: url.pathname + url.search, headers: headers, ca: CA, timeout: 120000 };
      if (socket) {
        // Node drops a new request whose socket already has unread bytes, and the TLS answer can arrive that early. TLS over a plain stream is not checked.
        const tunnel = stream.Duplex.from({ readable: socket, writable: socket });
        tunnel.on("error", () => {});
        options.createConnection = () => tls.connect(net.isIP(url.hostname.replace(/^\[|\]$/g, "")) ? { socket: tunnel, ca: CA } : { socket: tunnel, servername: url.hostname, ca: CA });
      }
      const req = https.request(options, (res) => {
        const chunks = [];
        res.on("data", (c) => chunks.push(c));
        res.on("end", () => resolve({ status: res.statusCode, headers: res.headers, body: Buffer.concat(chunks).toString("utf8") }));
      });
      req.on("timeout", () => req.destroy(new Error("timeout")));
      req.on("error", reject);
      req.end(body);
    };
    if (!proxy) { run(null); return; }
    const connectHeaders = {};
    if (proxy.username || proxy.password) connectHeaders["Proxy-Authorization"] = "Basic " + Buffer.from(decodeURIComponent(proxy.username) + ":" + decodeURIComponent(proxy.password)).toString("base64");
    const connect = http.request({ method: "CONNECT", hostname: proxy.hostname, port: proxy.port || 80, path: url.hostname + ":" + port, headers: connectHeaders, timeout: CONNECT_MS });
    connect.on("timeout", () => connect.destroy(new Error("proxy timeout")));
    connect.on("connect", (res, socket) => { if (res.statusCode === 200) { socket.setTimeout(0); run(socket); } else reject(new Error("proxy")); });
    connect.on("error", reject);
    connect.end();
  });
}
let chain = Promise.resolve();
readline.createInterface({ input: process.stdin }).on("line", (raw) => {
  const line = raw.trim();
  if (!line) return;
  chain = chain.then(async () => {
    let id = null;
    try { id = JSON.parse(line).id; } catch (e) { id = null; }
    const url = parse();
    if (!url) { fail(id, REFUSED); return; }
    try { loadCa(); } catch (e) { fail(id, CAFAIL); return; }
    try {
      const res = await send(url, line);
      if (res.headers["mcp-session-id"]) session = res.headers["mcp-session-id"];
      if (res.status < 200 || res.status > 299) { fail(id, "ShipLean answered HTTP " + res.status + "."); return; }
      if ((res.headers["content-type"] || "").includes("text/event-stream")) {
        res.body.split(/\r?\n/).filter((r) => r.startsWith("data:")).forEach((r) => out(r.slice(5).trim()));
      } else if (res.body.trim()) {
        out(res.body.replace(/\r?\n/g, ""));
      }
    } catch (e) { fail(id, "ShipLean could not be reached."); }
  });
});
""";

    private const string Shell = """
fail() {
  [ -n "$2" ] && printf '{"jsonrpc":"2.0","id":%s,"error":{"code":-32000,"message":"%s"}}\n' "$2" "$1"
  return 0
}
idof() {
  v=$(printf '%s' "$1" | grep -oE '"id" *: *("[^"]*"|[0-9]+) *} *$' | head -n 1 | sed 's/^"id" *: *//; s/ *} *$//')
  [ -n "$v" ] || v=$(printf '%s' "$1" | grep -oE '"id" *: *("[^"]*"|[0-9]+)' | head -n 1 | sed 's/^"id" *: *//')
  printf '%s' "$v"
}
if command -v python3 >/dev/null 2>&1 && python3 -c 'import ssl' >/dev/null 2>&1; then
  exec python3 -c '
""";

    private const string ShellAfterPython = """

'
fi
if command -v node >/dev/null 2>&1; then
  exec node -e '
""";

    private const string ShellAfterNode = """

'
fi
if command -v curl >/dev/null 2>&1; then
  umask 077
  tmp=$(mktemp -d) || exit 1
  trap 'rm -rf "$tmp"' EXIT
  trap 'rm -rf "$tmp"; exit 1' HUP INT TERM
  sid=""
  while IFS= read -r line; do
    [ -n "$line" ] || continue
    id=$(idof "$line")
    case "$SHIPLEAN_MCP_URL" in
      https://*@*) fail "ShipLean relay refused the URL: only an https ShipLean agent endpoint is allowed." "$id"; continue ;;
      https://*) ;;
      *) fail "ShipLean relay refused the URL: only an https ShipLean agent endpoint is allowed." "$id"; continue ;;
    esac
    printf 'Authorization: Bearer %s\nContent-Type: application/json\nAccept: application/json, text/event-stream\n' "$SHIPLEAN_TOKEN" > "$tmp/h"
    [ -n "$sid" ] && printf 'Mcp-Session-Id: %s\n' "$sid" >> "$tmp/h"
    printf '%s' "$line" > "$tmp/in"
    set -- -sS --proto =https --max-redirs 0 --max-time 120 -H @"$tmp/h" -D "$tmp/rh" -o "$tmp/body" -w '%{http_code}' --data-binary @"$tmp/in"
    [ -n "$SSL_CERT_FILE" ] && set -- "$@" --cacert "$SSL_CERT_FILE"
    code=$(curl -q "$@" "$SHIPLEAN_MCP_URL" 2>/dev/null)
    rm -f "$tmp/h"
    case "$code" in
      2??) ;;
      000) fail "ShipLean could not be reached." "$id"; continue ;;
      *) fail "ShipLean answered HTTP $code." "$id"; continue ;;
    esac
    new=$(grep -i '^mcp-session-id:' "$tmp/rh" | head -n 1 | sed 's/^[^:]*: *//' | tr -d '\r')
    [ -n "$new" ] && sid="$new"
    if grep -qi '^content-type: *text/event-stream' "$tmp/rh"; then
      sed -n 's/^data: *//p' "$tmp/body" | tr -d '\r'
    elif [ -s "$tmp/body" ]; then
      tr -d '\r\n' < "$tmp/body"
      printf '\n'
    fi
  done
  exit 0
fi
while IFS= read -r line; do
  id=$(idof "$line")
  fail "ShipLean relay needs python3 (with ssl), node or curl on the worker. Add one of them to the repo devcontainer image." "$id"
done
""";

    // The command argument of `sh -c`: python3 with ssl, else node, else curl, else an error for every call.
    public const string Launcher = Shell + Python + ShellAfterPython + Node + ShellAfterNode;
}
