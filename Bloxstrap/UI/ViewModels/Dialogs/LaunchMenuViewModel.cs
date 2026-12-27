using System.Windows;
using System.Windows.Input;
using CommunityToolkit.Mvvm.Input;

using Bloxstrap.UI.Elements.About;
using Bloxstrap.UI.Elements.Dialogs;

namespace Bloxstrap.UI.ViewModels.Installer
{
    public class LaunchMenuViewModel
    {
        public string Version => string.Format(Strings.Menu_About_Version, App.Version);

        public Visibility RobloxStudioOptionVisibility => App.IsStudioVisible ? Visibility.Visible : Visibility.Collapsed;

        public StudioThemeViewModel StudioTheme { get; } = new();

        public Visibility StudioThemeVisibility => RobloxStudioOptionVisibility;

        public ICommand StudioThemeCommand => new RelayCommand(OpenStudioTheme);

        public ICommand LaunchSettingsCommand => new RelayCommand(LaunchSettings);

        public ICommand LaunchRobloxCommand => new RelayCommand(LaunchRoblox);

        public ICommand LaunchRobloxStudioCommand => new RelayCommand(LaunchRobloxStudio);

        public ICommand LaunchAboutCommand => new RelayCommand(LaunchAbout);

        public event EventHandler<NextAction>? CloseWindowRequest;

        private void LaunchSettings() => CloseWindowRequest?.Invoke(this, NextAction.LaunchSettings);

        private void LaunchRoblox() => CloseWindowRequest?.Invoke(this, NextAction.LaunchRoblox);

        private void LaunchRobloxStudio()
        {
            StudioTheme.Use();
            CloseWindowRequest?.Invoke(this, NextAction.LaunchRobloxStudio);
        }

        private void OpenStudioTheme()
        {
            if (!StudioLayer.Installed && !InstallStudioLayer())
                return;

            new StudioThemeDialog(StudioTheme) { Owner = Application.Current.Windows.OfType<LaunchMenuDialog>().FirstOrDefault() }.ShowDialog();
        }

        private static bool InstallStudioLayer()
        {
            var answer = Frontend.ShowMessageBox(
                "Do you want to install the Studio layer and icons first?\n\nThe layer puts your colors over Roblox Studio, and the icons change to match. Your games aren't touched, and uninstalling Roblob puts Studio back to normal.",
                MessageBoxImage.Question, MessageBoxButton.YesNo);

            if (answer != MessageBoxResult.Yes)
                return false;

            try
            {
                StudioLayer.Install();
                return true;
            }
            catch (Exception ex)
            {
                App.Logger.WriteException("LaunchMenuViewModel::InstallStudioLayer", ex);
                Frontend.ShowMessageBox($"Couldn't install the Studio layer.\n\n{ex.Message}", MessageBoxImage.Error);
                return false;
            }
        }

        private void LaunchAbout() => new MainWindow().ShowDialog();
    }
}
