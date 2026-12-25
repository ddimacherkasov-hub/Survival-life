using System;
using System.Collections.Generic;
using System.Linq;
using SurvivalLife.Audio;
using SurvivalLife.Items;
using SurvivalLife.Localization;
using SurvivalLife.Promo;
using SurvivalLife.Save;
using UnityEngine;
using UnityEngine.UI;

namespace SurvivalLife.UI
{
    /// <summary>Окно «Ввести код» на паузе базы: код набирают или вставляют из буфера, подарок ложится на склад.</summary>
    public class PromoWindow : MonoBehaviour
    {
        private const int MaxTyped = 24; // 16 знаков, чёрточки и случайный пробел

        private Action onClose;
        private InputField field;
        private Text hint;
        private Text answer;
        private Button apply;
        private Button paste;
        private Image icon;

        public static PromoWindow Open(Transform parent, Action onClose)
        {
            var go = new GameObject("PromoWindow", typeof(RectTransform));
            go.transform.SetParent(parent, false);
            var rect = (RectTransform)go.transform;
            rect.anchorMin = Vector2.zero;
            rect.anchorMax = Vector2.one;
            rect.offsetMin = rect.offsetMax = Vector2.zero;
            var window = go.AddComponent<PromoWindow>();
            window.onClose = onClose;
            window.Build();
            return window;
        }

        private void Build()
        {
            MenuUi.Dim(transform, 0.7f);
            Transform box = MenuUi.Panel(transform, "Panel", new Vector2(1100f, 640f)).transform;
            MenuUi.Title(box, Loc.Get("ui.promo.title"));
            hint = MenuUi.Label(box, "Hint", Loc.Get("ui.promo.hint"), 32, TextAnchor.MiddleCenter, new Vector2(0f, 158f), new Vector2(980f, 90f));
            field = MenuUi.Input(box, "Code", string.Empty, "XXXX-XXXX-XXXX-XXXX", MaxTyped, new Vector2(-130f, 46f), new Vector2(720f, 92f));
            field.onValidateInput = (text, index, c) => char.IsLetterOrDigit(c) ? char.ToUpperInvariant(c) : c == '-' ? c : '\0';
            field.onSubmit.AddListener(_ => Apply());
            field.onValueChanged.AddListener(_ => Say(string.Empty, MenuUi.TextColor));
            paste = MenuUi.Button(box, "Paste", Loc.Get("ui.promo.paste"), new Vector2(370f, 46f), new Vector2(240f, 92f), Paste);
            answer = MenuUi.Label(box, "Answer", string.Empty, 32, TextAnchor.MiddleCenter, new Vector2(0f, -76f), new Vector2(980f, 110f));

            var iconGo = new GameObject("Icon", typeof(RectTransform), typeof(Image));
            iconGo.transform.SetParent(box, false);
            MenuUi.Rect(iconGo, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0f, 90f), new Vector2(220f, 220f));
            icon = iconGo.GetComponent<Image>();
            icon.preserveAspect = true;
            icon.raycastTarget = false;
            iconGo.SetActive(false);

            apply = MenuUi.Button(box, "Apply", Loc.Get("ui.promo.apply"), new Vector2(-240f, -218f), new Vector2(420f, 104f), Apply, MenuUi.AccentColor);
            MenuUi.Button(box, "Back", Loc.Get("ui.promo.back"), new Vector2(240f, -218f), new Vector2(420f, 104f), Close);
            if (!TouchScreenKeyboard.isSupported)
            {
                field.ActivateInputField();
            }
        }

        private void Paste()
        {
            // Из буфера могло прийти целое сообщение — поле само возьмёт только буквы и цифры, и не больше своей длины
            field.text = PromoBook.Normalize(GUIUtility.systemCopyBuffer);
        }

        private void Apply()
        {
            if (!field.gameObject.activeSelf)
            {
                return; // подарок уже получен: Enter и кнопка в одном кадре
            }
            PromoResult result = GameSession.Instance.RedeemCode(field.text, out List<ItemStack> gifts);
            if (result != PromoResult.Ok)
            {
                Say(Loc.Get("ui.promo." + result.ToString().ToLowerInvariant()), new Color(1f, 0.52f, 0.4f));
                return;
            }
            SoundPlayer.PlayUi("quest_done");
            field.gameObject.SetActive(false);
            paste.gameObject.SetActive(false);
            apply.gameObject.SetActive(false);
            hint.gameObject.SetActive(false);
            icon.gameObject.SetActive(true);
            ItemIcon.Set(icon, gifts[0].item);
            string names = string.Join(", ", gifts.Select(g => Loc.Get(g.item.nameKey) + (g.count > 1 ? " ×" + g.count : string.Empty)));
            Say(Loc.Format("ui.promo.ok", names), MenuUi.TitleColor);
            ((RectTransform)transform.Find("Panel/Back")).anchoredPosition = new Vector2(0f, -218f);
        }

        private void Say(string text, Color color)
        {
            answer.text = text;
            answer.color = color;
        }

        public void Close()
        {
            Destroy(gameObject);
            onClose?.Invoke();
        }
    }
}
