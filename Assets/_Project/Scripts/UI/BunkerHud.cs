using System.Collections.Generic;
using SurvivalLife.Camp;
using SurvivalLife.Localization;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

namespace SurvivalLife.UI
{
    /// <summary>
    /// Надписи пробы бункера: таблички комнат, имена над головами, карточка нажатого жителя, счётчик кадров и кнопка «Вся база».
    /// Раскопки и стройка — <see cref="BunkerWorkUi"/>.
    /// </summary>
    [DefaultExecutionOrder(100)] // после камеры: иначе имена отстают от людей на кадр
    public class BunkerHud : MonoBehaviour
    {
        private const float PersonReach = 1.1f; // м от середины тела: палец толще человека

        [SerializeField] private BunkerProbe probe;
        [SerializeField] private BunkerView view;

        private readonly List<RectTransform> signs = new List<RectTransform>(), tags = new List<RectTransform>();
        private Camera cam;
        private RectTransform board;
        private Canvas canvas, under;
        private Button all, again, night;
        private Image gloom;
        private float sureUntil; // «Начать заново» нажали один раз
        private Text rate, who, doing, hint;
        private GameObject card;
        private BunkerWalker chosen;
        private BunkerWorkUi digs;
        private InputAction back;
        private readonly float[] frames = new float[120];
        private int frame;
        private float nextRate;

        private void Awake()
        {
            cam = view.GetComponent<Camera>();
            under = MenuUi.CreateCanvas(transform, "BunkerSigns", 5);
            board = (RectTransform)under.transform;
            var shade = new GameObject("NightShade", typeof(RectTransform), typeof(Canvas), typeof(Image)); // ночь — под всеми надписями, на весь экран
            shade.transform.SetParent(transform, false);
            shade.GetComponent<Canvas>().renderMode = RenderMode.ScreenSpaceOverlay;
            shade.GetComponent<Canvas>().sortingOrder = 1;
            gloom = shade.GetComponent<Image>();
            gloom.raycastTarget = false;
            canvas = MenuUi.CreateCanvas(transform, "BunkerHud", 10);
            Transform root = canvas.transform;
            all = MenuUi.Button(root, "All", string.Empty, Vector2.zero, new Vector2(400f, 84f), () => probe.Show(!probe.Whole), MenuUi.AccentColor, 32);
            Pin(all.gameObject, new Vector2(1f, 1f), new Vector2(-24f, -20f));
            Button close = MenuUi.Button(root, "Close", Loc.Get("ui.common.close"), Vector2.zero, new Vector2(240f, 84f), Leave, null, 32);
            Pin(close.gameObject, new Vector2(1f, 1f), new Vector2(-440f, -20f));
            close.gameObject.SetActive(SceneManager.sceneCountInBuildSettings > 1);
            Button more = MenuUi.Button(root, "Supply", Loc.Get("ui.bunker.probe.supply"), Vector2.zero, new Vector2(300f, 64f), probe.Supply, null, 26);
            Pin(more.gameObject, new Vector2(1f, 1f), new Vector2(-24f, -114f));
            again = MenuUi.Button(root, "Again", string.Empty, Vector2.zero, new Vector2(340f, 64f), Again, null, 26);
            Pin(again.gameObject, new Vector2(1f, 1f), new Vector2(-340f, -114f));
            Button wound = MenuUi.Button(root, "Wound", Loc.Get("ui.bunker.probe.wound"), Vector2.zero, new Vector2(300f, 64f), probe.Wound, null, 26);
            Pin(wound.gameObject, new Vector2(1f, 1f), new Vector2(-696f, -114f));
            night = MenuUi.Button(root, "Night", string.Empty, Vector2.zero, new Vector2(300f, 64f), probe.SkipNight, null, 26);
            Pin(night.gameObject, new Vector2(1f, 1f), new Vector2(-24f, -188f));
            rate = MenuUi.Heading(root, "Rate", string.Empty, 30, TextAnchor.UpperLeft, Vector2.zero, new Vector2(760f, 44f), MenuUi.TitleColor);
            Pin(rate.gameObject, new Vector2(0f, 1f), new Vector2(28f, -22f));
            hint = MenuUi.Heading(root, "Hint", Loc.Get("ui.bunker.hint"), 24, TextAnchor.LowerCenter, Vector2.zero, new Vector2(1500f, 40f), MenuUi.DimTextColor);
            Pin(hint.gameObject, new Vector2(0.5f, 0f), new Vector2(0f, 14f));

            card = MenuUi.Panel(root, "Card", new Vector2(620f, 176f));
            Destroy(card.GetComponent<UiWindowFit>());
            Pin(card, new Vector2(0.5f, 0f), new Vector2(0f, 24f));
            who = MenuUi.Heading(card.transform, "Who", string.Empty, 40, TextAnchor.MiddleCenter, new Vector2(0f, 46f), new Vector2(570f, 54f), MenuUi.TitleColor);
            doing = MenuUi.Label(card.transform, "Doing", string.Empty, 29, TextAnchor.MiddleCenter, new Vector2(0f, -28f), new Vector2(570f, 84f));
            card.SetActive(false);
            digs = gameObject.AddComponent<BunkerWorkUi>();
            digs.Begin(probe, cam, root, under);
            back = new InputAction("BunkerBack", InputActionType.Button);
            back.AddBinding("<Keyboard>/escape");
            back.performed += _ => { if (digs.Back()) return; if (chosen != null) Choose(null); else Leave(); };
            back.Enable();
            probe.Changed += Refill;
            probe.Rebuilt += Name;
            view.Tapped += Tap;
        }

