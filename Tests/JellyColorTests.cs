using System.Windows.Media;
using Bloxstrap.Utility;
using NUnit.Framework;
using Wpf.Ui.Jelly;

namespace Roblob.Tests
{
    [TestFixture]
    public class JellyColorTests
    {
        [TestCase("#2F6BFF", "#2F6BFF")]
        [TestCase("2f6bff", "#2F6BFF")]
        [TestCase("#abc", "#AABBCC")]
        [TestCase("#2F6BFF80", "#2F6BFF80")]
        [TestCase("rgb(47 107 255)", "#2F6BFF")]
        [TestCase("rgba(47, 107, 255, 0.5)", "#2F6BFF80")]
        [TestCase("hsl(0 100% 50%)", "#FF0000")]
        [TestCase("hsl(120, 100%, 50%)", "#00FF00")]
        [TestCase("oklch(62.8% 0.258 29.2)", "#FF0000")]
        public void ReadsColors(string text, string hex)
        {
            var want = JellyColor.Read(hex)!.Value.ToColor();
            var got = JellyColor.Read(text)!.Value.ToColor();
            Assert.That(got.R, Is.EqualTo(want.R).Within(2));
            Assert.That(got.G, Is.EqualTo(want.G).Within(2));
            Assert.That(got.B, Is.EqualTo(want.B).Within(2));
            Assert.That(got.A, Is.EqualTo(want.A).Within(1));
        }

        [TestCase("")]
        [TestCase(null)]
        [TestCase("red")]
        [TestCase("#12345")]
        [TestCase("rgb(1 2)")]
        [TestCase("rgb(1.2.3 2 3)")]
        public void RejectsOtherText(string? text) => Assert.That(JellyColor.Read(text), Is.Null);

        [Test]
        public void EveryFormatReadsBack()
        {
            foreach (var hex in new[] { "#EC2220", "#2F6BFF", "#12A150", "#F4F4F4", "#000000", "#8B3DF580" })
                foreach (var format in JellyColor.Formats)
                {
                    var color = JellyColor.Read(hex)!.Value;
                    var want = color.ToColor();
                    var got = JellyColor.Read(color.Write(format), color.H)!.Value.ToColor();
                    Assert.That(got.R, Is.EqualTo(want.R).Within(4), $"{hex} {format}");
                    Assert.That(got.G, Is.EqualTo(want.G).Within(4), $"{hex} {format}");
                    Assert.That(got.B, Is.EqualTo(want.B).Within(4), $"{hex} {format}");
                }
        }

        [Test]
        public void TextStaysReadable()
        {
            foreach (var hex in new[] { "#EC2220", "#FFD23F", "#F4F4F4", "#202020", "#00FF00", "#2F6BFF" })
            {
                var color = JellyColor.Read(hex)!.Value.ToColor();
                Assert.That(JellyTheme.Contrast(JellyTheme.TextOn(color), color), Is.GreaterThan(2.5), hex);
            }
        }
    }
}
