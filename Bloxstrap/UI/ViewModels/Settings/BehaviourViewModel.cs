namespace Bloxstrap.UI.ViewModels.Settings
{
    public class BehaviourViewModel : NotifyPropertyChangedViewModel
    {

        public BehaviourViewModel()
        {
            App.Cookies.StateChanged += (object? _, CookieState state) => CookieLoadingFailed = state != CookieState.Success && state != CookieState.Unknown;
            FindCards();
        }

        public bool IsRobloxInstallationMissing => String.IsNullOrEmpty(App.RobloxState.Prop.Player.VersionGuid) && String.IsNullOrEmpty(App.RobloxState.Prop.Studio.VersionGuid);

        public bool CookieAccess
        {
            get => App.Settings.Prop.AllowCookieAccess;
            set
            {
                App.Settings.Prop.AllowCookieAccess = value;
                if (value)
                    Task.Run(App.Cookies.LoadCookies);

                OnPropertyChanged(nameof(CookieAccess));
            }
        }

        // guh
        private bool _cookieLoadingFailed;
        public bool CookieLoadingFailed
        {
            get => _cookieLoadingFailed;
            set
            {
                _cookieLoadingFailed = value;
                OnPropertyChanged(nameof(CookieLoadingFailed));
            }
        }

        public bool EnableBetterMatchmaking
        {
            get => App.Settings.Prop.EnableBetterMatchmaking;
            set => App.Settings.Prop.EnableBetterMatchmaking = value;
        }

        public bool EnableBetterMatchmakingRandomization
        {
            get => App.Settings.Prop.EnableBetterMatchmakingRandomization;
            set => App.Settings.Prop.EnableBetterMatchmakingRandomization = value;
        }

        public bool ConfirmLaunches
        {
            get => App.Settings.Prop.ConfirmLaunches;
            set => App.Settings.Prop.ConfirmLaunches = value;
        }

        public bool ForceRobloxLanguage
        {
            get => App.Settings.Prop.ForceRobloxLanguage;
            set => App.Settings.Prop.ForceRobloxLanguage = value;
        }

        public bool BackgroundUpdates
        {
            get => App.Settings.Prop.BackgroundUpdatesEnabled;
            set => App.Settings.Prop.BackgroundUpdatesEnabled = value;
        }

        public IReadOnlyList<GpuPreference> GpuPreferences { get; } = (GpuPreference[])Enum.GetValues(typeof(GpuPreference));

        public GpuPreference SelectedGpuPreference
        {
            get => App.Settings.Prop.GpuPreference;
            set
            {
                App.Settings.Prop.GpuPreference = value;
                Bloxstrap.Utility.GpuManager.ApplyPreference(value);
                Bloxstrap.Utility.GpuManager.SyncFastFlags(value);
                OnPropertyChanged(nameof(SelectedGpuPreference));
            }
        }

        private IReadOnlyList<string> _cards = Array.Empty<string>();

        public string GpuPreferenceDescription => Bloxstrap.Utility.GpuManager.Describe(_cards);

        private async void FindCards()
        {
            _cards = await Task.Run(Bloxstrap.Utility.GraphicsCards.Find);
            OnPropertyChanged(nameof(GpuPreferenceDescription));
        }

        public IReadOnlyList<RobloxProcessPriority> RobloxProcessPriorities { get; } = (RobloxProcessPriority[])Enum.GetValues(typeof(RobloxProcessPriority));

        public RobloxProcessPriority SelectedRobloxProcessPriority
        {
            get => App.Settings.Prop.RobloxProcessPriority;
            set
            {
                App.Settings.Prop.RobloxProcessPriority = value;
                OnPropertyChanged(nameof(SelectedRobloxProcessPriority));
            }
        }

        public CleanerOptions SelectedCleanUpMode
        {
            get => App.Settings.Prop.CleanerOptions;
            set => App.Settings.Prop.CleanerOptions = value;
        }

        public IEnumerable<CleanerOptions> CleanerOptions { get; } = CleanerOptionsEx.Selections;

        public CleanerOptions CleanerOption
        {
            get => App.Settings.Prop.CleanerOptions;
            set
            {
                App.Settings.Prop.CleanerOptions = value;
            }
        }

        private List<string> CleanerItems = App.Settings.Prop.CleanerDirectories;

        public bool CleanerLogs
        {
            get => CleanerItems.Contains("RobloxLogs");
            set
            {
                if (value)
                    CleanerItems.Add("RobloxLogs");
                else
                    CleanerItems.Remove("RobloxLogs"); // should we try catch it?
            }
        }

        public bool CleanerCache
        {
            get => CleanerItems.Contains("RobloxCache");
            set
            {
                if (value)
                    CleanerItems.Add("RobloxCache");
                else
                    CleanerItems.Remove("RobloxCache");
            }
        }

        public bool CleanerStudioCache
        {
            get => CleanerItems.Contains("RobloxStudioCache");
            set
            {
                if (value)
                    CleanerItems.Add("RobloxStudioCache");
                else
                    CleanerItems.Remove("RobloxStudioCache");
            }
        }

        public bool CleanerFishstrap
        {
            get => CleanerItems.Contains("RoblobLogs") || CleanerItems.Contains("FishstrapLogs");
            set
            {
                if (value)
                {
                    if (!CleanerItems.Contains("RoblobLogs"))
                        CleanerItems.Add("RoblobLogs");
                    if (!CleanerItems.Contains("FishstrapLogs"))
                        CleanerItems.Add("FishstrapLogs");
                }
                else
                {
                    CleanerItems.Remove("RoblobLogs");
                    CleanerItems.Remove("FishstrapLogs");
                }
            }
        }

        public bool CleanerRoblob
        {
            get => CleanerFishstrap;
            set => CleanerFishstrap = value;
        }
    }
}
