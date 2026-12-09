using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;

namespace DeadSignal
{
    /// <summary>
    /// Невидимая «фотостудия» далеко под картой: рендерит 3D-модели предметов в текстуры —
    /// иконки ячеек и вращающееся превью выбранного предмета (как осмотр в Resident Evil).
    /// </summary>
    internal sealed class ItemPreviewStage : MonoBehaviour
    {
        public const int StageLayer = 31;
        private static readonly Vector3 StageOrigin = new Vector3(0f, -600f, 0f);
        private static readonly Vector3 IconOffset = new Vector3(20f, 0f, 0f);

        private Camera previewCamera, iconCamera;
        private RenderTexture previewTexture;
        private Transform previewPivot, iconPivot;
        private GameObject previewModel;
        private Object previewSource;
        private float spin;
        private Vector3 previewBase;
        private Vector2 dragRotation;

        private readonly Dictionary<GameObject, RenderTexture> icons = new();
        private readonly Queue<GameObject> iconQueue = new();
        private GameObject iconModel;

        public RenderTexture PreviewTexture => previewTexture;

        public static ItemPreviewStage Create()
        {
            var go = new GameObject("Item Preview Stage");
            go.transform.position = StageOrigin;
            return go.AddComponent<ItemPreviewStage>();
        }

        private void Awake()
        {
            previewTexture = NewTexture(768);
            previewPivot = new GameObject("Preview Pivot").transform;
            previewPivot.SetParent(transform, false);
            previewCamera = NewCamera("Preview Camera", Vector3.zero, previewTexture);
            AddLights(Vector3.zero);

            iconPivot = new GameObject("Icon Pivot").transform;
            iconPivot.SetParent(transform, false);
            iconPivot.localPosition = IconOffset;
            iconCamera = NewCamera("Icon Camera", IconOffset, null);
            AddLights(IconOffset);
        }

        /// <summary>Иконка для образца предмета (рендерится в фоне за пару кадров).</summary>
        public Texture GetIcon(GameObject template)
        {
            if (template == null) return null;
            if (!icons.TryGetValue(template, out RenderTexture texture))
            {
                texture = NewTexture(160);
                icons[template] = texture;
                iconQueue.Enqueue(template);
            }
            return texture;
        }

        public void SetPreview(GameObject template, Vector3 rotation)
        {
            if (previewSource == template && previewModel != null) return;
            if (previewModel != null) Destroy(previewModel);
            previewSource = template;
            previewModel = template != null ? SpawnModel(template, previewPivot) : null;
            spin = 0f;
            dragRotation = Vector2.zero;
            previewBase = rotation;
            previewPivot.localRotation = Quaternion.Euler(rotation);
            previewCamera.enabled = previewModel != null;
        }

        public void Rotate(Vector2 delta) => dragRotation += delta;

        public void SetActive(bool active)
        {
            previewCamera.enabled = active && previewModel != null;
            if (!active) iconCamera.enabled = false;
            enabled = active;
        }

        private void LateUpdate()
        {
            if (OnDemandRendering.willCurrentFrameRender) UpdateIconCamera();
            if (previewModel == null) return;
            spin += Time.unscaledDeltaTime * 22f;
            previewPivot.localRotation = Quaternion.Euler(previewBase.x + dragRotation.y, previewBase.y + spin + dragRotation.x, previewBase.z);
        }

        private void UpdateIconCamera()
        {
            // Иконки: одна модель за кадр.
            if (iconModel != null)
            {
                Destroy(iconModel);
                iconModel = null;
                iconCamera.enabled = false;
            }
            while (iconQueue.Count > 0 && iconModel == null)
            {
                GameObject template = iconQueue.Dequeue();
                if (template == null || !icons.TryGetValue(template, out RenderTexture target)) continue;
                iconModel = SpawnModel(template, iconPivot);
                iconPivot.localRotation = Quaternion.Euler(-22f, 35f, 0f);
                iconCamera.targetTexture = target;
                iconCamera.enabled = true;
            }
        }

