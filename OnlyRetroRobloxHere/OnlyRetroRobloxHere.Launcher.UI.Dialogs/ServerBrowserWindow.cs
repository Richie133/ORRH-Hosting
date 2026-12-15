using System;
using System.Collections.Generic;
using System.ComponentModel;
using System.Runtime.InteropServices;
using System.Threading;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Input;
using OnlyRetroRobloxHere.Common;
using OnlyRetroRobloxHere.Launcher.Enums;
using OnlyRetroRobloxHere.Launcher.UI.Helpers;
using OnlyRetroRobloxHere.Launcher.UI.ViewModels.Dialogs;

namespace OnlyRetroRobloxHere.Launcher.UI.Dialogs;

public partial class ServerBrowserWindow : Window
{
	private readonly ServerBrowserViewModel _viewModel;

	private CancellationTokenSource? _refreshCts;

	public ServerBrowserWindow()
	{
		InitializeComponent();
		_viewModel = new ServerBrowserViewModel();
		base.DataContext = _viewModel;
		ImmersiveDarkMode.ApplyWindow(this);
	}

	private async Task RefreshAsync()
	{
		_refreshCts?.Cancel();
		CancellationTokenSource cts = (_refreshCts = new CancellationTokenSource(TimeSpan.FromSeconds(15.0)));
		if (MasterServerClient.NormaliseBaseUrl(_viewModel.MasterServerAddress) == null)
		{
			_viewModel.Servers.Clear();
			_viewModel.Status = "Enter a master server address (e.g. 203.0.113.5:5000) and press Refresh.";
			return;
		}
		string? selectedId = _viewModel.SelectedServer?.Id;
		_viewModel.IsBusy = true;
		_viewModel.Status = "Refreshing...";
		try
		{
			List<MasterServerListing> list = await MasterServerClient.GetServersAsync(_viewModel.MasterServerAddress, cts.Token);
			if (cts.IsCancellationRequested)
			{
				return;
			}
			_viewModel.Servers.Clear();
			MasterServerListing? toSelect = null;
			foreach (MasterServerListing item in list)
			{
				_viewModel.Servers.Add(item);
				if (item.Id == selectedId)
				{
					toSelect = item;
				}
			}
			_viewModel.SelectedServer = toSelect;
			_viewModel.Status = (list.Count == 0) ? "No servers online right now." : $"{list.Count} server(s) online. Greyed out servers use a client you don't have. Double-click to join.";
		}
		catch (OperationCanceledException)
		{
			if (_refreshCts == cts)
			{
				_viewModel.Status = "Master server took too long to respond.";
			}
		}
		catch (Exception ex)
		{
			Logger.Instance.Error($"Failed to refresh server list: {ex}");
			_viewModel.Status = "Could not reach master server: " + ex.Message;
		}
		finally
		{
			if (_refreshCts == cts)
			{
				_viewModel.IsBusy = false;
			}
		}
	}

	private void JoinSelected()
	{
		MasterServerListing? selectedServer = _viewModel.SelectedServer;
		if (selectedServer == null || _viewModel.IsBusy)
		{
			return;
		}
		if (!selectedServer.ClientInstalled)
		{
			Utils.ShowMessageBox("This server uses the " + selectedServer.Client + " client, which you don't have installed.", MessageBoxButton.OK, MessageBoxImage.Exclamation);
			return;
		}
		if (selectedServer.Address.Contains(':'))
		{
			Utils.ShowMessageBox("This server is listed with an IPv6 address (" + selectedServer.Address + "), which old Roblox clients can't connect to. Ask the host to set a Display IP.", MessageBoxButton.OK, MessageBoxImage.Exclamation);
			return;
		}
		// Switching the selected client on the Play page also selects its config.
		SharedViewModels.Play.SelectedClient = selectedServer.Client;
		ClientConfigManager.Select(selectedServer.Client);
		SharedViewModels.Play.SelectedAddress = selectedServer.FullAddress;
		if (SharedViewModels.Play.SelectedAddress != selectedServer.FullAddress)
		{
			Utils.ShowMessageBox("This server's address could not be used: " + selectedServer.FullAddress, MessageBoxButton.OK, MessageBoxImage.Hand);
			return;
		}
		if (!SharedViewModels.Play.AllowClientLaunch())
		{
			return;
		}
		if (selectedServer.Auth)
		{
			new JoinAuthServerWindow
			{
				Owner = this
			}.ShowDialog();
		}
		else
		{
			RobloxLauncher.Launch(LaunchType.Play);
		}
	}

	private void Window_Loaded(object sender, RoutedEventArgs e)
	{
		_ = RefreshAsync();
	}

	private void Window_Closing(object sender, CancelEventArgs e)
	{
		_refreshCts?.Cancel();
	}

	private void RefreshButton_Click(object sender, RoutedEventArgs e)
	{
		_ = RefreshAsync();
	}

	private void MasterAddress_KeyDown(object sender, KeyEventArgs e)
	{
		if (e.Key == Key.Return)
		{
			_ = RefreshAsync();
		}
	}

	private void JoinButton_Click(object sender, RoutedEventArgs e)
	{
		JoinSelected();
	}

	private void ServerList_MouseDoubleClick(object sender, MouseButtonEventArgs e)
	{
		JoinSelected();
	}

	private void CopyButton_Click(object sender, RoutedEventArgs e)
	{
		MasterServerListing? selectedServer = _viewModel.SelectedServer;
		if (selectedServer == null)
		{
			return;
		}
		try
		{
			Clipboard.SetText(selectedServer.FullAddress);
			_viewModel.Status = "Copied " + selectedServer.FullAddress;
		}
		catch (COMException ex)
		{
			_viewModel.Status = "Could not copy: " + ex.Message;
		}
	}
}
