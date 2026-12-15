using System;
using System.Collections.Generic;
using System.Net.Http;
using System.Net.Http.Json;
using System.Text.Json;
using System.Text.Json.Serialization;
using System.Threading;
using System.Threading.Tasks;

namespace OnlyRetroRobloxHere.Launcher;

internal class MasterServerListing
{
	public string Id { get; set; } = "";

	public string Name { get; set; } = "";

	public string Client { get; set; } = "";

	public string Map { get; set; } = "";

	public string Address { get; set; } = "";

	public int Port { get; set; }

	public int? Players { get; set; }

	public int? MaxPlayers { get; set; }

	public List<string> PlayerNames { get; set; } = new List<string>();

	public bool Auth { get; set; }

	public string Version { get; set; } = "";

	public long UptimeSeconds { get; set; }

	[JsonIgnore]
	public string FullAddress => $"{Address}:{Port}";

	[JsonIgnore]
	public string PlayersText
	{
		get
		{
			if (!Players.HasValue)
			{
				return "?";
			}
			if (!MaxPlayers.HasValue)
			{
				return Players.Value.ToString();
			}
			return $"{Players}/{MaxPlayers}";
		}
	}

	[JsonIgnore]
	public string PlayerNamesText
	{
		get
		{
			if (PlayerNames.Count != 0)
			{
				return string.Join(", ", PlayerNames);
			}
			return "No player names available";
		}
	}

	[JsonIgnore]
	public string DisplayName
	{
		get
		{
			if (!Auth)
			{
				return Name;
			}
			return "[Auth] " + Name;
		}
	}

	[JsonIgnore]
	public bool ClientInstalled => Clients.List.Contains(Client);
}

internal class MasterServerHeartbeat
{
	public string? Token { get; set; }

	public string Name { get; set; } = "";

	public string Client { get; set; } = "";

	public string Map { get; set; } = "";

	public int Port { get; set; }

	public int? Players { get; set; }

	public int? MaxPlayers { get; set; }

	public List<string>? PlayerNames { get; set; }

	public bool Auth { get; set; }

	public string Version { get; set; } = "";

	public string? Address { get; set; }
}

internal class MasterServerHeartbeatResult
{
	public string Id { get; set; } = "";

	public string Token { get; set; } = "";

	public string Address { get; set; } = "";

	public int Port { get; set; }

	public int Ttl { get; set; } = 60;
}

internal class MasterServerException : Exception
{
	public int StatusCode { get; }

	public MasterServerException(int statusCode, string message)
		: base(message)
	{
		StatusCode = statusCode;
	}
}

internal static class MasterServerClient
{
	private const string PasswordHeader = "X-ORRH-Master-Password";

	private static readonly JsonSerializerOptions JsonOptions = new JsonSerializerOptions
	{
		PropertyNamingPolicy = JsonNamingPolicy.CamelCase,
		PropertyNameCaseInsensitive = true,
		DefaultIgnoreCondition = JsonIgnoreCondition.WhenWritingNull
	};

	/// <summary>
	/// Accepts "1.2.3.4:5000", "master.example.com", or a full "http(s)://..." URL.
	/// </summary>
	public static string? NormaliseBaseUrl(string? address)
	{
		if (string.IsNullOrWhiteSpace(address))
		{
			return null;
		}
		string text = address.Trim().TrimEnd('/');
		if (!text.StartsWith("http://", StringComparison.OrdinalIgnoreCase) && !text.StartsWith("https://", StringComparison.OrdinalIgnoreCase))
		{
			text = "http://" + text;
		}
		if (!Uri.TryCreate(text, UriKind.Absolute, out Uri? _))
		{
			return null;
		}
		return text;
	}

	private static string RequireBaseUrl(string address)
	{
		return NormaliseBaseUrl(address) ?? throw new MasterServerException(0, "Master server address is not valid.");
	}

	private static async Task<MasterServerException> ToException(HttpResponseMessage response, CancellationToken token)
	{
		string message = $"Master server returned {(int)response.StatusCode} {response.ReasonPhrase}";
		try
		{
			using JsonDocument jsonDocument = JsonDocument.Parse(await response.Content.ReadAsStringAsync(token));
			if (jsonDocument.RootElement.ValueKind == JsonValueKind.Object && jsonDocument.RootElement.TryGetProperty("error", out var value))
			{
				message = value.GetString() ?? message;
			}
		}
		catch
		{
		}
		return new MasterServerException((int)response.StatusCode, message);
	}

	public static async Task<List<MasterServerListing>> GetServersAsync(string address, CancellationToken token = default(CancellationToken))
	{
		using HttpResponseMessage response = await Http.Client.GetAsync(RequireBaseUrl(address) + "/v1/servers", token);
		if (!response.IsSuccessStatusCode)
		{
			throw await ToException(response, token);
		}
		return (await response.Content.ReadFromJsonAsync<List<MasterServerListing>>(JsonOptions, token)) ?? new List<MasterServerListing>();
	}

	public static async Task<MasterServerHeartbeatResult> HeartbeatAsync(string address, string? password, MasterServerHeartbeat heartbeat, CancellationToken token = default(CancellationToken))
	{
		using HttpRequestMessage request = new HttpRequestMessage(HttpMethod.Post, RequireBaseUrl(address) + "/v1/servers/heartbeat");
		request.Content = JsonContent.Create(heartbeat, null, JsonOptions);
		if (!string.IsNullOrEmpty(password))
		{
			request.Headers.Add(PasswordHeader, password);
		}
		using HttpResponseMessage response = await Http.Client.SendAsync(request, token);
		if (!response.IsSuccessStatusCode)
		{
			throw await ToException(response, token);
		}
		return (await response.Content.ReadFromJsonAsync<MasterServerHeartbeatResult>(JsonOptions, token)) ?? throw new MasterServerException(0, "Master server sent an empty response.");
	}

	public static async Task UnregisterAsync(string address, string token, CancellationToken cancellationToken = default(CancellationToken))
	{
		using HttpResponseMessage response = await Http.Client.PostAsync(RequireBaseUrl(address) + "/v1/servers/unregister", JsonContent.Create(new { token }, null, JsonOptions), cancellationToken);
	}
}
