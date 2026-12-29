using UnityEngine;

namespace SurvivalLife.Enemies
{
    /// <summary>
    /// Звёзды над оглушённым боссом (Мясник, Вахтёр): шарики из генератора сцены становятся звёздами и кружат над головой.
    /// Когда их показать, решает босс — включает и выключает сам объект.
    /// </summary>
    public class StunStars : MonoBehaviour
    {
        private const float Scale = 1.7f;
        private const float Turn = 200f; // градусов в секунду

        private Quaternion turnInFile = Quaternion.identity; // модель в файле повёрнута
        private Camera view;

        /// <param name="parts">Props/boss_chain.fbx: звезда — деталь Star.</param>
        public static void Attach(GameObject indicator, GameObject parts)
        {
            MeshFilter star = HookChain.FindPart(parts, "Star");
            if (star == null || indicator == null)
            {
                return;
            }
            var stars = indicator.AddComponent<StunStars>();
            stars.turnInFile = star.transform.localRotation;
            foreach (MeshFilter ball in indicator.GetComponentsInChildren<MeshFilter>(true))
            {
                ball.sharedMesh = star.sharedMesh;
                ball.transform.localScale *= Scale;
            }
        }

        private void LateUpdate()
        {
            if (view == null)
            {
                view = Camera.main;
            }
            Vector3 forward = view != null ? view.transform.forward : Vector3.forward;
            transform.Rotate(0f, Turn * Time.deltaTime, 0f, Space.World);
            foreach (Transform star in transform)
            {
                // Звезда кружит, но лицом всегда к камере и покачивается
                star.rotation = Quaternion.LookRotation(forward) *
                                Quaternion.Euler(0f, 0f, 14f * Mathf.Sin(Time.time * 7f + star.GetSiblingIndex() * 2f)) * turnInFile;
            }
        }
    }
}
