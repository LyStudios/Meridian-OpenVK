using System;
using Newtonsoft.Json;

namespace Meridian.Model
{
    public class OvkAccessToken
    {
        public string Token { get; set; }

        public long UserId { get; set; }

        public string InstanceUrl { get; set; }

        public DateTime ExpiresIn { get; set; }

        [JsonIgnore]
        public bool HasExpired
        {
            get
            {
                if (string.IsNullOrWhiteSpace(Token))
                    return true;

                if (ExpiresIn == DateTime.MinValue || ExpiresIn == DateTime.MaxValue)
                    return false;

                return ExpiresIn <= DateTime.UtcNow;
            }
        }
    }
}
