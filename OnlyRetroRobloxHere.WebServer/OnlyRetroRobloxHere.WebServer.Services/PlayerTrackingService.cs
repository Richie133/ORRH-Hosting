using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.Json;
using System.Threading;
using OnlyRetroRobloxHere.Common;

namespace OnlyRetroRobloxHere.WebServer.Services;

internal class PlayerTrackingService
{
	private const int MaxPlayerNameRetries = 3;

	private Dictionary<int, string> _Players = new Dictionary<int, string>();

	public static PlayerTrackingService Default { get; set; } = new PlayerTrackingService();

	/// <summary>UDP port this server was asked to host on (set by Host.ashx), 0 if this isn't a server.</summary>
	public static int HostPort { get; set; }

	public void RegisterPlayer(int userId, string name)
	{
		lock (_Players)
		{
			_Players[userId] = name;
		}
		WriteServerStatus();
	}

	public void UnregisterPlayer(int userId)
	{
		lock (_Players)
		{
			if (!_Players.Remove(userId))
			{
				return;
			}
		}
		WriteServerStatus();
	}

	/// <summary>
	/// Publishes the live player list so the launcher can report it to a master server.
	/// Written to %LocalAppData%\OnlyRetroRobloxHere\ServerStatus\[client pid].json and port-[host port].json
	/// </summary>
	private void WriteServerStatus()
	{
		if (Program.WatchedProcessId == 0 && HostPort == 0)
		{
			return;
		}
		try
		{
			List<string> players;
			lock (_Players)
			{
				players = _Players.Values.ToList();
			}
			string directory = Path.Combine(PathHelper.UserAppData, "ServerStatus");
			Directory.CreateDirectory(directory);
			string json = JsonSerializer.Serialize(new
			{
				players = players,
				pid = Program.WatchedProcessId,
				port = HostPort,
				updated = DateTimeOffset.UtcNow
			});
			if (Program.WatchedProcessId != 0)
			{
				WriteAtomic(Path.Combine(directory, Program.WatchedProcessId + ".json"), json);
			}
			if (HostPort != 0)
			{
				WriteAtomic(Path.Combine(directory, "port-" + HostPort + ".json"), json);
			}
		}
		catch (Exception value)
		{
			Logger.Instance.Warn($"Failed to write server status: {value.Message}");
		}
	}

	private static void WriteAtomic(string path, string contents)
	{
		string text = path + ".tmp";
		File.WriteAllText(text, contents);
		File.Move(text, path, overwrite: true);
	}

	public string? GetPlayerNameFromId(int userId)
	{
		lock (_Players)
		{
			return _Players.TryGetValue(userId, out string? value) ? value : null;
		}
	}

	public string? GetPlayerNameFromIdSafe(int userId)
	{
		string playerNameFromId = GetPlayerNameFromId(userId);
		if (playerNameFromId != null)
		{
			return playerNameFromId;
		}
		for (int i = 0; i < MaxPlayerNameRetries; i++)
		{
			Thread.Sleep(100);
			playerNameFromId = GetPlayerNameFromId(userId);
			if (playerNameFromId != null)
			{
				return playerNameFromId;
			}
		}
		return null;
	}

	public int? GetPlayerIdFromName(string userName)
	{
		lock (_Players)
		{
			foreach (KeyValuePair<int, string> player in _Players)
			{
				if (player.Value == userName)
				{
					return player.Key;
				}
			}
		}
		return null;
	}
}
