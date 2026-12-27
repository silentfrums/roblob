using System.Windows.Media.Imaging;

namespace Bloxstrap.Models.SettingTasks
{
    /// <summary>
    /// The cursor shown while shift lock is on
    /// </summary>
    public class ShiftLockTask : CrosshairTask
    {
        public ShiftLockTask() : base("ShiftLock") { }

        public override ShiftLockStyle Style
        {
            get => App.Settings.Prop.ShiftLockStyle;
            set => App.Settings.Prop.ShiftLockStyle = value;
        }

        public override ShiftLockColor Color
        {
            get => App.Settings.Prop.ShiftLockColor;
            set => App.Settings.Prop.ShiftLockColor = value;
        }

        public override int Size
        {
            get => App.Settings.Prop.ShiftLockSize;
            set => App.Settings.Prop.ShiftLockSize = value;
        }

        protected override string RobloxFile => @"content\textures\MouseLockedCursor.png";

        protected override string SavedImageName => "CustomShiftLock.png";

        protected override BitmapSource RenderFallback() => ShiftLockRenderer.Render(ShiftLockStyle.Default, ShiftLockColor.White, ShiftLockRenderer.RobloxDefaultSize);
    }
}
