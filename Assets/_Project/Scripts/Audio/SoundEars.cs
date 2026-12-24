using SurvivalLife.Player;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace SurvivalLife.Audio
{
    /// <summary>
    /// «Уши» игрока. Камера игры висит далеко и сбоку, поэтому слушатель звука — не она, а отдельная точка:
    /// в рейде — на герое, на базе — там, куда смотрит камера. Отдалил камеру — уши поднимаются, звуки тише.
    /// AudioListener на камерах сцен выключается: в Unity он должен быть один.
    /// </summary>
    public class SoundEars : MonoBehaviour
    {
        private const float NormalZoom = 9f;

        private Camera cam;
        private Transform hero;
        private AudioListener own;
        private bool followHero;

        private void Awake()
        {
            own = gameObject.AddComponent<AudioListener>();
            SceneManager.sceneLoaded += OnSceneLoaded;
            Adopt();
        }

        private void OnDestroy() => SceneManager.sceneLoaded -= OnSceneLoaded;

        private void OnSceneLoaded(Scene scene, LoadSceneMode mode) => Adopt();

        private void Adopt()
        {
            foreach (AudioListener listener in FindObjectsByType<AudioListener>())
            {
                if (listener != own)
                {
                    listener.enabled = false;
                }
            }
            cam = Camera.main;
            followHero = SoundScene.Current == SceneKind.Raid;
            var movement = followHero ? FindAnyObjectByType<PlayerMovement>() : null;
            hero = movement != null ? movement.transform : null;
        }

        private void LateUpdate()
        {
            if (cam == null)
            {
                cam = Camera.main;
                if (cam == null)
                {
                    return;
                }
                if (cam.TryGetComponent(out AudioListener listener))
                {
                    listener.enabled = false; // камера появилась позже сцены
                }
            }

            Transform view = cam.transform;
            Vector3 forward = view.forward;
            Vector3 point = view.position;
            if (hero != null)
            {
                point = hero.position;
            }
            else if (forward.y < -0.05f)
            {
                point += forward * (point.y / -forward.y); // точка земли в центре экрана
            }
            if (cam.orthographic)
            {
                point.y += Mathf.Max(0f, cam.orthographicSize - NormalZoom);
            }

            forward.y = 0f;
            transform.SetPositionAndRotation(point,
                forward.sqrMagnitude > 0.001f ? Quaternion.LookRotation(forward) : Quaternion.identity);
        }
    }
}
