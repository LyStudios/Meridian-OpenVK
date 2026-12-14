using Meridian.Resources.Localization;

namespace Meridian.Model
{
    public class GenreRecommendation : Recommendation
    {
        public int GenreId { get; set; }

        public GenreRecommendation()
        {
            Group = MainResources.RecommendationsGenresGroup;
            GroupOrder = 2;
        }
    }
}
