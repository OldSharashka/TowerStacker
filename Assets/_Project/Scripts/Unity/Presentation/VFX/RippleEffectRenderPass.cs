using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;

public class RippleEffectRenderPass : ScriptableRenderPass
{
    private static Material rippleMaterial;
    private static Camera rippleCamera;
    private readonly ProfilingSampler sampler = new("RippleEffect");
    private RTHandle scratchColor;

    public static bool IsActiveFor(Camera camera) =>
        rippleMaterial && (!rippleCamera || camera == rippleCamera) &&
        (camera.cameraType == CameraType.Game || camera.cameraType == CameraType.SceneView);

    public static void SetMaterial(Material material, Camera camera = null)
    {
        rippleMaterial = material;
        rippleCamera = camera;
    }

    public override void Execute(ScriptableRenderContext context, ref RenderingData renderingData)
    {
        if (!IsActiveFor(renderingData.cameraData.camera)) return;

        var source = renderingData.cameraData.renderer.cameraColorTargetHandle.nameID;
        var descriptor = renderingData.cameraData.cameraTargetDescriptor;
        descriptor.depthBufferBits = 0;
        descriptor.msaaSamples = 1;
        descriptor.bindMS = false;
        RenderingUtils.ReAllocateIfNeeded(ref scratchColor, descriptor, FilterMode.Bilinear,
            TextureWrapMode.Clamp, name: "_TempRippleTexture");

        CommandBuffer cmd = CommandBufferPool.Get("Ripple Effect");
        using (new ProfilingScope(cmd, sampler))
        {
            cmd.Blit(source, scratchColor.nameID, rippleMaterial);
            cmd.Blit(scratchColor.nameID, source);
        }
        context.ExecuteCommandBuffer(cmd);
        CommandBufferPool.Release(cmd);
    }

    public void Release()
    {
        scratchColor?.Release();
        scratchColor = null;
    }
}
