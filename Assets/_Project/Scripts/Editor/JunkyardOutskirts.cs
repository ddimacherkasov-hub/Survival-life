using SurvivalLife.Visual;
using UnityEditor;
using UnityEngine;

namespace SurvivalLife.EditorTools
{
    /// <summary>
    /// За забором Свалки: окраина городка — шоссе с юга, дорога к въезду, рощицы, старые дома, водонапорная башня и труба вдали.
    /// Строит <see cref="BuildOutskirts"/>. Генератор вызывает это в конце DressJunkLook; для готовой сцены — меню Dress Junkyard Outskirts.
    /// </summary>
    public static partial class PrototypeSceneBuilder
    {
        private const string JunkOutsideFolder = "Assets/_Project/Art/Models/Props/JunkOutside/";

        [MenuItem("Survival Life/Models/Dress Junkyard Outskirts")]
        public static void DressJunkyardOutskirtsInScene() => DressJunkyardScene("местность за оградой, моделей", DressJunkOutskirts);

        private static int DressJunkOutskirts(Transform environment)
        {
            if (!AssetDatabase.IsValidFolder(JunkOutsideFolder.TrimEnd('/')))
                AssetDatabase.CreateFolder("Assets/_Project/Art/Models/Props", "JunkOutside");
            const float w = JunkHalfWidth, l = JunkHalfLength;
            var plan = new OutskirtsPlan
            {
                Folder = JunkOutsideFolder, HalfWidth = w, HalfLength = l, Seed = 5151,
                Ground = JunkGroundMaterial(), Plants = JunkLookMaterial("M_JunkPlants.mat", "SurvivalLife/Props/ChainFence"),
                Haze = new Color(0.60f, 0.50f, 0.40f, 0.62f), HazeRange = new Vector2(4f, 23f),
                Trees = new[] { "Farm/Tree_A", "Farm/Tree_B", "Farm/Tree_C", "Farm/Tree_A", "Farm/Tree_B" },
                Tall = new[] { "SalvageCars/Stack", "SalvageCars/StackSea", "SalvageCars/StackGold", "TireMound/TireMound_A", "TireMound/TireMound_C", "SchoolBus/Finishes/Bus_Ivory", "OilDepot/Boxcar_B" },
                Low = new[] { "SalvageCars/Ash", "SalvageCars/Moss", "SalvageCars/Oxide", "CrushedCar/Bale_A", "CrushedCar/Bale_C", "JunkMach/Scrap_A", "JunkMach/Scrap_B", "JunkMach/Scrap_C", "Base/Ruin_A", "Base/Ruin_B", "Quarry/Pipes", "Quarry/Boulder_B" },
            };
            // Шоссе вдоль южной ограды и съезд к въезду; к выходам с карты подходят грунтовки
            plan.Roads.Add((new Vector2(-w - 45f, -l - 15f), new Vector2(w + 45f, -l - 15f), 8f, true));
            plan.Roads.Add((new Vector2(0f, -l), new Vector2(0f, -l - 14f), 6f, true));
            foreach (float z in new[] { -110f, -8f })
                plan.Roads.Add((new Vector2(w, z), new Vector2(w + 45f, z + 6f), 4f, false));
            plan.Roads.Add((new Vector2(-w, 82f), new Vector2(-w - 45f, 76f), 4f, false));

            void Mark(MapSide side, float along, float away, string model, float yaw) => plan.Landmarks.Add((side, along, away, model, yaw));
            for (float x = -96f; x < 110f; x += 27f)
                Mark(MapSide.South, x, 9.4f, "OilDepot/LampMast", 0f);
            Mark(MapSide.North, -84f, 13f, "Farm/House", 180f);
            Mark(MapSide.North, -52f, 11f, "MeatPlant/WaterTower", 20f);
            Mark(MapSide.North, -22f, 12f, "OilDepot/PumpHouse", 180f);
            Mark(MapSide.North, 14f, 9f, "Quarry/Trailer_A", 175f);
            Mark(MapSide.North, 44f, 13f, "MeatPlant/Chimney", 0f);
            Mark(MapSide.North, 62f, 12f, "Park/RadioHouse", 180f);
            Mark(MapSide.North, 92f, 11f, "Farm/WindPump", 40f);
            Mark(MapSide.East, -196f, 13f, "Farm/House", 270f);
            Mark(MapSide.East, -160f, 10f, "OilDepot/Boxcar_A", 82f);
            Mark(MapSide.East, -128f, 11f, "Farm/WindPump", 0f);
            Mark(MapSide.East, -84f, 13f, "OilDepot/PumpHouse", 270f);
            Mark(MapSide.East, -46f, 11f, "MeatPlant/WaterTower", 0f);
            Mark(MapSide.East, 14f, 9f, "Quarry/Trailer_C", 262f);
            Mark(MapSide.East, 50f, 13f, "Farm/House", 262f);
            Mark(MapSide.East, 96f, 13f, "MeatPlant/Chimney", 0f);
            Mark(MapSide.East, 118f, 12f, "OilDepot/PumpHouse", 270f);
            Mark(MapSide.East, 160f, 11f, "Base/RadioMast", 0f);
            Mark(MapSide.East, 196f, 13f, "Park/RadioHouse", 270f);
            return BuildOutskirts(environment, JunkChild(environment, "Look").GetComponent<SceneLook>(), plan);
        }
    }
}
