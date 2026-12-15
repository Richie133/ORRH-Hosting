using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Text.Json;
using System.Threading;
using System.Threading.Tasks;
using OnlyRetroRobloxHere.Common;

namespace OnlyRetroRobloxHere.Launcher;

internal class ServerAnnounceInfo
{
	public string MasterServerAddress { get; set; } = "";

	public string? MasterServerPassword { get; set; }

	public string Name { get; set; } = "";

	public string Client { get; set; } = "";

	public string Map { get; set; } = "";

	public int Port { get; set; }

	public string? PublicAddress { get; set; }

	public int? MaxPlayers { get; set; }

	public bool Auth { get; set; }
}

/// <summary>
/// Keeps a hosted server listed on a master server for as long as the server process is alive.
/// </summary>
internal sealed class ServerAnnouncer : IDisposable
{
	private static readonly TimeSpan MinInterval = TimeSpan.FromSeconds(5.0);

	private static readonly object _currentLock = new object();

	private static ServerAnnouncer? _current;

	private readonly int _processId;

	private readonly ServerAnnounceInfo _info;

	private readonly CancellationTokenSource _cts = new CancellationTokenSource();

	private string? _token;

	private int _disposed;

	public event Action<string>? StatusChanged;

	public string Status { get; private set; } = "Not listed";

	public Task Completion { get; private set; } = Task.CompletedTask;

	/// <summary>Folder the ORRH web server writes the live player list of each hosted server into.</summary>
	public static string StatusDirectory => Path.Combine(PathHelper.UserAppData, "ServerStatus");

	public ServerAnnouncer(int processId, ServerAnnounceInfo info)
	{
		_processId = processId;
		_info = info;
	}

	/// <summary>Starts announcing, replacing any previous announcer (the launcher only hosts one server at a time).</summary>
	public static ServerAnnouncer StartNew(int processId, ServerAnnounceInfo info, Action<string>? onStatus = null)
	{
		ServerAnnouncer serverAnnouncer = new ServerAnnouncer(processId, info);
		if (onStatus != null)
		{
			serverAnnouncer.StatusChanged += onStatus;
		}
		ServerAnnouncer? previous;
		lock (_currentLock)
		{
			previous = _current;
			_current = serverAnnouncer;
		}
		previous?.Dispose();
		serverAnnouncer.Start();
		return serverAnnouncer;
	}

	private void SetStatus(string status)
	{
		Status = status;
		Logger.Instance.Info("[MasterServer] " + status);
		try
		{
			this.StatusChanged?.Invoke(status);
		}
		catch (Exception value)
		{
			Logger.Instance.Warn($"[MasterServer] Status handler failed: {value}");
		}
	}

	public void Start()
	{
		Completion = Task.Run(() => RunAsync(_cts.Token));
	}

	private bool IsProcessAlive()
	{
		try
		{
			using Process process = Process.GetProcessById(_processId);
			return !process.HasExited;
		}
		catch
		{
			return false;
		}
	}

