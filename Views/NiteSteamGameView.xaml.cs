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
using Playnite.SDK.Models;

namespace NiteSteam.Views
{
    public partial class NiteSteamGameView : UserControl
    {
        private static readonly SolidColorBrush BrushGreen = Freeze(52, 211, 153);
        private static readonly SolidColorBrush BrushAmber = Freeze(251, 191, 36);
        private static readonly SolidColorBrush BrushRed = Freeze(248, 113, 113);
        private static readonly SolidColorBrush BrushMuted = Freeze(148, 163, 184);
        private static readonly SolidColorBrush BrushText = Freeze(241, 245, 249);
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
        private readonly Game _game;
        private uint _appId;

        public NiteSteamGameView(NiteSteamPlugin plugin, Game game)
        {
            InitializeComponent();
            _plugin = plugin;
            _game = game;

            GameTitleText.Text = game?.Name ?? "NiteSteam";
            if (NiteSteamDatabase.TryGetSteamAppId(game, out uint appId))
            {
                _appId = appId;
                GameSubtitleText.Text = $"Steam AppID {appId}";
            }
            else
            {
                GameSubtitleText.Text = "Steam AppID —";
                RefreshButton.IsEnabled = false;
                OpenStoreButton.IsEnabled = false;
                OpenSteamDbButton.IsEnabled = false;
                OpenPcGamingWikiButton.IsEnabled = false;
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

        private static string Loc(string key, string fallback) => ResourceProvider.GetString(key) ?? fallback;

        private static SolidColorBrush GetScoreBrush(int percent)
        {
            if (percent >= 70) return BrushGreen;
            if (percent >= 40) return BrushAmber;
            return BrushRed;
        }

        private async Task LoadAsync(bool force)
        {
            RefreshButton.IsEnabled = false;
            GameSubtitleText.Text = $"Steam AppID {_appId} · …";
            try
            {
                SteamGameData data = await _plugin.Database.RefreshSingleGameAsync(_game, _plugin.SettingsViewModel.Settings, force);
                if (data != null)
                {
                    RenderData(data);
                    _plugin.UpdateThemeBindings(_game);
                }
                GameSubtitleText.Text = $"Steam AppID {_appId} · {Loc("LOCNiteSteamUpdated", "Updated")} {DateTime.Now:HH:mm:ss}";
            }
            catch (Exception ex)
            {
                GameSubtitleText.Text = $"Steam AppID {_appId} · {ex.Message}";
            }
            finally
            {
                RefreshButton.IsEnabled = true;
            }
        }

        private void RenderData(SteamGameData data)
        {
            NiteSteamSettings settings = _plugin.SettingsViewModel.Settings;
            string lblReviews = Loc("LOCNiteSteamReviewsLabel", "Reviews");
            string lblPlayers = Loc("LOCNiteSteamPlayersLabel", "Live Players");
            string lblMods = Loc("LOCNiteSteamModsLabel", "Mods");
            string lblSupported = Loc("LOCNiteSteamSupported", "Supported");
            string lblNotListed = Loc("LOCNiteSteamNotListed", "Not listed");

            DateTime? latest = data.LastTechUpdatedUtc ?? data.LastReviewsUpdatedUtc ?? data.LastNewsUpdatedUtc ?? data.LastPlayersUpdatedUtc;
            if (latest.HasValue && latest.Value > DateTime.MinValue)
            {
                GameSubtitleText.Text = $"Steam AppID {_appId} · {Loc("LOCNiteSteamUpdated", "Updated")} {latest.Value.ToLocalTime():dd.MM.yyyy HH:mm}";
            }

            // Header Pills
            if (data.Reviews != null && data.Reviews.TotalReviews > 0)
                ReviewPillText.Text = $"{lblReviews}: {data.Reviews.PositivePercent}% ({data.Reviews.ScoreDescription})";
            else
                ReviewPillText.Text = $"{lblReviews}: —";

            if (data.CurrentPlayers.HasValue)
            {
                string lowWarn = settings.LowPlayerWarningThreshold > 0 && data.CurrentPlayers.Value < settings.LowPlayerWarningThreshold
                    ? " (Low)"
                    : string.Empty;
                PlayersPillText.Text = $"{lblPlayers}: {data.CurrentPlayers.Value:N0}{lowWarn}";
            }
            else
            {
                PlayersPillText.Text = $"{lblPlayers}: —";
            }

            SolidColorBrush deckFg = BrushMuted;
            SolidColorBrush deckBorder = BorderMuted;
            string deckPrefix = string.Empty;
            if (data.Tech != null)
            {
                switch (data.Tech.DeckStatus)
                {
                    case SteamDeckCompatibility.Verified:
                        deckPrefix = "✓ "; deckFg = BrushGreen; deckBorder = BorderGreen; break;
                    case SteamDeckCompatibility.Playable:
                        deckPrefix = "⚠ "; deckFg = BrushAmber; deckBorder = BorderAmber; break;
                    case SteamDeckCompatibility.Unsupported:
                        deckPrefix = "✕ "; deckFg = BrushRed; deckBorder = BorderRed; break;
                }
                DeckPillText.Text = $"Deck: {deckPrefix}{data.Tech.DeckDisplay}";
            }
            else
            {
                DeckPillText.Text = "Deck: —";
            }
            DeckPillText.Foreground = deckFg;
            DeckPill.BorderBrush = deckBorder;

            WorkshopPillText.Text = data.Workshop != null && data.Workshop.ModCount > 0
                ? $"{lblMods}: {data.Workshop.ModCount} ({data.Workshop.TotalSizeDisplay})"
                : $"{lblMods}: 0";
            NewPatchPill.Visibility = data.HasNewPatchSinceLastPlayed ? Visibility.Visible : Visibility.Collapsed;

            // Tab 1: Tech & Deck
            if (data.Tech != null)
            {
                TechDeckText.Text = $"{deckPrefix}{data.Tech.DeckDisplay}";
                TechDeckText.Foreground = deckFg;

                TechControllerText.Text = string.IsNullOrWhiteSpace(data.Tech.ControllerSupport) ? "—" : data.Tech.ControllerSupport;
                TechControllerText.Foreground = BrushText;

                TechFamilyText.Text = data.Tech.HasFamilySharing ? $"✓ {lblSupported}" : $"✕ {lblNotListed}";
                TechFamilyText.Foreground = data.Tech.HasFamilySharing ? BrushGreen : BrushMuted;

                TechCloudText.Text = data.Tech.HasSteamCloud ? $"✓ {lblSupported}" : $"✕ {lblNotListed}";
                TechCloudText.Foreground = data.Tech.HasSteamCloud ? BrushGreen : BrushMuted;

                var feats = new List<string>();
                if (data.Tech.HasAchievements) feats.Add("Achievements");
                if (data.Tech.HasWorkshop) feats.Add("Steam Workshop");
                if (data.Tech.HasTradingCards) feats.Add("Trading Cards");
                if (data.Tech.HasHdr) feats.Add("HDR");
                if (feats.Count == 0) feats.Add("Standard");
                TechFeaturesChips.ItemsSource = feats;

                var cats = new List<string>(data.Tech.Categories ?? new List<string>());
                if (!string.IsNullOrWhiteSpace(data.Tech.AntiCheatNotice) && !cats.Contains(data.Tech.AntiCheatNotice))
                    cats.Insert(0, data.Tech.AntiCheatNotice);
                if (cats.Count == 0) cats.Add("—");
                TechCategoriesChips.ItemsSource = cats;

                if (!string.IsNullOrWhiteSpace(data.Tech.ShortDescription))
                {
                    TechDescriptionText.Text = data.Tech.ShortDescription;
                    SummaryCard.Visibility = Visibility.Visible;
                }
                else
                {
                    SummaryCard.Visibility = Visibility.Collapsed;
                }
            }
            else
            {
                SummaryCard.Visibility = Visibility.Collapsed;
            }

            // Tab 2: Patch Notes
            NewsList.ItemsSource = data.News;
            NewsEmptyText.Visibility = (data.News == null || data.News.Count == 0) ? Visibility.Visible : Visibility.Collapsed;

            // Tab 3: Reviews & Trend
            if (data.Reviews != null)
            {
                if (data.Reviews.TotalReviews > 0)
                {
                    OverallReviewScoreText.Text = $"{data.Reviews.PositivePercent}% — {data.Reviews.ScoreDescription}";
                    OverallReviewScoreText.Foreground = GetScoreBrush(data.Reviews.PositivePercent);
                    OverallReviewBar.Value = data.Reviews.PositivePercent;
                    OverallReviewBar.Foreground = GetScoreBrush(data.Reviews.PositivePercent);
                    OverallReviewBar.Visibility = Visibility.Visible;
                    OverallReviewCountsText.Text = data.Reviews.TotalPositive > 0 || data.Reviews.TotalNegative > 0
                        ? $"{data.Reviews.TotalPositive:N0} + · {data.Reviews.TotalNegative:N0} − ({data.Reviews.TotalReviews:N0})"
                        : $"{data.Reviews.TotalReviews:N0} {lblReviews}";
                }
                else
                {
                    OverallReviewScoreText.Text = "—";
                    OverallReviewScoreText.Foreground = BrushMuted;
                    OverallReviewBar.Visibility = Visibility.Collapsed;
                    OverallReviewCountsText.Text = "—";
                }

                if (data.Reviews.RecentPositivePercent.HasValue)
                {
                    int rp = data.Reviews.RecentPositivePercent.Value;
                    RecentReviewScoreText.Text = $"{rp}% — {data.Reviews.RecentScoreDescription}";
                    RecentReviewScoreText.Foreground = GetScoreBrush(rp);
                    RecentReviewBar.Value = rp;
                    RecentReviewBar.Foreground = GetScoreBrush(rp);
                    RecentReviewBar.Visibility = Visibility.Visible;
                    RecentReviewCountsText.Text = data.Reviews.RecentPositive > 0 || data.Reviews.RecentNegative > 0
                        ? $"{data.Reviews.RecentPositive:N0} + · {data.Reviews.RecentNegative:N0} − ({data.Reviews.RecentTotal:N0})"
                        : $"{data.Reviews.RecentTotal:N0} {lblReviews}";
                }
                else
                {
                    RecentReviewScoreText.Text = Loc("LOCNiteSteamNotEnoughReviews", "Not enough recent reviews");
                    RecentReviewScoreText.Foreground = BrushMuted;
                    RecentReviewBar.Visibility = Visibility.Collapsed;
                    RecentReviewCountsText.Text = "—";
                }

                if (data.Reviews.IsTrendingDown)
                {
                    TrendWarningBanner.Visibility = Visibility.Visible;
                    TrendWarningText.Text = $"⚠ {data.Reviews.RecentPositivePercent}% vs. {data.Reviews.PositivePercent}% ({lblReviews})";
                }
                else
                {
                    TrendWarningBanner.Visibility = Visibility.Collapsed;
                }

                bool hasTop = data.Reviews.TopReviews != null && data.Reviews.TopReviews.Count > 0;
                TopReviewsHeader.Visibility = hasTop ? Visibility.Visible : Visibility.Collapsed;
                ReviewsList.ItemsSource = data.Reviews.TopReviews;
            }

            // Tab 4: Workshop Mods
            if (data.Workshop != null && data.Workshop.ModCount > 0)
            {
                WorkshopSummaryText.Text = $"{data.Workshop.ModCount} {lblMods} · {data.Workshop.TotalSizeDisplay}";
                WorkshopList.ItemsSource = data.Workshop.Items;
            }
            else
            {
                WorkshopSummaryText.Text = Loc("LOCNiteSteamNoWorkshopMods", "No local Steam Workshop mods detected for this game.");
                WorkshopList.ItemsSource = null;
            }

            // Tab 5: Media (Screenshots & Trailers)
            bool hasTrailers = data.Media?.Trailers != null && data.Media.Trailers.Count > 0;
            bool hasScreens = data.Media?.Screenshots != null && data.Media.Screenshots.Count > 0;
            TrailersHeader.Visibility = hasTrailers ? Visibility.Visible : Visibility.Collapsed;
            TrailersList.ItemsSource = hasTrailers ? data.Media.Trailers : null;
            ScreenshotsHeader.Visibility = hasScreens ? Visibility.Visible : Visibility.Collapsed;
            ScreenshotsList.ItemsSource = hasScreens ? data.Media.Screenshots : null;
            MediaEmptyText.Visibility = (!hasTrailers && !hasScreens) ? Visibility.Visible : Visibility.Collapsed;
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

        private void OpenSteamDbButton_Click(object sender, RoutedEventArgs e)
        {
            if (_appId > 0)
                UrlSafety.OpenSafeUrl($"https://steamdb.info/app/{_appId}/");
        }

        private void OpenPcGamingWikiButton_Click(object sender, RoutedEventArgs e)
        {
            if (_appId > 0)
                UrlSafety.OpenSafeUrl($"https://www.pcgamingwiki.com/api/appid.php?appid={_appId}");
        }

        private void OpenLinkButton_Click(object sender, RoutedEventArgs e)
        {
            if (sender is Button btn && btn.Tag is string url)
                UrlSafety.OpenSafeUrl(url);
        }
    }
}
