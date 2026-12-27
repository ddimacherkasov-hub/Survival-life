using System.Collections.Generic;
using System.Linq;
using SurvivalLife.Combat;
using SurvivalLife.Items;
using SurvivalLife.Localization;
using SurvivalLife.Save;
using SurvivalLife.Visual;
using UnityEngine;
using UnityEngine.UI;

namespace SurvivalLife.UI
{
    /// <summary>
    /// Характеристики оружия: полоски с числами и сравнение с другим стволом. На базе здесь же ставят и снимают обвесы.
    /// Открывают рюкзак (в рейде и на базе), сборы и Мастерская — <see cref="Show"/>. Ставится на тот же объект, что и экран.
    /// </summary>
    public class WeaponCard : MonoBehaviour, IEscapeWindow
    {
        private const int SortingOrder = 57; // над окнами базы и рюкзаком, под паузой
        private const int MaxRows = 7;
        private const float RowStep = 62f;
        private const float BarWidth = 300f;

        private static Color BetterColor => new Color(0.55f, 0.85f, 0.42f);
        private static Color WorseColor => new Color(0.95f, 0.45f, 0.34f);

        /// <summary>Одна строка: число, полоска и что лучше — больше или меньше.</summary>
        private struct Stat
        {
            public string Key;
            public float Value;
            public string Text;
            public float Max;
            public bool LessIsBetter;
        }

        private class Row
        {
            public GameObject Root;
            public Text Name;
            public Text Value;
            public Text Delta;
            public Image Bar;
        }

        private class SlotView
        {
            public Button Button;
            public RawImage Icon;
            public Text Text;
        }

        private static readonly AttachmentSlot[] AllSlots =
        {
            AttachmentSlot.Laser, AttachmentSlot.Muzzle, AttachmentSlot.Grip, AttachmentSlot.Magazine,
        };

        private readonly List<ItemData> others = new List<ItemData>();
        private readonly List<Row> rows = new List<Row>();
        private readonly SlotView[] slots = new SlotView[4];

        private Canvas canvas;
        private Text title;
        private Text subtitle;
        private Text note;
        private Text compare;
        private Text attachTitle;
        private Text attachHint;
        private Image icon;
        private GameObject compareRow;
        private ItemData item;
        private ItemData plainBat;
        private int other;
        private bool canEdit;
        private GameObject dialog;

        public bool IsOpen => canvas != null && canvas.gameObject.activeSelf;

        void IEscapeWindow.Escape()
        {
            if (dialog != null) HidePart();
            else Close();
        }

        /// <summary>Есть ли у вещи характеристики: стволы и ближний бой.</summary>
        public static bool Has(ItemData item) => item != null && (item.category == ItemCategory.Weapon && item.weapon != null || item.melee != null);

        /// <param name="compareWith">С чем сравнивать (сама вещь и повторы пропускаются); первый — сразу на экране.</param>
        /// <param name="edit">Можно ставить обвесы: на базе да, в рейде только смотреть.</param>
        public void Show(ItemData shown, IEnumerable<ItemData> compareWith, bool edit)
        {
            if (!Has(shown))
            {
                return;
            }
            if (canvas == null)
            {
                Build();
            }
            HidePart();
            item = shown;
            canEdit = edit;
            others.Clear();
            if (item.melee != null)
            {
                others.Add(PlainBat());
            }
            foreach (ItemData candidate in compareWith)
            {
                if (Has(candidate) && candidate.melee != null == (item.melee != null) && candidate != item && !others.Contains(candidate))
                {
                    others.Add(candidate);
                }
            }
            other = 0;
            canvas.gameObject.SetActive(true);
            Refresh();
        }

        public void Close()
        {
            HidePart();
            if (canvas != null)
            {
                canvas.gameObject.SetActive(false);
            }
        }

        // ---------- Содержимое ----------

