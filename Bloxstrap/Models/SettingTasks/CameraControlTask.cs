using System.Windows.Media.Imaging;

namespace Bloxstrap.Models.SettingTasks
{
    /// <summary>
    /// The cursor shown while Roblox's camera toggle (tapping right-click) is on
    /// </summary>
    public class CameraControlTask : CrosshairTask
    {
        public CameraControlTask() : base("CameraControl") { }

        public override ShiftLockStyle Style
        {
            get => App.Settings.Prop.CameraControlStyle;
            set => App.Settings.Prop.CameraControlStyle = value;
        }

        public override ShiftLockColor Color
        {
            get => App.Settings.Prop.CameraControlColor;
            set => App.Settings.Prop.CameraControlColor = value;
        }

        public override int Size
        {
            get => App.Settings.Prop.CameraControlSize;
            set => App.Settings.Prop.CameraControlSize = value;
        }

        protected override string RobloxFile => @"content\textures\Cursors\CrossMouseIcon.png";

        protected override string SavedImageName => "CustomCameraControl.png";

        protected override BitmapSource RenderFallback() => ShiftLockRenderer.Render(ShiftLockStyle.Crosshair, ShiftLockColor.White, 14);
    }
}
