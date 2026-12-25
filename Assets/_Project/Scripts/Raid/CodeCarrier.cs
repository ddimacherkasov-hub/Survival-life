using SurvivalLife.Combat;
using SurvivalLife.Visual;
using UnityEngine;
using UnityEngine.Rendering;

namespace SurvivalLife.Raid
{
    /// <summary>
    /// Помощник Сорванца (рейдер с красной повязкой): крепче обычного, носит цифру кода от сейфа главаря
    /// (<see cref="SafeLock"/>). Убит — цифра у героя. Повязка на голове и кушак — по фигуре его модели
    /// (Props/carrier_wear.fbx: Band_ и Sash_ + имя модели), сидят на костях и двигаются вместе с ним.
    /// </summary>
    [RequireComponent(typeof(Health))]
    public class CodeCarrier : MonoBehaviour
    {
        [SerializeField] private float healthMultiplier = 1.8f;
        [SerializeField] private GameObject wear;
        [SerializeField] private Material wearMaterial;

        private bool dressed;

        public Health Health { get; private set; }

        private void Awake()
        {
            Health = GetComponent<Health>();
        }

        private void Start()
        {
            Health.SetMaxHealth(Health.Max * healthMultiplier);
            Health.ResetHealth();
        }

        private void Update()
        {
            if (!dressed && TryGetComponent(out CharacterVisual visual)) // модель надевает RaiderAI, порядок не важен
            {
                dressed = true;
                Dress(visual);
            }
        }

        private void Dress(CharacterVisual visual)
        {
            if (wear == null || visual.Skin == null || visual.Skin.model == null)
            {
                return;
            }
            SkinnedMeshRenderer body = null;
            foreach (SkinnedMeshRenderer r in visual.Model.GetComponentsInChildren<SkinnedMeshRenderer>())
            {
                if (r.name == "Body")
                {
                    body = r;
                }
            }
            if (body == null)
            {
                return;
            }
            foreach (MeshFilter part in wear.GetComponentsInChildren<MeshFilter>(true))
            {
                if (part.name == "Band_" + visual.Skin.model.name)
                {
                    PutOn(body, "Head", part.sharedMesh);
                }
                else if (part.name == "Sash_" + visual.Skin.model.name)
                {
                    PutOn(body, "Hips", part.sharedMesh);
                }
            }
        }

        /// <summary>Вещь сделана по модели в позе покоя: ставим её к кости так же, как стоит само тело.</summary>
        private void PutOn(SkinnedMeshRenderer body, string boneName, Mesh mesh)
        {
            int index = System.Array.FindIndex(body.bones, b => b != null && b.name == boneName);
            if (index < 0)
            {
                return;
            }
            Matrix4x4 bind = body.sharedMesh.bindposes[index];
            var go = new GameObject(mesh.name);
            go.transform.SetParent(body.bones[index], false);
            go.transform.localPosition = bind.GetColumn(3);
            go.transform.localRotation = bind.rotation;
            go.transform.localScale = bind.lossyScale;
            go.AddComponent<MeshFilter>().sharedMesh = mesh;
            var rend = go.AddComponent<MeshRenderer>();
            rend.sharedMaterial = wearMaterial;
            rend.shadowCastingMode = ShadowCastingMode.On;
        }

#if UNITY_EDITOR
        public void SetupInEditor(GameObject wearModel, Material material)
        {
            wear = wearModel;
            wearMaterial = material;
        }
#endif
    }
}
