using Bloxstrap.UI.ViewModels;

namespace Bloxstrap.UI.Elements.Dialogs
{
    public partial class StudioThemeDialog
    {
        public StudioThemeDialog(StudioThemeViewModel viewModel)
        {
            DataContext = viewModel;
            Closing += (_, _) => viewModel.Flush();
            InitializeComponent();
        }
    }
}
