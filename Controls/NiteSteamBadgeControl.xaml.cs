using System;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Input;
using System.Windows.Media;
using NiteSteam.Models;
using NiteSteam.Services;
using Playnite.SDK;
using Playnite.SDK.Controls;
using Playnite.SDK.Models;

namespace NiteSteam.Controls
{
    public partial class NiteSteamBadgeControl : PluginUserControl
    {
        private static readonly SolidColorBrush BrushGreen = Freeze(52, 211, 153);
        private static readonly SolidColorBrush BrushAmber = Freeze(251, 191, 36);
        private static readonly SolidColorBrush BrushRed = Freeze(248, 113, 113);
        private static readonly SolidColorBrush BrushMuted = Freeze(148, 163, 184);
        private static readonly SolidColorBrush BorderGreen = Freeze(102, 52, 211, 153);
        private static readonly SolidColorBrush BorderAmber = Freeze(102, 251, 191, 36);
        private static readonly SolidColorBrush BorderRed = Freeze(102, 248, 113, 113);
        private static readonly SolidColorBrush BorderMuted = Freeze(68, 148, 163, 184);

        private static SolidColorBrush Freeze(byte r, byte g, byte b) => Freeze(255, r, g, b);
        private static SolidColorBrush Freeze(byte a, byte r, byte g, byte b)
        {
            var br = new SolidColorBrush(Color.FromArgb(a, r, g, b));
            br.Freeze();
            return br;
        }

        private readonly NiteSteamPlugin _plugin;
        private Game _currentGame;

        public NiteSteamBadgeControl(NiteSteamPlugin plugin)
        {
            InitializeComponent();
            _plugin = plugin;
            Loaded += (_, __) =>
            {
                _plugin.Database.GameDataUpdated -= OnGameDataUpdated;
                _plugin.Database.GameDataUpdated += OnGameDataUpdated;
                if (_currentGame != null) UpdateDisplay(_currentGame);
            };
            Unloaded += (_, __) => _plugin.Database.GameDataUpdated -= OnGameDataUpdated;
        }

        private void OnGameDataUpdated(Guid gameId)
        {
            if (_currentGame != null && _currentGame.Id == gameId)
            {
                Dispatcher.BeginInvoke((Action)(() => UpdateDisplay(_currentGame)));
            }
        }

        public override void GameContextChanged(Game oldContext, Game newContext)
        {
            base.GameContextChanged(oldContext, newContext);
            _currentGame = newContext;
            UpdateDisplay(newContext);

            if (newContext != null &&
                NiteSteamDatabase.TryGetSteamAppId(newContext, out _) &&
                _plugin.Database.GetCached(newContext.Id) == null)
            {
                _ = Task.Run(async () =>
                {
                    try
                    {
                        await _plugin.Database.RefreshSingleGameAsync(newContext, _plugin.SettingsViewModel.Settings, force: false).ConfigureAwait(false);
                    }
                    catch { }
                });
            }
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

            string lblReviews = ResourceProvider.GetString("LOCNiteSteamReviewsLabel") ?? "Reviews";
            string lblPlayers = ResourceProvider.GetString("LOCNiteSteamPlayersLabel") ?? "Live Players";
            string lblMods = ResourceProvider.GetString("LOCNiteSteamModsLabel") ?? "Mods";

            bool any = false;

            if (data.Reviews != null && data.Reviews.TotalReviews > 0)
            {
                ReviewText.Text = $"{lblReviews}: {data.Reviews.PositivePercent}% ({data.Reviews.ScoreDescription})";
                ReviewChip.Visibility = Visibility.Visible;
                any = true;
            }
            else ReviewChip.Visibility = Visibility.Collapsed;

            if (data.CurrentPlayers.HasValue)
            {
                PlayersText.Text = $"{lblPlayers}: {data.CurrentPlayers.Value:N0}";
                PlayersChip.Visibility = Visibility.Visible;
                any = true;
            }
            else PlayersChip.Visibility = Visibility.Collapsed;

            if (data.Tech != null && data.Tech.DeckStatus != SteamDeckCompatibility.Unknown)
            {
                string prefix = string.Empty;
                SolidColorBrush fg = BrushMuted;
                SolidColorBrush border = BorderMuted;
                switch (data.Tech.DeckStatus)
                {
                    case SteamDeckCompatibility.Verified:
                        prefix = "✓ "; fg = BrushGreen; border = BorderGreen; break;
                    case SteamDeckCompatibility.Playable:
                        prefix = "⚠ "; fg = BrushAmber; border = BorderAmber; break;
                    case SteamDeckCompatibility.Unsupported:
                        prefix = "✕ "; fg = BrushRed; border = BorderRed; break;
                }
                DeckText.Text = $"Deck: {prefix}{data.Tech.DeckDisplay}";
                DeckText.Foreground = fg;
                DeckChip.BorderBrush = border;
                DeckChip.Visibility = Visibility.Visible;
                any = true;
            }
            else DeckChip.Visibility = Visibility.Collapsed;

            if (data.Workshop != null)
            {
                ModsText.Text = data.Workshop.ModCount > 0
                    ? $"{lblMods}: {data.Workshop.ModCount} ({data.Workshop.TotalSizeDisplay})"
                    : $"{lblMods}: 0";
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
