using System.Reflection;

namespace Meridian.Helpers
{
    public static class AppVersionHelper
    {
        public static string GetDisplayVersion()
        {
            var assembly = Assembly.GetExecutingAssembly();
            var infoVersion = assembly.GetCustomAttribute<AssemblyInformationalVersionAttribute>()?.InformationalVersion;

            if (!string.IsNullOrWhiteSpace(infoVersion))
            {
                int plusIndex = infoVersion.IndexOf('+');
                if (plusIndex >= 0 && plusIndex + 1 < infoVersion.Length)
                {
                    string versionPart = infoVersion.Substring(0, plusIndex);
                    string hashPart = infoVersion.Substring(plusIndex + 1);
                    if (hashPart.Length > 7)
                        hashPart = hashPart.Substring(0, 7);

                    return versionPart + "+" + hashPart;
                }

                return infoVersion;
            }

            return assembly.GetName().Version?.ToString() ?? "5.6.0";
        }
    }
}
