namespace SurvivalLife.Save
{
    /// <summary>
    /// «Семь имён»: что игрок уже разложил по строкам папки приёма (<see cref="UI.NamesWindow"/>). Это обычные счётчики игры,
    /// формат сохранения прежний: 0 — строка пустая, иначе номер вещи плюс один. Ключ в сохранениях, не менять.
    /// </summary>
    public partial class GameSession
    {
        private const string NamePutPrefix = "names_put:";

        /// <summary>Какая вещь лежит в строке; −1 — никакой.</summary>
        public int ThingInRow(int row) => GetStat(NamePutPrefix + row) - 1;

        public void PutThing(int row, int thing) => SetStat(NamePutPrefix + row, thing + 1);
    }
}
