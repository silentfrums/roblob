using System.Windows;
using System.Windows.Controls;
using System.Windows.Documents;
using System.Windows.Media;
using Bloxstrap.UI.ViewModels;

namespace Bloxstrap.UI.Elements.Controls
{
    /// <summary>A few lines of code in the colors Studio's script editor will have.</summary>
    public class StudioCodePreview : Border
    {
        private static readonly (string Kind, string Text)[] Code =
        {
            ("local", "local "), ("function", "function "), ("functionname", "jump"), ("bracket", "(p) "), ("comment", "-- boing\n"),
            ("local", "    local "), ("default", "look "), ("operator", "= "), ("default", "p."), ("property", "CFrame.LookVector "), ("operator", "* "), ("type", "Vector3.new"), ("bracket", "("), ("number", "1, 0, 1"), ("bracket", ")\n"),
            ("keyword", "    if "), ("default", "p.state "), ("operator", "~= "), ("string", "\"Idle\" "), ("keyword", "then return "), ("nil", "nil "), ("keyword", "end\n"),
            ("builtin", "    print"), ("bracket", "("), ("string", "\"hello\""), ("default", ", look"), ("bracket", ")\n"),
            ("keyword", "end")
        };

        private readonly TextBlock _text = new() { FontFamily = new System.Windows.Media.FontFamily("Cascadia Mono, Consolas"), FontSize = 11 };
        private readonly Dictionary<string, string> _original = StudioScriptColors.Original(StudioScriptColors.RegistryPath, Paths.StudioScriptColorsFile);
        private StudioThemeViewModel? _model;

        public StudioCodePreview()
        {
            CornerRadius = new CornerRadius(6); Padding = new Thickness(10, 7, 10, 7); Child = _text;
            foreach (var (_, text) in Code) _text.Inlines.Add(new Run(text));
            DataContextChanged += (_, _) =>
            {
                if (_model is not null) _model.ThemeChanged -= Update;
                _model = DataContext as StudioThemeViewModel;
                if (_model is not null) { _model.ThemeChanged += Update; Update(null, EventArgs.Empty); }
            };
        }

        private void Update(object? sender, EventArgs e)
        {
            var colors = StudioScriptColors.For(_model!.Theme, _original);
            Brush Of(string kind) { var b = new SolidColorBrush((Color)ColorConverter.ConvertFromString(colors[kind])); b.Freeze(); return b; }
            Background = Of("background");
            int i = 0;
            foreach (Run run in _text.Inlines.OfType<Run>())
            {
                string kind = Code[i++].Kind;
                run.Foreground = Of(kind);
                run.FontWeight = kind is "local" or "function" or "keyword" or "nil" ? FontWeights.Bold : FontWeights.Normal;
            }
        }
    }
}
