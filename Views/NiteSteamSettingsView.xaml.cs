using System.Linq;
using System.Windows;
using System.Windows.Controls;

namespace NiteSteam.Views
{
    public partial class NiteSteamSettingsView : UserControl
    {
        private readonly NiteSteamPlugin _plugin;

        public NiteSteamSettingsView(NiteSteamPlugin plugin)
        {
            InitializeComponent();
            _plugin = plugin;
        }

        private void ScanInstalled_Click(object sender, RoutedEventArgs e)
        {
            var installed = _plugin.PlayniteApi.Database.Games.Where(g => g.IsInstalled).ToList();
            _plugin.Database.RefreshGamesWithProgress(installed, _plugin.SettingsViewModel.Settings, "Scanning Installed Steam Games", force: false);
        }

        private void ClearCache_Click(object sender, RoutedEventArgs e)
        {
            _plugin.Database.Clear();
            _plugin.PlayniteApi.Dialogs.ShowMessage("NiteSteam local cache cleared.", "NiteSteam");
        }
    }
}
