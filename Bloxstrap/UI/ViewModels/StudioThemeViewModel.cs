using System.Collections.ObjectModel;
using System.Windows;
using System.Windows.Media;
using System.Windows.Threading;

namespace Bloxstrap.UI.ViewModels
{
    public class StudioThemeChoice : NotifyPropertyChangedViewModel
    {
        private readonly StudioThemeViewModel _owner;
        public StudioThemeColor Color { get; }
        public string Name => Color.Name;
        public Brush Swatch { get; }

        public StudioThemeChoice(StudioThemeViewModel owner, StudioThemeColor color)
        {
            _owner = owner; Color = color;
            var (r, g, b) = color.Swatch;
            var top = System.Windows.Media.Color.FromRgb((byte)Math.Min(255, r * 1.2 + 14), (byte)Math.Min(255, g * 1.2 + 14), (byte)Math.Min(255, b * 1.2 + 14));
            var brush = new LinearGradientBrush(top, System.Windows.Media.Color.FromRgb((byte)(r * .62), (byte)(g * .62), (byte)(b * .62)), 90);
            brush.Freeze(); Swatch = brush;
        }

        public bool IsSelected { get => _owner.Theme.Colors.Contains(Color.Id); set => _owner.Select(this, value); }

        public double Brightness
        {
            get => _owner.Theme.BrightnessOf(Color.Id) * 100;
            set { _owner.Theme.Brightness[Color.Id] = Math.Round(value) / 100; OnPropertyChanged(nameof(Brightness)); OnPropertyChanged(nameof(BrightnessText)); _owner.Changed(); }
        }
        public string BrightnessText => $"{Brightness:0}%";

        public void Refresh() { OnPropertyChanged(nameof(IsSelected)); OnPropertyChanged(nameof(Brightness)); OnPropertyChanged(nameof(BrightnessText)); }
    }

    public class StudioThemeViewModel : NotifyPropertyChangedViewModel
    {
        private readonly DispatcherTimer _save = new() { Interval = TimeSpan.FromMilliseconds(250) };

        public StudioTheme Theme { get; }
        public IReadOnlyList<StudioThemeChoice> Choices { get; }
        public ObservableCollection<StudioThemeChoice> Selected { get; } = new();
        public event EventHandler? ThemeChanged;

        public StudioThemeViewModel()
        {
            Theme = StudioTheme.Load(Paths.StudioThemeRemembered);
            Choices = StudioThemeColors.All.Select(x => new StudioThemeChoice(this, x)).ToList();
            foreach (string id in Theme.Colors) Selected.Add(Choices.First(x => x.Color.Id == id));
            _save.Tick += (_, _) => Save();
        }

        public void Select(StudioThemeChoice choice, bool on)
        {
            if (on == choice.IsSelected) return;
            if (on) { Theme.Colors.Add(choice.Color.Id); Selected.Add(choice); }
            else { Theme.Colors.Remove(choice.Color.Id); Selected.Remove(choice); }
            choice.Refresh();
            OnPropertyChanged(nameof(Hint)); OnPropertyChanged(nameof(GradientVisibility)); OnPropertyChanged(nameof(BrightnessVisibility));
            Changed();
        }

        public double Speed
        {
            get => Theme.Speed;
            set { Theme.Speed = Math.Round(value * 4) / 4; OnPropertyChanged(nameof(Speed)); OnPropertyChanged(nameof(SpeedText)); Changed(); }
        }
        public string SpeedText => Theme.Speed == 0 ? "Still" : $"{Theme.Speed:0.##}x";

        public bool Remember
        {
            get => Theme.Remember;
            set { Theme.Remember = value; OnPropertyChanged(nameof(Remember)); OnPropertyChanged(nameof(RememberText)); Changed(); }
        }
        public string RememberText => Theme.Remember ? "Studio keeps this theme until you change it here." : "Only for the next time Studio opens. After that, your last remembered theme is back.";

        public Visibility GradientVisibility => Selected.Count > 1 ? Visibility.Visible : Visibility.Collapsed;
        public Visibility BrightnessVisibility => Selected.Count > 0 ? Visibility.Visible : Visibility.Collapsed;
        public string Hint => Selected.Count switch
        {
            0 => "No theme. Studio keeps its normal look.",
            1 => "Pick more than one to make a moving gradient.",
            _ => $"Gradient: {string.Join(", ", Selected.Select(x => x.Name))}"
        };

        public void Changed()
        {
            ThemeChanged?.Invoke(this, EventArgs.Empty);
            _save.Stop(); _save.Start();
        }

        /// <summary>Studio is about to open with exactly what is picked now.</summary>
        public void Use()
        {
            if (File.Exists(Paths.StudioLayer)) Save();
        }

        /// <summary>Saves a change that was made right before the window closed.</summary>
        public void Flush() { if (_save.IsEnabled) Save(); }

        private void Save()
        {
            _save.Stop();
            try
            {
                Theme.Save(Paths.StudioThemeActive);
                Bloxstrap.Bootstrapper.StudioThemePicked = true;
                if (Theme.Remember)
                    Theme.Save(Paths.StudioThemeRemembered);
                else
                {
                    // only the tick itself is kept, the remembered look stays as it was
                    var remembered = StudioTheme.Load(Paths.StudioThemeRemembered);
                    if (remembered.Remember) { remembered.Remember = false; remembered.Save(Paths.StudioThemeRemembered); }
                }
                // a layer that is already open picks the change up by itself; it closed if there was no theme before
                if (Theme.Colors.Any() && Process.GetProcessesByName("RobloxStudioBeta").Any() && !Process.GetProcessesByName("StudioRedLayer").Any())
                    Bloxstrap.Bootstrapper.StartStudioLayer(Paths.StudioLayer);
            }
            catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
            {
                App.Logger.WriteException("StudioThemeViewModel::Save", ex);
            }
        }
    }
}
