using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Runtime.InteropServices;
using System.Threading;
using System.Threading.Tasks;
using System.Windows;
using OnlyRetroRobloxHere.Common;
using OnlyRetroRobloxHere.Launcher.Enums;
using OnlyRetroRobloxHere.Launcher.Models;
using OnlyRetroRobloxHere.Launcher.UI;

namespace OnlyRetroRobloxHere.Launcher;

/// <summary>
/// Headless hosting for VPS / always-on machines:
///   OnlyRetroRobloxHere.exe --dedicated --client 2010M --map "Crossroads.rbxl" --port 53640 --name "My Server" --master 203.0.113.5:5000
/// No launcher window is shown; the server restarts itself if it crashes and stays listed on the master server.
/// </summary>
internal static class DedicatedServer
{
	private class Options
	{
		public string? Client;

		public string? Map;

		public ushort Port = 53640;

		public string? Name;

		public string? Master;

		public string? MasterPassword;

		public string? PublicIp;

		public int? PublicPort;

		public int? MaxPlayers;

		public bool Auth;

		public bool AutoSave;

		public bool Render;

		public bool Hidden;

		public bool Restart = true;

		public bool NoList;
	}

	private const string Usage = "Only Retro Roblox Here - dedicated server mode\n\nUsage:\n  OnlyRetroRobloxHere.exe --dedicated --client <client> --map <map> [options]\n\nRequired:\n  --client <name>            Client folder name, e.g. 2010M (see data\\clients)\n  --map <path>               Map path relative to the maps folder, e.g. \"Crossroads.rbxl\"\n\nOptions:\n  --port <port>              UDP port to host on (default 53640)\n  --name <text>              Name shown in the server browser\n  --master <address>         Master server to list on, e.g. 203.0.113.5:5000 (default: launcher setting)\n  --master-password <pw>     Master server host password (default: launcher setting)\n  --no-list                  Don't list on a master server\n  --public-ip <address>      Address players should connect to (default: the IP the master sees)\n  --public-port <port>       Port players should connect to (default: --port)\n  --max-players <n>          Max players to show in the server browser\n  --auth                     Enable ORRH key authorization\n  --autosave                 Enable auto save\n  --render                   Keep 3D rendering on (default: off, needed on VPSes without a GPU)\n  --hidden                   Hide the Roblox server window\n  --no-restart               Don't restart the server when it closes or crashes\n";

	private static readonly TimeSpan RestartDelay = TimeSpan.FromSeconds(5.0);

	private static readonly TimeSpan QuickExit = TimeSpan.FromSeconds(30.0);

	private const int MaxQuickExits = 5;

	private static volatile bool _stopRequested;

	private static Process? _serverProcess;

	private static ServerAnnouncer? _announcer;

	private static readonly List<PosixSignalRegistration> _signals = new List<PosixSignalRegistration>();

	[DllImport("kernel32.dll", SetLastError = true)]
	private static extern bool AllocConsole();

	[DllImport("kernel32.dll", SetLastError = true)]
	private static extern bool AttachConsole(int dwProcessId);

	[DllImport("kernel32.dll")]
	private static extern IntPtr GetConsoleWindow();

	public static bool IsRequested(string[] args)
	{
		return args.Any((string a) => string.Equals(a, "--dedicated", StringComparison.OrdinalIgnoreCase));
	}

	private static void SetupConsole()
	{
		if (!OperatingSystem.IsWindows())
		{
			return;
		}
		if (GetConsoleWindow() == IntPtr.Zero && !AttachConsole(-1))
		{
			AllocConsole();
		}
		// The launcher is a GUI app, so Console.Out was bound to nothing at startup. Rebind it to the console we now own.
		StreamWriter streamWriter = new StreamWriter(Console.OpenStandardOutput());
		streamWriter.AutoFlush = true;
		Console.SetOut(streamWriter);
		StreamWriter streamWriter2 = new StreamWriter(Console.OpenStandardError());
		streamWriter2.AutoFlush = true;
		Console.SetError(streamWriter2);
		try
		{
			Console.Title = "ORRH Dedicated Server";
		}
		catch
		{
		}
	}

	private static string? Next(string[] args, ref int i, string name)
	{
		if (i + 1 >= args.Length)
		{
			throw new ArgumentException(name + " needs a value");
		}
		i++;
		return args[i];
	}

