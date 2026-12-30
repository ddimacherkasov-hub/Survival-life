namespace SurvivalLife.Combat
{
    /// <summary>Кого ток «Разряда» берёт сильнее обычного (Седьмой: на цепях он держится).</summary>
    public interface IArcSensitive
    {
        /// <param name="full">Полный разряд (каждый четвёртый выстрел).</param>
        void OnArc(bool full);
    }
}
