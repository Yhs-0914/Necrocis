using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.RenderGraphModule;
using UnityEngine.Rendering.RenderGraphModule.Util;
using UnityEngine.Rendering.Universal;

namespace Necrocis
{
    // Copy the world once for simultaneous ruptures, then lift a thin strip at each moving front.
    internal sealed class ParasiticBombRipple : ScriptableRenderPass
    {
        internal const float Duration = .17f;
        private static readonly List<ParasiticBombRupture> Active = new();
        private static readonly int SceneCopy = Shader.PropertyToID("_SceneCopy");
        private static readonly int PoseTexture = Shader.PropertyToID("_PoseTexture");
        private static readonly int PoseUv = Shader.PropertyToID("_PoseUV");
        private static readonly int Wave = Shader.PropertyToID("_Wave");
        private static readonly Plane[] CameraPlanes = new Plane[6];
        private static ParasiticBombRipple pass;
        private static Material material;
        private static readonly MaterialPropertyBlock Properties = new();

        private sealed class PassData
        {
            internal TextureHandle source;
        }

        internal static void Begin(ParasiticBombRupture burst)
        {
            if (Active.Count == 0)
                RenderPipelineManager.beginCameraRendering += Enqueue;
            Active.Add(burst);
        }

        internal static void End(ParasiticBombRupture burst)
        {
            if (Active.Remove(burst) && Active.Count == 0)
                RenderPipelineManager.beginCameraRendering -= Enqueue;
        }

        private static void Enqueue(ScriptableRenderContext context, Camera camera)
        {
            if (camera.cameraType != CameraType.Game || camera != DontStarveCamera.GetActiveCamera()
                || !camera.TryGetComponent<UniversalAdditionalCameraData>(out var cameraData))
                return;
            GeometryUtility.CalculateFrustumPlanes(camera, CameraPlanes);
            if (!Active.Exists(IsVisible)) return;

            if (material == null)
            {
                var shader = Resources.Load<Shader>("ItemEffects/ParasiticBombRipple");
                if (shader == null || !shader.isSupported) return;
                material = CoreUtils.CreateEngineMaterial(shader);
            }
            pass ??= new ParasiticBombRipple {
                renderPassEvent = RenderPassEvent.AfterRenderingTransparents,
                requiresIntermediateTexture = true
            };
            cameraData.scriptableRenderer.EnqueuePass(pass);
        }

        private static bool IsVisible(ParasiticBombRupture burst) =>
            GeometryUtility.TestPlanesAABB(CameraPlanes, burst.Bounds);

        public override void RecordRenderGraph(RenderGraph graph, ContextContainer frameData)
        {
            var resources = frameData.Get<UniversalResourceData>();
            var color = resources.activeColorTexture;
            var desc = graph.GetTextureDesc(color);
            desc.name = "Parasitic bomb scene copy";
            desc.clearBuffer = false;
            desc.msaaSamples = MSAASamples.None;
            var snapshot = graph.CreateTexture(desc);
            graph.AddBlitPass(color, snapshot, Vector2.one, Vector2.zero, passName: "Parasitic bomb scene copy");
            using var builder = graph.AddRasterRenderPass<PassData>("Parasitic bomb ground displacement", out var data);
            data.source = snapshot;
            builder.UseTexture(snapshot);
            builder.SetRenderAttachment(color, 0, AccessFlags.ReadWrite);
            builder.SetRenderFunc(static (PassData data, RasterGraphContext context) =>
            {
                Properties.SetTexture(SceneCopy, (RTHandle)data.source);
                foreach (var burst in Active)
                {
                    float age = burst.Age;
                    float t = Mathf.Clamp01(age / .12f);
                    float front = Mathf.Lerp(7f / 205f, 1f, 1f - Mathf.Pow(1f - t, 1.65f));
                    float lift = 1f - Mathf.InverseLerp(.055f, Duration, age);
                    float opacity = .85f * (1f - Mathf.InverseLerp(.11f, Duration, age));
                    Properties.SetVector(Wave, new Vector4(burst.Radius, front, lift, opacity));
                    var pose = burst.Pose;
                    var texture = pose.texture;
                    var pivotInAtlas = pose.rect.position + pose.pivot;
                    var pixelsPerRadius = pose.pixelsPerUnit * burst.Radius / burst.transform.lossyScale.x;
                    Properties.SetTexture(PoseTexture, texture);
                    Properties.SetVector(PoseUv, new Vector4(pixelsPerRadius / texture.width,
                        pixelsPerRadius * ParasiticBombRupture.GroundAspect / texture.height,
                        pivotInAtlas.x / texture.width, pivotInAtlas.y / texture.height));
                    // Rotation maps the local XY quad to the same ground plane as the animation.
                    var plane = Matrix4x4.TRS(burst.transform.position, burst.transform.rotation, Vector3.one);
                    context.cmd.DrawProcedural(plane, material, 0, MeshTopology.Triangles, 6, 1, Properties);
                }
            });
        }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void Reset()
        {
            RenderPipelineManager.beginCameraRendering -= Enqueue;
            Active.Clear();
            CoreUtils.Destroy(material);
            material = null;
            pass = null;
        }
    }
}
