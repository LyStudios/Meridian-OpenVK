using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Linq;
using System.Net;
using System.Net.Http;
using System.Threading;
using System.Threading.Tasks;
using Newtonsoft.Json.Linq;

namespace DeezerLib.Core
{
    internal static class DeezerRequest
    {
        private static readonly HttpClient Client = CreateHttpClient();

        private static HttpClient CreateHttpClient()
        {
            var handler = new HttpClientHandler();
            if (handler.SupportsAutomaticDecompression)
            {
                handler.AutomaticDecompression = DecompressionMethods.GZip | DecompressionMethods.Deflate;
            }

            var client = new HttpClient(handler)
            {
                Timeout = TimeSpan.FromSeconds(6)
            };
            client.DefaultRequestHeaders.UserAgent.ParseAdd("Meridian-OpenVK/5.6");
            return client;
        }

        public static async Task<JObject> GetAsync(string url, Dictionary<string, string> parameters = null, CancellationToken token = default(CancellationToken))
        {
            var uri = new Uri(url);
            var fullUri = GetFullUri(uri, parameters);

            Debug.WriteLine($"GET {fullUri}");

            using (var responseMessage = await Client.GetAsync(fullUri, token).ConfigureAwait(false))
            {
                if (!responseMessage.IsSuccessStatusCode)
                    return null;

                var content = await responseMessage.Content.ReadAsStringAsync().ConfigureAwait(false);
                if (!string.IsNullOrEmpty(content))
                {
                    return JObject.Parse(content);
                }
            }

            return null;
        }

        private static Uri GetFullUri(Uri baseUri, Dictionary<string, string> parameters)
        {
            if (parameters != null && parameters.Count > 0)
            {
                var paramStr = string.Join("&", parameters.Select(kp => $"{Uri.EscapeDataString(kp.Key)}={Uri.EscapeDataString(kp.Value ?? string.Empty)}"));
                return new Uri(string.Concat(baseUri, "?", paramStr));
            }

            return baseUri;
        }
    }
}