        private void Refresh()
        {
            ItemData versus = others.Count > 0 ? others[other] : null;
            title.text = Loc.Get(item.nameKey);
            string rarity = Loc.Get("ui.rarity." + item.rarity.ToString().ToLowerInvariant());
            string color = UiFormat.RarityColor(item.rarity);
            subtitle.text = color == null ? rarity : "<color=" + color + ">" + rarity + "</color>";
            ItemIcon.Set(icon, item);
            note.text = Note();

            List<Stat> mine = StatsOf(item);
            List<Stat> theirs = versus != null ? StatsOf(versus) : null;
            for (int i = 0; i < rows.Count; i++)
            {
                rows[i].Root.SetActive(i < mine.Count);
                if (i < mine.Count)
                {
                    int match = theirs != null ? theirs.FindIndex(s => s.Key == mine[i].Key) : -1;
                    Fill(rows[i], mine[i], match >= 0 ? theirs[match] : (Stat?)null);
                }
            }
            compareRow.SetActive(versus != null);
            compare.text = versus != null ? UiFormat.ItemName(versus) : string.Empty;
            RefreshAttachments();
        }

        /// <summary>Обычная бита всегда с героем и предметом не бывает; здесь она — чтобы с ней сравнить.</summary>
        private ItemData PlainBat()
        {
            if (plainBat == null)
            {
                plainBat = ScriptableObject.CreateInstance<ItemData>();
                plainBat.nameKey = "item.bat.name";
                plainBat.category = ItemCategory.Equipment;
                plainBat.melee = Resources.Load<MeleeWeaponData>(PlayerMelee.DataPath);
            }
            return plainBat;
        }

        private string Note() => item.melee != null
            ? Loc.Get(item.descriptionKey)
            : item.weapon.projectile != null && item.weapon.ammoItem != null
                ? Loc.Format("ui.weapon.shells", Loc.Get(item.weapon.ammoItem.nameKey))
            : item.weapon.ammoItem != null ? Loc.Get(item.weapon.ammoItem.nameKey) : string.Empty;

        private static List<Stat> StatsOf(ItemData item)
        {
            if (item.melee != null)
            {
                return StatsOf(item.melee);
            }
            WeaponStats s = WeaponStats.Of(item.weapon);
            string metres = Loc.Get("ui.weapon.metres");
            string seconds = Loc.Get("ui.weapon.seconds");
            return new List<Stat>
            {
                new Stat
                {
                    Key = "ui.weapon.damage", Value = s.ShotDamage, Max = 130f,
                    Text = s.Pellets > 1 ? Mathf.RoundToInt(s.Damage) + " ×" + s.Pellets : Mathf.RoundToInt(s.Damage).ToString(),
                },
                new Stat { Key = "ui.weapon.rate", Value = s.FireRate, Max = 16f, Text = Number(s.FireRate) },
                new Stat { Key = "ui.weapon.magazine", Value = s.Magazine, Max = 64f, Text = s.Magazine.ToString() },
                new Stat { Key = "ui.weapon.reload", Value = s.ReloadTime, Max = 4f, Text = Number(s.ReloadTime) + seconds, LessIsBetter = true },
                new Stat { Key = "ui.weapon.accuracy", Value = s.Accuracy, Max = 100f, Text = s.Accuracy + "%" },
                new Stat { Key = "ui.weapon.range", Value = s.Range, Max = 34f, Text = Mathf.RoundToInt(s.Range) + metres },
                new Stat { Key = "ui.weapon.noise", Value = s.Noise, Max = 34f, Text = Mathf.RoundToInt(s.Noise) + metres, LessIsBetter = true },
            };
        }

