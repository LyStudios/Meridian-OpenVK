namespace Meridian.Model
{
    public class OvkUser : OvkProfileBase
    {
        private string _name;

        public string FirstName { get; set; }

        public string LastName { get; set; }

        public string ScreenName { get; set; }

        public override string Name
        {
            get
            {
                if (!string.IsNullOrWhiteSpace(_name))
                    return _name;

                var fullName = string.Format("{0} {1}", FirstName, LastName).Trim();
                return !string.IsNullOrWhiteSpace(fullName) ? fullName : ScreenName ?? string.Empty;
            }
            set { _name = value; }
        }
    }
}