        private GameObject SpawnModel(GameObject template, Transform pivot)
        {
            GameObject model = Instantiate(template, pivot, false);
            model.transform.localPosition = Vector3.zero;
            model.transform.localRotation = Quaternion.identity;
            model.transform.localScale = Vector3.one;
            foreach (var behaviour in model.GetComponentsInChildren<MonoBehaviour>(true)) DestroyImmediate(behaviour);
            foreach (var collider in model.GetComponentsInChildren<Collider>(true)) DestroyImmediate(collider);
            foreach (var light in model.GetComponentsInChildren<Light>(true)) DestroyImmediate(light);
            foreach (var t in model.GetComponentsInChildren<Transform>(true)) t.gameObject.layer = StageLayer;
            model.SetActive(true);

            // Центруем и вписываем в куб ~1 м.
            Renderer[] renderers = model.GetComponentsInChildren<Renderer>(true);
            if (renderers.Length > 0)
            {
                Bounds bounds = renderers[0].bounds;
                foreach (Renderer r in renderers)
                {
                    bounds.Encapsulate(r.bounds);
                    r.shadowCastingMode = ShadowCastingMode.Off;
                }
                float size = Mathf.Max(bounds.size.x, bounds.size.y, bounds.size.z);
                float scale = size > 0.0001f ? 0.9f / size : 1f;
                model.transform.localScale = Vector3.one * scale;
                model.transform.localPosition = -pivot.InverseTransformVector(bounds.center - pivot.position) * scale;
            }
            return model;
        }

        private Camera NewCamera(string name, Vector3 localPosition, RenderTexture target)
        {
            var go = new GameObject(name);
            go.transform.SetParent(transform, false);
            go.transform.localPosition = localPosition + new Vector3(0f, 0f, -2.1f);
            var camera = go.AddComponent<Camera>();
            camera.clearFlags = CameraClearFlags.SolidColor;
            camera.backgroundColor = new Color(0f, 0f, 0f, 0f);
            camera.cullingMask = 1 << StageLayer;
            camera.fieldOfView = 28f;
            camera.nearClipPlane = 0.5f;
            camera.farClipPlane = 6f;
            camera.targetTexture = target;
            camera.enabled = false;
            var data = camera.GetUniversalAdditionalCameraData();
            data.renderPostProcessing = false;
            data.renderShadows = false;
            data.antialiasing = AntialiasingMode.SubpixelMorphologicalAntiAliasing;
            return camera;
        }

        private void AddLights(Vector3 localPosition)
        {
            AddLight(localPosition + new Vector3(-1.4f, 1.6f, -1.8f), new Color(1f, 0.92f, 0.8f), 3.2f);
            AddLight(localPosition + new Vector3(1.6f, 0.4f, 1.2f), new Color(0.55f, 0.7f, 1f), 2.2f);
            AddLight(localPosition + new Vector3(0.2f, -1.2f, -1.4f), new Color(0.9f, 0.85f, 0.8f), 0.8f);
        }

        private void AddLight(Vector3 localPosition, Color color, float intensity)
        {
            var go = new GameObject("Stage Light");
            go.transform.SetParent(transform, false);
            go.transform.localPosition = localPosition;
            var light = go.AddComponent<Light>();
            light.type = LightType.Point;
            light.color = color;
            light.intensity = intensity;
            light.range = 6f;
            light.shadows = LightShadows.None;
        }

        private static RenderTexture NewTexture(int size)
        {
            var texture = new RenderTexture(size, size, 24, RenderTextureFormat.ARGB32) { antiAliasing = 4, name = "Item Preview" };
            texture.Create();
            return texture;
        }

        private void OnDestroy()
        {
            if (previewTexture != null) previewTexture.Release();
            foreach (RenderTexture texture in icons.Values)
                if (texture != null) texture.Release();
        }
    }
}
