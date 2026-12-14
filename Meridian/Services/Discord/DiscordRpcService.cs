using System;
using System.Diagnostics;
using System.IO;
using System.IO.Pipes;
using System.Text;
using System.Threading;
using System.Threading.Tasks;
using Meridian.Domain;
using Meridian.Model;
using Newtonsoft.Json;
using Newtonsoft.Json.Linq;

namespace Meridian.Services.Discord
{
    /// <summary>
    /// Lightweight zero-dependency Discord Rich Presence IPC client (named pipe \\.\pipe\discord-ipc-0..9).
    /// Works on both .NET Framework 4.8 (Windows 7 SP1+) and .NET 10 (Windows 10/11).
    /// </summary>
    public sealed class DiscordRpcService : IDisposable
    {
        public const string DefaultClientId = "1582006974114046004";

        private const int OpHandshake = 0;
        private const int OpFrame = 1;
        private const int OpClose = 2;
        private const int OpPing = 3;
        private const int OpPong = 4;

        private readonly SemaphoreSlim _sync = new SemaphoreSlim(1, 1);
        private NamedPipeClientStream _pipe;
        private string _connectedClientId;
        private bool _disposed;
        private DateTime _lastConnectAttemptUtc = DateTime.MinValue;

        public Task UpdatePresenceAsync(Audio track, bool isPlaying, TimeSpan position, Uri coverUri = null)
        {
            if (_disposed)
                return Task.CompletedTask;

            return Task.Run(async () =>
            {
                if (!Settings.Instance.EnableDiscordRpc)
                {
                    await ClearInternalAsync().ConfigureAwait(false);
                    return;
                }

                var clientId = (Settings.Instance.DiscordClientId ?? string.Empty).Trim();
                if (string.IsNullOrWhiteSpace(clientId))
                    clientId = DefaultClientId;

                if (track == null)
                {
                    await ClearInternalAsync().ConfigureAwait(false);
                    return;
                }

                await _sync.WaitAsync().ConfigureAwait(false);
                try
                {
                    if (_disposed)
                        return;

                    if (!await EnsureConnectedLockedAsync(clientId).ConfigureAwait(false))
                        return;

                    var details = ClampDiscordField(track.Title, "Unknown track");
                    var state = ClampDiscordField(track.Artist, "Unknown artist");

                    var activity = new JObject
                    {
                        ["type"] = 2, // Listening
                        ["details"] = details,
                        ["state"] = state
                    };

                    var assets = new JObject
                    {
                        ["large_text"] = ClampDiscordField("Meridian for OpenVK", "Meridian"),
                        ["small_text"] = isPlaying ? "Playing" : "Paused"
                    };

                    var imageUrl = ResolvePublicImageUrl(coverUri ?? track.AlbumCover);
                    if (!string.IsNullOrEmpty(imageUrl))
                    {
                        assets["large_image"] = imageUrl;
                    }

                    activity["assets"] = assets;

                    if (isPlaying && track.Duration > TimeSpan.Zero)
                    {
                        var nowUtc = DateTimeOffset.UtcNow;
                        var safePos = position < TimeSpan.Zero ? TimeSpan.Zero : position;
                        if (safePos > track.Duration)
                            safePos = track.Duration;

                        var startUnix = (nowUtc - safePos).ToUnixTimeSeconds();
                        var endUnix = (nowUtc + (track.Duration - safePos)).ToUnixTimeSeconds();

                        activity["timestamps"] = new JObject
                        {
                            ["start"] = startUnix,
                            ["end"] = endUnix
                        };
                    }

                    var payload = new JObject
                    {
                        ["cmd"] = "SET_ACTIVITY",
                        ["args"] = new JObject
                        {
                            ["pid"] = Process.GetCurrentProcess().Id,
                            ["activity"] = activity
                        },
                        ["nonce"] = Guid.NewGuid().ToString("N")
                    };

                    await SendFrameLockedAsync(OpFrame, payload.ToString(Formatting.None)).ConfigureAwait(false);
                    await DrainIncomingFrameLockedAsync().ConfigureAwait(false);
                }
                catch
                {
                    ClosePipeLocked();
                }
                finally
                {
                    _sync.Release();
                }
            });
        }

