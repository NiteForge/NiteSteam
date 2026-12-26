using System;
using System.Collections.Generic;
using Playnite.SDK;
using Playnite.SDK.Data;

namespace NiteSteam.Settings
{
    public class NiteSteamSettings : ObservableObject
    {
        // Module toggles (all 5 enabled by default)
        private bool _enablePatchNotes = true;
        public bool EnablePatchNotes { get => _enablePatchNotes; set => SetValue(ref _enablePatchNotes, value); }

        private bool _enableReviews = true;
        public bool EnableReviews { get => _enableReviews; set => SetValue(ref _enableReviews, value); }

        private bool _enableTechCheck = true;
        public bool EnableTechCheck { get => _enableTechCheck; set => SetValue(ref _enableTechCheck, value); }

        private bool _enableLivePlayers = true;
        public bool EnableLivePlayers { get => _enableLivePlayers; set => SetValue(ref _enableLivePlayers, value); }

        private bool _enableWorkshopMods = true;
        public bool EnableWorkshopMods { get => _enableWorkshopMods; set => SetValue(ref _enableWorkshopMods, value); }

        private bool _enableMedia = true;
        public bool EnableMedia { get => _enableMedia; set => SetValue(ref _enableMedia, value); }

        // Automation & Notifications
        private bool _autoScanNewGames = true;
        public bool AutoScanNewGames { get => _autoScanNewGames; set => SetValue(ref _autoScanNewGames, value); }

        private bool _notifyNewPatchesOnStartup = true;
        public bool NotifyNewPatchesOnStartup { get => _notifyNewPatchesOnStartup; set => SetValue(ref _notifyNewPatchesOnStartup, value); }

        private bool _syncPlayniteTags = false;
        public bool SyncPlayniteTags { get => _syncPlayniteTags; set => SetValue(ref _syncPlayniteTags, value); }

        private bool _showInExtensionsMenu = false;
        public bool ShowInExtensionsMenu { get => _showInExtensionsMenu; set => SetValue(ref _showInExtensionsMenu, value); }

        // API & Localization preferences
        private string _steamLanguage = "auto";
        public string SteamLanguage { get => _steamLanguage; set => SetValue(ref _steamLanguage, value); }

        private int _newsCountPerGame = 8;
        public int NewsCountPerGame { get => _newsCountPerGame; set => SetValue(ref _newsCountPerGame, Math.Max(1, Math.Min(25, value))); }

        private int _topReviewsCount = 5;
        public int TopReviewsCount { get => _topReviewsCount; set => SetValue(ref _topReviewsCount, Math.Max(1, Math.Min(15, value))); }

        private int _cacheHours = 12;
        public int CacheHours { get => _cacheHours; set => SetValue(ref _cacheHours, Math.Max(1, Math.Min(168, value))); }

        private int _lowPlayerWarningThreshold = 50;
        public int LowPlayerWarningThreshold { get => _lowPlayerWarningThreshold; set => SetValue(ref _lowPlayerWarningThreshold, Math.Max(0, Math.Min(10000, value))); }

        // Live theme-bound properties (updated on OnGameSelected)
        private bool _hasData;
        [DontSerialize]
        public bool HasData { get => _hasData; set => SetValue(ref _hasData, value); }

        private string _reviewSummaryBadge = string.Empty;
        [DontSerialize]
        public string ReviewSummaryBadge { get => _reviewSummaryBadge; set => SetValue(ref _reviewSummaryBadge, value); }

        private string _playersBadge = string.Empty;
        [DontSerialize]
        public string PlayersBadge { get => _playersBadge; set => SetValue(ref _playersBadge, value); }

        private string _deckBadge = string.Empty;
        [DontSerialize]
        public string DeckBadge { get => _deckBadge; set => SetValue(ref _deckBadge, value); }

        private string _workshopBadge = string.Empty;
        [DontSerialize]
        public string WorkshopBadge { get => _workshopBadge; set => SetValue(ref _workshopBadge, value); }

        private bool _hasNewPatchBadge;
        [DontSerialize]
        public bool HasNewPatchBadge { get => _hasNewPatchBadge; set => SetValue(ref _hasNewPatchBadge, value); }
    }

    public class NiteSteamSettingsViewModel : ObservableObject, ISettings
    {
        private readonly NiteSteamPlugin _plugin;
        private NiteSteamSettings _editingClone;
        private NiteSteamSettings _settings;

        public NiteSteamSettings Settings
        {
            get => _settings;
            set => SetValue(ref _settings, value);
        }

        public NiteSteamSettingsViewModel(NiteSteamPlugin plugin)
        {
            _plugin = plugin;
            NiteSteamSettings saved = plugin.LoadPluginSettings<NiteSteamSettings>();
            Settings = saved ?? new NiteSteamSettings();
        }

        public void BeginEdit()
        {
            _editingClone = Serialization.GetClone(Settings);
        }

        public void CancelEdit()
        {
            Settings = _editingClone;
        }

        public void EndEdit()
        {
            _plugin.SavePluginSettings(Settings);
        }

        public bool VerifySettings(out List<string> errors)
        {
            errors = new List<string>();
            return true;
        }
    }
}
