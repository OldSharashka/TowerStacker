using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;

namespace Tower.Unity.View
{
    public sealed class BuildingScoreOutlineFeature : ScriptableRendererFeature
    {
        [SerializeField] private Shader outlineShader;

        internal readonly struct Target
        {
            internal readonly MeshFilter Filter;
            internal readonly Vector4 Selection;

            internal Target(MeshFilter filter, Vector4 selection)
            {
                Filter = filter;
                Selection = selection;
            }
        }

        private readonly struct GlowState
        {
            internal readonly IReadOnlyList<Target> Targets;
            internal readonly IReadOnlyList<Mesh> Halos;
            internal readonly Transform Planet;
            internal readonly float Radius;

            internal GlowState(IReadOnlyList<Target> targets, IReadOnlyList<Mesh> halos, Transform planet, float radius)
            {
                Targets = targets;
                Halos = halos;
                Planet = planet;
                Radius = radius;
            }
        }

        private static readonly Dictionary<Camera, GlowState> VisibleTargets = new Dictionary<Camera, GlowState>();
        private GlowPass _pass;

        internal static void SetTargets(Camera camera, IReadOnlyList<Target> targets, IReadOnlyList<Mesh> halos,
            Transform planet, float radius)
        {
            if (!camera) return;
            if (targets.Count > 0) VisibleTargets[camera] = new GlowState(targets, halos, planet, radius);
            else VisibleTargets.Remove(camera);
        }

        internal static void ClearTargets(Camera camera)
        {
            if (!ReferenceEquals(camera, null)) VisibleTargets.Remove(camera);
        }

        public override void Create()
        {
            _pass?.Dispose();
            _pass = outlineShader ? new GlowPass(outlineShader) : null;
        }

        public override void AddRenderPasses(ScriptableRenderer renderer, ref RenderingData renderingData)
        {
            if (_pass != null && renderingData.cameraData.requiresDepthTexture &&
                VisibleTargets.ContainsKey(renderingData.cameraData.camera))
                renderer.EnqueuePass(_pass);
        }

        protected override void Dispose(bool disposing) => _pass?.Dispose();

        private sealed class GlowPass : ScriptableRenderPass
        {
            private static readonly int SelectionId = Shader.PropertyToID("_ScoreOutlineSelection");
            private static readonly int RadiusId = Shader.PropertyToID("_ScorePlanetRadius");
            private static readonly int ScreenParamsId = Shader.PropertyToID("_ScoreGlowScreen");
            private static readonly Vector4 FullTexture = new Vector4(1f, 1f, 0f, 0f);

            private readonly Material _material;
            private readonly MaterialPropertyBlock _properties = new MaterialPropertyBlock();
            private RTHandle _mask;

            internal GlowPass(Shader shader)
            {
                _material = CoreUtils.CreateEngineMaterial(shader);
                profilingSampler = new ProfilingSampler("Building Score Uplight");
                renderPassEvent = RenderPassEvent.AfterRenderingTransparents + 1;
                // Use the depth the ocean camera already requests before transparent rendering.
                // A late depth input here would move URP's copy past the ocean pass.
            }

            public override void OnCameraSetup(CommandBuffer cmd, ref RenderingData renderingData)
            {
                var descriptor = renderingData.cameraData.cameraTargetDescriptor;
                descriptor.depthBufferBits = 0;
                descriptor.graphicsFormat = UnityEngine.Experimental.Rendering.GraphicsFormat.R8_UNorm;
                descriptor.msaaSamples = 1;
                descriptor.bindMS = false;
                RenderingUtils.ReAllocateIfNeeded(ref _mask, descriptor, FilterMode.Point,
                    TextureWrapMode.Clamp, name: "_BuildingScoreUplightMask");
            }

            public override void Execute(ScriptableRenderContext context, ref RenderingData renderingData)
            {
                var camera = renderingData.cameraData.camera;
                if (!VisibleTargets.TryGetValue(camera, out var state) || !state.Planet || state.Targets.Count == 0)
                    return;

                var renderer = renderingData.cameraData.renderer;
                CommandBuffer cmd = CommandBufferPool.Get();
                using (new ProfilingScope(cmd, profilingSampler))
                {
                    CoreUtils.SetRenderTarget(cmd, _mask, ClearFlag.Color, Color.clear);
                    _properties.SetFloat(RadiusId, state.Radius);
                    foreach (Target target in state.Targets)
                    {
                        if (target.Selection == Vector4.zero || !target.Filter ||
                            !target.Filter.gameObject.activeInHierarchy) continue;
                        Mesh mesh = target.Filter.sharedMesh;
                        if (!mesh) continue;

                        _properties.SetVector(SelectionId, target.Selection);
                        Matrix4x4 matrix = target.Filter.transform.localToWorldMatrix;
                        for (int submesh = 0; submesh < mesh.subMeshCount; submesh++)
                            if (mesh.GetIndexCount(submesh) > 0)
                                cmd.DrawMesh(mesh, matrix, _material, submesh, 0, _properties);
                    }

                    CoreUtils.SetRenderTarget(cmd, renderer.cameraColorTargetHandle, ClearFlag.None);
                    var descriptor = renderingData.cameraData.cameraTargetDescriptor;
                    Vector3 center = camera.WorldToViewportPoint(state.Planet.position);
                    cmd.SetGlobalVector(ScreenParamsId,
                        new Vector4(descriptor.width, descriptor.height, center.x, center.y));
                    Blitter.BlitTexture(cmd, _mask, FullTexture, _material, 1);
                    foreach (Mesh halo in state.Halos)
                        cmd.DrawMesh(halo, state.Planet.localToWorldMatrix, _material, 0, 2, _properties);
                }
                context.ExecuteCommandBuffer(cmd);
                CommandBufferPool.Release(cmd);
            }

            internal void Dispose()
            {
                _mask?.Release();
                _mask = null;
                CoreUtils.Destroy(_material);
            }
        }
    }
}
