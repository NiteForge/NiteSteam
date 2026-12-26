using System.Windows;
using System.Windows.Input;
using NiteSteam.Models;
using Playnite.SDK.Controls;
using Playnite.SDK.Models;

namespace NiteSteam.Controls
{
    public partial class NiteSteamBadgeControl : PluginUserControl
    {
        private readonly NiteSteamPlugin _plugin;

        public NiteSteamBadgeControl(NiteSteamPlugin plugin)
        {
            InitializeComponent();
            _plugin = plugin;
        }

        public override void GameContextChanged(Game oldContext, Game newContext)
        {
            base.GameContextChanged(oldContext, newContext);
            UpdateDisplay(newContext);
        }

        private void UpdateDisplay(Game game)
        {
            if (game == null)
            {
                BadgePanel.Visibility = Visibility.Collapsed;
                return;
            }

            SteamGameData data = _plugin.Database.GetCached(game.Id);
            if (data == null)
            {
                BadgePanel.Visibility = Visibility.Collapsed;
                return;
            }

            bool any = false;

            if (data.Reviews != null && data.Reviews.TotalReviews > 0)
            {
                ReviewText.Text = $"{data.Reviews.PositivePercent}% {data.Reviews.ScoreDescription}";
                ReviewChip.Visibility = Visibility.Visible;
                any = true;
            }
            else ReviewChip.Visibility = Visibility.Collapsed;

            if (data.CurrentPlayers.HasValue)
            {
                PlayersText.Text = $"{data.CurrentPlayers.Value:N0} playing";
                PlayersChip.Visibility = Visibility.Visible;
                any = true;
            }
            else PlayersChip.Visibility = Visibility.Collapsed;

            if (data.Tech != null && data.Tech.DeckStatus != SteamDeckCompatibility.Unknown)
            {
                DeckText.Text = $"Deck: {data.Tech.DeckDisplay}";
                DeckChip.Visibility = Visibility.Visible;
                any = true;
            }
            else DeckChip.Visibility = Visibility.Collapsed;

            if (data.Workshop != null && data.Workshop.ModCount > 0)
            {
                ModsText.Text = $"{data.Workshop.ModCount} Mods ({data.Workshop.TotalSizeDisplay})";
                ModsChip.Visibility = Visibility.Visible;
                any = true;
            }
            else ModsChip.Visibility = Visibility.Collapsed;

            PatchChip.Visibility = data.HasNewPatchSinceLastPlayed ? Visibility.Visible : Visibility.Collapsed;
            if (data.HasNewPatchSinceLastPlayed) any = true;

            BadgePanel.Visibility = any ? Visibility.Visible : Visibility.Collapsed;
        }

        private void Control_MouseLeftButtonUp(object sender, MouseButtonEventArgs e)
        {
            if (GameContext != null)
                _plugin.OpenGameHubWindow(GameContext);
        }
    }
}
