using System.Windows;
using System.Windows.Input;
using System.Windows.Media.Imaging;

using Microsoft.Win32;

using CommunityToolkit.Mvvm.Input;

using Bloxstrap.Models.SettingTasks;

namespace Bloxstrap.UI.ViewModels.Settings
{
    /// <summary>
    /// Settings and live preview for one cursor (shift lock or camera control)
    /// </summary>
    public class CrosshairViewModel : NotifyPropertyChangedViewModel
    {
        private readonly CrosshairTask _task;

        private double _dpiScale = 1;

        public CrosshairViewModel(CrosshairTask task, string styleDescription, string sizeDescription)
        {
            _task = task;
            StyleDescription = styleDescription;
            SizeDescription = sizeDescription;
            Preview = _task.RenderCurrent();
        }

        public string StyleDescription { get; }

        public string SizeDescription { get; }

        public IReadOnlyList<ShiftLockStyle> Styles { get; } = Enum.GetValues<ShiftLockStyle>();

        public IReadOnlyList<ShiftLockColor> Colors { get; } = Enum.GetValues<ShiftLockColor>();

        public ShiftLockStyle SelectedStyle
        {
            get => _task.Style;
            set
            {
                _task.Style = value;
                OnChanged();
            }
        }

        public ShiftLockColor SelectedColor
        {
            get => _task.Color;
            set
            {
                _task.Color = value;
                OnChanged();
            }
        }

        public int Size
        {
            get => Math.Clamp(_task.Size, ShiftLockRenderer.MinSize, ShiftLockRenderer.MaxSize);
            set
            {
                _task.Size = value;
                OnChanged();
            }
        }

        public BitmapSource Preview { get; private set; }

        // one image pixel on one screen pixel, whatever the display scaling is
        public double PreviewSize => Preview.PixelWidth / _dpiScale;

        // size in pixels of Resources/ShiftLockScene.jpg
        public double SceneWidth => 1273 / _dpiScale;

        public double SceneHeight => 589 / _dpiScale;

        public string SizeText => SizeEnabled ? $"{Size} px" : "Default";

        public bool SizeEnabled => SelectedStyle != ShiftLockStyle.Default;

        public Visibility ColorVisibility =>
            SelectedStyle is ShiftLockStyle.Default or ShiftLockStyle.Smiley or ShiftLockStyle.CustomImage
                ? Visibility.Collapsed : Visibility.Visible;

        public Visibility ImageVisibility =>
            SelectedStyle == ShiftLockStyle.CustomImage ? Visibility.Visible : Visibility.Collapsed;

        public ICommand ChooseImageCommand => new RelayCommand(ChooseImage);

        public void SetPreviewDpi(double dpiScale)
        {
            _dpiScale = dpiScale;
            OnPropertyChanged(nameof(SceneWidth));
            OnPropertyChanged(nameof(SceneHeight));
            OnPropertyChanged(nameof(PreviewSize));
        }

        private void ChooseImage()
        {
            var dialog = new OpenFileDialog { Filter = "Images|*.png;*.jpg;*.jpeg;*.bmp;*.gif" };

            if (dialog.ShowDialog() != true)
                return;

            BitmapSource? image = ShiftLockRenderer.LoadImage(dialog.FileName);

            if (image is null)
            {
                Frontend.ShowMessageBox("That file couldn't be opened as an image.", MessageBoxImage.Error);
                return;
            }

            _task.SetCustomImage(image);
            OnChanged();
        }

        private void OnChanged()
        {
            _task.MarkChanged();
            Preview = _task.RenderCurrent();

            OnPropertyChanged(nameof(SelectedStyle));
            OnPropertyChanged(nameof(SelectedColor));
            OnPropertyChanged(nameof(Size));
            OnPropertyChanged(nameof(Preview));
            OnPropertyChanged(nameof(PreviewSize));
            OnPropertyChanged(nameof(SizeText));
            OnPropertyChanged(nameof(SizeEnabled));
            OnPropertyChanged(nameof(ColorVisibility));
            OnPropertyChanged(nameof(ImageVisibility));
        }
    }
}
