using System.Windows.Media;

using Bloxstrap.UI.ViewModels.Settings;

namespace Bloxstrap.UI.Elements.Settings.Pages
{
    /// <summary>
    /// Interaction logic for ModsPage.xaml
    /// </summary>
    public partial class ModsPage
    {
        public ModsPage()
        {
            DataContext = new ModsViewModel();
            InitializeComponent();

            Loaded += (_, _) => ((ModsViewModel)DataContext).SetPreviewDpi(VisualTreeHelper.GetDpi(this).DpiScaleX);
        }
    }
}
