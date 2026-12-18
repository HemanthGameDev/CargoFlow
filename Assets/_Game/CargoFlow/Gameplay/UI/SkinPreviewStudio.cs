using System.Collections.Generic;
using CargoFlow.Gameplay.Economy;
using UnityEngine;
using UnityEngine.Rendering.Universal;

namespace CargoFlow.Gameplay.UI
{
    /// <summary>
    /// The CARGO SHOP's 3D previews: a little photo studio far below the scene holds an instance of the real parcel
    /// model already present in the loaded level or Home scene (the owner's art is never changed). It photographs
    /// each skin into a tile texture and a larger live preview. The selected skin keeps turning; the others are taken
    /// once. Built only in Play Mode. Everything it made is released when the shop closes.
    /// </summary>
    public sealed class SkinPreviewStudio : MonoBehaviour
    {
        public const int TextureSize = 256;
        public const int HeroTextureSize = 768;
        private const string ParcelModel = "PF_CF_Parcel";
        private static readonly Vector3 Origin = new Vector3(0f, -600f, 0f);

        private readonly Dictionary<string, RenderTexture> _textures = new Dictionary<string, RenderTexture>();
        private Camera _camera;
        private Transform _model, _turntable;
        private string _live;
        private RenderTexture _liveTexture;
        private float _angle = 35f;

        /// <summary>The selected skin shown in the live preview, or null.</summary>
        public string Live => _live;
        public Texture LiveTexture => _liveTexture;

        /// <summary>Sets up the studio from the real parcel model in the loaded level or Home scene.</summary>
        public static SkinPreviewStudio Create()
        {
            if (!Application.isPlaying) return null;
            Transform source = FindParcelModel();
            if (source == null)
            {
                Debug.LogWarning("[Cargo Flow] Shop preview needs PF_CF_Parcel or the Home scene's ParcelTemplate.");
                return null;
            }

            var root = new GameObject("CF_SkinPreviewStudio");
            root.transform.position = Origin;
            var studio = root.AddComponent<SkinPreviewStudio>();
            studio.Build(source);
            if (studio._camera == null)
            {
                Destroy(root);
                return null;
            }
            return studio;
        }

        // The shop opens rarely, so one search of the loaded scenes (inactive templates included) is fine here.
        private static Transform FindParcelModel()
        {
            foreach (Transform t in Resources.FindObjectsOfTypeAll<Transform>())
            {
                if ((t.name != ParcelModel && t.name != "ParcelTemplate") || !t.gameObject.scene.IsValid()) continue;
                if (t.GetComponentInChildren<Renderer>(true) != null) return t;
            }
            return null;
        }

        private void Build(Transform source)
        {
            _turntable = new GameObject("Turntable").transform;
            _turntable.SetParent(transform, false);

            GameObject copy = Instantiate(source.gameObject, _turntable, false);
            copy.name = "PreviewParcel";
            copy.SetActive(true);
            // a still model: no scripts, no type tags (the shop shows the cardboard), no colliders
            foreach (var tag in copy.GetComponentsInChildren<PackageTag>(true))
                if (tag != null && tag.gameObject != copy) DestroyImmediate(tag.gameObject); // gone before the first photo
            foreach (var behaviour in copy.GetComponentsInChildren<MonoBehaviour>(true))
            {
                behaviour.enabled = false;
                Destroy(behaviour);
            }
            foreach (var collider in copy.GetComponentsInChildren<Collider>(true)) Destroy(collider);
            _model = copy.transform;
            _model.localPosition = Vector3.zero;
            _model.localRotation = Quaternion.identity;
            _model.localScale = source.lossyScale;
            foreach (Transform t in copy.GetComponentsInChildren<Transform>(true)) t.gameObject.SetActive(true);

            // centre the box on the turntable
            Bounds bounds = WorldBounds(_model);
            _model.position += _turntable.position - bounds.center;
            float size = Mathf.Max(0.01f, bounds.extents.magnitude);

            // a soft key light that only reaches the studio
            var key = new GameObject("Key").AddComponent<Light>();
            key.transform.SetParent(transform, false);
            key.type = LightType.Point;
            key.range = size * 12f;
            key.intensity = 2.2f;
            key.color = new Color(1f, 0.95f, 0.86f);
            key.transform.localPosition = new Vector3(-size * 2.2f, size * 3f, -size * 3f);

            _camera = new GameObject("Camera").AddComponent<Camera>();
            _camera.transform.SetParent(transform, false);
            _camera.enabled = false; // photographs on demand only
            _camera.clearFlags = CameraClearFlags.SolidColor;
            _camera.backgroundColor = new Color(0f, 0f, 0f, 0f); // the tile's own colour shows round the box
            _camera.fieldOfView = 26f;
            _camera.nearClipPlane = size * 0.2f;
            _camera.farClipPlane = size * 20f;
            float distance = size / Mathf.Tan(_camera.fieldOfView * 0.5f * Mathf.Deg2Rad) * 1.05f;
            _camera.transform.position = _turntable.position + Quaternion.Euler(24f, 0f, 0f) * new Vector3(0f, 0f, -distance);
            _camera.transform.LookAt(_turntable.position);
            var data = _camera.GetUniversalAdditionalCameraData();
            data.renderPostProcessing = false;
            data.renderShadows = false;
            data.antialiasing = AntialiasingMode.None;
        }

        private static Bounds WorldBounds(Transform root)
        {
            Renderer[] renderers = root.GetComponentsInChildren<Renderer>(true);
            var bounds = new Bounds(root.position, Vector3.zero);
            for (int i = 0; i < renderers.Length; i++)
            {
                if (i == 0) bounds = renderers[i].bounds;
                else bounds.Encapsulate(renderers[i].bounds);
            }
            return bounds;
        }

        /// <summary>The tile picture for a skin (taken on first ask).</summary>
        public Texture TextureOf(CargoSkin skin, int size = TextureSize)
        {
            if (skin == null) return null;
            string key = skin.Id + "_" + size;
            if (!_textures.TryGetValue(key, out RenderTexture texture))
            {
                texture = new RenderTexture(size, size, 16, RenderTextureFormat.ARGB32) { name = "CF_SkinPreview_" + key, antiAliasing = 2 };
                texture.Create();
                _textures[key] = texture;
                Photograph(skin, texture);
            }
            return texture;
        }

        /// <summary>Sets the featured skin whose large preview keeps turning.</summary>
        public void SetLive(string skinId)
        {
            _live = skinId;
            _liveTexture = TextureOf(CargoSkins.Find(skinId), HeroTextureSize) as RenderTexture;
        }

        private void LateUpdate()
        {
            if (_live == null || _liveTexture == null) return;
            if (!Feel.FeelSettings.ReducedMotion) _angle += 40f * Time.unscaledDeltaTime;
            Photograph(CargoSkins.Find(_live), _liveTexture);
        }

        private void Photograph(CargoSkin skin, RenderTexture texture)
        {
            if (_camera == null || skin == null) return;
            _turntable.localRotation = Quaternion.Euler(0f, _angle, 0f);
            SkinPainter.PaintParcel(_model, skin);
            _camera.targetTexture = texture;
            _camera.Render();
            _camera.targetTexture = null;
        }

        private void OnDestroy()
        {
            foreach (RenderTexture texture in _textures.Values)
            {
                if (texture == null) continue;
                texture.Release();
                Destroy(texture);
            }
            _textures.Clear();
        }
    }
}