        public Task ClearPresenceAsync()
        {
            if (_disposed)
                return Task.CompletedTask;

            return Task.Run(ClearInternalAsync);
        }

        private async Task ClearInternalAsync()
        {
            await _sync.WaitAsync().ConfigureAwait(false);
            try
            {
                if (_pipe == null || !_pipe.IsConnected)
                    return;

                var payload = new JObject
                {
                    ["cmd"] = "SET_ACTIVITY",
                    ["args"] = new JObject
                    {
                        ["pid"] = Process.GetCurrentProcess().Id,
                        ["activity"] = null
                    },
                    ["nonce"] = Guid.NewGuid().ToString("N")
                };

                await SendFrameLockedAsync(OpFrame, payload.ToString(Formatting.None)).ConfigureAwait(false);
                await DrainIncomingFrameLockedAsync().ConfigureAwait(false);
            }
            catch
            {
                ClosePipeLocked();
            }
            finally
            {
                _sync.Release();
            }
        }

        private async Task<bool> EnsureConnectedLockedAsync(string clientId)
        {
            if (_pipe != null && _pipe.IsConnected)
            {
                if (string.Equals(_connectedClientId, clientId, StringComparison.Ordinal))
                    return true;

                ClosePipeLocked();
            }

            if ((DateTime.UtcNow - _lastConnectAttemptUtc) < TimeSpan.FromSeconds(5))
                return false;

            _lastConnectAttemptUtc = DateTime.UtcNow;

            for (int i = 0; i < 10; i++)
            {
                NamedPipeClientStream candidate = null;
                try
                {
                    candidate = new NamedPipeClientStream(".", "discord-ipc-" + i, PipeDirection.InOut, PipeOptions.Asynchronous);
                    candidate.Connect(150);

                    _pipe = candidate;
                    candidate = null;

                    var handshake = new JObject
                    {
                        ["v"] = 1,
                        ["client_id"] = clientId
                    };

                    await SendFrameLockedAsync(OpHandshake, handshake.ToString(Formatting.None)).ConfigureAwait(false);
                    var ok = await ReadHandshakeResponseLockedAsync().ConfigureAwait(false);
                    if (ok)
                    {
                        _connectedClientId = clientId;
                        return true;
                    }

                    ClosePipeLocked();
                }
                catch
                {
                    candidate?.Dispose();
                    ClosePipeLocked();
                }
            }

            return false;
        }

        private async Task SendFrameLockedAsync(int opcode, string json)
        {
            if (_pipe == null || !_pipe.IsConnected)
                throw new IOException("Discord IPC pipe is not connected.");

            var payloadBytes = Encoding.UTF8.GetBytes(json);
            var frame = new byte[8 + payloadBytes.Length];
            WriteInt32LE(frame, 0, opcode);
            WriteInt32LE(frame, 4, payloadBytes.Length);
            Buffer.BlockCopy(payloadBytes, 0, frame, 8, payloadBytes.Length);

            using (var cts = new CancellationTokenSource(TimeSpan.FromSeconds(2)))
            {
                await _pipe.WriteAsync(frame, 0, frame.Length, cts.Token).ConfigureAwait(false);
                await _pipe.FlushAsync(cts.Token).ConfigureAwait(false);
            }
        }

        private async Task<bool> ReadHandshakeResponseLockedAsync()
        {
            var response = await ReadFrameLockedAsync(TimeSpan.FromSeconds(2)).ConfigureAwait(false);
            if (response == null)
                return false;

            if (response.Value.Opcode == OpClose)
                return false;

            return response.Value.Opcode == OpFrame &&
                   response.Value.Payload != null &&
                   response.Value.Payload.IndexOf("READY", StringComparison.OrdinalIgnoreCase) >= 0;
        }

