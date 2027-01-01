using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;

namespace F1Game.Rendering
{
    public sealed class RaceLightingFeature : ScriptableRendererFeature
    {
        public Shader lightingShader;
        LightingPass pass;

        public override void Create()
        {
            pass?.Dispose();
            pass = lightingShader && lightingShader.isSupported && SystemInfo.supports3DTextures &&
                SystemInfo.SupportsRenderTextureFormat(RenderTextureFormat.ARGBHalf)
                ? new LightingPass(lightingShader) : null;
            if (pass == null)
                Debug.LogWarning("[Apex] Race lighting unavailable. Check RaceLighting.shader, HDR and 3D texture support.");
        }

        public override void AddRenderPasses(ScriptableRenderer renderer, ref RenderingData data)
        {
            if (pass == null || GraphicsPresetService.Tier < 1 || !RaceOptics.Active ||
                data.cameraData.camera != RaceOptics.View || data.cameraData.camera.stereoEnabled ||
                data.cameraData.renderType != CameraRenderType.Base) return;

            renderer.EnqueuePass(pass);
        }

        protected override void Dispose(bool disposing)
        {
            pass?.Dispose();
            pass = null;
        }

        sealed class LightingPass : ScriptableRenderPass
        {
            readonly Material material;
            readonly Texture3D noise;
            RTHandle source, lighting, road;

            public LightingPass(Shader shader)
            {
                renderPassEvent = RenderPassEvent.AfterRenderingSkybox + 1;
                ConfigureInput(ScriptableRenderPassInput.Depth);
                material = CoreUtils.CreateEngineMaterial(shader);
                // Periodic filtered noise, independent of the gameplay RNG.
                const int size = 32;
                var bytes = new byte[size * size * size];
                new System.Random(5681).NextBytes(bytes);
                noise = new Texture3D(size, size, size, TextureFormat.R8, false)
                {
                    name = "Cloud density", filterMode = FilterMode.Bilinear,
                    wrapMode = TextureWrapMode.Repeat, hideFlags = HideFlags.HideAndDontSave
                };
                noise.SetPixelData(bytes, 0);
                noise.Apply(false, true);
                material.SetTexture("_CloudNoise", noise);
            }

            public override void OnCameraSetup(CommandBuffer cmd, ref RenderingData data)
            {
                var desc = data.cameraData.cameraTargetDescriptor;
                desc.depthBufferBits = 0;
                desc.msaaSamples = 1;
                desc.bindMS = false;
                RenderingUtils.ReAllocateIfNeeded(ref source, desc, FilterMode.Bilinear,
                    TextureWrapMode.Clamp, name: "_RaceOpaque");
                int divisor = GraphicsPresetService.Tier == 1 ? 3 : 2;
                desc.width = Mathf.Max(1, desc.width / divisor);
                desc.height = Mathf.Max(1, desc.height / divisor);
                desc.colorFormat = RenderTextureFormat.ARGBHalf;
                RenderingUtils.ReAllocateIfNeeded(ref lighting, desc, FilterMode.Bilinear,
                    TextureWrapMode.Clamp, name: "_RaceLight");
                if (GraphicsPresetService.Tier >= 2 && RaceOptics.Active.Wetness > .01f)
                    RenderingUtils.ReAllocateIfNeeded(ref road, desc, FilterMode.Point,
                        TextureWrapMode.Clamp, name: "_RaceRoad");
            }

            public override void Execute(ScriptableRenderContext context, ref RenderingData data)
            {
                var state = RaceOptics.Active;
                if (!state) return;
                var target = data.cameraData.renderer.cameraColorTargetHandle;
                bool wet = GraphicsPresetService.Tier >= 2 && state.Wetness > .01f && state.Road && road != null;
                var cmd = CommandBufferPool.Get("Race lighting");
                try
                {
                    material.SetVector("_RaceWeather", new Vector4(wet ? state.Wetness : 0f,
                        state.Clouds, state.Night ? 1f : 0f, GraphicsPresetService.Tier));
                    material.SetVector("_RacePlane", state.PlaneEquation);
                    material.SetMatrix("_MirrorVP", state.MirrorVP);
                    material.SetFloat("_HasMirror", state.Planar ? 1f : 0f);
                    material.SetTexture("_RoadMirror", state.Planar ? (Texture)state.Planar : Texture2D.blackTexture);
                    material.SetVector("_LightSize", new Vector4(lighting.rt.width, lighting.rt.height,
                        1f / lighting.rt.width, 1f / lighting.rt.height));
                    Blitter.BlitCameraTexture(cmd, target, source);
                    if (wet)
                    {
                        CoreUtils.SetRenderTarget(cmd, road, ClearFlag.Color, Color.clear);
                        cmd.DrawRenderer(state.Road, material, 0, 0);
                        material.SetTexture("_RoadData", road.rt);
                    }
                    else material.SetTexture("_RoadData", Texture2D.blackTexture);

                    Blitter.BlitCameraTexture(cmd, source, lighting, material, 1);
                    material.SetTexture("_LightingDelta", lighting.rt);
                    Blitter.BlitCameraTexture(cmd, source, target, material, 2);
                    context.ExecuteCommandBuffer(cmd);
                    state.RecordLightingPass(wet);
                }
                finally { CommandBufferPool.Release(cmd); }
            }

            public void Dispose()
            {
                source?.Release();
                lighting?.Release();
                road?.Release();
                CoreUtils.Destroy(noise);
                CoreUtils.Destroy(material);
            }
        }
    }
}
