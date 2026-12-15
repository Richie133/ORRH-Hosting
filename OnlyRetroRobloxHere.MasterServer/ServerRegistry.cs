using System.Collections.Concurrent;
using System.Net;
using System.Security.Cryptography;
using System.Text.RegularExpressions;
using Microsoft.Extensions.Options;

namespace OnlyRetroRobloxHere.MasterServer;

public record HeartbeatRequest
{
	public string? Token { get; init; }
	public string? Name { get; init; }
	public string? Client { get; init; }
	public string? Map { get; init; }
	public int Port { get; init; }
	public int? Players { get; init; }
	public int? MaxPlayers { get; init; }
	public List<string>? PlayerNames { get; init; }
	public bool Auth { get; init; }
	public string? Version { get; init; }
	public string? Address { get; init; }
}

public record HeartbeatResponse(string Id, string Token, string Address, int Port, int Ttl);

public record UnregisterRequest(string? Token);

public record ServerListing
{
	public required string Id { get; init; }
	public required string Name { get; init; }
	public required string Client { get; init; }
	public required string Map { get; init; }
	public required string Address { get; init; }
	public required int Port { get; init; }
	public int? Players { get; init; }
	public int? MaxPlayers { get; init; }
	public List<string> PlayerNames { get; init; } = new();
	public bool Auth { get; init; }
	public string Version { get; init; } = "";
	public long UptimeSeconds { get; init; }
	public DateTimeOffset LastSeen { get; init; }
}

internal class ServerEntry
{
	public required string Id { get; init; }
	public required string Token { get; init; }
	public required IPAddress SourceIp { get; init; }
	public required DateTimeOffset Created { get; init; }
	public DateTimeOffset LastSeen { get; set; }
	public required ServerListing Listing { get; set; }
}

public class HeartbeatException : Exception
{
	public int StatusCode { get; }

	public HeartbeatException(int statusCode, string message) : base(message)
	{
		StatusCode = statusCode;
	}
}

public partial class ServerRegistry
{
	private readonly ConcurrentDictionary<string, ServerEntry> _byToken = new();
	private readonly object _writeLock = new();
	private readonly IOptionsMonitor<MasterOptions> _options;
	private readonly ILogger<ServerRegistry> _logger;

	public ServerRegistry(IOptionsMonitor<MasterOptions> options, ILogger<ServerRegistry> logger)
	{
		_options = options;
		_logger = logger;
	}

	private MasterOptions Options => _options.CurrentValue;

	[GeneratedRegex(@"^[A-Za-z0-9.\-:\[\]]{1,253}$")]
	private static partial Regex AddressRegex();

	private static string Clean(string? value, int max, string fallback)
	{
		if (string.IsNullOrWhiteSpace(value))
		{
			return fallback;
		}
		string cleaned = new string(value.Where(c => !char.IsControl(c)).ToArray()).Trim();
		if (cleaned.Length == 0)
		{
			return fallback;
		}
		return cleaned.Length > max ? cleaned[..max] : cleaned;
	}

	private static string NewSecret(int bytes) => Convert.ToHexString(RandomNumberGenerator.GetBytes(bytes)).ToLowerInvariant();

