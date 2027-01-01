using System.Collections;
using SurvivalLife.Combat;
using SurvivalLife.Core;
using SurvivalLife.Localization;
using SurvivalLife.Quests;
using SurvivalLife.UI;
using UnityEngine;
using UnityEngine.AI;

namespace SurvivalLife.Raid
{
    /// <summary>
    /// Тайник за запертыми воротами (редкий лут). Открыть можно:
    /// • ключом — лежит в одном из мест карты (<see cref="keys"/>), и то не всегда (<see cref="keyChance"/>);
    ///   подошёл к воротам с ключом — открылись;
    /// • взрывом замка — граната или взрывная бочка рядом с замком (пули его не берут). Громко: шум зовёт зомби.
    /// • связкой Тома (<see cref="LastingGifts.TomKeys"/>): обычный и электрический замок, без ключа и без тока. Где своя преграда
    ///   (огонь, вода, тир, сейф с кодом, карта — у них своя подсказка), связка не помогает.
    /// Ворота — NavMeshObstacle: пока закрыты, зомби обходят, открылись — проход есть.
    /// </summary>
    public class StashGate : MonoBehaviour
    {
        [SerializeField] private Transform door;
        [SerializeField] private Health lockHealth;
        [Tooltip("Ключи, разложенные генератором по карте (выключены); в рейде включается максимум один")]
        [SerializeField] private RaidKey[] keys = new RaidKey[0];
        [Tooltip("Шанс, что ключ вообще есть на карте")]
        [Range(0f, 1f)] [SerializeField] private float keyChance = 0.75f;
        [SerializeField] private float openDistance = 3.5f;
        [Tooltip("Шум взрыва замка (радиус слышимости)")]
        [SerializeField] private float blowNoise = 35f;
        [Tooltip("Электрозамок (Больница): без ключей и замка, открывает генератор (PowerGenerator)")]
        [SerializeField] private bool electric;
        [Tooltip("Подсказка у закрытого тайника без ключа (пусто — обычная). Нефтебаза: огонь — перекрой задвижку")]
        [SerializeField] private string lockedNoticeKey = "";
        [Tooltip("Что сказать, когда ключ найден и когда открылось (пусто — обычное)")]
        [SerializeField] private string foundNoticeKey = "", openedNoticeKey = "";
        [Tooltip("Насколько отъезжает створка, м (0 — на свою ширину)")]
        [SerializeField] private float slide;
        [Tooltip("Изнутри открывается без ключа (в эту сторону от ворот, по осям сцены). Ноль — нет")]
        [SerializeField] private Vector3 inside;

        private Transform player;
        private bool hasKey;
        private bool opened;
        private bool warned;
        private bool tomKeys;

        public bool HasKey => hasKey;
        public bool IsOpen => opened;

        private void Start()
        {
            GameObject playerGo = GameObject.FindWithTag("Player");
            player = playerGo != null ? playerGo.transform : null;

            tomKeys = string.IsNullOrEmpty(lockedNoticeKey) && LastingGifts.Has(LastingGifts.TomKeys);
            int chosen = keys.Length > 0 && !tomKeys && Random.value < keyChance ? Random.Range(0, keys.Length) : -1;
            for (int i = 0; i < keys.Length; i++)
            {
                if (keys[i] != null)
                {
                    keys[i].gameObject.SetActive(i == chosen);
                }
            }
            if (lockHealth != null)
            {
                lockHealth.Died += OnLockBlown;
            }
        }

        private void OnDestroy()
        {
            if (lockHealth != null)
            {
                lockHealth.Died -= OnLockBlown;
            }
        }

        /// <summary>Герой подобрал ключ.</summary>
        public void GiveKey()
        {
            if (hasKey || opened)
            {
                return;
            }
            hasKey = true;
            RaidNotice.Show(Loc.Get(string.IsNullOrEmpty(foundNoticeKey) ? "ui.raid.key_found" : foundNoticeKey));
        }

        private void Update()
        {
            if (opened || player == null)
            {
                return;
            }
            Vector3 d = player.position - transform.position;
            d.y = 0f;
            float distance = d.magnitude;
            if (distance <= openDistance)
            {
                if (hasKey || tomKeys || Vector3.Dot(d, inside) > 0.5f)
                {
                    Open();
                    RaidNotice.Show(Loc.Get(tomKeys ? "ui.raid.stash_tom" : string.IsNullOrEmpty(openedNoticeKey) ? "ui.raid.stash_opened" : openedNoticeKey));
                }
                else if (!warned)
                {
                    warned = true;
                    string key = !string.IsNullOrEmpty(lockedNoticeKey) ? lockedNoticeKey
                        : electric ? "ui.raid.stash_no_power" : "ui.raid.stash_locked";
                    RaidNotice.Show(Loc.Get(key));
                }
            }
            else if (distance > openDistance + 8f)
            {
                warned = false; // отошёл — в следующий раз напомнит снова
            }
        }

        /// <summary>Дали ток (генератор завёлся) — электрозамок открылся.</summary>
        public void PowerOpen()
        {
            if (!opened)
            {
                Open();
            }
        }

        private void OnLockBlown()
        {
            if (opened)
            {
                return;
            }
            Open();
            NoiseEvents.Emit(transform.position, blowNoise);
            RaidNotice.Show(Loc.Get("ui.raid.stash_blown"));
        }

        private void Open()
        {
            opened = true;
            if (lockHealth != null)
            {
                lockHealth.gameObject.SetActive(false);
            }
            if (door == null)
            {
                return;
            }
            foreach (Collider c in door.GetComponentsInChildren<Collider>())
            {
                c.enabled = false;
            }
            foreach (NavMeshObstacle obstacle in door.GetComponentsInChildren<NavMeshObstacle>())
            {
                obstacle.enabled = false;
            }
            StartCoroutine(Slide());
        }

        private IEnumerator Slide()
        {
            // Створка уезжает вбок за забор
            Vector3 from = door.localPosition;
            Vector3 to = from + door.right * (slide != 0f ? slide : door.lossyScale.x + 0.3f);
            for (float t = 0f; t < 1f; t += Time.deltaTime / 0.8f)
            {
                door.localPosition = Vector3.Lerp(from, to, Mathf.SmoothStep(0f, 1f, t));
                yield return null;
            }
            door.localPosition = to;
        }

#if UNITY_EDITOR
        public void SetupInEditor(Transform doorTransform, Health lockTarget, RaidKey[] keyList, float chance)
        {
            door = doorTransform;
            lockHealth = lockTarget;
            keys = keyList;
            keyChance = chance;
        }

        /// <summary>Открывается снаружи (задвижка на Нефтебазе): без ключей и замка, своя подсказка.</summary>
        public void SetRemoteInEditor(Transform doorTransform, string noticeKey)
        {
            SetElectricInEditor(doorTransform);
            lockedNoticeKey = noticeKey;
        }

        /// <summary>Замок на карту (<see cref="PassCard"/>): ключ приходит с офицера, взрыв не берёт.</summary>
        public void SetCardInEditor(Transform doorTransform, float slideBy, Vector3 from, float near, string locked, string found, string open)
        {
            door = doorTransform;
            keyChance = 0f;
            slide = slideBy;
            inside = from;
            openDistance = near;
            lockedNoticeKey = locked;
            foundNoticeKey = found;
            openedNoticeKey = open;
        }

        public void SetElectricInEditor(Transform doorTransform)
        {
            door = doorTransform;
            lockHealth = null;
            keys = new RaidKey[0];
            keyChance = 0f;
            electric = true;
        }
#endif
    }
}
