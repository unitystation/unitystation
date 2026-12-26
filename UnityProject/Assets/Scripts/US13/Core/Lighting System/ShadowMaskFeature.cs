using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.RenderGraphModule;
using UnityEngine.Rendering.Universal;

namespace US13.Core.Lighting_System
{
	/// <summary>
	/// Draws the three shadow inputs using one camera's culling results.
	/// </summary>
	public class ShadowMaskFeature : ScriptableRendererFeature
	{
		private MaskPass pass;

		public override void Create()
		{
			pass = new MaskPass { renderPassEvent = RenderPassEvent.BeforeRenderingPostProcessing };
		}

		public override void AddRenderPasses(ScriptableRenderer renderer, ref RenderingData renderingData)
		{
			var camera = renderingData.cameraData.camera;
			if (!camera.TryGetComponent<ShadowMaskRenderer>(out var masks) || !masks.renderingMasks) return;
			pass.masks = masks;
			renderer.EnqueuePass(pass);
		}

		private class MaskPass : ScriptableRenderPass
		{
			public ShadowMaskRenderer masks;
			private static readonly List<ShaderTagId> ShaderTags = new()
			{
				// Match Renderer2D's pass list. Including UniversalForward as well
				// draws multipass sprite materials twice and changes their alpha.
				new ShaderTagId("SRPDefaultUnlit"),
				new ShaderTagId("Universal2D")
			};

			private class PassData
			{
				public RendererListHandle renderers;
				public Rect viewport;
				public ShadowMaskRenderer completedMasks;
			}

			public override void RecordRenderGraph(RenderGraph renderGraph, ContextContainer frameData)
			{
				var resources = frameData.Get<UniversalResourceData>();
				if (resources.activeColorTexture.IsValid() == false) return;

				var items = resources.activeColorTexture;
				var tables = ImportColor(renderGraph, masks.tableMaskHandle, masks.tableMaskTexture);
				var walls = ImportColor(renderGraph, masks.wallMaskHandle, masks._WallRT);
				var itemInfo = renderGraph.GetRenderTargetInfo(items);
				var maskInfo = renderGraph.GetRenderTargetInfo(tables);
				var maskDepth = CreateDepth(renderGraph, maskInfo);
				var itemDepth = itemInfo.width == maskInfo.width && itemInfo.height == maskInfo.height && itemInfo.msaaSamples == maskInfo.msaaSamples ?
					maskDepth : CreateDepth(renderGraph, itemInfo);

				DrawMask(renderGraph, frameData, items, itemDepth, masks.itemLayers, "Shadow Items", false);
				DrawMask(renderGraph, frameData, tables, maskDepth, masks.mTableMaskCamera.cullingMask, "Shadow Tables", false);
				DrawMask(renderGraph, frameData, walls, maskDepth, masks.mWallMaskCamera.cullingMask, "Shadow Walls", true);
			}

			private static TextureHandle CreateDepth(RenderGraph renderGraph, RenderTargetInfo target)
			{
				return renderGraph.CreateTexture(new TextureDesc(target.width, target.height)
				{
					name = "Shadow Mask Depth",
					clearBuffer = true,
					msaaSamples = (MSAASamples)target.msaaSamples,
					depthBufferBits = DepthBits.Depth24
				});
			}

			private static TextureHandle ImportColor(RenderGraph renderGraph, RTHandle handle, RenderTexture texture)
			{
				return renderGraph.ImportTexture(handle, new RenderTargetInfo
				{
					width = texture.width,
					height = texture.height,
					volumeDepth = texture.volumeDepth,
					msaaSamples = texture.antiAliasing,
					format = texture.graphicsFormat
				});
			}

			private void DrawMask(RenderGraph renderGraph, ContextContainer frameData, TextureHandle target,
				TextureHandle depth, int layers, string name, bool completesMasks)
			{
				var rendering = frameData.Get<UniversalRenderingData>();
				var camera = frameData.Get<UniversalCameraData>();
				var lights = frameData.Get<UniversalLightData>();
				var drawing = RenderingUtils.CreateDrawingSettings(ShaderTags, rendering, camera, lights, SortingCriteria.CommonTransparent);
				var filtering = new FilteringSettings(RenderQueueRange.all, layers);
				var parameters = new RendererListParams(rendering.cullResults, drawing, filtering);
				using (var builder = renderGraph.AddRasterRenderPass<PassData>(name, out var data))
				{
					data.renderers = renderGraph.CreateRendererList(parameters);
					data.viewport = camera.camera.pixelRect;
					data.completedMasks = completesMasks ? masks : null;
					builder.UseRendererList(data.renderers);
					builder.SetRenderAttachment(target, 0, AccessFlags.Write);
					builder.SetRenderAttachmentDepth(depth, AccessFlags.ReadWrite);
					builder.AllowPassCulling(false);
					builder.SetRenderFunc(static (PassData passData, RasterGraphContext context) =>
					{
						context.cmd.ClearRenderTarget(true, true, Color.clear);
						context.cmd.SetViewport(passData.viewport);
						context.cmd.DrawRendererList(passData.renderers);
						if (passData.completedMasks != null) passData.completedMasks.masksRendered = true;
					});
				}
			}
		}
	}
}
