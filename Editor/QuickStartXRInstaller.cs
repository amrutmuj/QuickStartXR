using System.Threading.Tasks;

namespace QuickStartXR.Editor
{
    public static class QuickStartXRInstaller
    {
        public static readonly string[] RequiredPackageIds =
        {
            "com.unity.xr.management",
            "com.unity.xr.openxr",
            "com.unity.inputsystem",
            "com.meta.xr.sdk.all"
        };

        public static async Task InstallRequiredPackagesAsync()
        {
            for (int i = 0; i < RequiredPackageIds.Length; i++)
            {
                await QuickStartXRPackageUtility.AddPackageAsync(RequiredPackageIds[i]);
            }
        }
    }
}
