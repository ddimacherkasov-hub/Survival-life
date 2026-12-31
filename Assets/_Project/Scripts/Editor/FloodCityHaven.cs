using System.Collections.Generic;
using System.Linq;
using SurvivalLife.Camp;
using SurvivalLife.Raid;
using SurvivalLife.Visual;
using UnityEditor;
using UnityEngine;
using UnityEngine.AI;

namespace SurvivalLife.EditorTools
{
    /// <summary>
    /// Сюжет Затопленного города на сцене: люди «Причала» и врач (<see cref="RoofCamp"/>), баррикада Ады, приказ в щитовой, главный затвор
    /// на пароме (<see cref="CityGate"/>) и всё, что появляется в сухом городе (<see cref="FloodCity"/>). Зовёт <c>BuildFloodedCity</c>.
    /// </summary>
    public static partial class PrototypeSceneBuilder
    {
        private const float TunnelDrop = 1.9f; // главный затвор осушает и дальнюю половину тоннеля: остаётся по колено
        private const string AdaSkinPath = "Assets/_Project/Data/Skins/Skin_ada_marsh.asset";

        private static readonly Vector3 AdaPlace = new Vector3(-60f, 0f, 0.4f), MedicPlace = new Vector3(-81.6f, 0f, -14.8f), OrderPlace = new Vector3(-109.6f, 0f, 80.4f), MainGate = new Vector3(11f, 0f, 189f);

        private static RoofCamp.Person Roofer(string look, float x, float z, float yaw, WorkPose work = WorkPose.None, bool guard = false, Vector3 walkTo = default) =>
            new RoofCamp.Person { look = look, at = new Vector3(x, 0f, z), yaw = yaw, work = work, guard = guard, walkTo = walkTo };

        /// <summary>Кто живёт на крышах. Без имени — Ада.</summary>
        private static RoofCamp.Person[] CityPeople() => new[]
        {
            Roofer("", AdaPlace.x, AdaPlace.z, 205f),
            // Часовые: пристань, склад, мостки в порт
            Roofer("Jack", -64.6f, -53f, 180f, guard: true), Roofer("Kate", -14.4f, -14.6f, 95f, guard: true), Roofer("Frank", -101f, -15.6f, 215f, guard: true),
            // Огород, мастерская, врач
            Roofer("Daisy", -37.5f, -44.6f, 90f, WorkPose.Dig), Roofer("Rose", -30.4f, -46.4f, 270f, WorkPose.Dig),
            Roofer("Walter", -36f, 2.1f, 0f, WorkPose.Repair), Roofer("Helen", -79.2f, -13.6f, 235f, WorkPose.Heal),
            // У костра и на прогулке
            Roofer("Eddie", -70f, -10.6f, 50f), Roofer("Holly", -65.9f, -7.6f, 235f),
            Roofer("Sam", -58f, -15.4f, 270f, walkTo: new Vector3(-68f, 0f, -34f)), Roofer("Annie", -106f, -42f, 180f, walkTo: new Vector3(-118f, 0f, -44f)),
        };

        /// <summary>Баррикада на мостках в порт: первый разговор с Адой её убирает.</summary>
        private static Transform CityAdaGate(WorksSite s)
        {
            var gate = new GameObject("AdaGate").transform;
            gate.SetParent(s.Environment, false);
            gate.position = new Vector3(12f, 0f, -10f);
            GameObject model = Oil(gate, Wk + "Barricade", gate.position, Vector3.left);
            foreach (Transform part in model.GetComponentsInChildren<Transform>(true))
                GameObjectUtility.SetStaticEditorFlags(part.gameObject, 0); // уходит вниз
            var box = gate.gameObject.AddComponent<BoxCollider>();
            box.center = new Vector3(0f, 1.2f, 0f);
            box.size = new Vector3(0.8f, 2.4f, 4.4f);
            var hole = gate.gameObject.AddComponent<NavMeshObstacle>();
            hole.center = box.center;
            hole.size = box.size;
            hole.carving = true;
            return gate;
        }

        private static void CityHavenPeople(WorksSite s)
        {
            Transform root = JunkDistrict(s.Environment, "RoofCamp");
            foreach (Vector3 at in CityPeople().Select(p => p.at).Concat(new[] { AdaPlace, AdaPlace + Vector3.back * 2f, MedicPlace, OrderPlace, MainGate + Vector3.back * 2f }))
                s.Free.Add(new Rect(at.x - 1.3f, at.z - 1.3f, 2.6f, 2.6f));
            // Койка врача: постоял рядом — перевязали
            s.Put("Hospital/Cot_A", MedicPlace.x, MedicPlace.z + 1.2f, 90f);
            var medic = new GameObject("RoofMedic");
            medic.transform.SetParent(root, false);
            medic.transform.position = MedicPlace;
            HoldSpot hold = medic.AddComponent<HoldSpot>().SetupInEditor(2.5f, 2.3f, 3.2f, 0f, false, 2.9f, "ui.raid.roofs_medic", "");
            // Записка на случай, если «Причал» ушёл
            GameObject note = CityPage(root, "Farewell", AdaPlace, 0.45f);
            note.AddComponent<NoticeSpot>().SetupInEditor(3.2f, 7f, "", "", "ui.raid.roofs_empty_1", "ui.raid.roofs_empty_2");
            note.SetActive(false);

            var skin = AssetDatabase.LoadAssetAtPath<CharacterSkin>(AdaSkinPath);
            if (skin == null)
            {
                Debug.LogWarning("[Город] Нет модели Ады — пока стоит радистка.");
                skin = AssetDatabase.LoadAssetAtPath<CharacterSkin>("Assets/_Project/Data/Skins/Skin_radio_operator.asset");
            }
            EventIcon("Assets/_Project/Resources/UI/MapIcons/talk.png");
            root.gameObject.AddComponent<RoofCamp>().SetupInEditor(CityRoofs, CityPeople(), SurvivorsMenu.GetOrCreateLooks(), skin, CityAdaGate(s), hold,
                GetOrCreateUnlitMaterial("RoofGuardShot", new Color(1f, 0.86f, 0.45f)), note);
        }

