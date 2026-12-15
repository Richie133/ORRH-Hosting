namespace OnlyRetroRobloxHere.MasterServer;

public class MasterOptions
{
	/// <summary>If set, hosts must send this in the X-ORRH-Master-Password header to list a server. Browsing stays public.</summary>
	public string HostPassword { get; set; } = "";

	/// <summary>Lets hosts advertise a different address than the one they connect from (needed for Playit/tunnels).</summary>
	public bool AllowAddressOverride { get; set; } = true;

	/// <summary>A server disappears this many seconds after its last heartbeat.</summary>
	public int ServerTtlSeconds { get; set; } = 60;

	public int MaxServersPerIp { get; set; } = 10;

	public int MaxServers { get; set; } = 500;

	/// <summary>Turn on only when running behind a reverse proxy (nginx, Caddy, Cloudflare) so the real client IP is used.</summary>
	public bool TrustForwardedHeaders { get; set; }

	public string Title { get; set; } = "ORRH Server Browser";
}
