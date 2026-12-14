namespace Meridian.Model
{
    /// <summary>
    /// Объект, представляющий собой рекомендацию (например для жанров - это жанр)
    /// </summary>
    public class Recommendation
    {
        /// <summary>
        /// Порядок группы
        /// </summary>
        public int GroupOrder { get; set; }

        /// <summary>
        /// Группа
        /// </summary>
        public string Group { get; set; }

        /// <summary>
        /// Отображаемый заголовок
        /// </summary>
        public string Title { get; set; }

        /// <summary>
        /// Внутренний ключ (например для жанров - ключевое слово жанра)
        /// </summary>
        public string Key { get; set; }
    }
}
