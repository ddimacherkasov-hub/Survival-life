using System.Collections.Generic;
using SurvivalLife.Combat;
using SurvivalLife.Localization;
using SurvivalLife.UI;
using UnityEngine;

namespace SurvivalLife.Raid
{
    /// <summary>
    /// Тир Луна-парка — «Главный приз»: подошёл к стойке — мишени выскакивают и прячутся, сбей
    /// <see cref="hitsNeeded"/> за <see cref="timeLimit"/> с. Выбил — витрина с главными призами (<see cref="StashGate"/>)
    /// открыта. Не успел — отойди и подойди снова. Мишени — враги для автоприцела (на телефоне тоже), с высоким приоритетом.
    /// Выстрелы шумят — зомби сбегаются, пока стреляешь.
    /// </summary>
    public class ShootingGalleryGame : MonoBehaviour
    {
        [SerializeField] private StashGate prize;
        [Tooltip("Где мишени выскакивают (на уровне пуль)")]
        [SerializeField] private Vector3[] slots = new Vector3[0];
        [SerializeField] private Material targetMaterial;
        [Tooltip("Модель мишени (уточка), лицом к −Z. Пусто — простой диск.")]
        [SerializeField] private GameObject targetModel;
        [SerializeField] private int hitsNeeded = 12;
        [SerializeField] private float timeLimit = 30f;
        [SerializeField] private float popTime = 1.4f;
        [SerializeField] private float popInterval = 0.8f;
        [SerializeField] private float standDistance = 3f;

        private class Target
        {
            public GameObject Go;
            public Health Health;
            public float HideAt;
            public int Slot;
        }

        private readonly List<Target> targets = new List<Target>();
        private Transform player;
        private bool running;
        private bool won;
        private bool waitForLeave;
        private int hits;
        private float endTime;
        private float nextPop;
        private int lastSecond = -1;

        private void Start()
        {
            GameObject go = GameObject.FindWithTag("Player");
            player = go != null ? go.transform : null;
        }

        private void Update()
        {
            if (won || player == null)
            {
                return;
            }
            Vector3 d = player.position - transform.position;
            d.y = 0f;
            float distance = d.magnitude;
            if (!running)
            {
                if (waitForLeave)
                {
                    waitForLeave = distance < standDistance + 3f;
                    return;
                }
                if (distance <= standDistance)
                {
                    StartGame();
                }
                return;
            }

            float left = endTime - Time.time;
            int second = Mathf.CeilToInt(Mathf.Max(0f, left));
            if (second != lastSecond)
            {
                lastSecond = second;
                RaidNotice.Show(Loc.Format("ui.raid.gallery_progress", hits, hitsNeeded, second));
            }
            UpdateTargets();
            if (Time.time >= nextPop)
            {
                nextPop = Time.time + popInterval * Random.Range(0.7f, 1.2f);
                Pop();
            }
            if (left <= 0f)
            {
                Finish(false);
            }
        }

        private void StartGame()
        {
            running = true;
            hits = 0;
            lastSecond = -1;
            endTime = Time.time + timeLimit;
            nextPop = Time.time + 1f;
            RaidNotice.Show(Loc.Format("ui.raid.gallery_start", hitsNeeded, Mathf.RoundToInt(timeLimit)));
        }

        private void Pop()
        {
            if (slots.Length == 0)
            {
                return;
            }
            int slot = Random.Range(0, slots.Length);
            foreach (Target t in targets)
            {
                if (t.Slot == slot)
                {
                    return; // занято — в следующий раз
                }
            }
            GameObject go = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
            go.name = "GalleryTarget";
            go.transform.SetParent(transform, false);
            go.transform.localPosition = slots[slot];
            go.transform.localRotation = Quaternion.Euler(90f, 0f, 0f); // диск лицом к стойке
            go.transform.localScale = new Vector3(0.9f, 0.06f, 0.9f);
            if (targetMaterial != null)
            {
                go.GetComponent<Renderer>().sharedMaterial = targetMaterial;
            }
            if (targetModel != null)
            {
                go.GetComponent<Renderer>().enabled = false;
                Transform model = Instantiate(targetModel, go.transform.position, Quaternion.LookRotation(Vector3.back)).transform;
                model.SetParent(go.transform, true); // диск сплющен — модель сохраняет свой размер
            }
            Destroy(go.GetComponent<Collider>());
            var box = go.AddComponent<BoxCollider>();
            box.size = new Vector3(1.1f, 8f, 1.1f); // толще диска — пуля не проскочит
            var health = go.AddComponent<Health>();
            health.Configure(1f, 3f); // одно попадание; автоприцел берёт мишени раньше зомби
            health.SetTeam(Team.Enemy);
            health.ResetHealth();
            var target = new Target { Go = go, Health = health, HideAt = Time.time + popTime, Slot = slot };
            health.Died += () => OnTargetHit(target);
            targets.Add(target);
        }

        private void OnTargetHit(Target target)
        {
            if (!running)
            {
                return;
            }
            hits++;
            Remove(target);
            RaidNotice.Show(Loc.Format("ui.raid.gallery_progress", hits, hitsNeeded, Mathf.CeilToInt(Mathf.Max(0f, endTime - Time.time))));
            if (hits >= hitsNeeded)
            {
                Finish(true);
            }
        }

        private void UpdateTargets()
        {
            for (int i = targets.Count - 1; i >= 0; i--)
            {
                if (Time.time >= targets[i].HideAt)
                {
                    Remove(targets[i]);
                }
            }
        }

        private void Remove(Target target)
        {
            targets.Remove(target);
            if (target.Go != null)
            {
                Destroy(target.Go);
            }
        }

        private void Finish(bool success)
        {
            running = false;
            for (int i = targets.Count - 1; i >= 0; i--)
            {
                Remove(targets[i]);
            }
            if (success)
            {
                won = true;
                if (prize != null)
                {
                    prize.PowerOpen();
                }
                RaidNotice.Show(Loc.Get("ui.raid.gallery_won"));
            }
            else
            {
                waitForLeave = true;
                RaidNotice.Show(Loc.Format("ui.raid.gallery_lost", hits, hitsNeeded));
            }
        }

#if UNITY_EDITOR
        public void SetupInEditor(StashGate prizeGate, Vector3[] targetSlots, Material material)
        {
            prize = prizeGate;
            slots = targetSlots;
            targetMaterial = material;
        }
#endif
    }
}