        private void OnDestroy()
        {
            probe.Changed -= Refill;
            probe.Rebuilt -= Name;
            view.Tapped -= Tap;
            back.Dispose();
        }

        private static void Pin(GameObject go, Vector2 corner, Vector2 at)
        {
            var rect = (RectTransform)go.transform;
            rect.anchorMin = rect.anchorMax = rect.pivot = corner;
            rect.anchoredPosition = at;
        }

        /// <summary>Второе нажатие подряд снимает копию прохождения заново: всё построенное в пробе пропадёт.</summary>
        private void Again()
        {
            bool sure = Time.unscaledTime < sureUntil;
            sureUntil = sure ? 0f : Time.unscaledTime + 4f;
            if (sure)
            {
                probe.Restart();
            }
        }

        private void Leave()
        {
            if (SceneManager.sceneCountInBuildSettings > 1)
            {
                SceneManager.LoadScene(0);
            }
        }

        private void Refill()
        {
            Name();
            Tag();
            MenuUi.SetButtonText(all, Loc.Get(probe.Whole ? "ui.bunker.three" : "ui.bunker.all"));
            Choose(null);
            frame = 0;
            nextRate = Time.unscaledTime + 2.5f;
            rate.text = string.Empty;
        }

        private void Tag()
        {
            foreach (RectTransform old in tags)
            {
                Destroy(old.gameObject);
            }
            tags.Clear();
            foreach (BunkerWalker walker in probe.People)
            {
                tags.Add(Plate(walker.Title, 24, Color.white, false));
            }
        }

        private void Name()
        {
            foreach (RectTransform old in signs)
            {
                Destroy(old.gameObject);
            }
            signs.Clear();
            foreach (BunkerProbe.Sign sign in probe.Signs)
            {
                signs.Add(Plate(Loc.Get(sign.key) + (sign.count > 1 ? " ×" + sign.count : string.Empty), 30, new Color(0.98f, 0.90f, 0.70f), true));
            }
        }

        private RectTransform Plate(string text, int size, Color color, bool corner)
        {
            Text label = MenuUi.Heading(board, text, text, size, corner ? TextAnchor.MiddleLeft : TextAnchor.LowerCenter, Vector2.zero, new Vector2(420f, 40f), color);
            label.horizontalOverflow = HorizontalWrapMode.Overflow;
            RectTransform rect = label.rectTransform;
            rect.anchorMin = rect.anchorMax = Vector2.zero;
            rect.pivot = corner ? new Vector2(0f, 0.5f) : new Vector2(0.5f, 0f);
            return rect;
        }