        /// <summary>Лист бумаги со светом под ним, как страницы журнала смены.</summary>
        private static GameObject CityPage(Transform parent, string name, Vector3 at, float height)
        {
            var page = new GameObject(name);
            page.transform.SetParent(parent, false);
            page.transform.position = at;
            var model = (GameObject)PrefabUtility.InstantiatePrefab(AssetDatabase.LoadAssetAtPath<GameObject>("Assets/_Project/Art/Models/Props/Works/works_log.fbx"), page.transform);
            model.transform.localPosition = new Vector3(0f, height, 0f);
            model.transform.localRotation = Quaternion.Euler(0f, 40f, 0f) * model.transform.localRotation;
            model.transform.localScale *= 1.5f;
            GroundItemsMenu.AddHalo(page.transform);
            page.transform.Find("Halo").localPosition = new Vector3(0f, 0.05f, 0f);
            return page;
        }

        /// <summary>Приказ, главный затвор и сухой город. Воды уже построены.</summary>
        private static void CityFate(WorksSite s, FloodWater[] waters, Transform wetOnly)
        {
            Transform root = JunkDistrict(s.Environment, "CityFate"), dry = JunkDistrict(s.Environment, "DryOnly");
            var city = root.gameObject.AddComponent<FloodCity>();
            GameObject order = CityPage(root, "Order", OrderPlace, 0.45f);
            order.AddComponent<NoticeSpot>().SetupInEditor(2.6f, 7f, CityStory.StatOrder, "pickup", "ui.raid.order_1", "ui.raid.order_2", "ui.raid.order_3");

            // Лишние ящики сухого города: на дне канала и в дальней половине тоннеля
            foreach (var (x, z) in new[] { (-131f, -113f), (-98f, -117f), (-84f, -114f), (-46f, -113f), (-14f, -112f), (18f, -113f), (36f, -85f) })
                JunkCrate(dry, s.Ctx, s.Crates, new Vector3(x, 0f, z));
            var rich = new EnvContext { Ground = s.Ctx.Ground, Wall = s.Ctx.Wall, Crate = s.Ctx.Crate, CrateLoot = TunnelLoot(s.Ctx), PickupPrefab = s.Ctx.PickupPrefab, Items = s.Ctx.Items };
            foreach (var (x, z) in new[] { (24f, 2f), (40f, 14f), (22f, 42.4f), (41f, 30f) })
                JunkCrate(dry, rich, s.Crates, new Vector3(x, 0f, TunnelZ + z));
            // Конец тоннеля: дальше Научный комплекс
            foreach (float z in new[] { 8f, 36f })
            {
                s.Put(Ml + "BkSeal", TunnelEast - 0.8f, TunnelZ + z, 270f);
                var end = new GameObject("TunnelEnd");
                end.transform.SetParent(dry, false);
                end.transform.position = new Vector3(TunnelEast - 3f, 0f, TunnelZ + z);
                end.AddComponent<NoticeSpot>().SetupInEditor(6f, 8f, "", "", "ui.raid.tunnel_end");
            }
            dry.gameObject.SetActive(false);
            city.SetupInEditor(waters, dry.gameObject, wetOnly.gameObject, order.transform, AssetDatabase.LoadAssetAtPath<SurvivorSettings>("Assets/_Project/Data/Survivors/SurvivorSettings.asset"));

            // Главный затвор: на пароме, за спиной у боссов
            s.Put(Tp + "Sluice", MainGate.x, MainGate.z);
            GameObject wheel = Oil(s.Root, Tp + "SluiceWheel", MainGate + new Vector3(0f, 1.9f, -0.45f), Vector3.back);
            foreach (Transform part in wheel.GetComponentsInChildren<Transform>(true))
                GameObjectUtility.SetStaticEditorFlags(part.gameObject, 0); // крутится
            var gate = new GameObject("MainGate");
            gate.transform.SetParent(root, false);
            gate.transform.position = MainGate;
            var sign = new GameObject("Sign").transform;
            sign.SetParent(gate.transform, false);
            sign.localPosition = new Vector3(0f, 3.6f, -0.5f);
            GameObject ropes = AssetDatabase.LoadAssetAtPath<GameObject>(ModelImportRules.PropsFolder + "/rescue_ropes.fbx");
            GameObject bang = Object.Instantiate(ropes.transform.Find("Bang").gameObject, sign);
            bang.transform.localPosition = Vector3.zero;
            bang.transform.localScale *= 1.7f;
            bang.GetComponent<Renderer>().sharedMaterial = GetOrCreateUnlitMaterial("RescueMarker", new Color(1f, 0.85f, 0.1f));
            gate.AddComponent<HoldSpot>().SetupInEditor(2f, 2.8f, 4f, 0f, true, 3f);
            gate.AddComponent<CityGate>().SetupInEditor(city, wheel.transform, sign);
        }
    }
}
