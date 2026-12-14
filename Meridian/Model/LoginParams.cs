using System.Collections.Generic;

namespace Meridian.Model
{
    public class LoginParams
    {
        public string Login { get; set; }

        public string Password { get; set; }

        public Dictionary<string, string> AdditionalParams { get; set; }

        public LoginParams()
        {
            AdditionalParams = new Dictionary<string, string>();
        }
    }
}
