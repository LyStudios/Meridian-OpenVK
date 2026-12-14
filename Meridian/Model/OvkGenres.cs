using System.Collections.Generic;
using System.Linq;

namespace Meridian.Model
{
    public static class OvkGenres
    {
        public static List<OvkGenre> GetAll()
        {
            return new List<OvkGenre>
            {
                new OvkGenre { Id = 1, Title = "Rock" },
                new OvkGenre { Id = 2, Title = "Pop" },
                new OvkGenre { Id = 3, Title = "Rap & Hip-Hop" },
                new OvkGenre { Id = 4, Title = "Easy Listening" },
                new OvkGenre { Id = 5, Title = "House & Dance" },
                new OvkGenre { Id = 6, Title = "Instrumental" },
                new OvkGenre { Id = 7, Title = "Metal" },
                new OvkGenre { Id = 8, Title = "Dubstep" },
                new OvkGenre { Id = 10, Title = "Drum & Bass" },
                new OvkGenre { Id = 11, Title = "Trance" },
                new OvkGenre { Id = 12, Title = "Chanson" },
                new OvkGenre { Id = 13, Title = "Ethnic" },
                new OvkGenre { Id = 14, Title = "Acoustic & Vocal" },
                new OvkGenre { Id = 15, Title = "Reggae" },
                new OvkGenre { Id = 16, Title = "Classical" },
                new OvkGenre { Id = 17, Title = "Indie Pop" },
                new OvkGenre { Id = 18, Title = "Other" },
                new OvkGenre { Id = 19, Title = "Speech" },
                new OvkGenre { Id = 21, Title = "Alternative" },
                new OvkGenre { Id = 22, Title = "Electropop & Disco" },
                new OvkGenre { Id = 1001, Title = "Jazz & Blues" }
            };
        }

        public static string GetTitleById(long genreId)
        {
            return GetAll().FirstOrDefault(g => g.Id == genreId)?.Title;
        }
    }
}