        private async Task DrainIncomingFrameLockedAsync()
        {
            var response = await ReadFrameLockedAsync(TimeSpan.FromMilliseconds(400)).ConfigureAwait(false);
            if (response == null)
                return;

            if (response.Value.Opcode == OpPing)
            {
                await SendFrameLockedAsync(OpPong, response.Value.Payload ?? "{}").ConfigureAwait(false);
            }
            else if (response.Value.Opcode == OpClose)
            {
                ClosePipeLocked();
            }
        }

        private async Task<(int Opcode, string Payload)?> ReadFrameLockedAsync(TimeSpan timeout)
        {
            if (_pipe == null || !_pipe.IsConnected)
                return null;

            using (var cts = new CancellationTokenSource(timeout))
            {
                var header = new byte[8];
                if (!await ReadExactAsync(_pipe, header, 8, cts.Token).ConfigureAwait(false))
                    return null;

                int opcode = ReadInt32LE(header, 0);
                int length = ReadInt32LE(header, 4);
                if (length < 0 || length > 1024 * 1024)
                    throw new IOException("Invalid Discord IPC frame length.");

                var payload = new byte[length];
                if (length > 0 && !await ReadExactAsync(_pipe, payload, length, cts.Token).ConfigureAwait(false))
                    return null;

                return (opcode, Encoding.UTF8.GetString(payload));
            }
        }

        private static async Task<bool> ReadExactAsync(Stream stream, byte[] buffer, int count, CancellationToken token)
        {
            int offset = 0;
            while (offset < count)
            {
                int read = await stream.ReadAsync(buffer, offset, count - offset, token).ConfigureAwait(false);
                if (read <= 0)
                    return false;
                offset += read;
            }

            return true;
        }

        private void ClosePipeLocked()
        {
            _connectedClientId = null;
            if (_pipe != null)
            {
                try
                {
                    _pipe.Dispose();
                }
                catch
                {
                    // Ignore dispose error
                }
                _pipe = null;
            }
        }

        private static string ResolvePublicImageUrl(Uri uri)
        {
            if (uri == null || !uri.IsAbsoluteUri)
                return null;

            if (uri.Scheme != Uri.UriSchemeHttp && uri.Scheme != Uri.UriSchemeHttps)
                return null;

            var url = uri.AbsoluteUri;
            return url.Length <= 256 ? url : null;
        }

        private static string ClampDiscordField(string value, string fallback)
        {
            var trimmed = (value ?? string.Empty).Trim();
            if (trimmed.Length == 0)
                trimmed = fallback;

            if (trimmed.Length == 1)
                trimmed += " ";

            if (trimmed.Length > 128)
                trimmed = trimmed.Substring(0, 125) + "...";

            return trimmed;
        }

        private static void WriteInt32LE(byte[] buffer, int offset, int value)
        {
            buffer[offset] = (byte)(value & 0xFF);
            buffer[offset + 1] = (byte)((value >> 8) & 0xFF);
            buffer[offset + 2] = (byte)((value >> 16) & 0xFF);
            buffer[offset + 3] = (byte)((value >> 24) & 0xFF);
        }

        private static int ReadInt32LE(byte[] buffer, int offset)
        {
            return buffer[offset]
                | (buffer[offset + 1] << 8)
                | (buffer[offset + 2] << 16)
                | (buffer[offset + 3] << 24);
        }

        public void Dispose()
        {
            if (_disposed)
                return;

            _disposed = true;
            try
            {
                if (_sync.Wait(TimeSpan.FromMilliseconds(300)))
                {
                    try
                    {
                        ClosePipeLocked();
                    }
                    finally
                    {
                        _sync.Release();
                    }
                }
            }
            catch
            {
                // Ignore shutdown errors
            }
            finally
            {
                _sync.Dispose();
            }
        }
    }
}