        private void Tap(Vector2 at)
        {
            BunkerWalker best = null;
            float near = PersonReach;
            foreach (BunkerWalker walker in probe.People)
            {
                float metre = (cam.WorldToScreenPoint(walker.Middle + Vector3.up) - cam.WorldToScreenPoint(walker.Middle)).magnitude;
                float away = ((Vector2)cam.WorldToScreenPoint(walker.Middle) - at).magnitude / Mathf.Max(metre, Screen.height * 0.03f);
                if (away < near)
                {
                    near = away;
                    best = walker;
                }
            }
            if (best != null && best == probe.Guest && best.AtOwn)
            {
                Choose(null);
                digs.Hide();
                digs.OpenTrade();
                return;
            }
            if (best != null && best.AtOwn && !probe.IsResident(best) && best != probe.Guest)
            {
                Choose(null);
                digs.Hide();
                digs.OpenAir(); // гость у гермодвери: пустить или нет
                return;
            }
            Choose(best);
            if (best == null)
            {
                digs.Tap(at);
            }
            else
            {
                digs.Hide();
            }
        }

        public void Choose(BunkerWalker walker)
        {
            chosen = walker;
            card.SetActive(walker != null);
        }

        private void LateUpdate()
        {
            if (tags.Count != probe.People.Count) // пришёл или ушёл торговец
            {
                chosen = null;
                card.SetActive(false);
                Tag();
            }
            hint.gameObject.SetActive(chosen == null && !digs.HasCard && view.Closeness < 0.5f); // вблизи подсказка закрывала бы комнату
            float scale = Mathf.Lerp(probe.Whole ? 0.62f : 0.85f, 1.15f, view.Closeness);
            for (int i = 0; i < signs.Count; i++)
            {
                Follow(signs[i], probe.Signs[i].at, scale);
                Vector2 up = signs[i].localPosition;
                signs[i].gameObject.SetActive(up.y < board.rect.yMax - 170f); // вверху строки тока и склада, кнопки
            }
            for (int i = 0; i < tags.Count; i++)
            {
                BunkerWalker walker = probe.People[i];
                // Издали имена толпы слились бы: видно только выбранного
                bool seen = walker == chosen || !probe.Whole || view.Closeness > 0.45f;
                tags[i].gameObject.SetActive(seen);
                if (seen)
                {
                    Follow(tags[i], walker.Head, scale);
                    tags[i].GetComponent<Text>().color = walker == chosen ? MenuUi.TitleColor : Color.white;
                }
            }
            if (chosen != null)
            {
                who.text = chosen.Title;
                string room = chosen.RoomKey;
                string now = Loc.Get(chosen.Doing);
                now = room == null ? now : Loc.Get(room) + ". " + now;
                string job = UiFormat.BunkerJob(probe.Work, chosen.Who);
                doing.text = probe.Whole || !probe.IsResident(chosen) ? now
                    : now + "\n" + char.ToUpper(job[0]) + job.Substring(1) + " · " + Loc.Format("ui.survivors.mood", Mathf.RoundToInt(chosen.Who.mood));
            }
            gloom.enabled = probe.Dusk > 0f;
            gloom.color = new Color(0.02f, 0.035f, 0.10f, 0.42f * probe.Dusk);
            MenuUi.SetButtonText(night, Loc.Get(probe.Night ? "ui.bunker.probe.morning" : "ui.bunker.probe.night"));
            MenuUi.SetButtonText(again, Loc.Get(Time.unscaledTime < sureUntil ? "ui.bunker.probe.sure" : "ui.bunker.probe.again"));
            Count();
        }

        private void Follow(RectTransform plate, Vector3 at, float scale)
        {
            Vector3 screen = cam.WorldToScreenPoint(at);
            RectTransformUtility.ScreenPointToLocalPointInRectangle(board, screen, under.renderMode == RenderMode.ScreenSpaceOverlay ? null : cam, out Vector2 at2);
            plate.localPosition = at2;
            plate.localScale = Vector3.one * scale;
        }

        /// <summary>Средние кадры в секунду и самый медленный кадр за две секунды.</summary>
        private void Count()
        {
            frames[frame++ % frames.Length] = Time.unscaledDeltaTime;
            if (Time.unscaledTime < nextRate)
            {
                return;
            }
            nextRate = Time.unscaledTime + 1f;
            float sum = 0f, worst = 0f;
            int count = Mathf.Min(frame, frames.Length);
            for (int i = 0; i < count; i++)
            {
                sum += frames[i];
                worst = Mathf.Max(worst, frames[i]);
            }
            rate.text = Loc.Format("ui.bunker.rate", Mathf.RoundToInt(count / sum), Mathf.RoundToInt(1f / worst));
        }

#if UNITY_EDITOR
        public void SetupInEditor(BunkerProbe owner, BunkerView eye)
        {
            probe = owner;
            view = eye;
        }
#endif
    }
}
