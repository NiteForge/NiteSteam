using System;
using System.Collections.Generic;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Controls;
using NiteSteam.Models;
using NiteSteam.Services;
using NiteSteam.Settings;
using Playnite.SDK.Controls;
using Playnite.SDK.Models;

namespace NiteSteam.Controls
{
    public partial class NiteSteamHubControl : PluginUserControl
    {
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
            TechDeckText.Text = TechControllerText.Text = TechFamilyText.Text = TechCloudText.Text = TechFeaturesText.Text = TechCategoriesText.Text = "—";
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

            ReviewPillText.Text = data.Reviews != null && data.Reviews.TotalReviews > 0
                ? $"Reviews: {data.Reviews.PositivePercent}% ({data.Reviews.ScoreDescription})"
                : "Reviews: —";

            if (data.CurrentPlayers.HasValue)
            {
                string low = settings.LowPlayerWarningThreshold > 0 && data.CurrentPlayers.Value < settings.LowPlayerWarningThreshold ? " (Low)" : string.Empty;
                PlayersPillText.Text = $"Live Players: {data.CurrentPlayers.Value:N0}{low}";
            }
            else PlayersPillText.Text = "Live Players: —";

            DeckPillText.Text = data.Tech != null ? $"Deck: {data.Tech.DeckDisplay}" : "Deck: —";
            WorkshopPillText.Text = data.Workshop != null && data.Workshop.ModCount > 0
                ? $"Mods: {data.Workshop.ModCount} ({data.Workshop.TotalSizeDisplay})"
                : "Mods: 0";
            NewPatchPill.Visibility = data.HasNewPatchSinceLastPlayed ? Visibility.Visible : Visibility.Collapsed;

            if (data.Tech != null)
            {
                TechDeckText.Text = data.Tech.DeckDisplay;
                TechControllerText.Text = data.Tech.ControllerSupport;
                TechFamilyText.Text = data.Tech.HasFamilySharing ? "Supported" : "Not listed";
                TechCloudText.Text = data.Tech.HasSteamCloud ? "Supported" : "Not listed";

                var feats = new List<string>();
                if (data.Tech.HasAchievements) feats.Add("Achievements");
                if (data.Tech.HasWorkshop) feats.Add("Workshop");
                if (data.Tech.HasTradingCards) feats.Add("Trading Cards");
                if (data.Tech.HasHdr) feats.Add("HDR");
                TechFeaturesText.Text = feats.Count > 0 ? string.Join(" · ", feats) : "Standard";

                var cats = new List<string>(data.Tech.Categories ?? new List<string>());
                if (!string.IsNullOrWhiteSpace(data.Tech.AntiCheatNotice) && !cats.Contains(data.Tech.AntiCheatNotice))
                    cats.Insert(0, data.Tech.AntiCheatNotice);
                TechCategoriesText.Text = cats.Count > 0 ? string.Join(" · ", cats) : "—";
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
