using System.Collections.ObjectModel;
using System.Windows;
using OnlyRetroRobloxHere.Launcher.Models;

namespace OnlyRetroRobloxHere.Launcher.UI.ViewModels.Pages;

internal class HostViewModel : ViewModelBase
{
	private TreePathItem? _selectedMap;

	private ushort _selectedPort = 53640;

	private bool _authEnabled;

	private string _serverDetailsText = "";

	private string _copyServerDetailsButtonText = "Copy to Clipboard";

	public ObservableCollection<TreePathItem> Maps { get; } = new ObservableCollection<TreePathItem>();

	public TreePathItem? SelectedMap
	{
		get
		{
			return _selectedMap;
		}
		set
		{
			SetProperty(ref _selectedMap, value, "SelectedMap");
		}
	}

	public ushort SelectedPort
	{
		get
		{
			return _selectedPort;
		}
		set
		{
			SetProperty(ref _selectedPort, value, "SelectedPort");
		}
	}

	public string MapsPath
	{
		get
		{
			return Settings.Default.Launch.CustomMapsDirectory;
		}
		set
		{
			if (Settings.Default.Launch.CustomMapsDirectory != value)
			{
				Settings.Default.Launch.CustomMapsDirectory = value;
				OnPropertyChanged("MapsPath");
			}
		}
	}

	public bool AutoSaveEnabled
	{
		get
		{
			return Settings.Default.Launch.AutoSaveEnabled;
		}
		set
		{
			if (Settings.Default.Launch.AutoSaveEnabled != value)
			{
				Settings.Default.Launch.AutoSaveEnabled = value;
				OnPropertyChanged("AutoSaveEnabled");
			}
		}
	}

	public bool AuthEnabled
	{
		get
		{
			return _authEnabled;
		}
		set
		{
			SetProperty(ref _authEnabled, value, "AuthEnabled");
		}
	}

	public string ServerDetailsText
	{
		get
		{
			return _serverDetailsText;
		}
		set
		{
			SetProperty(ref _serverDetailsText, value, "ServerDetailsText");
		}
	}

	public string DisplayIP
	{
		get
		{
			return Settings.Default.Launch.DisplayIP;
		}
		set
		{
			if (Settings.Default.Launch.DisplayIP != value)
			{
				Settings.Default.Launch.DisplayIP = value;
				OnPropertyChanged("DisplayIP");
			}
		}
	}

	public int DisplayPort
	{
		get
		{
			return Settings.Default.Launch.DisplayPort;
		}
		set
		{
			if (Settings.Default.Launch.DisplayPort != value)
			{
				Settings.Default.Launch.DisplayPort = value;
				OnPropertyChanged("DisplayPort");
			}
		}
	}

	public string DisplayPortString
	{
		get
		{
			if (DisplayPort != -1)
			{
				return DisplayPort.ToString();
			}
			return "";
		}
		set
		{
			ushort result;
			if (string.IsNullOrEmpty(value))
			{
				DisplayPort = -1;
				OnPropertyChanged("DisplayPortString");
			}
			else if (!ushort.TryParse(value, out result))
			{
				Utils.ShowMessageBox("Display port must be a value from 0-65535 or empty.", MessageBoxButton.OK, MessageBoxImage.Hand);
			}
			else
			{
				DisplayPort = result;
				OnPropertyChanged("DisplayPortString");
			}
		}
	}

	public string CopyServerDetailsButtonText
	{
		get
		{
			return _copyServerDetailsButtonText;
		}
		set
		{
			SetProperty(ref _copyServerDetailsButtonText, value, "CopyServerDetailsButtonText");
		}
	}

	private string _masterServerStatus = "Not listed";

	public string MasterServerAddress
	{
		get
		{
			return Settings.Default.Launch.MasterServerAddress;
		}
		set
		{
			if (Settings.Default.Launch.MasterServerAddress != value)
			{
				Settings.Default.Launch.MasterServerAddress = value?.Trim() ?? "";
				OnPropertyChanged("MasterServerAddress");
			}
		}
	}

	public string MasterServerPassword
	{
		get
		{
			return Settings.Default.Launch.MasterServerPassword;
		}
		set
		{
			if (Settings.Default.Launch.MasterServerPassword != value)
			{
				Settings.Default.Launch.MasterServerPassword = value ?? "";
				OnPropertyChanged("MasterServerPassword");
			}
		}
	}

	public bool ListOnMasterServer
	{
		get
		{
			return Settings.Default.Launch.ListOnMasterServer;
		}
		set
		{
			if (Settings.Default.Launch.ListOnMasterServer != value)
			{
				Settings.Default.Launch.ListOnMasterServer = value;
				OnPropertyChanged("ListOnMasterServer");
			}
		}
	}

	public string ServerName
	{
		get
		{
			return Settings.Default.Launch.ServerName;
		}
		set
		{
			if (Settings.Default.Launch.ServerName != value)
			{
				Settings.Default.Launch.ServerName = value ?? "";
				OnPropertyChanged("ServerName");
			}
		}
	}

	public string MasterServerStatus
	{
		get
		{
			return _masterServerStatus;
		}
		set
		{
			SetProperty(ref _masterServerStatus, value, "MasterServerStatus");
		}
	}

	public bool ServerNo3D
	{
		get
		{
			return Settings.Default.Launch.ServerNo3D;
		}
		set
		{
			if (Settings.Default.Launch.ServerNo3D != value)
			{
				Settings.Default.Launch.ServerNo3D = value;
				OnPropertyChanged("ServerNo3D");
			}
		}
	}
}
