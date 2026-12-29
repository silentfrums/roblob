using System.Reflection;

namespace Bloxstrap.Utility
{
    public static class StudioLayer
    {
        private const string Prefix = "Layer/";

        public static bool Installed => File.Exists(Paths.StudioLayer);

        private static List<string> Names() => Assembly.GetExecutingAssembly().GetManifestResourceNames().Where(x => x.StartsWith(Prefix)).ToList();

        public static void Install()
        {
            string dir = Path.GetDirectoryName(Paths.StudioLayer)!;
            var assembly = Assembly.GetExecutingAssembly();
            var names = Names();

            if (names.Count == 0)
                throw new FileNotFoundException("The Studio layer is missing from this build");

            Directory.CreateDirectory(dir);

            // exe goes last, thats the one Installed looks for
            foreach (string name in names.OrderBy(x => x.EndsWith(".exe")))
            {
                using var from = assembly.GetManifestResourceStream(name)!;
                using var to = File.Create(Path.Combine(dir, name[Prefix.Length..]));
                from.CopyTo(to);
            }
        }

        // only for people who already have it, returns if it was open
        internal static bool Replace()
        {
            if (!Installed)
                return false;

            bool open = false;

            foreach (var process in Process.GetProcessesByName("StudioRedLayer"))
            {
                if (!String.Equals(process.MainModule?.FileName, Paths.StudioLayer, StringComparison.OrdinalIgnoreCase))
                    continue;

                process.Kill();
                process.WaitForExit(2000);
                open = true;
            }

            Install();
            return open;
        }

        public static void Update()
        {
            try
            {
                if (Replace())
                    Bootstrapper.StartStudioLayer(Paths.StudioLayer);
            }
            catch (Exception ex)
            {
                App.Logger.WriteLine("StudioLayer::Update", "Couldn't update the layer");
                App.Logger.WriteException("StudioLayer::Update", ex);
            }
        }

        // puts studio back to its normal look
        public static void Remove()
        {
            if (!Installed)
                return;

            foreach (var process in Process.GetProcessesByName("StudioRedLayer"))
            {
                process.Kill();
                process.WaitForExit(2000);
            }

            string dir = Path.GetDirectoryName(Paths.StudioLayer)!;
            var none = new StudioTheme { Colors = new() };
            StudioIcons.Apply(none, "", Paths.StudioIconPack, dir);
            StudioScriptColors.Apply(none, StudioScriptColors.RegistryPath, Paths.StudioScriptColorsFile);

            foreach (string name in Names())
                File.Delete(Path.Combine(dir, name[Prefix.Length..]));
        }
    }
}
