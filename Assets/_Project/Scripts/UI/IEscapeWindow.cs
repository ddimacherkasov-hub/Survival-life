namespace SurvivalLife.UI
{
    /// <summary>Окно, которое закрывается клавишей Esc. Какое из открытых верхнее, решает <see cref="EscapeKey"/>.</summary>
    public interface IEscapeWindow
    {
        bool IsOpen { get; }

        /// <summary>Шаг назад: снять вопрос или выбор внутри окна, а если их нет — закрыть окно.</summary>
        void Escape();
    }
}
