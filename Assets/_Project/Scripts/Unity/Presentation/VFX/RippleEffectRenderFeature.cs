using UnityEngine.Rendering.Universal;

public class RippleEffectRenderFeature : ScriptableRendererFeature
{
    private RippleEffectRenderPass ripplePass;

    public override void Create()
    {
        ripplePass?.Release();
        ripplePass = new RippleEffectRenderPass
        {
            renderPassEvent = RenderPassEvent.AfterRenderingTransparents
        };
    }

    public override void AddRenderPasses(ScriptableRenderer renderer, ref RenderingData renderingData)
    {
        if (RippleEffectRenderPass.IsActiveFor(renderingData.cameraData.camera))
            renderer.EnqueuePass(ripplePass);
    }

    protected override void Dispose(bool disposing)
    {
        ripplePass?.Release();
    }
}
