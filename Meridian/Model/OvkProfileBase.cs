namespace Meridian.Model
{
    public class OvkProfileBase
    {
        public long Id { get; set; }

        public virtual string Name { get; set; }

        public string Photo { get; set; }

        public string PhotoMedium { get; set; }

        public string PhotoLarge { get; set; }
    }
}
