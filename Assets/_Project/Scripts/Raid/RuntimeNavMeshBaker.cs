using System.Collections.Generic;
using UnityEngine;
using UnityEngine.AI;

namespace SurvivalLife.Raid
{
    /// <summary>
    /// Строит NavMesh (карту проходимости для зомби) при старте уровня по коллайдерам в заданной области.
    /// Не требует пакета AI Navigation. Герой и сами зомби в карту не попадают.
    /// </summary>
    [DefaultExecutionOrder(-100)]
    public class RuntimeNavMeshBaker : MonoBehaviour
    {
        [Tooltip("Размер области (центр — позиция этого объекта)")]
        [SerializeField] private Vector3 size = new Vector3(64f, 10f, 64f);
        [Tooltip("0 = Humanoid (стандартный тип агента)")]
        [SerializeField] private int agentTypeId = 0;

        private NavMeshDataInstance instance;

        private void Awake()
        {
            Bake();
        }

        public void Bake()
        {
            var sources = new List<NavMeshBuildSource>();
            var markups = new List<NavMeshBuildMarkup>();
            var worldBounds = new Bounds(transform.position, size);

            NavMeshBuilder.CollectSources(worldBounds, ~0, NavMeshCollectGeometry.PhysicsColliders, 0, markups, sources);

            // Не делаем «дыр» под героем и зомби
            sources.RemoveAll(s => s.component != null &&
                                   (s.component is CharacterController ||
                                    s.component.GetComponentInParent<NavMeshAgent>() != null));

            NavMeshBuildSettings settings = NavMesh.GetSettingsByID(agentTypeId);
            NavMeshData data = NavMeshBuilder.BuildNavMeshData(
                settings, sources, new Bounds(Vector3.zero, size), transform.position, Quaternion.identity);

            if (instance.valid)
            {
                instance.Remove();
            }
            instance = NavMesh.AddNavMeshData(data);
        }

        private void OnDestroy()
        {
            if (instance.valid)
            {
                instance.Remove();
            }
        }

        private void OnDrawGizmosSelected()
        {
            Gizmos.color = new Color(0.2f, 0.8f, 1f, 0.5f);
            Gizmos.DrawWireCube(transform.position, size);
        }
    }
}
