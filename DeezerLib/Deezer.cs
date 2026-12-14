using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;
using DeezerLib.Core;
using DeezerLib.Data;
using Newtonsoft.Json;

namespace DeezerLib
{
    public class Deezer
    {
        private const string ApiBaseUrl = "https://api.deezer.com";

        internal string AppId { get; set; }

        internal string SecretKey { get; set; }

        public Deezer(string appId = null, string secretKey = null)
        {
            AppId = appId;
            SecretKey = secretKey;
        }

        public async Task<List<DeezerArtist>> SearchArtists(string query, int limit = 0, CancellationToken token = default(CancellationToken))
        {
            var p = new Dictionary<string, string>
            {
                ["q"] = query
            };
            if (limit > 0)
                p["limit"] = limit.ToString();

            var response = await DeezerRequest.GetAsync($"{ApiBaseUrl}/search/artist", p, token).ConfigureAwait(false);
            if (response?["data"] != null)
            {
                return JsonConvert.DeserializeObject<List<DeezerArtist>>(response["data"].ToString());
            }

            return null;
        }

        public async Task<List<DeezerAlbum>> SearchAlbums(string query, int limit = 0, CancellationToken token = default(CancellationToken))
        {
            var p = new Dictionary<string, string>
            {
                ["q"] = query
            };
            if (limit > 0)
                p["limit"] = limit.ToString();

            var response = await DeezerRequest.GetAsync($"{ApiBaseUrl}/search/album", p, token).ConfigureAwait(false);
            if (response?["data"] != null)
            {
                return JsonConvert.DeserializeObject<List<DeezerAlbum>>(response["data"].ToString());
            }

            return null;
        }

        public async Task<List<DeezerTrack>> SearchTracks(string query, int limit = 0, CancellationToken token = default(CancellationToken))
        {
            var p = new Dictionary<string, string>
            {
                ["q"] = query
            };
            if (limit > 0)
                p["limit"] = limit.ToString();

            var response = await DeezerRequest.GetAsync($"{ApiBaseUrl}/search/track", p, token).ConfigureAwait(false);
            if (response?["data"] != null)
            {
                return JsonConvert.DeserializeObject<List<DeezerTrack>>(response["data"].ToString());
            }

            return null;
        }

        public async Task<List<DeezerTrack>> GetAlbumTracks(string id, CancellationToken token = default(CancellationToken))
        {
            var response = await DeezerRequest.GetAsync($"{ApiBaseUrl}/album/{id}/tracks", null, token).ConfigureAwait(false);
            if (response?["data"] != null)
            {
                return JsonConvert.DeserializeObject<List<DeezerTrack>>(response["data"].ToString());
            }

            return null;
        }

        public async Task<List<DeezerTrack>> GetArtistTopTracks(string id, int limit = 0, int index = 0, CancellationToken token = default(CancellationToken))
        {
            var p = new Dictionary<string, string>();
            if (limit > 0)
                p["limit"] = limit.ToString();
            if (index > 0)
                p["index"] = index.ToString();

            var response = await DeezerRequest.GetAsync($"{ApiBaseUrl}/artist/{id}/top", p, token).ConfigureAwait(false);
            if (response?["data"] != null)
            {
                return JsonConvert.DeserializeObject<List<DeezerTrack>>(response["data"].ToString());
            }

            return null;
        }

        public async Task<List<DeezerArtist>> GetArtistRelated(string id, CancellationToken token = default(CancellationToken))
        {
            var response = await DeezerRequest.GetAsync($"{ApiBaseUrl}/artist/{id}/related", null, token).ConfigureAwait(false);
            if (response?["data"] != null)
            {
                return JsonConvert.DeserializeObject<List<DeezerArtist>>(response["data"].ToString());
            }

            return null;
        }

        public async Task<List<DeezerAlbum>> GetArtistAlbums(string id, int limit = 0, CancellationToken token = default(CancellationToken))
        {
            var p = new Dictionary<string, string>();
            if (limit > 0)
                p["limit"] = limit.ToString();

            var response = await DeezerRequest.GetAsync($"{ApiBaseUrl}/artist/{id}/albums", p, token).ConfigureAwait(false);
            if (response?["data"] != null)
            {
                return JsonConvert.DeserializeObject<List<DeezerAlbum>>(response["data"].ToString());
            }

            return null;
        }
    }
}
