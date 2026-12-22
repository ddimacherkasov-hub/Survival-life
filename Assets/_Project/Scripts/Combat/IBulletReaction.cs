namespace SurvivalLife.Combat
{
    /// <summary>
    /// Предмет без здоровья, который отзывается на попадание пули (машина с сигнализацией).
    /// Ищется у коллайдера и его родителей, когда пуля упёрлась в препятствие.
    /// </summary>
    public interface IBulletReaction
    {
        void OnBulletHit();
    }
}
