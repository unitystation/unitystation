using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.Rendering.Universal;
using UnityEngine.SceneManagement;
using US13.Core.Camera;
using US13.Core.Input_System;
using US13.Core.Lighting_System;
using US13.Managers.SettingsManager;
using US13.Managers.UpdateManager;
using US13.Player;
using Util;

namespace US13.UI.Core
{
	public class CameraZoomHandler : MonoBehaviour
	{

		private PixelPerfectCamera pixelPerfectCamera;
		private bool lightingDisabledByZoom;

		void OnEnable()
		{
			UpdateManager.Add(CallbackType.UPDATE, UpdateMe);
			DisplaySettings.Instance.SettingsChanged += DisplaySettings_SettingsChanged;
			SceneManager.activeSceneChanged += SceneManager_activeSceneChanged;
			UpdatePixelPerfectCamera();

		}

		private void OnDisable()
		{
			UpdateManager.Remove(CallbackType.UPDATE, UpdateMe);
			DisplaySettings.Instance.SettingsChanged -= DisplaySettings_SettingsChanged;
			SceneManager.activeSceneChanged -= SceneManager_activeSceneChanged;

		}

		private void SceneManager_activeSceneChanged(Scene arg0, Scene arg1)
		{
			UpdatePixelPerfectCamera();
		}

		private void UpdatePixelPerfectCamera()
		{
			// Connect up to the PixelPerfectCamera in the OnlineScene
			PixelPerfectCamera current = Camera.main.OrNull()?.GetComponent<PixelPerfectCamera>();

			// Discard our old reference if it is from an old OnlineScene
			if (current != null && pixelPerfectCamera != current)
			{
				pixelPerfectCamera = current;
			}

			Refresh();
		}

		private void DisplaySettings_SettingsChanged(object sender, DisplaySettings.DisplaySettingsChangedEventArgs e)
		{
			if (e.ZoomLevelChanged)
			{
				Refresh();
			}
		}


		/// <summary>
		/// Increment at which zoom changes when using Increase / DecreaseZoomLevel().
		/// </summary>
		private readonly int zoomIncrement = 32;

		void UpdateMe()
		{
			//Process any scroll wheel zooming:
			if (DisplaySettings.Instance.ScrollWheelZoom && !EventSystem.current.IsPointerOverGameObject())
			{
				if (Input.mouseScrollDelta.y > 0f)
				{
					if (!MouseOutside()) IncreaseZoomLevel();
				}

				if (Input.mouseScrollDelta.y < 0f)
				{
					if (!MouseOutside()) DecreaseZoomLevel();
				}
			}
		}

		bool MouseOutside()
		{
			var view = Camera.main.ScreenToViewportPoint(CommonInput.mousePosition);
			return view.x < 0 || view.x > 1 || view.y < 0 || view.y > 1;
		}

		// Refreshes after setting zoom level.

		public void Refresh()
		{
			if (pixelPerfectCamera == null)
			{
				return; //probably in the lobby
			}

			pixelPerfectCamera.assetsPPU = DisplaySettings.Instance.ZoomLevel;
			UpdateLightingForZoom();

			if (Camera2DFollow.followControl != null)
			{
				Camera2DFollow.followControl.SetCameraXOffset();
			}
			Camera.main.GetComponent<CameraReferences>().UICamera.orthographicSize = Camera.main.orthographicSize;
		}

		private void UpdateLightingForZoom()
		{
			bool tooFarOut = DisplaySettings.Instance.ZoomLevel < 32;

			var lightingSystem = Camera.main.GetComponent<LightingSystem>();

			if (tooFarOut && lightingSystem.enabled)
			{
				lightingSystem.enabled = false;
				lightingDisabledByZoom = true;
			}
			else if (tooFarOut == false && lightingDisabledByZoom)
			{
				lightingSystem.enabled = true;
				lightingDisabledByZoom = false;
			}
		}





		public void SetZoomLevel(int _zoomLevel)
		{
			DisplaySettings.Instance.ZoomLevel = _zoomLevel;
		}

		/// <summary>
		/// A convenient way to increase zoom level
		/// <summary>
		public void IncreaseZoomLevel()
		{
			int current = DisplaySettings.Instance.ZoomLevel;

			//32 is the normal minimum, below it only ghosts can be
			if (current < 32)
			{
				DisplaySettings.Instance.ZoomLevel = current + (current < 8 ? 1 : 4);
				return;
			}

			DisplaySettings.Instance.ZoomLevel += zoomIncrement;
		}

		/// <summary>
		/// A convenient way to increase zoom level
		/// ZoomLevel of 0 = Auto Zoom
		/// <summary>
		public void DecreaseZoomLevel()
		{
			int current = DisplaySettings.Instance.ZoomLevel;

			if (current <= 32 && PlayerManager.LocalPlayerScript.OrNull()?.IsGhost == true)
			{
				DisplaySettings.Instance.ZoomLevel = current - (current <= 8 ? 1 : 4);
				return;
			}

			DisplaySettings.Instance.ZoomLevel -= zoomIncrement;
		}
		public void SetScrollWheelZoom(bool activeState)
		{
			DisplaySettings.Instance.ScrollWheelZoom = activeState;
		}
	}
}