	public HeartbeatResponse Heartbeat(HeartbeatRequest request, IPAddress sourceIp)
	{
		if (request.Port < 1 || request.Port > 65535)
		{
			throw new HeartbeatException(400, "Port must be between 1 and 65535.");
		}
		string address = sourceIp.IsIPv4MappedToIPv6 ? sourceIp.MapToIPv4().ToString() : sourceIp.ToString();
		if (!string.IsNullOrWhiteSpace(request.Address) && Options.AllowAddressOverride)
		{
			string requested = request.Address.Trim();
			if (!AddressRegex().IsMatch(requested))
			{
				throw new HeartbeatException(400, "Advertised address is not a valid IP or hostname.");
			}
			address = requested;
		}
		DateTimeOffset now = DateTimeOffset.UtcNow;
		List<string> playerNames = (request.PlayerNames ?? new List<string>())
			.Take(100)
			.Select(n => Clean(n, 32, ""))
			.Where(n => n.Length > 0)
			.ToList();
		int? players = request.Players ?? (request.PlayerNames != null ? playerNames.Count : null);

		lock (_writeLock)
		{
			Prune();
			ServerEntry? entry = null;
			if (!string.IsNullOrEmpty(request.Token))
			{
				_byToken.TryGetValue(request.Token, out entry);
				if (entry != null && !entry.SourceIp.Equals(sourceIp))
				{
					// A token only works from the IP that registered it, so a leaked token can't hijack a listing.
					throw new HeartbeatException(403, "Token belongs to a different host.");
				}
			}
			if (entry == null)
			{
				if (_byToken.Count >= Options.MaxServers)
				{
					throw new HeartbeatException(503, "Master server is full.");
				}
				int fromThisIp = _byToken.Values.Count(e => e.SourceIp.Equals(sourceIp));
				if (fromThisIp >= Options.MaxServersPerIp)
				{
					throw new HeartbeatException(429, $"Too many servers from your IP (limit {Options.MaxServersPerIp}).");
				}
				string id;
				do
				{
					id = NewSecret(4);
				}
				while (_byToken.Values.Any(e => e.Id == id));
				entry = new ServerEntry
				{
					Id = id,
					Token = NewSecret(32),
					SourceIp = sourceIp,
					Created = now,
					LastSeen = now,
					Listing = null!
				};
				_byToken[entry.Token] = entry;
				_logger.LogInformation("Registered server {Id} \"{Name}\" at {Address}:{Port} from {Source}", id, request.Name, address, request.Port, sourceIp);
			}
			entry.LastSeen = now;
			entry.Listing = new ServerListing
			{
				Id = entry.Id,
				Name = Clean(request.Name, 50, "ORRH Server"),
				Client = Clean(request.Client, 32, "Unknown"),
				Map = Clean(request.Map, 100, "Unknown"),
				Address = address,
				Port = request.Port,
				Players = players is < 0 ? 0 : players,
				MaxPlayers = request.MaxPlayers is > 0 ? request.MaxPlayers : null,
				PlayerNames = playerNames,
				Auth = request.Auth,
				Version = Clean(request.Version, 32, ""),
				UptimeSeconds = (long)(now - entry.Created).TotalSeconds,
				LastSeen = now
			};
			return new HeartbeatResponse(entry.Id, entry.Token, address, request.Port, Options.ServerTtlSeconds);
		}
	}

	public bool Unregister(string? token, IPAddress sourceIp)
	{
		if (string.IsNullOrEmpty(token))
		{
			return false;
		}
		lock (_writeLock)
		{
			if (_byToken.TryGetValue(token, out ServerEntry? entry) && entry.SourceIp.Equals(sourceIp))
			{
				_byToken.TryRemove(token, out _);
				_logger.LogInformation("Unregistered server {Id}", entry.Id);
				return true;
			}
		}
		return false;
	}

	public List<ServerListing> List()
	{
		lock (_writeLock)
		{
			Prune();
		}
		DateTimeOffset now = DateTimeOffset.UtcNow;
		return _byToken.Values
			.Select(e => e.Listing with { UptimeSeconds = (long)(now - e.Created).TotalSeconds })
			.OrderByDescending(l => l.Players ?? 0)
			.ThenBy(l => l.Name, StringComparer.OrdinalIgnoreCase)
			.ToList();
	}

	public void Prune()
	{
		DateTimeOffset cutoff = DateTimeOffset.UtcNow.AddSeconds(-Options.ServerTtlSeconds);
		foreach (var pair in _byToken)
		{
			if (pair.Value.LastSeen < cutoff && _byToken.TryRemove(pair.Key, out ServerEntry? removed))
			{
				_logger.LogInformation("Server {Id} timed out", removed.Id);
			}
		}
	}
}
