using System.Linq;
using SurvivalLife.Enemies;
using SurvivalLife.Raid;
using UnityEditor;
using UnityEngine;

namespace SurvivalLife.EditorTools
{
    /// <summary>
    /// «Семь имён», финал «Перекличка»: где Дойл ждёт героя, пульт громкой связи в северо-восточной комнате штаба (MilitaryLocation.cs),
    /// кто приходит на тревогу и кто остаётся до последнего имени.
    /// </summary>
    public static partial class SevenNamesMenu
    {
        private static void BuildCall(Transform root, SevenNames names)
        {
            Transform hide = Child(root, "DoyleHideout", new Vector3(137f, 0f, -71f)); // за восточной стеной штаба
            hide.rotation = Quaternion.Euler(0f, 200f, 0f);
            Transform stand = Child(root, "MicStand", new Vector3(112f, 0f, -70.1f)); // пульт — на 112; −68,4
            stand.rotation = Quaternion.identity;
            HoldSpot mic = Child(root, "Microphone", new Vector3(112f, 0f, -70.6f)).gameObject.AddComponent<HoldSpot>()
                .SetupInEditor(2.5f, 2.6f, 3.6f, 0f, false, 2.6f, "ui.raid.call_mic", "");
            RaiderAI[] Men(params string[] ids) => ids.Select(id => AssetDatabase.LoadAssetAtPath<RaiderAI>("Assets/_Project/Prefabs/P_Raider_Company" + id + ".prefab")).ToArray();
            names.SetupCallInEditor(hide, mic, stand,
                Men("Shooter", "Brawler", "Shield", "Shooter", "Brawler", "Shooter", "Sapper", "Brawler", "Shooter", "Shield", "Shooter", "Brawler", "Shooter", "Shooter"),
                Men("Officer", "Shield", "Shooter"));
            BuildApcCall();
        }

        /// <summary>Броневик: модель с колёсами и картинки кнопок. Готовые числа в ассете не переписывает.</summary>
        private static void BuildApcCall()
        {
            const string icon = "Assets/_Project/Art/UI/Icons/Items/apc_call.png", calls = "Assets/_Project/Art/UI/Icons/Items/raid_calls.png", path = "Assets/_Project/Resources/" + ApcSettings.ResourcePath + ".asset";
            CompanyTruckMenu.BuildApc();
            PrototypeSceneBuilder.EventIcon(icon);
            PrototypeSceneBuilder.EventIcon(calls);
            var settings = AssetDatabase.LoadAssetAtPath<ApcSettings>(path);
            if (settings == null)
            {
                AssetDatabase.CreateAsset(settings = ScriptableObject.CreateInstance<ApcSettings>(), path);
            }
            settings.icon = AssetDatabase.LoadAssetAtPath<Sprite>(icon);
            settings.callsIcon = AssetDatabase.LoadAssetAtPath<Sprite>(calls);
            settings.apc = AssetDatabase.LoadAssetAtPath<GameObject>(CompanyTruckMenu.ApcPath);
            settings.doyle = AssetDatabase.LoadAssetAtPath<Visual.CharacterSkin>(DoyleLook);
            EditorUtility.SetDirty(settings);
        }
    }
}
