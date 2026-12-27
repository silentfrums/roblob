using System.Windows;

namespace Bloxstrap.UI.ViewModels.About
{
    public class AboutViewModel : NotifyPropertyChangedViewModel
    {
        public string Version => string.Format(Strings.Menu_About_Version, App.Version);

        public BuildMetadataAttribute BuildMetadata => App.BuildMetadata;
            
        public string BuildTimestamp => BuildMetadata.Timestamp.ToFriendlyString();
        public string BuildCommitHashUrl => $"{App.ProjectLink}/commit/{BuildMetadata.CommitHash}";

        public string? RepositoryUrl => App.HasRepository ? App.ProjectLink : null;
        public string? IssuesUrl => App.HasRepository ? App.ProjectSupportLink : null;
        public Visibility RepositoryVisibility => App.HasRepository ? Visibility.Visible : Visibility.Collapsed;

        public Visibility BuildInformationVisibility => App.IsProductionBuild ? Visibility.Collapsed : Visibility.Visible;
        public Visibility BuildCommitVisibility => App.IsActionBuild ? Visibility.Visible : Visibility.Collapsed;
    }
}