        private static List<Stat> StatsOf(MeleeWeaponData m)
        {
            string metres = Loc.Get("ui.weapon.metres");
            var stats = new List<Stat>
            {
                new Stat { Key = "ui.weapon.damage", Value = m.damage, Max = 100f, Text = Mathf.RoundToInt(m.damage).ToString() },
                new Stat { Key = "ui.weapon.hits", Value = m.Rate, Max = 6f, Text = Number(m.Rate) },
                new Stat { Key = "ui.weapon.targets", Value = m.maxTargets, Max = 6f, Text = m.maxTargets.ToString() },
                new Stat { Key = "ui.weapon.reach", Value = m.reach, Max = 3f, Text = Number(m.reach) + metres },
                new Stat { Key = "ui.weapon.noise", Value = m.noiseRadius, Max = 34f, Text = Mathf.RoundToInt(m.noiseRadius) + metres, LessIsBetter = true },
            };
            if (m.bleedDps > 0f)
            {
                float wound = m.bleedDps * m.bleedTime;
                stats.Insert(1, new Stat { Key = "ui.weapon.bleed", Value = wound, Max = 100f, Text = Loc.Format("ui.weapon.bleed_value", Mathf.RoundToInt(wound), Number(m.bleedTime)) });
            }
            return stats;
        }

        private static string Number(float value) => value.ToString(value < 9.95f ? "0.#" : "0", System.Globalization.CultureInfo.InvariantCulture);

        private static void Fill(Row row, Stat mine, Stat? theirs)
        {
            row.Name.text = Loc.Get(mine.Key);
            row.Value.text = mine.Text;
            row.Bar.rectTransform.sizeDelta = new Vector2((BarWidth - 8f) * Mathf.Clamp(mine.Value / mine.Max, 0.03f, 1f), 26f);
            float delta = theirs.HasValue ? mine.Value - theirs.Value.Value : 0f;
            if (Mathf.Abs(delta) < 0.05f)
            {
                row.Delta.text = string.Empty;
                return;
            }
            row.Delta.text = (delta > 0f ? "+" : "−") + Number(Mathf.Abs(delta));
            row.Delta.color = delta > 0f != mine.LessIsBetter ? BetterColor : WorseColor;
        }

        private void NextOther(int step)
        {
            other = (other + step + others.Count) % others.Count;
            Refresh();
        }

        // ---------- Обвесы ----------

        private void RefreshAttachments()
        {
            GameSession session = GameSession.Instance;
            WeaponData gun = item.weapon;
            bool any = gun != null && gun.attachmentSlots.Length > 0 && session.Items.Items.Any(i => i != null && i.category == ItemCategory.Attachment);
            attachTitle.gameObject.SetActive(any);
            attachHint.gameObject.SetActive(any);
            attachHint.text = Loc.Get(canEdit ? "ui.weapon.attach_hint" : "ui.weapon.attach_base");
            int place = 0; // места без дыр: у пистолета нет рукоятки, у дробовика магазина
            for (int i = 0; i < slots.Length; i++)
            {
                AttachmentSlot slot = AllSlots[i];
                bool fits = any && System.Array.IndexOf(gun.attachmentSlots, slot) >= 0;
                slots[i].Button.gameObject.SetActive(fits);
                if (!fits)
                {
                    continue;
                }
                ItemData on = session.AttachmentIn(gun, slot);
                ItemData spare = on == null ? Spare(gun, slot) : null;
                ItemData shown = on ?? spare ?? session.Items.Items.FirstOrDefault(i2 => i2 != null && i2.attachSlot == slot && GameSession.Fits(gun, i2));
                if (shown == null)
                {
                    slots[i].Button.gameObject.SetActive(false);
                    continue;
                }
                ((RectTransform)slots[i].Button.transform).anchoredPosition = new Vector2(-435f + place++ * 290f, -236f);
                AttachmentVisuals.Preview(slots[i].Icon, gun, shown);
                slots[i].Icon.color = on != null ? Color.white : new Color(1f, 1f, 1f, 0.35f);
                slots[i].Text.text = Loc.Get(shown.nameKey) + "\n<size=20>" +
                                     Loc.Get(on != null ? "ui.weapon.attach_on" : spare != null ? "ui.weapon.attach_put" : "ui.weapon.attach_none") + "</size>";
                slots[i].Button.interactable = canEdit;
                slots[i].Button.image.color = on != null ? new Color(0.24f, 0.44f, 0.22f) : MenuUi.ButtonColor;
            }
        }

