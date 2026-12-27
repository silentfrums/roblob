using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading.Tasks;
using System.Xml.Linq;

namespace Bloxstrap.Utility
{
    internal static class Filesystem
    {
        internal static long GetFreeDiskSpace(string path)
        {
            foreach (var drive in DriveInfo.GetDrives())
            {
                // https://github.com/bloxstraplabs/bloxstrap/issues/1648#issuecomment-2192571030
                if (path.ToUpperInvariant().StartsWith(drive.Name))
                    return drive.AvailableFreeSpace;
            }

            return -1;
        }

        /// <summary>
        /// Windows doesn't let anything write to an executable while it's running
        /// </summary>
        internal static bool IsFileInUse(string filePath)
        {
            try
            {
                using var stream = new FileStream(filePath, FileMode.Open, FileAccess.Write, FileShare.ReadWrite | FileShare.Delete);
                return false;
            }
            catch (IOException)
            {
                return true;
            }
            catch (UnauthorizedAccessException)
            {
                return true;
            }
        }

        internal static void AssertReadOnly(string filePath)
        {
            var fileInfo = new FileInfo(filePath);

            if (!fileInfo.Exists || !fileInfo.IsReadOnly)
                return;

            fileInfo.IsReadOnly = false;
            App.Logger.WriteLine("Filesystem::AssertReadOnly", $"The following file was set as read-only: {filePath}");
        }

        internal static void AssertReadOnlyDirectory(string directoryPath)
        {
            var directory = new DirectoryInfo(directoryPath) { Attributes = FileAttributes.Normal };

            foreach (var info in directory.GetFileSystemInfos("*", SearchOption.AllDirectories))
                info.Attributes = FileAttributes.Normal;

            App.Logger.WriteLine("Filesystem::AssertReadOnlyDirectory", $"The following directory was set as read-only: {directoryPath}");
        }

        internal static void CopyExecutableAndDependencies(string sourceExePath, string destExePath)
        {
            File.Copy(sourceExePath, destExePath, true);

            string? sourceDir = Path.GetDirectoryName(sourceExePath);
            string? destDir = Path.GetDirectoryName(destExePath);

            if (String.IsNullOrEmpty(sourceDir) || String.IsNullOrEmpty(destDir) || sourceDir.Equals(destDir, StringComparison.OrdinalIgnoreCase))
                return;

            foreach (var ext in new[] { "*.dll", "*.runtimeconfig.json", "*.deps.json" })
            {
                foreach (var file in Directory.GetFiles(sourceDir, ext))
                {
                    string targetFile = Path.Combine(destDir, Path.GetFileName(file));
                    try
                    {
                        File.Copy(file, targetFile, true);
                    }
                    catch (Exception ex)
                    {
                        App.Logger.WriteLine("Filesystem::CopyExecutableAndDependencies", $"Could not copy accompanying file {file} to {targetFile}");
                        App.Logger.WriteException("Filesystem::CopyExecutableAndDependencies", ex);
                    }
                }
            }

            foreach (var subDir in Directory.GetDirectories(sourceDir))
            {
                string dirName = Path.GetFileName(subDir);
                if (Directory.GetFiles(subDir, "*.resources.dll").Any() || dirName.Equals("runtimes", StringComparison.OrdinalIgnoreCase))
                {
                    string targetSubDir = Path.Combine(destDir, dirName);
                    Directory.CreateDirectory(targetSubDir);
                    foreach (var file in Directory.GetFiles(subDir, "*", SearchOption.AllDirectories))
                    {
                        string relative = Path.GetRelativePath(subDir, file);
                        string destSubFile = Path.Combine(targetSubDir, relative);
                        try
                        {
                            Directory.CreateDirectory(Path.GetDirectoryName(destSubFile)!);
                            File.Copy(file, destSubFile, true);
                        }
                        catch (Exception ex)
                        {
                            App.Logger.WriteLine("Filesystem::CopyExecutableAndDependencies", $"Could not copy accompanying resource file {file} to {destSubFile}");
                            App.Logger.WriteException("Filesystem::CopyExecutableAndDependencies", ex);
                        }
                    }
                }
            }
        }
    }
}