	private static ushort ParsePort(string? value, string name)
	{
		if (!ushort.TryParse(value, out var result) || result == 0)
		{
			throw new ArgumentException(name + " must be a port from 1-65535");
		}
		return result;
	}

	private static Options Parse(string[] args)
	{
		Options options = new Options();
		for (int i = 0; i < args.Length; i++)
		{
			string text = args[i];
			switch (text.ToLowerInvariant())
			{
			case "--dedicated":
				break;
			case "--client":
				options.Client = Next(args, ref i, text);
				break;
			case "--map":
				options.Map = Next(args, ref i, text);
				break;
			case "--port":
				options.Port = ParsePort(Next(args, ref i, text), text);
				break;
			case "--name":
				options.Name = Next(args, ref i, text);
				break;
			case "--master":
				options.Master = Next(args, ref i, text);
				break;
			case "--master-password":
				options.MasterPassword = Next(args, ref i, text);
				break;
			case "--public-ip":
				options.PublicIp = Next(args, ref i, text);
				break;
			case "--public-port":
				options.PublicPort = ParsePort(Next(args, ref i, text), text);
				break;
			case "--max-players":
			{
				if (!int.TryParse(Next(args, ref i, text), out var result) || result < 1)
				{
					throw new ArgumentException("--max-players must be a positive number");
				}
				options.MaxPlayers = result;
				break;
			}
			case "--auth":
				options.Auth = true;
				break;
			case "--autosave":
				options.AutoSave = true;
				break;
			case "--render":
				options.Render = true;
				break;
			case "--hidden":
				options.Hidden = true;
				break;
			case "--no-restart":
				options.Restart = false;
				break;
			case "--no-list":
				options.NoList = true;
				break;
			case "--help":
			case "-h":
			case "/?":
				throw new ArgumentException("");
			default:
				throw new ArgumentException("Unknown option " + text);
			}
		}
		if (string.IsNullOrWhiteSpace(options.Client))
		{
			throw new ArgumentException("--client is required");
		}
		if (string.IsNullOrWhiteSpace(options.Map))
		{
			throw new ArgumentException("--map is required");
		}
		return options;
	}

	private static void Print(string message)
	{
		Logger.Instance.Info("[Dedicated] " + message);
	}

	private static void PrintError(string message)
	{
		Logger.Instance.Error("[Dedicated] " + message);
	}

	private static TreePathItem BuildMapItem(string relativePath)
	{
		string[] array = relativePath.Split(new char[2] { '\\', '/' }, StringSplitOptions.RemoveEmptyEntries);
		TreePathItem? treePathItem = null;
		for (int i = 0; i < array.Length; i++)
		{
			TreePathItem treePathItem2 = ((i == array.Length - 1) ? new TreePathFileItem() : new TreePathDirectoryItem());
			treePathItem2.Name = array[i];
			treePathItem2.Parent = treePathItem;
			if (treePathItem is TreePathDirectoryItem treePathDirectoryItem)
			{
				treePathDirectoryItem.Items.Add(treePathItem2);
			}
			treePathItem = treePathItem2;
		}
		return treePathItem ?? throw new ArgumentException("--map is empty");
	}

	private static string ResolveMap(string map)
	{
		string fullPath = Path.GetFullPath(Utils.GetMapsDirectory());
		string text = (Path.IsPathRooted(map) ? Path.GetFullPath(map) : Path.GetFullPath(Path.Combine(fullPath, map)));
		string text2 = Path.GetRelativePath(fullPath, text);
		if (text2.StartsWith("..") || Path.IsPathRooted(text2))
		{
			throw new ArgumentException("Map must be inside the maps folder (" + fullPath + ")");
		}
		if (!File.Exists(text))
		{
			string[] source = (Directory.Exists(fullPath) ? (from f in Directory.EnumerateFiles(fullPath, "*", SearchOption.AllDirectories)
				select Path.GetRelativePath(fullPath, f)).Take(40).ToArray() : Array.Empty<string>());
			throw new ArgumentException("Map not found: " + text2 + "\nSome maps you have:\n  " + string.Join("\n  ", source));
		}
		return text2;
	}

