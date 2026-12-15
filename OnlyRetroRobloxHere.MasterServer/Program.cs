using System.Net;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using Microsoft.AspNetCore.HttpOverrides;
using Microsoft.Extensions.Options;
using OnlyRetroRobloxHere.MasterServer;

WebApplicationBuilder builder = WebApplication.CreateBuilder(args);
builder.Services.Configure<MasterOptions>(builder.Configuration.GetSection("Master"));
builder.Services.AddSingleton<ServerRegistry>();
builder.Services.ConfigureHttpJsonOptions(o =>
{
	o.SerializerOptions.PropertyNamingPolicy = JsonNamingPolicy.CamelCase;
});
builder.Services.Configure<ForwardedHeadersOptions>(o =>
{
	o.ForwardedHeaders = ForwardedHeaders.XForwardedFor | ForwardedHeaders.XForwardedProto;
	// Only used when Master:TrustForwardedHeaders is on; the proxy is expected to be the only thing reaching this port.
	o.KnownNetworks.Clear();
	o.KnownProxies.Clear();
});

WebApplication app = builder.Build();
MasterOptions startupOptions = app.Services.GetRequiredService<IOptions<MasterOptions>>().Value;
if (startupOptions.TrustForwardedHeaders)
{
	app.UseForwardedHeaders();
}

app.Logger.LogInformation("ORRH master server starting. Host password {State}. Address override {Override}.",
	string.IsNullOrEmpty(startupOptions.HostPassword) ? "OFF" : "ON",
	startupOptions.AllowAddressOverride ? "allowed" : "disabled");

static IPAddress SourceIp(HttpContext ctx)
{
	IPAddress ip = ctx.Connection.RemoteIpAddress ?? IPAddress.Loopback;
	return ip.IsIPv4MappedToIPv6 ? ip.MapToIPv4() : ip;
}

static bool PasswordOk(HttpContext ctx, MasterOptions options)
{
	if (string.IsNullOrEmpty(options.HostPassword))
	{
		return true;
	}
	string given = ctx.Request.Headers["X-ORRH-Master-Password"].ToString();
	byte[] a = SHA256.HashData(Encoding.UTF8.GetBytes(given));
	byte[] b = SHA256.HashData(Encoding.UTF8.GetBytes(options.HostPassword));
	return CryptographicOperations.FixedTimeEquals(a, b);
}

app.MapGet("/health", () => Results.Ok(new { ok = true }));

app.MapGet("/v1/info", (IOptionsMonitor<MasterOptions> options) => Results.Ok(new
{
	name = "ORRH Master Server",
	version = typeof(MasterOptions).Assembly.GetName().Version?.ToString(3),
	title = options.CurrentValue.Title,
	passwordRequired = !string.IsNullOrEmpty(options.CurrentValue.HostPassword),
	ttl = options.CurrentValue.ServerTtlSeconds
}));

app.MapGet("/v1/servers", (ServerRegistry registry) => Results.Ok(registry.List()));

app.MapPost("/v1/servers/heartbeat", (HttpContext ctx, HeartbeatRequest request, ServerRegistry registry, IOptionsMonitor<MasterOptions> options) =>
{
	if (!PasswordOk(ctx, options.CurrentValue))
	{
		return Results.Json(new { error = "Wrong or missing master server password." }, statusCode: 401);
	}
	try
	{
		return Results.Ok(registry.Heartbeat(request, SourceIp(ctx)));
	}
	catch (HeartbeatException ex)
	{
		return Results.Json(new { error = ex.Message }, statusCode: ex.StatusCode);
	}
});

app.MapPost("/v1/servers/unregister", (HttpContext ctx, UnregisterRequest request, ServerRegistry registry) =>
	registry.Unregister(request.Token, SourceIp(ctx)) ? Results.Ok(new { ok = true }) : Results.NotFound(new { error = "Unknown token." }));

app.MapGet("/", (ServerRegistry registry, IOptionsMonitor<MasterOptions> options) =>
{
	static string E(string? s) => WebUtility.HtmlEncode(s ?? "");
	List<ServerListing> servers = registry.List();
	StringBuilder rows = new();
	foreach (ServerListing s in servers)
	{
		string players = s.Players.HasValue ? (s.MaxPlayers.HasValue ? $"{s.Players}/{s.MaxPlayers}" : s.Players.ToString()!) : "?";
		string who = s.PlayerNames.Count > 0 ? $" title=\"{E(string.Join(", ", s.PlayerNames))}\"" : "";
		rows.Append($"<tr><td>{(s.Auth ? "&#128274; " : "")}{E(s.Name)}</td><td>{E(s.Client)}</td><td>{E(s.Map)}</td><td{who}>{E(players)}</td><td><code>{E(s.Address)}:{s.Port}</code></td></tr>");
	}
	if (servers.Count == 0)
	{
		rows.Append("<tr><td colspan=\"5\" class=\"empty\">No servers online right now.</td></tr>");
	}
	string html = $$"""
	<!DOCTYPE html>
	<html lang="en"><head><meta charset="utf-8"><meta name="viewport" content="width=device-width,initial-scale=1">
	<meta http-equiv="refresh" content="15"><title>{{E(options.CurrentValue.Title)}}</title>
	<style>
	body{margin:0;background:#000;color:#fff;font:14px Verdana,sans-serif}
	header{background:linear-gradient(#2a6fd6,#0b3d91);padding:14px 20px;border-bottom:2px solid #fff}
	h1{margin:0;font-size:22px}
	main{padding:16px 20px}
	table{width:100%;border-collapse:collapse;background:#111}
	th,td{border:1px solid #444;padding:6px 8px;text-align:left}
	th{background:#222}
	tr:hover td{background:#1b2a44}
	code{color:#9cf}
	.empty{text-align:center;color:#999;padding:20px}
	p{color:#aaa}
	</style></head><body>
	<header><h1>{{E(options.CurrentValue.Title)}}</h1></header>
	<main>
	<p>{{servers.Count}} server(s) online. Join from ORRH: Play &rarr; Open Server Browser, or paste the address into Server Address. This page refreshes every 15 seconds.</p>
	<table><thead><tr><th>Name</th><th>Client</th><th>Map</th><th>Players</th><th>Address</th></tr></thead><tbody>{{rows}}</tbody></table>
	</main></body></html>
	""";
	return Results.Content(html, "text/html; charset=utf-8");
});

app.Run();
