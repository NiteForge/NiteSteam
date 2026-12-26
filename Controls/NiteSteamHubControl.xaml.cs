using System;
using System.Collections.Generic;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using NiteSteam.Models;
using NiteSteam.Services;
using NiteSteam.Settings;
using Playnite.SDK;
using Playnite.SDK.Controls;
using Playnite.SDK.Models;

namespace NiteSteam.Controls
{
    public partial class NiteSteamHubControl : PluginUserControl
    {
        private static readonly SolidColorBrush BrushGreen = Freeze(52, 211, 153);
        private static readonly SolidColorBrush BrushAmber = Freeze(251, 191, 36);
        private static readonly SolidColorBrush BrushRed = Freeze(248, 113, 113);
        private static readonly SolidColorBrush BrushCyan = Freeze(56, 189, 248);
        private static readonly SolidColorBrush BrushMuted = Freeze(148, 163, 184);
        private static readonly SolidColorBrush BrushLight = Freeze(241, 245, 249);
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
        private uint _currentAppId;

        public NiteSteamHubControl(NiteSteamPlugin plugin)
        {
            InitializeComponent();
            _plugin = plugin;
        }

        public override void GameContextChanged(Game oldContext, Game newContext)
        {
            base.GameContextChanged(oldContext, newContext);
            _currentGame = newContext;

            if (!NiteSteamDatabase.TryGetSteamAppId(newContext, out uint appId))
            {
                _currentAppId = 0;
                ClearDisplay();
                return;
            }

            _currentAppId = appId;
            RefreshButton.IsEnabled = true;
            OpenStoreButton.IsEnabled = true;

            SteamGameData cached = _plugin.Database.GetCached(newContext.Id);
            if (cached != null)
            {
                RenderData(cached);
            }
            else
            {
                ClearDisplay();
                RefreshButton.IsEnabled = true;
                OpenStoreButton.IsEnabled = true;
                _ = AutoLoadOnDemandAsync(newContext);
            }
        }

        private async Task AutoLoadOnDemandAsync(Game target)
        {
            try
            {
                SteamGameData data = await _plugin.Database.RefreshSingleGameAsync(target, _plugin.SettingsViewModel.Settings, force: false);
                if (data != null && _currentGame?.Id == target.Id)
                {
                    RenderData(data);
                    _plugin.UpdateThemeBindings(target);
                }
            }
            catch
            {
                // Keep UI resilient on network failure.
            }
        }

        private void ClearDisplay()
        {
            ReviewPillText.Text = "Reviews: —";
            PlayersPillText.Text = "Live Players: —";
            DeckPillText.Text = "Deck: —";
            WorkshopPillText.Text = "Mods: 0";
            NewPatchPill.Visibility = Visibility.Collapsed;
            TechDeckText.Text = TechControllerText.Text = TechFamilyText.Text = TechCloudText.Text = "—";
            TechFeaturesPills.ItemsSource = null;
            TechCategoriesPills.ItemsSource = null;
            NewsList.ItemsSource = null;
            NewsEmptyText.Visibility = Visibility.Visible;
            OverallReviewScoreText.Text = RecentReviewScoreText.Text = "—";
            OverallReviewCountsText.Text = RecentReviewCountsText.Text = "—";
            TrendWarningBanner.Visibility = Visibility.Collapsed;
            ReviewsList.ItemsSource = null;
            WorkshopSummaryText.Text = "No local Steam Workshop mods detected.";
            WorkshopList.ItemsSource = null;
            RefreshButton.IsEnabled = false;
            OpenStoreButton.IsEnabled = false;
        }

