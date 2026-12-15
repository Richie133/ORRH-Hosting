using System.Collections.ObjectModel;

namespace OnlyRetroRobloxHere.Launcher.UI.ViewModels.Dialogs;

internal class ServerBrowserViewModel : ViewModelBase
{
	private string _status = "";

	private bool _isBusy;

	private MasterServerListing? _selectedServer;

	public ObservableCollection<MasterServerListing> Servers { get; } = new ObservableCollection<MasterServerListing>();

	public string MasterServerAddress
	{
		get
		{
			return Settings.Default.Launch.MasterServerAddress;
		}
		set
		{
			string text = value?.Trim() ?? "";
			if (Settings.Default.Launch.MasterServerAddress != text)
			{
				Settings.Default.Launch.MasterServerAddress = text;
				OnPropertyChanged("MasterServerAddress");
				SharedViewModels.Host.OnPropertyChanged("MasterServerAddress");
			}
		}
	}

	public string Status
	{
		get
		{
			return _status;
		}
		set
		{
			SetProperty(ref _status, value, "Status");
		}
	}

	public bool IsBusy
	{
		get
		{
			return _isBusy;
		}
		set
		{
			if (SetProperty(ref _isBusy, value, "IsBusy"))
			{
				OnPropertyChanged("CanJoin");
			}
		}
	}

	public MasterServerListing? SelectedServer
	{
		get
		{
			return _selectedServer;
		}
		set
		{
			if (SetProperty(ref _selectedServer, value, "SelectedServer"))
			{
				OnPropertyChanged("CanJoin");
			}
		}
	}

	public bool CanJoin
	{
		get
		{
			if (!_isBusy)
			{
				return _selectedServer != null;
			}
			return false;
		}
	}
}
