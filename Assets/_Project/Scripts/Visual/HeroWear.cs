using System.Collections.Generic;
using SurvivalLife.Combat;
using SurvivalLife.Items;
using UnityEngine;

namespace SurvivalLife.Visual
{
    /// <summary>
    /// Одевает героя в то, что на нём надето в рюкзаке (<see cref="Inventory.Equipped"/>): шлем, верх, штаны, ботинки.
    /// Тело под вещами собирает заново только когда надели или сняли.
    /// </summary>
    public sealed class HeroWear : MonoBehaviour
    {
        private HeroWearData data;
        private SkinnedMeshRenderer body;
        private Inventory inventory;
        private readonly Dictionary<HeroWearData.Piece, SkinnedMeshRenderer> worn = new Dictionary<HeroWearData.Piece, SkinnedMeshRenderer>();
        private readonly List<HeroWearData.Piece> now = new List<HeroWearData.Piece>();

        /// <summary>Тело под нынешней бронёй: целиком и без кистей.</summary>
        public Mesh Whole { get; private set; }
        public Mesh NoHands { get; private set; }
        /// <summary>Растёт, когда что-то надели или сняли: спина стала другой.</summary>
        public int Version { get; private set; }
        internal SkinnedMeshRenderer Body => body;
        internal bool Wears(SkinnedMeshRenderer skin) => worn.ContainsValue(skin);

        public static HeroWear On(Animator animator, CharacterSkin skin)
        {
            HeroWearData data = HeroWearData.Get();
            if (!data || !data.body || !skin || !skin.pistolGripMesh || !animator) return null;
            if (animator.TryGetComponent(out HeroWear known)) return known;
            var body = animator.GetComponentInChildren<SkinnedMeshRenderer>();
            if (!body || body.bones.Length != data.body.bindposeCount) return null;
            var wear = animator.gameObject.AddComponent<HeroWear>();
            wear.data = data;
            wear.body = body;
            wear.inventory = animator.GetComponentInParent<Inventory>();
            if (wear.inventory) wear.inventory.Changed += wear.Refresh;
            wear.Whole = Instantiate(data.body);
            wear.NoHands = Instantiate(data.body);
            wear.NoHands.ClearBlendShapes();
            wear.Rebuild();
            body.sharedMesh = wear.Whole;
            wear.Refresh();
            return wear;
        }

        private void Refresh()
        {
            now.Clear();
            if (inventory)
            {
                foreach (ItemStack stack in inventory.Equipped)
                {
                    HeroWearData.Piece piece = stack != null && stack.item ? data.Of(stack.item.id) : null;
                    if (piece != null && !now.Contains(piece)) now.Add(piece);
                }
            }
            bool same = now.Count == worn.Count;
            foreach (HeroWearData.Piece piece in now) same &= worn.ContainsKey(piece);
            if (same) return;
            foreach (HeroWearData.Piece piece in new List<HeroWearData.Piece>(worn.Keys))
            {
                if (now.Contains(piece)) continue;
                if (worn[piece]) Destroy(worn[piece].gameObject);
                worn.Remove(piece);
            }
            foreach (HeroWearData.Piece piece in now)
            {
                if (!worn.ContainsKey(piece)) worn[piece] = piece.wear.Put(body, piece.material);
            }
            Rebuild();
            var flash = GetComponentInParent<HitFlash>();
            if (flash) flash.Refresh();
        }

        /// <summary>Сетки те же самые, меняется только начинка: на них ссылаются хват и перчатки.</summary>
        private void Rebuild()
        {
            Vector3[] points = data.body.vertices;
            int[] all = data.body.triangles;
            var hidden = new bool[all.Length / 3];
            Version++;
            foreach (HeroWearData.Piece piece in worn.Keys)
            {
                foreach (int i in piece.hidden) hidden[i] = true;
                for (int i = 0; i < piece.index.Length; i++) points[piece.index[i]] += piece.shift[i];
            }
            Whole.vertices = points;
            Whole.triangles = Seen(all, hidden);
            foreach (int i in data.hands) hidden[i] = true;
            for (int i = 0; i < data.cuffIndex.Length; i++) points[data.cuffIndex[i]] += data.cuffShift[i];
            NoHands.vertices = points;
            NoHands.triangles = Seen(all, hidden);
        }

        private static int[] Seen(int[] all, bool[] hidden)
        {
            var list = new List<int>(all.Length);
            for (int i = 0; i < hidden.Length; i++)
            {
                if (hidden[i]) continue;
                list.Add(all[i * 3]);
                list.Add(all[i * 3 + 1]);
                list.Add(all[i * 3 + 2]);
            }
            return list.ToArray();
        }

        private void OnDestroy()
        {
            if (inventory) inventory.Changed -= Refresh;
            if (Whole) Destroy(Whole);
            if (NoHands) Destroy(NoHands);
        }
    }
}