        private void RenderData(SteamGameData data)
        {
            NiteSteamSettings settings = _plugin.SettingsViewModel.Settings;

            string lblReviews = ResourceProvider.GetString("LOCNiteSteamReviewsLabel") ?? "Reviews";
            string lblPlayers = ResourceProvider.GetString("LOCNiteSteamPlayersLabel") ?? "Live Players";
            string lblMods = ResourceProvider.GetString("LOCNiteSteamModsLabel") ?? "Mods";
            string lblSupported = ResourceProvider.GetString("LOCNiteSteamSupported") ?? "Supported";
            string lblNotListed = ResourceProvider.GetString("LOCNiteSteamNotListed") ?? "Not listed";

            ReviewPillText.Text = data.Reviews != null && data.Reviews.TotalReviews > 0
                ? $"{lblReviews}: {data.Reviews.PositivePercent}% ({data.Reviews.ScoreDescription})"
                : $"{lblReviews}: —";

            if (data.CurrentPlayers.HasValue)
            {
                string low = settings.LowPlayerWarningThreshold > 0 && data.CurrentPlayers.Value < settings.LowPlayerWarningThreshold ? " (Low)" : string.Empty;
                PlayersPillText.Text = $"{lblPlayers}: {data.CurrentPlayers.Value:N0}{low}";
            }
            else PlayersPillText.Text = $"{lblPlayers}: —";

            // Semantic Steam Deck color coding (Verified=Green, Playable=Amber, Unsupported=Red, Unknown=Muted)
            SteamDeckCompatibility deckStatus = data.Tech?.DeckStatus ?? SteamDeckCompatibility.Unknown;
            string deckPrefix = string.Empty;
            SolidColorBrush deckFg = BrushMuted;
            SolidColorBrush deckBorder = BorderMuted;
            switch (deckStatus)
            {
                case SteamDeckCompatibility.Verified:
                    deckPrefix = "✓ "; deckFg = BrushGreen; deckBorder = BorderGreen; break;
                case SteamDeckCompatibility.Playable:
                    deckPrefix = "⚠ "; deckFg = BrushAmber; deckBorder = BorderAmber; break;
                case SteamDeckCompatibility.Unsupported:
                    deckPrefix = "✕ "; deckFg = BrushRed; deckBorder = BorderRed; break;
            }
            string deckLabel = data.Tech != null ? data.Tech.DeckDisplay : "—";
            DeckPillText.Text = $"Deck: {deckPrefix}{deckLabel}";
            DeckPillText.Foreground = deckFg;
            DeckPill.BorderBrush = deckBorder;

            WorkshopPillText.Text = data.Workshop != null && data.Workshop.ModCount > 0
                ? $"{lblMods}: {data.Workshop.ModCount} ({data.Workshop.TotalSizeDisplay})"
                : $"{lblMods}: 0";
            NewPatchPill.Visibility = data.HasNewPatchSinceLastPlayed ? Visibility.Visible : Visibility.Collapsed;

            if (data.Tech != null)
            {
                TechDeckText.Text = $"{deckPrefix}{data.Tech.DeckDisplay}";
                TechDeckText.Foreground = deckFg;

                TechControllerText.Text = data.Tech.ControllerSupport;
                TechControllerText.Foreground = data.Tech.ControllerSupport.StartsWith("Full", StringComparison.OrdinalIgnoreCase)
                    ? BrushGreen
                    : data.Tech.ControllerSupport.StartsWith("Partial", StringComparison.OrdinalIgnoreCase) ? BrushAmber : BrushLight;

                TechFamilyText.Text = data.Tech.HasFamilySharing ? $"✓ {lblSupported}" : $"— {lblNotListed}";
                TechFamilyText.Foreground = data.Tech.HasFamilySharing ? BrushGreen : BrushMuted;

                TechCloudText.Text = data.Tech.HasSteamCloud ? $"✓ {lblSupported}" : $"— {lblNotListed}";
                TechCloudText.Foreground = data.Tech.HasSteamCloud ? BrushGreen : BrushMuted;

                var feats = new List<string>();
                if (data.Tech.HasAchievements) feats.Add("Achievements");
                if (data.Tech.HasWorkshop) feats.Add("Workshop");
                if (data.Tech.HasTradingCards) feats.Add("Trading Cards");
                if (data.Tech.HasHdr) feats.Add("HDR");
                if (feats.Count == 0) feats.Add("Standard");
                TechFeaturesPills.ItemsSource = feats;

                var cats = new List<string>(data.Tech.Categories ?? new List<string>());
                if (!string.IsNullOrWhiteSpace(data.Tech.AntiCheatNotice) && !cats.Contains(data.Tech.AntiCheatNotice))
                    cats.Insert(0, data.Tech.AntiCheatNotice);
                if (cats.Count == 0) cats.Add("—");
                TechCategoriesPills.ItemsSource = cats;
            }

            NewsList.ItemsSource = data.News;
            NewsEmptyText.Visibility = (data.News == null || data.News.Count == 0) ? Visibility.Visible : Visibility.Collapsed;

            if (data.Reviews != null)
            {
                OverallReviewScoreText.Text = data.Reviews.TotalReviews > 0
                    ? $"{data.Reviews.PositivePercent}% — {data.Reviews.ScoreDescription}"
                    : "No reviews yet";
                OverallReviewCountsText.Text = $"{data.Reviews.TotalPositive:N0} pos · {data.Reviews.TotalNegative:N0} neg ({data.Reviews.TotalReviews:N0})";

                if (data.Reviews.RecentPositivePercent.HasValue)
                {
                    RecentReviewScoreText.Text = $"{data.Reviews.RecentPositivePercent.Value}% — {data.Reviews.RecentScoreDescription}";
                    RecentReviewCountsText.Text = $"{data.Reviews.RecentPositive:N0} pos · {data.Reviews.RecentNegative:N0} neg ({data.Reviews.RecentTotal:N0})";
                }
                else
                {
                    RecentReviewScoreText.Text = "Not enough recent reviews";
                    RecentReviewCountsText.Text = "< 10 reviews in last 30 days";
                }

                if (data.Reviews.IsTrendingDown)
                {
                    TrendWarningBanner.Visibility = Visibility.Visible;
                    TrendWarningText.Text = $"Review Trend Warning: Recent score ({data.Reviews.RecentPositivePercent}%) dropped sharply vs. all-time ({data.Reviews.PositivePercent}%).";
                }
                else TrendWarningBanner.Visibility = Visibility.Collapsed;

                ReviewsList.ItemsSource = data.Reviews.TopReviews;
            }

            if (data.Workshop != null && data.Workshop.ModCount > 0)
            {
                WorkshopSummaryText.Text = $"{data.Workshop.ModCount} installed Workshop mod(s) · {data.Workshop.TotalSizeDisplay} on disk";
                WorkshopList.ItemsSource = data.Workshop.Items;
            }
            else
            {
                WorkshopSummaryText.Text = "No local Steam Workshop mods detected.";
                WorkshopList.ItemsSource = null;
            }

            bool hasTrailers = data.Media?.Trailers != null && data.Media.Trailers.Count > 0;
            bool hasScreens = data.Media?.Screenshots != null && data.Media.Screenshots.Count > 0;
            TrailersHeader.Visibility = hasTrailers ? Visibility.Visible : Visibility.Collapsed;
            TrailersList.ItemsSource = hasTrailers ? data.Media.Trailers : null;
            ScreenshotsHeader.Visibility = hasScreens ? Visibility.Visible : Visibility.Collapsed;
            ScreenshotsList.ItemsSource = hasScreens ? data.Media.Screenshots : null;
            MediaEmptyText.Visibility = (!hasTrailers && !hasScreens) ? Visibility.Visible : Visibility.Collapsed;
        }

        private async void RefreshButton_Click(object sender, RoutedEventArgs e)
        {
            if (_currentGame == null || _currentAppId == 0)
                return;

            Game target = _currentGame;
            RefreshButton.IsEnabled = false;
            try
            {
                SteamGameData data = await _plugin.Database.RefreshSingleGameAsync(target, _plugin.SettingsViewModel.Settings, force: true);
                if (data != null && _currentGame?.Id == target.Id)
                {
                    RenderData(data);
                    _plugin.UpdateThemeBindings(target);
                }
            }
            finally
            {
                RefreshButton.IsEnabled = _currentAppId > 0;
            }
        }

        private void OpenStoreButton_Click(object sender, RoutedEventArgs e)
        {
            if (_currentAppId > 0)
                UrlSafety.OpenSafeUrl($"https://store.steampowered.com/app/{_currentAppId}/");
        }

        private void OpenLinkButton_Click(object sender, RoutedEventArgs e)
        {
            if (sender is Button btn && btn.Tag is string url)
                UrlSafety.OpenSafeUrl(url);
        }
    }
}
