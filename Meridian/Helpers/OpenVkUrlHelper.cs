using System;

namespace Meridian.Helpers
{
    public static class OpenVkUrlHelper
    {
        public const string DefaultInstanceUrl = "https://openvk.org";

        public static string NormalizeInstanceUrl(string input)
        {
            if (string.IsNullOrWhiteSpace(input))
                return DefaultInstanceUrl;

            var value = input.Trim();

            if (!value.StartsWith("http://", StringComparison.OrdinalIgnoreCase) &&
                !value.StartsWith("https://", StringComparison.OrdinalIgnoreCase))
            {
                value = "https://" + value;
            }

            if (Uri.TryCreate(value, UriKind.Absolute, out var uri) &&
                (uri.Scheme == Uri.UriSchemeHttp || uri.Scheme == Uri.UriSchemeHttps))
            {
                return uri.GetLeftPart(UriPartial.Path).TrimEnd('/');
            }

            return value.TrimEnd('/');
        }

        public static bool IsValidInstanceUrl(string input)
        {
            if (string.IsNullOrWhiteSpace(input))
                return false;

            var normalized = NormalizeInstanceUrl(input);
            return Uri.TryCreate(normalized, UriKind.Absolute, out var uri) &&
                   (uri.Scheme == Uri.UriSchemeHttp || uri.Scheme == Uri.UriSchemeHttps) &&
                   !string.IsNullOrWhiteSpace(uri.Host);
        }
    }
}