	private List<string>? ReadPlayerNames()
	{
		try
		{
			string path = Path.Combine(StatusDirectory, _processId + ".json");
			if (!File.Exists(path))
			{
				return null;
			}
			using FileStream utf8Json = new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.ReadWrite | FileShare.Delete);
			using JsonDocument jsonDocument = JsonDocument.Parse(utf8Json);
			if (!jsonDocument.RootElement.TryGetProperty("players", out var value) || value.ValueKind != JsonValueKind.Array)
			{
				return null;
			}
			List<string> list = new List<string>();
			foreach (JsonElement item in value.EnumerateArray())
			{
				string? @string = item.GetString();
				if (!string.IsNullOrEmpty(@string))
				{
					list.Add(@string);
				}
			}
			return list;
		}
		catch (Exception value2)
		{
			Logger.Instance.Debug($"[MasterServer] Could not read player list: {value2.Message}");
			return null;
		}
	}

	private MasterServerHeartbeat BuildHeartbeat()
	{
		List<string>? list = ReadPlayerNames();
		return new MasterServerHeartbeat
		{
			Token = _token,
			Name = _info.Name,
			Client = _info.Client,
			Map = _info.Map,
			Port = _info.Port,
			Players = list?.Count,
			PlayerNames = list,
			MaxPlayers = _info.MaxPlayers,
			Auth = _info.Auth,
			Version = Utils.Version,
			Address = (string.IsNullOrWhiteSpace(_info.PublicAddress) ? null : _info.PublicAddress.Trim())
		};
	}

	private async Task RunAsync(CancellationToken token)
	{
		TimeSpan delay = TimeSpan.FromSeconds(15.0);
		int failures = 0;
		SetStatus("Contacting master server...");
		try
		{
			while (!token.IsCancellationRequested && IsProcessAlive())
			{
				try
				{
					MasterServerHeartbeatResult result = await MasterServerClient.HeartbeatAsync(_info.MasterServerAddress, _info.MasterServerPassword, BuildHeartbeat(), token);
					bool firstListing = _token == null;
					_token = result.Token;
					failures = 0;
					// Heartbeat at roughly a third of the master's timeout so one dropped request doesn't delist us.
					delay = TimeSpan.FromSeconds(Math.Clamp(result.Ttl / 3.0, MinInterval.TotalSeconds, 30.0));
					if (firstListing)
					{
						SetStatus($"Listed as {result.Address}:{result.Port}");
					}
				}
				catch (OperationCanceledException) when (token.IsCancellationRequested)
				{
					break;
				}
				catch (MasterServerException ex) when (ex.StatusCode == 401 || ex.StatusCode == 400)
				{
					// Wrong password or rejected details won't fix themselves; stop instead of spamming.
					SetStatus("Master server refused listing: " + ex.Message);
					return;
				}
				catch (MasterServerException ex2) when (ex2.StatusCode == 403)
				{
					// Our IP changed since we registered; register again from scratch.
					_token = null;
					SetStatus("Re-registering with master server...");
				}
				catch (Exception ex3)
				{
					failures++;
					SetStatus($"Master server unreachable ({failures}): {ex3.Message}");
				}
				await Task.Delay((failures > 0) ? TimeSpan.FromSeconds(Math.Min(60, 5 * failures)) : delay, token);
			}
		}
		catch (OperationCanceledException)
		{
		}
		finally
		{
			await UnregisterAsync();
		}
	}

	private async Task UnregisterAsync()
	{
		string? token = Interlocked.Exchange(ref _token, null);
		try
		{
			File.Delete(Path.Combine(StatusDirectory, _processId + ".json"));
		}
		catch
		{
		}
		if (token == null)
		{
			return;
		}
		try
		{
			using CancellationTokenSource cancellationTokenSource = new CancellationTokenSource(TimeSpan.FromSeconds(5.0));
			await MasterServerClient.UnregisterAsync(_info.MasterServerAddress, token, cancellationTokenSource.Token);
			SetStatus("Server removed from master server");
		}
		catch (Exception ex)
		{
			SetStatus("Could not unlist server (it will time out on its own): " + ex.Message);
		}
	}

	public void Dispose()
	{
		if (Interlocked.Exchange(ref _disposed, 1) != 0)
		{
			return;
		}
		_cts.Cancel();
		try
		{
			Completion.Wait(TimeSpan.FromSeconds(6.0));
		}
		catch
		{
		}
		_cts.Dispose();
		lock (_currentLock)
		{
			if (_current == this)
			{
				_current = null;
			}
		}
	}

	/// <summary>Stops and unlists whatever server is currently being announced (used on launcher exit).</summary>
	public static void StopCurrent()
	{
		ServerAnnouncer? current;
		lock (_currentLock)
		{
			current = _current;
		}
		current?.Dispose();
	}
}
