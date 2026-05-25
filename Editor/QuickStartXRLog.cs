using UnityEngine;

namespace QuickStartXR.Editor
{
    public static class QuickStartXRLog
    {
        public static void Info(string message)
        {
            Debug.Log("[QuickStartXR] " + message);
        }

        public static void Warning(string message)
        {
            Debug.LogWarning("[QuickStartXR] " + message);
        }

        public static void Error(string message)
        {
            Debug.LogError("[QuickStartXR] " + message);
        }
    }
}