        /// <summary>Обвес на это место, который лежит на складе.</summary>
        private static ItemData Spare(WeaponData gun, AttachmentSlot slot)
        {
            GameSession session = GameSession.Instance;
            return session.Items.Items.FirstOrDefault(i => i != null && i.attachSlot == slot && GameSession.Fits(gun, i) && session.CountInStash(i) > 0);
        }

        private void TapSlot(int index)
        {
            if (canEdit && dialog == null)
            {
                ShowParts(AllSlots[index]);
            }
        }

        private void HidePart()
        {
            if (dialog == null) return;
            dialog.SetActive(false);
            Destroy(dialog);
            dialog = null;
        }

        /// <summary>Всё, что ставится на это место: картинка, числа «без него › с ним» и кнопка. Магазинов два — два столбца.</summary>
        private void ShowParts(AttachmentSlot slot)
        {
            GameSession session = GameSession.Instance;
            List<ItemData> parts = session.Items.Items
                .Where(i => i != null && i.attachSlot == slot && GameSession.Fits(item.weapon, i)).ToList();
            dialog = MenuUi.Dim(canvas.transform, 0.78f);
            Transform panel = MenuUi.Panel(dialog.transform, "Attachment", new Vector2(parts.Count * 470f + 90f, 730f)).transform;
            for (int i = 0; i < parts.Count; i++)
            {
                ShowPart(panel, parts[i], (i - (parts.Count - 1) * 0.5f) * 470f);
            }
            MenuUi.Button(panel, "Back", Loc.Get("ui.common.close"), new Vector2(0f, -297f), new Vector2(256f, 80f), HidePart, null, 30);
        }

        private void ShowPart(Transform panel, ItemData part, float x)
        {
            GameSession session = GameSession.Instance;
            WeaponData gun = item.weapon;
            AttachmentSlot slot = part.attachSlot;
            bool on = session.AttachmentIn(gun, slot) == part;
            int spares = session.CountInStash(part);
            Text name = MenuUi.Heading(panel, "Name", Loc.Get(part.nameKey), 34, TextAnchor.MiddleCenter, new Vector2(x, 306f), new Vector2(440f, 60f));
            name.resizeTextForBestFit = true;
            name.resizeTextMinSize = 20;
            name.resizeTextMaxSize = 34;
            var picture = new GameObject("Preview", typeof(RectTransform), typeof(RawImage));
            picture.transform.SetParent(panel, false);
            MenuUi.Rect(picture, Vector2.one * 0.5f, Vector2.one * 0.5f, new Vector2(x, 168f), new Vector2(272f, 204f));
            AttachmentVisuals.Preview(picture.GetComponent<RawImage>(), gun, part);

            WeaponStats before = WeaponStats.With(gun, slot, null);
            WeaponStats after = WeaponStats.With(gun, slot, part);
            int row = 0;
            void Change(string key, float from, float to, bool lessIsBetter, string suffix = "")
            {
                if (Mathf.Approximately(from, to)) return;
                float y = 32f - row++ * 44f;
                MenuUi.Label(panel, "Stat", Loc.Get("ui.weapon." + key), 26, TextAnchor.MiddleLeft, new Vector2(x - 120f, y), new Vector2(190f, 42f));
                MenuUi.Label(panel, "Before", from.ToString("0.##") + suffix, 26, TextAnchor.MiddleRight, new Vector2(x + 28f, y), new Vector2(110f, 42f));
                MenuUi.Label(panel, "After", "›  " + to.ToString("0.##") + suffix, 28, TextAnchor.MiddleLeft, new Vector2(x + 164f, y), new Vector2(140f, 42f),
                    to < from == lessIsBetter ? BetterColor : WorseColor);
            }
            string metres = Loc.Get("ui.weapon.metres");
            Change("magazine", before.Magazine, after.Magazine, false);
            Change("spread", before.Spread, after.Spread, true, "°");
            Change("range", before.Range, after.Range, false, metres);
            Change("noise", before.Noise, after.Noise, true, metres);
            Change("damage", before.Damage, after.Damage, false);
            Change("reload", before.ReloadTime, after.ReloadTime, true, Loc.Get("ui.weapon.seconds"));

            MenuUi.Label(panel, "Stock", on ? Loc.Get("ui.weapon.part_on") : Loc.Format("ui.weapon.part_stock", spares), 24, TextAnchor.MiddleCenter,
                new Vector2(x, -132f), new Vector2(440f, 40f), on || spares > 0 ? BetterColor : MenuUi.DimTextColor);
            Button action = MenuUi.Button(panel, on ? "Remove" : "Fit", Loc.Get(on ? "ui.weapon.remove_part" : "ui.weapon.fit_part"),
                new Vector2(x, -198f), new Vector2(300f, 84f), () =>
                {
                    if (!canEdit || dialog == null) return;
                    bool done = on ? session.Detach(gun, slot) : session.Attach(gun, part);
                    HidePart();
                    Refresh();
                    if (!done && on) attachHint.text = UiFormat.Warning(Loc.Get("ui.weapon.attach_full"));
                }, on ? (Color?)null : new Color(0.24f, 0.44f, 0.22f), 30);
            action.interactable = on || spares > 0;
        }

