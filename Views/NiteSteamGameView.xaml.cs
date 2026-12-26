using System;
using System.Collections.Generic;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Controls;
using NiteSteam.Models;
using NiteSteam.Services;
using NiteSteam.Settings;
using Playnite.SDK.Models;

namespace NiteSteam.Views
{
    public partial class NiteSteamGameView : UserControl
    {
        private readonly NiteSteamPlugin _plugin;
        private readonly Game _game;
        private uint _appId;

        public NiteSteamGameView(NiteSteamPlugin plugin, Game game)
        {
            InitializeComponent();
            _plugin = plugin;
            _game = game;

            GameTitleText.Text = game?.Name ?? "NiteSteam Hub";
            if (NiteSteamDatabase.TryGetSteamAppId(game, out uint appId))
            {
                _appId = appId;
                GameSubtitleText.Text = $"Steam AppID {appId}";
            }
            else
            {
                GameSubtitleText.Text = "No Steam AppID linked to this game.";
                RefreshButton.IsEnabled = false;
                OpenStoreButton.IsEnabled = false;
            }

            SteamGameData cached = _plugin.Database.GetCached(game.Id);
            if (cached != null)
            {
                RenderData(cached);
            }
            else if (_appId > 0)
            {
                _ = LoadAsync(force: false);
            }
        }

        private async Task LoadAsync(bool force)
        {
            RefreshButton.IsEnabled = false;
            GameSubtitleText.Text = $"Steam AppID {_appId} — Refreshing live Steam data...";
            try
            {
                SteamGameData data = await _plugin.Database.RefreshSingleGameAsync(_game, _plugin.SettingsViewModel.Settings, force);
                if (data != null)
                {
                    RenderData(data);
                    _plugin.UpdateThemeBindings(_game);
                }
                GameSubtitleText.Text = $"Steam AppID {_appId} — Updated {DateTime.Now:HH:mm:ss}";
            }
            catch (Exception ex)
            {
                GameSubtitleText.Text = $"Refresh failed: {ex.Message}";
            }
            finally
            {
                RefreshButton.IsEnabled = true;
            }
        }

