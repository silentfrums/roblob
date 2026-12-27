using System.Collections.Generic;
using Bloxstrap;
using Bloxstrap.UI.ViewModels.Settings;
using NUnit.Framework;

namespace Roblob.Tests
{
    [TestFixture]
    public class GraySkyTests
    {
        private Dictionary<string, object> _saved = null!;

        [SetUp]
        public void Setup()
        {
            _saved = App.FastFlags.Prop;
            App.FastFlags.Prop = new();
        }

        [TearDown]
        public void TearDown() => App.FastFlags.Prop = _saved;

        [Test]
        public void GraySky_TogglesOnlyItsOwnFlag()
        {
            App.FastFlags.SetValue("FFlagDebugGraphicsPreferD3D11", "True");
            var viewModel = new FastFlagsViewModel();
            Assert.That(viewModel.GraySky, Is.False);

            viewModel.GraySky = true;
            Assert.That(viewModel.GraySky, Is.True);
            Assert.That(App.FastFlags.GetValue("FFlagDebugSkyGray"), Is.EqualTo("True"));

            viewModel.GraySky = false;
            Assert.That(App.FastFlags.Prop.ContainsKey("FFlagDebugSkyGray"), Is.False);
            Assert.That(App.FastFlags.GetValue("FFlagDebugGraphicsPreferD3D11"), Is.EqualTo("True"));
        }
    }
}