        // ---------- Построение ----------

        private void Build()
        {
            canvas = MenuUi.CreateCanvas(transform, "WeaponCard", SortingOrder);
            Transform root = canvas.transform;
            MenuUi.Dim(root, 0.72f).AddComponent<Button>().onClick.AddListener(Close); // мимо окна — закрыть
            Transform panel = MenuUi.Panel(root, "Panel", new Vector2(1240f, 880f)).transform;
            title = MenuUi.Title(panel, string.Empty, 860f);
            title.resizeTextForBestFit = true;
            title.resizeTextMinSize = 30;
            title.resizeTextMaxSize = 54;
            title.rectTransform.sizeDelta = new Vector2(800f, 80f);

            var frame = new GameObject("IconFrame", typeof(RectTransform), typeof(Image));
            frame.transform.SetParent(panel, false);
            MenuUi.Rect(frame, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(-430f, 190f), new Vector2(290f, 240f));
            var frameImage = frame.GetComponent<Image>();
            frameImage.color = new Color(0.085f, 0.075f, 0.065f, 1f);
            frameImage.raycastTarget = false;
            UiSkin.Set(frameImage, UiPlate.Kind.Groove, 4f, false);
            var iconGo = new GameObject("Icon", typeof(RectTransform), typeof(Image));
            iconGo.transform.SetParent(frame.transform, false);
            MenuUi.Rect(iconGo, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(216f, 216f));
            icon = iconGo.GetComponent<Image>();
            subtitle = MenuUi.Heading(panel, "Rarity", string.Empty, 32, TextAnchor.MiddleCenter, new Vector2(-430f, 38f), new Vector2(330f, 44f));
            note = MenuUi.Label(panel, "Note", string.Empty, 24, TextAnchor.UpperCenter, new Vector2(-430f, -30f), new Vector2(330f, 84f), MenuUi.DimTextColor);

            for (int i = 0; i < MaxRows; i++)
            {
                rows.Add(CreateRow(panel, 290f - i * RowStep));
            }

            attachTitle = MenuUi.Heading(panel, "AttachTitle", Loc.Get("ui.weapon.attachments"), 30, TextAnchor.MiddleLeft, new Vector2(-420f, -158f), new Vector2(320f, 40f));
            attachHint = MenuUi.Label(panel, "AttachHint", string.Empty, 24, TextAnchor.MiddleLeft, new Vector2(170f, -158f), new Vector2(820f, 40f), MenuUi.DimTextColor);
            for (int i = 0; i < slots.Length; i++)
            {
                int index = i;
                Button button = MenuUi.Button(panel, "Attach_" + AllSlots[i], string.Empty, new Vector2(-435f + i * 290f, -236f), new Vector2(280f, 100f), () => TapSlot(index));
                var pic = new GameObject("ItemIcon", typeof(RectTransform), typeof(RawImage));
                pic.transform.SetParent(button.transform, false);
                MenuUi.Rect(pic, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(-91f, 0f), new Vector2(92f, 69f));
                Text text = MenuUi.Label(button.transform, "Name", string.Empty, 24, TextAnchor.MiddleLeft, new Vector2(42f, 0f), new Vector2(182f, 88f));
                text.resizeTextForBestFit = true;
                text.resizeTextMinSize = 15;
                text.resizeTextMaxSize = 24;
                slots[i] = new SlotView { Button = button, Icon = pic.GetComponent<RawImage>(), Text = text };
            }

            compareRow = new GameObject("Compare", typeof(RectTransform));
            compareRow.transform.SetParent(panel, false);
            MenuUi.Rect(compareRow, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(-190f, -366f), new Vector2(800f, 90f));
            MenuUi.Label(compareRow.transform, "Label", Loc.Get("ui.weapon.compare"), 26, TextAnchor.MiddleRight, new Vector2(-290f, 0f), new Vector2(210f, 60f), MenuUi.DimTextColor);
            MenuUi.Button(compareRow.transform, "Prev", "‹", new Vector2(-124f, 0f), new Vector2(88f, 80f), () => NextOther(-1), null, 54);
            MenuUi.Button(compareRow.transform, "Next", "›", new Vector2(356f, 0f), new Vector2(88f, 80f), () => NextOther(1), null, 54);
            compare = MenuUi.Heading(compareRow.transform, "Name", string.Empty, 30, TextAnchor.MiddleCenter, new Vector2(116f, 0f), new Vector2(370f, 80f));
            compare.resizeTextForBestFit = true;
            compare.resizeTextMinSize = 18;
            compare.resizeTextMaxSize = 30;
            MenuUi.Button(panel, "Close", Loc.Get("ui.common.close"), new Vector2(420f, -366f), new Vector2(330f, 88f), Close, null, 34);
        }

