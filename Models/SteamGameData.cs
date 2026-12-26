using System;
using System.Collections.Generic;
using Newtonsoft.Json;

namespace NiteSteam.Models
{
    public enum SteamDeckCompatibility
    {
        Unknown = 0,
        Unsupported = 1,
        Playable = 2,
        Verified = 3
    }

    public class SteamGameData
    {
        public Guid PlayniteGameId { get; set; }
        public uint SteamAppId { get; set; }
        public string GameName { get; set; } = string.Empty;

        // Module 1: Patch Notes & News
        public List<SteamNewsItem> News { get; set; } = new List<SteamNewsItem>();
        public DateTime? LastNewsUpdatedUtc { get; set; }
        public string LastNotifiedNewsGid { get; set; } = string.Empty;

        // Module 2: Reviews & Trend
        public SteamReviewSummary Reviews { get; set; }
        public DateTime? LastReviewsUpdatedUtc { get; set; }

        // Module 3: Tech & Compatibility (IStoreBrowseService)
        public SteamTechInfo Tech { get; set; }
        public DateTime? LastTechUpdatedUtc { get; set; }

        // Module 4: Live Player Count
        public int? CurrentPlayers { get; set; }
        public DateTime? LastPlayersUpdatedUtc { get; set; }

        // Module 5: Local Steam Workshop Mods
        public SteamWorkshopSummary Workshop { get; set; }
        public DateTime? LastWorkshopUpdatedUtc { get; set; }

        // Module 6: Steam Screenshots & Trailers
        public SteamMediaInfo Media { get; set; }

        [JsonIgnore]
        public bool HasNewPatchSinceLastPlayed { get; set; }
    }

    public class SteamNewsItem
    {
        public string Gid { get; set; } = string.Empty;
        public string Title { get; set; } = string.Empty;
        public string Url { get; set; } = string.Empty;
        public string Author { get; set; } = string.Empty;
        public string FeedLabel { get; set; } = string.Empty;
        public string Contents { get; set; } = string.Empty;
        public DateTime PublishedUtc { get; set; }

        [JsonIgnore]
        public string PublishedLocalDisplay => PublishedUtc.ToLocalTime().ToString("yyyy-MM-dd HH:mm");
    }

    public class SteamReviewSummary
    {
        public int TotalPositive { get; set; }
        public int TotalNegative { get; set; }
        public int TotalReviews { get; set; }
        public string ScoreDescription { get; set; } = string.Empty;
        public int? RecentPositive { get; set; }
        public int? RecentNegative { get; set; }
        public int? RecentTotal { get; set; }
        public string RecentScoreDescription { get; set; } = string.Empty;
        public List<SteamUserReview> TopReviews { get; set; } = new List<SteamUserReview>();

        [JsonIgnore]
        public int PositivePercent => TotalReviews > 0 ? (int)Math.Round(TotalPositive * 100.0 / TotalReviews) : 0;

        [JsonIgnore]
        public int? RecentPositivePercent => RecentTotal.HasValue && RecentTotal.Value > 0 && RecentPositive.HasValue
            ? (int)Math.Round(RecentPositive.Value * 100.0 / RecentTotal.Value)
            : (int?)null;

        [JsonIgnore]
        public bool IsTrendingDown => RecentPositivePercent.HasValue && TotalReviews >= 100 && (PositivePercent - RecentPositivePercent.Value) >= 15;
    }

    public class SteamUserReview
    {
        public string RecommendationId { get; set; } = string.Empty;
        public bool VotedUp { get; set; }
        public string Text { get; set; } = string.Empty;
        public int VotesUp { get; set; }
        public double PlaytimeHours { get; set; }
        public DateTime CreatedUtc { get; set; }

        [JsonIgnore]
        public string VerdictLabel => VotedUp ? "Recommended" : "Not Recommended";

        [JsonIgnore]
        public string MetaDisplay => $"{VerdictLabel} · {PlaytimeHours:0.0}h on record · {VotesUp} helpful · {CreatedUtc.ToLocalTime():yyyy-MM-dd}";
    }

    public class SteamTechInfo
    {
        public SteamDeckCompatibility DeckStatus { get; set; } = SteamDeckCompatibility.Unknown;
        public string ControllerSupport { get; set; } = "None";
        public bool HasSteamCloud { get; set; }
        public bool HasFamilySharing { get; set; }
        public bool HasAchievements { get; set; }
        public bool HasWorkshop { get; set; }
        public bool HasTradingCards { get; set; }
        public bool HasHdr { get; set; }
        public string AntiCheatNotice { get; set; } = string.Empty;
        public string ShortDescription { get; set; } = string.Empty;
        public string HeaderImageUrl { get; set; } = string.Empty;
        public List<string> Categories { get; set; } = new List<string>();

        [JsonIgnore]
        public string DeckDisplay => DeckStatus switch
        {
            SteamDeckCompatibility.Verified => "Verified",
            SteamDeckCompatibility.Playable => "Playable",
            SteamDeckCompatibility.Unsupported => "Unsupported",
            _ => "Unknown"
        };
    }

    public class SteamWorkshopSummary
    {
        public int ModCount { get; set; }
        public long TotalSizeBytes { get; set; }
        public DateTime? LastUpdatedUtc { get; set; }
        public List<SteamWorkshopItem> Items { get; set; } = new List<SteamWorkshopItem>();

        [JsonIgnore]
        public string TotalSizeDisplay
        {
            get
            {
                if (TotalSizeBytes >= 1024L * 1024L * 1024L)
                    return $"{TotalSizeBytes / (1024.0 * 1024.0 * 1024.0):0.00} GB";
                if (TotalSizeBytes >= 1024L * 1024L)
                    return $"{TotalSizeBytes / (1024.0 * 1024.0):0.0} MB";
                if (TotalSizeBytes > 0)
                    return $"{TotalSizeBytes / 1024.0:0} KB";
                return "0 MB";
            }
        }
    }

    public class SteamWorkshopItem
    {
        public string PublishedFileId { get; set; } = string.Empty;
        public string Title { get; set; } = string.Empty;
        public long SizeBytes { get; set; }
        public DateTime? UpdatedUtc { get; set; }
        public string PreviewUrl { get; set; } = string.Empty;

        [JsonIgnore]
        public string Url => $"https://steamcommunity.com/sharedfiles/filedetails/?id={PublishedFileId}";

        [JsonIgnore]
        public string SizeDisplay => SizeBytes >= 1024L * 1024L
            ? $"{SizeBytes / (1024.0 * 1024.0):0.0} MB"
            : $"{Math.Max(1, SizeBytes / 1024.0):0} KB";

        [JsonIgnore]
        public string UpdatedDisplay => UpdatedUtc.HasValue ? UpdatedUtc.Value.ToLocalTime().ToString("yyyy-MM-dd") : "—";
    }

    public class SteamMediaInfo
    {
        public List<SteamScreenshotItem> Screenshots { get; set; } = new List<SteamScreenshotItem>();
        public List<SteamTrailerItem> Trailers { get; set; } = new List<SteamTrailerItem>();

        [JsonIgnore]
        public bool HasAny => (Screenshots != null && Screenshots.Count > 0) || (Trailers != null && Trailers.Count > 0);
    }

    public class SteamScreenshotItem
    {
        public string ThumbnailUrl { get; set; } = string.Empty;
        public string FullUrl { get; set; } = string.Empty;
    }

    public class SteamTrailerItem
    {
        public string Name { get; set; } = string.Empty;
        public string ThumbnailUrl { get; set; } = string.Empty;
        public string VideoUrl { get; set; } = string.Empty;
    }
}
