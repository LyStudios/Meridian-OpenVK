using Meridian.Resources.Localization;

namespace Meridian.Model
{
    public class MoodRecommendation : Recommendation
    {
        public MoodRecommendation()
        {
            Group = MainResources.RecommendationsMoodsGroup;
            GroupOrder = 1;
        }
    }
}