        private static Row CreateRow(Transform panel, float y)
        {
            var go = new GameObject("Stat", typeof(RectTransform));
            go.transform.SetParent(panel, false);
            MenuUi.Rect(go, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(170f, y), new Vector2(840f, RowStep));
            var groove = new GameObject("Groove", typeof(RectTransform), typeof(Image));
            groove.transform.SetParent(go.transform, false);
            MenuUi.Rect(groove, new Vector2(0.5f, 0.5f), new Vector2(0f, 0.5f), new Vector2(-140f, 0f), new Vector2(BarWidth, 34f));
            var back = groove.GetComponent<Image>();
            back.color = new Color(0.085f, 0.075f, 0.065f, 1f);
            back.raycastTarget = false;
            UiSkin.Set(back, UiPlate.Kind.Groove, 3f, false);
            var fill = new GameObject("Bar", typeof(RectTransform), typeof(Image));
            fill.transform.SetParent(groove.transform, false);
            MenuUi.Rect(fill, new Vector2(0f, 0.5f), new Vector2(0f, 0.5f), new Vector2(4f, 0f), new Vector2(10f, 26f));
            var bar = fill.GetComponent<Image>();
            bar.color = new Color(0.80f, 0.50f, 0.16f);
            bar.raycastTarget = false;
            UiSkin.Set(bar, UiPlate.Kind.Row, 2f, false);
            return new Row
            {
                Root = go,
                Bar = bar,
                Name = MenuUi.Label(go.transform, "Name", string.Empty, 28, TextAnchor.MiddleLeft, new Vector2(-282f, 0f), new Vector2(256f, 50f)),
                Value = MenuUi.Heading(go.transform, "Value", string.Empty, 32, TextAnchor.MiddleLeft, new Vector2(248f, 0f), new Vector2(150f, 50f)),
                Delta = MenuUi.Heading(go.transform, "Delta", string.Empty, 28, TextAnchor.MiddleLeft, new Vector2(366f, 0f), new Vector2(100f, 50f)),
            };
        }
    }
}
