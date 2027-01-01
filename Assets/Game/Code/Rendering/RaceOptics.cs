using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;

namespace F1Game.Rendering
{
    // The race world owns the capture and releases it on teardown.
    public sealed class RaceOptics : MonoBehaviour
    {
        internal static RaceOptics Active { get; private set; }
        internal static Camera View { get; set; }
        internal MeshRenderer Road { get; private set; }
        internal float Wetness { get; private set; }
        internal float Clouds { get; private set; }
        internal bool Night { get; private set; }
        internal RenderTexture Planar { get; private set; }
        internal Vector4 PlaneEquation { get; private set; }
        internal Matrix4x4 MirrorVP { get; private set; }
        MeshCollider surface;
        Camera mirror;
        RenderTexture target;
        bool rendering, failed;
        bool showStatus, wetPass;
        int lastPass = -10;
        float nextReport;
        string report = "";

        internal void RecordLightingPass(bool wet)
        {
            lastPass = Time.frameCount;
            wetPass = wet;
        }

        // Report actual pass submission, separately from configured quality.
        // No per-frame strings or UI objects when the overlay is hidden.
        void Update()
        {
            if (Input.GetKeyDown(KeyCode.F6))
            {
                showStatus = !showStatus;
                nextReport = 0;
            }
            if (!showStatus || Time.unscaledTime < nextReport || !View) return;
            nextReport = Time.unscaledTime + .4f;
            int tier = GraphicsPresetService.Tier;
            bool submitted = Time.frameCount - lastPass <= 2;
            var cameraData = View.GetComponent<UniversalAdditionalCameraData>();
            bool post = cameraData && cameraData.renderPostProcessing;
            bool pbr = Road && Road.sharedMaterial && Road.sharedMaterial.IsKeywordEnabled("_NORMALMAP");
            string lighting = tier == 0 ? "off (Low)" : submitted ? "running" : "missing";
            string pipeline = ShaderCompat.UrpActive ? "URP" : "Built-in";
            string reflections = Wetness <= .01f ? "dry" : !submitted || !wetPass ? "probe only" :
                Planar ? "screen + planar" : "screen";
            report = $"{pipeline}   /   {View.pixelWidth} x {View.pixelHeight}   /   {QualitySettings.names[QualitySettings.GetQualityLevel()]}\n" +
                $"Post FX {(post ? "on" : "off")}    |    Lighting {lighting}    |    Road normals {(pbr ? "on" : "off")}\n" +
                $"Surface water {Wetness:P0}    |    Reflections {reflections}";
        }

        void OnGUI()
        {
            if (showStatus && Active == this && !string.IsNullOrEmpty(report))
                GUI.Box(new Rect((Screen.width - 412f) * .5f, Screen.height * .23f, 412, 68), report);
        }

        // Reuse a small set of pixel lights at real fixture positions. Reassign
        // only outlying lamps as the view moves past them around the circuit.
        List<Vector3> heads;
        Light[] fixtures;
        Vector3 lastEye;
        bool placed;

        public void SetFloodlights(List<Vector3> positions)
        {
            if (positions.Count == 0) return;
            heads = positions;
            fixtures = new Light[Mathf.Min(positions.Count, GraphicsPresetService.Tier >= 2 ? 6 : 3)];
            for (int i = 0; i < fixtures.Length; i++)
            {
                var go = new GameObject("Circuit floodlight");
                go.transform.SetParent(transform, false);
                var lamp = fixtures[i] = go.AddComponent<Light>();
                lamp.enabled = false;
                lamp.type = LightType.Point;
                lamp.shadows = LightShadows.None;
                lamp.range = 58;
                lamp.color = new Color(.98f, .96f, .91f);
                lamp.intensity = Night ? 205f : 84f;
            }
        }

        int CompareDistance(Vector3 a, Vector3 b)
        {
            return (a - lastEye).sqrMagnitude.CompareTo((b - lastEye).sqrMagnitude);
        }

        void LateUpdate()
        {
            if (fixtures == null || !View || Active != this) return;
            Vector3 eye = View.transform.position;
            if (placed && (eye - lastEye).sqrMagnitude < 100f) return;
            lastEye = eye;
            placed = true;
            heads.Sort(CompareDistance);
            for (int i = 0; i < fixtures.Length; i++)
            {
                fixtures[i].transform.position = heads[i];
                fixtures[i].enabled = (heads[i] - eye).sqrMagnitude < 175f * 175f;
            }
        }

        public void Initialize(MeshCollider asphalt, bool night)
        {
            surface = asphalt;
            Road = surface ? surface.GetComponent<MeshRenderer>() : null;
            Night = night;
        }

        public void SetWeather(float water, float coverage, bool immediate)
        {
            Wetness = Mathf.Clamp01(water);
            Clouds = immediate ? coverage : Mathf.MoveTowards(Clouds, coverage, Time.deltaTime * .035f);
        }

        void OnEnable()
        {
            Active = this;
            RenderPipelineManager.beginCameraRendering += BeforeCamera;
        }

