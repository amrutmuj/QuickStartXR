using System.Collections.Generic;
using System.IO;
using System.Threading.Tasks;
using UnityEditor.PackageManager;
using UnityEditor.PackageManager.Requests;

namespace QuickStartXR.Editor
{
    public static class QuickStartXRPackageUtility
    {
        private static HashSet<string> _installedPackageIds;

        public static bool IsPackageInstalledOrListed(string packageId)
        {
            if (string.IsNullOrEmpty(packageId))
            {
                return false;
            }

            if (_installedPackageIds != null && _installedPackageIds.Contains(packageId))
            {
                return true;
            }

            return IsPackageListedInManifest(packageId);
        }

        public static async Task<HashSet<string>> GetInstalledPackagesAsync()
        {
            ListRequest request = Client.List(true);

            while (!request.IsCompleted)
            {
                await Task.Delay(100);
            }

            if (request.Status == StatusCode.Failure)
            {
                throw new System.Exception(request.Error.message);
            }

            HashSet<string> packageIds = new HashSet<string>();
            foreach (PackageInfo package in request.Result)
            {
                packageIds.Add(package.name);
            }

            _installedPackageIds = packageIds;
            return new HashSet<string>(packageIds);
        }

        public static async Task AddPackageAsync(string packageId)
        {
            if (IsPackageInstalledOrListed(packageId))
            {
                QuickStartXRLog.Info(packageId + " is already installed or listed in the manifest.");
                return;
            }

            QuickStartXRLog.Info("Installing " + packageId + "...");
            QuickStartXRProjectSetup.SetPackageResumePending(true);

            AddRequest request = Client.Add(packageId);
            while (!request.IsCompleted)
            {
                await Task.Delay(100);
            }

            if (request.Status == StatusCode.Failure)
            {
                throw new System.Exception("Failed to install package " + packageId + ": " + request.Error.message);
            }

            if (_installedPackageIds == null)
            {
                _installedPackageIds = new HashSet<string>();
            }

            _installedPackageIds.Add(packageId);
            QuickStartXRLog.Info("Installed " + packageId + ".");
        }

        private static bool IsPackageListedInManifest(string packageId)
        {
            string manifestPath = Path.Combine(Directory.GetCurrentDirectory(), "Packages", "manifest.json");
            if (!File.Exists(manifestPath))
            {
                return false;
            }

            string manifestText = File.ReadAllText(manifestPath);
            return manifestText.Contains("\"" + packageId + "\"");
        }
    }
}
