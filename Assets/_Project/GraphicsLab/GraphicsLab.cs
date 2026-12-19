using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;

namespace SurvivalLife.Lab
{
    [Unity.Scripting.LifecycleManagement.AutoStaticsCleanup]
    public sealed partial class GraphicsLab : MonoBehaviour
    {
        public Camera lens;
        public Transform pivot;
        public Renderer[] body;
        public Material studio, toon;
        public UniversalRenderPipelineAsset forward;
        public Light key;
        public enum View { Full, Face, Raid }
        public enum Detail { Low, High, Ultra }
        public Detail initial = Detail.Ultra;
        public RuntimeAnimatorController locomotion;
        [Range(1.6f,6f)] public float raidHeight = 2f;
        private Animator hero;
        private float speed;
        private bool wide;

        public void SetSpeed(float normalized)
        {
            speed = Mathf.Clamp01(normalized);
        }

        private static RenderPipelineAsset beforeGame;
        private RenderPipelineAsset previous;
        private UniversalRenderPipelineAsset pipeline;
        private bool compare, spin, dragging, hide, fullTexture;
        private MaterialPropertyBlock textureOverride;
        private float yaw, lastX;
        private View view;
        private Detail detail;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterAssembliesLoaded)]
        private static void RememberPipeline() => beforeGame = QualitySettings.renderPipeline;

        void OnEnable()
        {
            previous = QualitySettings.renderPipeline;
            pipeline = Instantiate(forward);
            SetDetail(initial);
            QualitySettings.renderPipeline = pipeline;
            hero = pivot.GetComponentInChildren<Animator>();
            if (hero && locomotion)
            {
                hero.applyRootMotion = false;
                hero.runtimeAnimatorController = locomotion;
            }
            Frame(View.Full);
            ShowToon(false);
        }

        void OnApplicationQuit() => previous = beforeGame;

        void OnDisable()
        {
            if (pipeline && QualitySettings.renderPipeline == pipeline)
                QualitySettings.renderPipeline = previous;
            if (pipeline) Destroy(pipeline);
        }

        public void SetDetail(Detail level)
        {
            detail = level;
            bool low = level == Detail.Low;
            pipeline.renderScale = low ? .8f : level == Detail.High ? 1f : 2f;
            pipeline.msaaSampleCount = low ? 1 : 4;
            pipeline.shadowDistance = low ? 0f : 48f;
            key.shadows = low ? LightShadows.None : LightShadows.Soft;
        }

        public void ShowToon(bool on)
        {
            compare = on;
            foreach (var r in body)
            {
                var slots = r.sharedMaterials;
                for (int i = 0; i < slots.Length; i++) slots[i] = on ? toon : studio;
                r.sharedMaterials = slots;
            }
            UseTexture(!on);
        }

        // Isolate texture resolution from the lighting model without editing either material.
        public void UseTexture(bool full)
        {
            fullTexture = full;
            textureOverride ??= new MaterialPropertyBlock();
            textureOverride.SetTexture("_BaseMap", (full ? studio : toon).GetTexture("_BaseMap"));
            foreach (var r in body) r.SetPropertyBlock(textureOverride);
        }

        public void Frame(View mode)
        {
            view = mode;
            // Humanoid retargeting faces +Z. The raw FBX bind pose faces -Z.
            yaw = mode == View.Raid ? 45f : 0f;
            pivot.localRotation = Quaternion.Euler(0,yaw,0);
            float tilt = mode == View.Raid ? 35f : mode == View.Face ? 3f : 8f;
            lens.transform.rotation = Quaternion.Euler(tilt,180,0);
            float h = mode == View.Face ? 3.42f : mode == View.Raid ? 1.1f : 1.88f;
            lens.transform.position = Vector3.up * h - lens.transform.forward * 24;
            SizeLens();
        }

        void SizeLens()
        {
            // Studio model height is 4. Raid view compares sizes at a fixed camera distance.
            pivot.localScale = Vector3.one * (view == View.Raid ? raidHeight * .25f : 1f);
            float size = view == View.Face ? .94f : view == View.Raid ? (wide ? 9f : 4.6f) : 2.42f;
            lens.orthographicSize = size * Mathf.Max(1f, .7f / lens.aspect);
        }

        float Bar => Mathf.Clamp(Screen.width / 16f, 38, 64);

        void Update()
        {
            SizeLens();
            var k = Keyboard.current;
            if (k != null)
            {
                if (k.hKey.wasPressedThisFrame) hide = !hide;
                if (k.spaceKey.wasPressedThisFrame) ShowToon(!compare);
                if (k.digit1Key.wasPressedThisFrame) Frame(View.Full);
                if (k.digit2Key.wasPressedThisFrame) Frame(View.Face);
                if (k.digit3Key.wasPressedThisFrame) Frame(View.Raid);
                if (k.digit4Key.wasPressedThisFrame) SetSpeed(0);
                if (k.digit5Key.wasPressedThisFrame) SetSpeed(.5f);
                if (k.digit6Key.wasPressedThisFrame) SetSpeed(1);
            }
            if (hero && locomotion) hero.SetFloat("Speed",speed,.12f,Time.deltaTime);
            var p = Pointer.current;
            if (p != null)
            {
                var pos = p.position.ReadValue();
                if (p.press.wasPressedThisFrame)
                {
                    dragging = hide || (pos.y > Bar && pos.y < Screen.height - Bar);
                    lastX = pos.x;
                }
                if (!p.press.isPressed) dragging = false;
                if (dragging)
                {
                    yaw += (pos.x - lastX) * 360f / Screen.width;
                    lastX = pos.x;
                    spin = false;
                }
            }
            if (spin) yaw += 22f * Time.unscaledDeltaTime;
            pivot.localRotation = Quaternion.Euler(0,yaw,0);
        }

        void OnGUI()
        {
            if (hide) return;
            float w = Mathf.Min(Screen.width, 920);
            var style = new GUIStyle(GUI.skin.button) { fontSize = Mathf.Clamp((int)(w/56),10,16) };
            bool Button(int col, string label, bool active)
            {
                GUI.backgroundColor = active ? new Color(.32f,.84f,.78f) : new Color(.28f,.33f,.4f);
                return GUI.Button(new Rect((Screen.width-w)/2 + col*w/7 + 2, Screen.height-Bar+3,
                    w/7-4, Bar-8),label,style);
            }
            Color old = GUI.backgroundColor;
            float cell = Mathf.Min(124f,Screen.width / (view == View.Raid ? 7f : 3f));
            float left = (Screen.width - cell * (view == View.Raid ? 7 : 3)) * .5f;
            bool Top(int index, string label, bool selected)
            {
                GUI.backgroundColor = selected ? new Color(.32f,.84f,.78f) : new Color(.28f,.33f,.4f);
                return GUI.Button(new Rect(left+index*cell+2,4,cell-4,Bar-10),label,style);
            }
            if (Top(0,"Покой",speed==0)) SetSpeed(0);
            if (Top(1,"Шаг",speed==.5f)) SetSpeed(.5f);
            if (Top(2,"Бег",speed==1)) SetSpeed(1);
            if (view == View.Raid)
            {
                if (Top(3,"−",false)) raidHeight = Mathf.Max(1.6f,raidHeight-.2f);
                if (Top(4,raidHeight.ToString("0.0")+" м",false)) raidHeight = 2;
                if (Top(5,"+",false)) raidHeight = Mathf.Min(6,raidHeight+.2f);
                if (Top(6,wide ? "Общий" : "Ближе",wide)) wide = !wide;
            }
            if (Button(0,"Рост",view==View.Full)) Frame(View.Full);
            if (Button(1,"Лицо",view==View.Face)) Frame(View.Face);
            if (Button(2,"Рейд",view==View.Raid)) Frame(View.Raid);
            if (Button(3,compare ? "Toon" : "Studio",!compare)) ShowToon(!compare);
            if (Button(4,fullTexture ? "2K" : "1K",fullTexture)) UseTexture(!fullTexture);
            if (Button(5,detail.ToString(),detail==Detail.Ultra)) SetDetail((Detail)(((int)detail+1)%3));
            if (Button(6,spin ? "Стоп" : "Обзор",spin)) spin = !spin;
            GUI.backgroundColor = old;
        }
    }
}
