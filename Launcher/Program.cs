using System;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Windows.Forms;

[assembly: AssemblyTitle("Roblob")]
[assembly: AssemblyProduct("Roblob")]

// built with the .net that comes with windows, so it can open even when .net 6 isnt there
static class Program
{
    [STAThread]
    static int Main(string[] args)
    {
        Application.EnableVisualStyles();

        if (!Environment.Is64BitOperatingSystem)
        {
            MessageBox.Show("Roblob needs 64-bit Windows, sorry.", "Roblob", MessageBoxButtons.OK, MessageBoxIcon.Error);
            return 1;
        }

        try
        {
            string dir = Path.Combine(Path.GetTempPath(), "RoblobSetup-" + Guid.NewGuid().ToString("N").Substring(0, 8));
            Directory.CreateDirectory(dir);

            if (!HasNet6() && !InstallNet6(dir))
                return 1;

            string exe = Unpack("Roblob.exe", dir);
            var start = new ProcessStartInfo(exe, string.Join(" ", args.Select(Quote)));
            start.UseShellExecute = false;
            Process.Start(start);
            return 0;
        }
        catch (Exception ex)
        {
            MessageBox.Show("Couldn't open Roblob.\n\n" + ex.Message, "Roblob", MessageBoxButtons.OK, MessageBoxIcon.Error);
            return 1;
        }
    }

    static string Unpack(string name, string dir)
    {
        string path = Path.Combine(dir, name);
        using (var from = Assembly.GetExecutingAssembly().GetManifestResourceStream(name))
        using (var to = File.Create(path))
            from.CopyTo(to);
        return path;
    }

    static bool InstallNet6(string dir)
    {
        string setup = Unpack("net6.exe", dir);
        int code;

        try
        {
            using (var run = Process.Start(setup, "/install /passive /norestart"))
            {
                run.WaitForExit();
                code = run.ExitCode;
            }
        }
        finally
        {
            try { File.Delete(setup); } catch (IOException) { }
        }

        // all of these mean they pressed cancel or no
        if (code == 1602 || code == 1223 || code == unchecked((int)0x800704C7))
            return false;

        if (HasNet6())
            return true;

        MessageBox.Show("Couldn't set up .NET 6, which Roblob needs. (code " + code + ")\n\nRestart your PC and open this again.", "Roblob", MessageBoxButtons.OK, MessageBoxIcon.Error);
        return false;
    }

    static bool HasNet6()
    {
        string files = Environment.GetEnvironmentVariable("ProgramW6432") ?? Environment.GetFolderPath(Environment.SpecialFolder.ProgramFiles);
        string root = Environment.GetEnvironmentVariable("ROBLOB_DOTNET") ?? Path.Combine(files, "dotnet");
        return Has(root, "Microsoft.WindowsDesktop.App") && Has(root, "Microsoft.NETCore.App");
    }

    static bool Has(string root, string name)
    {
        string dir = Path.Combine(root, "shared", name);
        return Directory.Exists(dir) && Directory.GetDirectories(dir, "6.0.*").Any(x => Directory.GetFiles(x, "*.dll").Length > 0);
    }

    static string Quote(string arg)
    {
        return "\"" + arg.Replace("\\\"", "\\\\\"").Replace("\"", "\\\"") + (arg.EndsWith("\\") ? "\\" : "") + "\"";
    }
}