        private void RenderData(SteamGameData data)
        {
            NiteSteamSettings settings = _plugin.SettingsViewModel.Settings;

            // Header Pills
            if (data.Reviews != null && data.Reviews.TotalReviews > 0)
                ReviewPillText.Text = $"Reviews: {data.Reviews.PositivePercent}% ({data.Reviews.ScoreDescription})";
            else
                ReviewPillText.Text = "Reviews: —";

            if (data.CurrentPlayers.HasValue)
            {
                string lowWarn = settings.LowPlayerWarningThreshold > 0 && data.CurrentPlayers.Value < settings.LowPlayerWarningThreshold
                    ? " (Low)"
                    : string.Empty;
                PlayersPillText.Text = $"Live Players: {data.CurrentPlayers.Value:N0}{lowWarn}";
            }
            else
            {
                PlayersPillText.Text = "Live Players: —";
            }

            DeckPillText.Text = data.Tech != null ? $"Steam Deck: {data.Tech.DeckDisplay}" : "Steam Deck: —";
            WorkshopPillText.Text = data.Workshop != null && data.Workshop.ModCount > 0
                ? $"Workshop Mods: {data.Workshop.ModCount} ({data.Workshop.TotalSizeDisplay})"
                : "Workshop Mods: 0";
            NewPatchPill.Visibility = data.HasNewPatchSinceLastPlayed ? Visibility.Visible : Visibility.Collapsed;

            // Tab 1: Overview & Tech
            if (data.Tech != null)
            {
                TechDeckText.Text = data.Tech.DeckDisplay;
                TechControllerText.Text = data.Tech.ControllerSupport;
                TechFamilyText.Text = data.Tech.HasFamilySharing ? "Supported" : "Not listed";
                TechCloudText.Text = data.Tech.HasSteamCloud ? "Supported" : "Not listed";

                var feats = new List<string>();
                if (data.Tech.HasAchievements) feats.Add("Achievements");
                if (data.Tech.HasWorkshop) feats.Add("Steam Workshop");
                if (data.Tech.HasTradingCards) feats.Add("Trading Cards");
                if (data.Tech.HasHdr) feats.Add("HDR");
                TechFeaturesText.Text = feats.Count > 0 ? string.Join(" · ", feats) : "Standard";

                var cats = new List<string>(data.Tech.Categories ?? new List<string>());
                if (!string.IsNullOrWhiteSpace(data.Tech.AntiCheatNotice) && !cats.Contains(data.Tech.AntiCheatNotice))
                    cats.Insert(0, data.Tech.AntiCheatNotice);
                TechCategoriesText.Text = cats.Count > 0 ? string.Join(" · ", cats) : "—";
                TechDescriptionText.Text = string.IsNullOrWhiteSpace(data.Tech.ShortDescription) ? "No description available." : data.Tech.ShortDescription;
            }

            // Tab 2: Patch Notes & News
            NewsList.ItemsSource = data.News;
            NewsEmptyText.Visibility = (data.News == null || data.News.Count == 0) ? Visibility.Visible : Visibility.Collapsed;

            // Tab 3: Reviews & Trend
            if (data.Reviews != null)
            {
                OverallReviewScoreText.Text = data.Reviews.TotalReviews > 0
                    ? $"{data.Reviews.PositivePercent}% — {data.Reviews.ScoreDescription}"
                    : "No reviews yet";
                OverallReviewCountsText.Text = $"{data.Reviews.TotalPositive:N0} positive · {data.Reviews.TotalNegative:N0} negative ({data.Reviews.TotalReviews:N0} total)";

                if (data.Reviews.RecentPositivePercent.HasValue)
                {
                    RecentReviewScoreText.Text = $"{data.Reviews.RecentPositivePercent.Value}% — {data.Reviews.RecentScoreDescription}";
                    RecentReviewCountsText.Text = $"{data.Reviews.RecentPositive:N0} positive · {data.Reviews.RecentNegative:N0} negative ({data.Reviews.RecentTotal:N0} in 30d)";
                }
                else
                {
                    RecentReviewScoreText.Text = "Not enough recent reviews";
                    RecentReviewCountsText.Text = "Fewer than 10 reviews in the last 30 days";
                }

                if (data.Reviews.IsTrendingDown)
                {
                    TrendWarningBanner.Visibility = Visibility.Visible;
                    TrendWarningText.Text = $"Review Trend Warning: Recent 30-day score ({data.Reviews.RecentPositivePercent}%) dropped sharply compared to all-time ({data.Reviews.PositivePercent}%). Check recent Patch Notes or Reviews before updating.";
                }
                else
                {
                    TrendWarningBanner.Visibility = Visibility.Collapsed;
                }

                ReviewsList.ItemsSource = data.Reviews.TopReviews;
            }

            // Tab 4: Workshop Mods
            if (data.Workshop != null && data.Workshop.ModCount > 0)
            {
                WorkshopSummaryText.Text = $"{data.Workshop.ModCount} installed Workshop mod(s) · {data.Workshop.TotalSizeDisplay} on disk";
                WorkshopList.ItemsSource = data.Workshop.Items;
            }
            else
            {
                WorkshopSummaryText.Text = "No local Steam Workshop mods detected for this game.";
                WorkshopList.ItemsSource = null;
            }
        }

        private void RefreshButton_Click(object sender, RoutedEventArgs e)
        {
            if (_appId > 0)
                _ = LoadAsync(force: true);
        }

        private void OpenStoreButton_Click(object sender, RoutedEventArgs e)
        {
            if (_appId > 0)
                UrlSafety.OpenSafeUrl($"https://store.steampowered.com/app/{_appId}/");
        }

        private void OpenLinkButton_Click(object sender, RoutedEventArgs e)
        {
            if (sender is Button btn && btn.Tag is string url)
                UrlSafety.OpenSafeUrl(url);
        }
    }
}