	private static void ValidateClient(string client)
	{
		if (!Directory.Exists(PathHelper.Clients) || !File.Exists(ClientConfigManager.GetClientConfigPath(client)) || !Müllschutz.IsWhitelisted(client))
		{
			IEnumerable<string> values = (Directory.Exists(PathHelper.Clients) ? (from d in Directory.GetDirectories(PathHelper.Clients)
				select Path.GetFileName(d) into n
				where File.Exists(ClientConfigManager.GetClientConfigPath(n)) && Müllschutz.IsWhitelisted(n)
				orderby n
				select n) : Enumerable.Empty<string>());
			throw new ArgumentException("Unknown client: " + client + "\nInstalled clients: " + string.Join(", ", values));
		}
	}

	private static bool WaitForPort(Options options)
	{
		for (int i = 0; i < 30; i++)
		{
			if (_stopRequested)
			{
				return false;
			}
			if (options.Auth ? Utils.IsPortSafeForAuthServers(options.Port) : Utils.IsUdpPortAvailable(options.Port))
			{
				return true;
			}
			if (i == 0)
			{
				Print($"Port {options.Port} is busy, waiting for it to free up...");
			}
			Thread.Sleep(1000);
		}
		return false;
	}

	private static void HookShutdown()
	{
		Action<PosixSignalContext> handler = delegate(PosixSignalContext ctx)
		{
			ctx.Cancel = true;
			RequestStop("Received " + ctx.Signal);
		};
		foreach (PosixSignal signal in new PosixSignal[4]
		{
			PosixSignal.SIGINT,
			PosixSignal.SIGQUIT,
			PosixSignal.SIGTERM,
			PosixSignal.SIGHUP
		})
		{
			try
			{
				_signals.Add(PosixSignalRegistration.Create(signal, handler));
			}
			catch (Exception ex)
			{
				Logger.Instance.Warn($"[Dedicated] Could not hook {signal}: {ex.Message}");
			}
		}
		AppDomain.CurrentDomain.ProcessExit += delegate
		{
			RequestStop("Launcher exiting");
		};
	}

	private static void RequestStop(string reason)
	{
		if (_stopRequested)
		{
			return;
		}
		_stopRequested = true;
		Print(reason + " - stopping server");
		try
		{
			_announcer?.Dispose();
		}
		catch
		{
		}
		try
		{
			Process? serverProcess = _serverProcess;
			if (serverProcess != null && !serverProcess.HasExited)
			{
				serverProcess.Kill(entireProcessTree: true);
			}
		}
		catch (Exception ex)
		{
			Logger.Instance.Warn("[Dedicated] Could not stop server process: " + ex.Message);
		}
	}

	/// <summary>Entry point from App.OnStartup. Returns without blocking; the app shuts down when hosting ends.</summary>
	public static void Start(Application app, string[] args)
	{
		SetupConsole();
		Options options;
		try
		{
			options = Parse(args);
			ValidateClient(options.Client);
			options.Map = ResolveMap(options.Map);
		}
		catch (ArgumentException ex)
		{
			if (!string.IsNullOrEmpty(ex.Message))
			{
				Console.Error.WriteLine("Error: " + ex.Message + "\n");
			}
			Console.WriteLine(Usage);
			app.Shutdown(2);
			return;
		}
		HookShutdown();
		Task.Run(() => Run(app, options)).ContinueWith(delegate(Task<int> t)
		{
			_stopRequested = true;
			int exitCode = (t.IsFaulted ? 1 : t.Result);
			if (t.IsFaulted)
			{
				PrintError($"Dedicated server crashed: {t.Exception}");
			}
			foreach (PosixSignalRegistration signal in _signals)
			{
				signal.Dispose();
			}
			app.Dispatcher.Invoke(new Action(() => app.Shutdown(exitCode)));
		});
	}

	private static void ApplySettings(Options options)
	{
		ClientConfigManager.Select(options.Client);
		SharedViewModels.Play.SelectedClient = options.Client;
		SharedViewModels.Host.SelectedMap = BuildMapItem(options.Map);
		SharedViewModels.Host.SelectedPort = options.Port;
		SharedViewModels.Host.AuthEnabled = options.Auth;
		Settings.Default.Launch.SelectedClient = options.Client;
		Settings.Default.Launch.SelectedMap = options.Map;
		Settings.Default.Launch.ServerNo3D = !options.Render;
		Settings.Default.Launch.AutoSaveEnabled = options.AutoSave;
	}