        void OnDisable()
        {
            RenderPipelineManager.beginCameraRendering -= BeforeCamera;
            if (Active == this) Active = null;
            if (mirror) Destroy(mirror.gameObject);
            ReleaseTarget();
        }

        void ReleaseTarget()
        {
            Planar = null;
            if (!target) return;
            if (mirror) mirror.targetTexture = null;
            target.Release();
            Destroy(target);
            target = null;
        }

        // Reflect in a local plane so crests and downhill sections work.
        public static Matrix4x4 Reflection(Vector3 unitNormal, Vector3 point)
        {
            var result = Matrix4x4.identity;
            float offset = Vector3.Dot(unitNormal, point);
            for (int i = 0; i < 3; i++)
            {
                for (int j = 0; j < 3; j++)
                    result[i, j] -= 2f * unitNormal[i] * unitNormal[j];
                result[i, 3] = 2f * unitNormal[i] * offset;
            }
            return result;
        }

        void BeforeCamera(ScriptableRenderContext context, Camera source)
        {
            if (Active != this || source != View || rendering || failed) return;
            Planar = null;
            if (GraphicsPresetService.Tier < 3 || Wetness < .12f || !surface ||
                !ShaderCompat.UrpActive || source.orthographic || source.stereoEnabled ||
                !SystemInfo.supports3DTextures || !SystemInfo.SupportsRenderTextureFormat(RenderTextureFormat.ARGBHalf))
            {
                if (target) ReleaseTarget();
                return;
            }

            Vector3 eye = source.transform.position;
            if (!surface.Raycast(new Ray(eye, Vector3.down), out var hit, 24f) ||
                hit.distance < .12f || hit.normal.y < .8f) return;

            bool invert = GL.invertCulling;
            rendering = true;
            try
            {
                if (!mirror)
                {
                    var go = new GameObject("Wet road reflection") { hideFlags = HideFlags.HideAndDontSave };
                    mirror = go.AddComponent<Camera>();
                    mirror.enabled = false;
                    var data = mirror.GetUniversalAdditionalCameraData();
                    data.renderShadows = false;
                    data.renderPostProcessing = false;
                    data.requiresColorOption = CameraOverrideOption.Off;
                    data.requiresDepthOption = CameraOverrideOption.Off;
                }
                int width = Mathf.Clamp(source.pixelWidth / 2, 64, 960);
                int height = Mathf.Clamp(Mathf.RoundToInt(width / source.aspect), 32, 960);
                if (!target || target.width != width || target.height != height)
                {
                    ReleaseTarget();
                    target = new RenderTexture(width, height, 24, RenderTextureFormat.DefaultHDR)
                    {
                        name = "Wet asphalt", filterMode = FilterMode.Bilinear,
                        wrapMode = TextureWrapMode.Clamp, hideFlags = HideFlags.DontSave
                    };
                    if (!target.Create()) throw new System.InvalidOperationException("Reflection target unavailable");
                }

                mirror.CopyFrom(source);
                mirror.enabled = false;
                mirror.allowMSAA = false;
                mirror.useOcclusionCulling = false;
                mirror.targetTexture = target;
                mirror.rect = new Rect(0, 0, 1, 1);
                mirror.farClipPlane = Mathf.Min(source.farClipPlane, 140f);
                mirror.aspect = source.aspect;
                mirror.ResetProjectionMatrix();
                var reflect = Reflection(hit.normal, hit.point);
                mirror.transform.SetPositionAndRotation(reflect.MultiplyPoint3x4(eye),
                    Quaternion.LookRotation(reflect.MultiplyVector(source.transform.forward),
                        reflect.MultiplyVector(source.transform.up)));
                var view = source.worldToCameraMatrix * reflect;
                mirror.worldToCameraMatrix = view;
                var n = view.MultiplyVector(hit.normal).normalized;
                var origin = view.MultiplyPoint3x4(hit.point + hit.normal * .025f);
                mirror.projectionMatrix = mirror.CalculateObliqueMatrix(
                    new Vector4(n.x, n.y, n.z, -Vector3.Dot(n, origin)));
                GL.invertCulling = !invert;
                // URP 14's single-camera entry point does not re-enter the render callbacks.
#pragma warning disable CS0618
                UniversalRenderPipeline.RenderSingleCamera(context, mirror);
#pragma warning restore CS0618
                PlaneEquation = new Vector4(hit.normal.x, hit.normal.y, hit.normal.z, -Vector3.Dot(hit.normal, hit.point));
                MirrorVP = GL.GetGPUProjectionMatrix(mirror.projectionMatrix, true) * view;
                Planar = target;
            }
            catch (System.Exception e)
            {
                failed = true;
                ReleaseTarget();
                Debug.LogWarning("[Race optics] Planar capture disabled for this session: " + e.Message);
            }
            finally
            {
                GL.invertCulling = invert;
                rendering = false;
            }
        }
    }
}
