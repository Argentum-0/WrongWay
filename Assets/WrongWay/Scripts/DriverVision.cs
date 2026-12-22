using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.RenderGraphModule;
using UnityEngine.Rendering.Universal;

namespace WrongWay
{
    internal sealed class DriverVision : ScriptableRenderPass, System.IDisposable
    {
        readonly Material material;
        readonly Camera view;

        public DriverVision(Camera camera)
        {
            view = camera;
            material = CoreUtils.CreateEngineMaterial(Resources.Load<Shader>("DriverVision"));
            renderPassEvent = RenderPassEvent.BeforeRenderingPostProcessing;
            requiresIntermediateTexture = true;
            ConfigureInput(ScriptableRenderPassInput.Depth);
            RenderPipelineManager.beginCameraRendering += Enqueue;
        }

        void Enqueue(ScriptableRenderContext context, Camera camera)
        {
            if (camera == view)
                camera.GetUniversalAdditionalCameraData().scriptableRenderer.EnqueuePass(this);
        }

        sealed class Data
        {
            public TextureHandle source;
            public Material material;
            public int axis;
        }

        public override void RecordRenderGraph(RenderGraph graph, ContextContainer frame)
        {
            var resources = frame.Get<UniversalResourceData>();
            if (resources.isActiveTargetBackBuffer) return;
            var input = resources.activeColorTexture;
            var desc = graph.GetTextureDesc(input);
            desc.clearBuffer = false;
            desc.msaaSamples = MSAASamples.None;
            for (int axis = 0; axis < 2; axis++)
            {
                desc.name = axis == 0 ? "Driver vision horizontal" : "Driver vision vertical";
                var output = graph.CreateTexture(desc);
                using var pass = graph.AddRasterRenderPass<Data>(desc.name, out var data);
                data.source = input;
                data.material = material;
                data.axis = axis;
                pass.UseTexture(input);
                pass.UseTexture(resources.cameraDepthTexture);
                pass.SetRenderAttachment(output, 0);
                pass.SetRenderFunc(static (Data d, RasterGraphContext ctx) =>
                    Blitter.BlitTexture(ctx.cmd, d.source, new Vector4(1,1,0,0), d.material, d.axis));
                input = output;
            }
            resources.cameraColor = input;
        }

        public void Dispose()
        {
            RenderPipelineManager.beginCameraRendering -= Enqueue;
            CoreUtils.Destroy(material);
        }
    }
}