	private static ServerAnnounceInfo? BuildAnnounceInfo(Options options)
	{
		string text = options.Master ?? Settings.Default.Launch.MasterServerAddress;
		if (options.NoList || string.IsNullOrWhiteSpace(text))
		{
			return null;
		}
		if (MasterServerClient.NormaliseBaseUrl(text) == null)
		{
			PrintError("Master server address is not valid: " + text + " - not listing.");
			return null;
		}
		string fileName = Path.GetFileName(options.Map);
		string text2 = options.PublicIp ?? Settings.Default.Launch.DisplayIP;
		return new ServerAnnounceInfo
		{
			MasterServerAddress = text,
			MasterServerPassword = (options.MasterPassword ?? Settings.Default.Launch.MasterServerPassword),
			Name = (string.IsNullOrWhiteSpace(options.Name) ? (string.IsNullOrWhiteSpace(Settings.Default.Launch.ServerName) ? (Settings.Default.Player.Name + "'s Server") : Settings.Default.Launch.ServerName) : options.Name.Trim()),
			Client = options.Client,
			Map = (fileName.EndsWith(".gz") ? Path.GetFileNameWithoutExtension(fileName) : fileName),
			Port = (options.PublicPort ?? options.Port),
			HostPort = options.Port,
			PublicAddress = (string.IsNullOrWhiteSpace(text2) ? null : text2),
			MaxPlayers = options.MaxPlayers,
			Auth = options.Auth
		};
	}

	private static int Run(Application app, Options options)
	{
		Print($"Client {options.Client}, map {options.Map}, port {options.Port} (UDP{(options.Auth ? " + TCP for auth" : "")})");
		Print(options.Render ? "3D rendering ON" : "3D rendering OFF (use --render to turn it on)");
		ServerAnnounceInfo? serverAnnounceInfo = BuildAnnounceInfo(options);
		Print((serverAnnounceInfo == null) ? "Not listing on a master server" : ("Listing on master server " + serverAnnounceInfo.MasterServerAddress + " as \"" + serverAnnounceInfo.Name + "\""));
		Print("Press Ctrl+C to stop.");
		int num = 0;
		int num2 = 0;
		while (!_stopRequested)
		{
			if (!WaitForPort(options))
			{
				if (_stopRequested)
				{
					break;
				}
				PrintError($"Port {options.Port} is still in use by another program. Pick another --port.");
				return 3;
			}
			Process? process = app.Dispatcher.Invoke(new Func<Process?>(() =>
			{
				ApplySettings(options);
				return RobloxLauncher.LaunchProcess(LaunchType.Host, options.Auth, options.Hidden);
			}));
			if (process == null)
			{
				PrintError("Failed to start the server process (see log above).");
				return 4;
			}
			num2++;
			_serverProcess = process;
			DateTime now = DateTime.Now;
			Print($"Server started (pid {process.Id}, run #{num2})");
			if (serverAnnounceInfo != null && !_stopRequested)
			{
				_announcer = ServerAnnouncer.StartNew(process.Id, serverAnnounceInfo);
			}
			process.WaitForExit();
			TimeSpan timeSpan = DateTime.Now - now;
			int value;
			try
			{
				value = process.ExitCode;
			}
			catch
			{
				value = -1;
			}
			_announcer?.Dispose();
			_announcer = null;
			_serverProcess = null;
			process.Dispose();
			if (_stopRequested)
			{
				break;
			}
			Print($"Server closed after {timeSpan:hh\\:mm\\:ss} (exit code {value})");
			if (!options.Restart)
			{
				return 0;
			}
			num = ((timeSpan < QuickExit) ? (num + 1) : 0);
			if (num >= MaxQuickExits)
			{
				PrintError($"Server closed within {QuickExit.TotalSeconds}s {MaxQuickExits} times in a row - giving up. Try --render, a different client, or check the map.");
				return 5;
			}
			Print($"Restarting in {RestartDelay.TotalSeconds}s...");
			Thread.Sleep(RestartDelay);
		}
		Print("Stopped.");
		return 0;
	}
}
