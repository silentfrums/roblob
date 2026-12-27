using System.Windows.Media.Imaging;

namespace Bloxstrap.Models.SettingTasks
{
    /// <summary>
    /// Writes a chosen cursor into the modifications folder when settings are saved.
    /// Each cursor (shift lock, camera control) has its own settings, image and file.
    /// </summary>
    public abstract class CrosshairTask : BaseTask
    {
        private const string LOG_IDENT = "CrosshairTask";

        public abstract ShiftLockStyle Style { get; set; }
        public abstract ShiftLockColor Color { get; set; }
        public abstract int Size { get; set; }

        /// <summary>
        /// Where Roblox keeps this cursor, relative to its version folder
        /// </summary>
        protected abstract string RobloxFile { get; }

        // a copy of the user's own image, so moving or deleting the original doesn't break it
        protected abstract string SavedImageName { get; }

        /// <summary>
        /// Stand-in for Roblox's own cursor, only used when the real file can't be read
        /// </summary>
        protected abstract BitmapSource RenderFallback();

        private string ModFile => Path.Combine(Paths.Modifications, RobloxFile);

        private string SavedImageFile => Path.Combine(Paths.Base, SavedImageName);

        private bool _changed;
        private bool _imageChanged;

        // whether the file in the modifications folder was put there by us, rather than added by hand
        private bool _modFileIsOurs;

        public BitmapSource? CustomImage { get; private set; }

        public override bool Changed => _changed;

        protected CrosshairTask(string name) : base("ModPreset", name)
        {
            _modFileIsOurs = Style != ShiftLockStyle.Default;
            CustomImage = ShiftLockRenderer.LoadImage(SavedImageFile);
        }

        public void MarkChanged()
        {
            _changed = true;
            App.PendingSettingTasks[Name] = this;
        }

        public void SetCustomImage(BitmapSource image)
        {
            CustomImage = image;
            _imageChanged = true;
            MarkChanged();
        }

        /// <summary>
        /// What Roblox will show with the current settings
        /// </summary>
        public BitmapSource RenderCurrent()
        {
            if (UsesRobloxDefault)
                return LoadRobloxDefault() ?? RenderFallback();

            return ShiftLockRenderer.Render(Style, Color, Size, CustomImage);
        }

        private bool UsesRobloxDefault =>
            Style == ShiftLockStyle.Default ||
            (Style == ShiftLockStyle.CustomImage && CustomImage is null);

        private BitmapSource? LoadRobloxDefault()
        {
            // once a mod is installed, the copy in the version folder is the modded one
            if (File.Exists(ModFile) || String.IsNullOrEmpty(App.RobloxState.Prop.Player.VersionGuid))
                return null;

            return ShiftLockRenderer.LoadImage(Path.Combine(
                Paths.Versions, App.RobloxState.Prop.Player.VersionGuid, RobloxFile));
        }

        public override void Execute()
        {
            if (_imageChanged && CustomImage is not null)
                File.WriteAllBytes(SavedImageFile, ShiftLockRenderer.EncodePng(CustomImage));

            if (!UsesRobloxDefault)
            {
                Directory.CreateDirectory(Path.GetDirectoryName(ModFile)!);
                Filesystem.AssertReadOnly(ModFile);
                File.WriteAllBytes(ModFile, ShiftLockRenderer.EncodePng(RenderCurrent()));
                _modFileIsOurs = true;
                App.Logger.WriteLine(LOG_IDENT, $"Installed {Style} cursor for {Name} at {Size}px");
            }
            else if (_modFileIsOurs && File.Exists(ModFile))
            {
                // the original is restored from Roblox's package on the next launch
                Filesystem.AssertReadOnly(ModFile);
                File.Delete(ModFile);
                _modFileIsOurs = false;
                App.Logger.WriteLine(LOG_IDENT, $"Removed custom cursor for {Name}");
            }

            _changed = false;
            _imageChanged = false;
        }
    }
}
