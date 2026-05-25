using System;
using System.ComponentModel;
using System.Diagnostics;
using System.IO;
using System.Threading.Tasks;
using UnityEditor;

namespace QuickStartXR.Editor
{
    public static class QuickStartXRPassthroughImporter
    {
        private const string RepoUrl = "https://github.com/oculus-samples/Unity-PassthroughCameraApiSamples.git";
        private const string RelativeSamplePath = "Assets/PassthroughCameraApiSamples";
        private const string DestinationPath = "Assets/PassthroughCameraApiSamples";

        public static async Task ImportAsync()
        {
            string tempRoot = Path.Combine(Path.GetTempPath(), "QuickStartXR_" + Guid.NewGuid().ToString("N"));
            string clonePath = Path.Combine(tempRoot, "repo");

            try
            {
                Directory.CreateDirectory(tempRoot);
                QuickStartXRLog.Info("Importing PassthroughCameraApiSamples...");
                await RunProcessAsync("git", "clone --depth 1 \"" + RepoUrl + "\" \"" + clonePath + "\"");

                string source = Path.Combine(clonePath, RelativeSamplePath.Replace('/', Path.DirectorySeparatorChar));
                string destination = Path.Combine(Directory.GetCurrentDirectory(), DestinationPath.Replace('/', Path.DirectorySeparatorChar));

                if (!Directory.Exists(source))
                {
                    throw new DirectoryNotFoundException("Sample folder not found in repository: " + RelativeSamplePath);
                }

                if (Directory.Exists(destination))
                {
                    bool replace = EditorUtility.DisplayDialog(
                        "Replace Existing Samples?",
                        "Assets/PassthroughCameraApiSamples already exists. Replace it?",
                        "Replace",
                        "Cancel");

                    if (!replace)
                    {
                        QuickStartXRLog.Info("Passthrough sample import cancelled by user.");
                        return;
                    }

                    AssetDatabase.DeleteAsset(DestinationPath);
                    DeleteMetaFileIfPresent(destination);
                }

                CopyDirectory(source, destination);
                AssetDatabase.Refresh();
                QuickStartXRLog.Info("PassthroughCameraApiSamples imported.");
            }
            finally
            {
                if (Directory.Exists(tempRoot))
                {
                    try
                    {
                        Directory.Delete(tempRoot, true);
                    }
                    catch (Exception ex)
                    {
                        QuickStartXRLog.Warning("Could not delete temporary import folder: " + ex.Message);
                    }
                }
            }
        }

        private static async Task RunProcessAsync(string fileName, string arguments)
        {
            ProcessStartInfo startInfo = new ProcessStartInfo
            {
                FileName = fileName,
                Arguments = arguments,
                UseShellExecute = false,
                RedirectStandardOutput = true,
                RedirectStandardError = true,
                CreateNoWindow = true
            };

            Process process;
            try
            {
                process = Process.Start(startInfo);
            }
            catch (Win32Exception ex)
            {
                throw new Exception("Git was not found on PATH.\n\nInstall Git or manually copy Assets/PassthroughCameraApiSamples from the Oculus sample repository into this project.", ex);
            }

            if (process == null)
            {
                throw new Exception("Failed to start process: " + fileName);
            }

            using (process)
            {
                Task<string> stdoutTask = process.StandardOutput.ReadToEndAsync();
                Task<string> stderrTask = process.StandardError.ReadToEndAsync();
                Task waitTask = Task.Run(() => process.WaitForExit());

                await Task.WhenAll(stdoutTask, stderrTask, waitTask);

                string stdout = stdoutTask.Result;
                string stderr = stderrTask.Result;

                if (process.ExitCode != 0)
                {
                    throw new Exception("Process failed: " + fileName + " " + arguments + "\n" + stdout + "\n" + stderr);
                }
            }
        }

        private static void CopyDirectory(string sourceDirectory, string destinationDirectory)
        {
            Directory.CreateDirectory(destinationDirectory);

            string[] files = Directory.GetFiles(sourceDirectory);
            for (int i = 0; i < files.Length; i++)
            {
                string destinationFile = Path.Combine(destinationDirectory, Path.GetFileName(files[i]));
                File.Copy(files[i], destinationFile, true);
            }

            string[] directories = Directory.GetDirectories(sourceDirectory);
            for (int i = 0; i < directories.Length; i++)
            {
                string destinationSubDirectory = Path.Combine(destinationDirectory, Path.GetFileName(directories[i]));
                CopyDirectory(directories[i], destinationSubDirectory);
            }
        }

        private static void DeleteMetaFileIfPresent(string assetDirectoryPath)
        {
            string metaPath = assetDirectoryPath + ".meta";
            if (File.Exists(metaPath))
            {
                File.Delete(metaPath);
            }
        }
    }
}
