# Findings: setup

Findings counts what people and agents use in an app and shows the counts in this ShipLean project. `@shiplean/findings` counts what people do in a web app. `ShipLean.Findings.Mcp` counts the tool calls of an ASP.NET Core MCP server. Add what the app needs.

## The app's name

Both take the app's name. It must be the app name in this project's Settings (capitals don't matter); `findings_report` answers it as `app`. Write it as a constant, the same in web, server and every installation. Never build it from a host name or environment: installations are told apart by host.

## Web app

```sh
npm install @shiplean/findings
```

```ts
import { findings } from '@shiplean/findings';

// Once, when you know who is signed in and what the admin chose.
if (settings.findingsEnabled) {
  findings.start({ app: 'ExampleApp', person: user.id });
}
```

- `person` is your own id for the signed-in person, never a name or an email address. The collector keeps only a hash. Without a person, `start` sends nothing.
- A blank name, or one over 60 characters, sends nothing either. The console says `findings: not started`. A name that matches no project is answered 404, and the counts are lost.
- Reload the page on sign-out, or uses go on under the person before.
- If the app has a content security policy, allow the collector: `connect-src 'self' https://shiplean.app`.

## MCP server

```sh
dotnet add package ShipLean.Findings.Mcp
```

```csharp
using ShipLean.Findings.Mcp;

builder.Services.AddMcpServer()
    .WithFindings("ExampleApp") // first, before any other call-tool filter
    .WithHttpTransport(options => options.Stateless = true)
    .WithToolsFromAssembly();
```

Behind a proxy, take the forwarded host, or every installation shows up under its internal one:

```csharp
using Microsoft.AspNetCore.HttpOverrides;

app.UseForwardedHeaders(new ForwardedHeadersOptions { ForwardedHeaders = ForwardedHeaders.XForwardedHost });
```

Only a proxy on the same machine is trusted; name any other in `KnownProxies` or `KnownIPNetworks`. If the app already forwards headers, add the host to those options.

## The admin's notice and switch

Both packages send without asking first. Tell the app's admin that it is on and what is sent (which features are used, how often, and a person's id that is kept as a hash), and give them a setting to turn it off. Off means:

- web: don't call `findings.start`. An open page keeps sending until it is reloaded.
- server: set `Findings:Enabled` to `false`.

The server reads both settings from its configuration:

| Setting | Default | |
|---|---|---|
| `Findings:Enabled` | `true` | `false` stops sending |
| `Findings:Collector` | `https://shiplean.app/v1/findings` | Where the counts go |

On the web, `start` takes a `collector` option in place of `Findings:Collector`.

## The app's own tests

The packages send from everywhere, test runs included, so tests must not reach other hosts. In Playwright:

```ts
await context.route(
  (url) => !['localhost', '127.0.0.1'].includes(url.hostname),
  (route) => route.abort(),
);
```

This doesn't see what the server sends. Run server tests with no way out to other hosts, or give them a local `Findings:Collector`.

## Check that it arrives

A check by hand sends real counts, and a name stays for good, so use the final names.

- Web: use a feature and wait 10 seconds. The network panel shows a POST to `/v1/findings` answered `204`. 404 means the app name doesn't match. After a failure the library pauses, so reload once fixed.
- Server: call a tool and wait 10 seconds. A failure logs `Findings can't be sent`. Restart once fixed.
- Then look at the project's Findings page.
