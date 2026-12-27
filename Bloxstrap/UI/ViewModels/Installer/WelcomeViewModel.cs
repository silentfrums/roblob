namespace Bloxstrap.UI.ViewModels.Installer
{
    public class WelcomeViewModel : NotifyPropertyChangedViewModel
    {
        // formatting is done here instead of in xaml, it's just a bit easier
        public string MainText
        {
            get
            {
                string text = Strings.Installer_Welcome_MainText.Replace("\r\n", "\n");

                if (App.HasRepository)
                    return String.Format(text, $"[github.com/{App.ProjectRepository}]({App.ProjectLink})", $"[{App.ProjectName}]({App.ProjectDownloadLink})");

                // no download page yet so skip that part
                return String.Join("\n\n", text.Split("\n\n").Where(x => !x.Contains("{0}") && !x.Contains("{1}")));
            }
        }

        public bool CanContinue { get; set; } = false;
    }
}
