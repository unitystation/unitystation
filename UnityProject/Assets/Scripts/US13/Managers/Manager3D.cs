using System;
using System.Collections.Generic;
using Mirror;
using SecureStuff;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.Tilemaps;
using US13._3D;
using US13.Core.Camera;
using US13.Core.Camera.Parallax;
using US13.Managers.NetworkManagement;
using US13.Messages.Server;
using US13.ScriptableObjects;
using US13.Tilemaps.Behaviours.Layers;
using US13.Tilemaps.Behaviours.Objects;
using US13.Tilemaps.Utils;
using US13.UI.Core;
using US13.UI.Systems;
using Util;
using Random = System.Random;

namespace US13.Managers
{
	public class Manager3D : MonoBehaviour
	{
		public static Manager3D Instance;
		public void Awake()
		{
			if (Instance == null)
			{
				Instance = this;
			}
			else
			{
				Destroy(this);
			}
		}


		public static bool Is3D = false;

		public GameObject objectToSpawn;

		public void PlayerLoadedIn(NetworkConnectionToClient Player)
		{
			//TODO Action system Lazy for now

			if (Is3D)
			{
				Activate3DMode.SendTo(Player);
			}
		}

		public void PromptConvertTo3D()
		{
			if (Is3D) return;

			DynamicChoiceUI.ClientDisplayChoicesNotNetworked("Doom? **Hold !!!TAB to use mouse, will freeze for a few seconds", " would you like to activate DOOM mode?, is a WIP so is buggy will freeze for a few seconds *Hold !TAB! to use mouse!*, Would you also like music to accompany it? ",
				new List<DynamicUIChoiceEntryData>()
				{
					// new DynamicUIChoiceEntryData()
					// {
					// 	ChoiceAction =  Ceilings,
					// 	Text = " Give me DOOM with ceilings! ( Performance heavy )"
					// },
					new DynamicUIChoiceEntryData()
					{
						ChoiceAction =  ConvertTo3DWithMusic,
						Text = " Give me music and DOOM! ( Opens YouTube in browser )  "
					},
					new DynamicUIChoiceEntryData()
					{
						ChoiceAction =  NoCeilings,
						Text = " Give me DOOM! "
					},
					new DynamicUIChoiceEntryData()
					{
						ChoiceAction = null,
						Text = " No, thank you. "
					}
				});
		}


		public void ConvertTo3DWithMusic()
		{
			Random rand = new Random();
			int randomNumber = rand.Next(701);
			char[] charArray = randomNumber.ToString().ToCharArray();
			Array.Reverse(charArray);
			string reversedString = new string(charArray);

			if (reversedString == "007")
			{
				_ = SafeURL.Open("https://www.youtube.com/watch?v=fahO8mCWL44");
			}
			else
			{
				_ = SafeURL.Open("https://www.youtube.com/watch?v=BSsfjHCFosw");
			}

			ConvertTo3D();
		}

		private void Ceilings()
		{
			ConvertTo3D(true);
		}

		private void NoCeilings()
		{
			ConvertTo3D();
		}


		[NaughtyAttributes.Button()]
		public void ConvertTo3D(bool addCeilings = false)
		{
			Is3D = true;

			if (CustomNetworkManager.IsServer)
			{
				Activate3DMode.SendToEveryone();
			}

			if(GameData.IsHeadlessServer) return;

			// Get the specific scene by name or index
			Scene targetScene = SceneManager.GetSceneByName("OnlineScene");
			// Alternatively, you can use the scene index: SceneManager.GetSceneByIndex(0);

			// Check if the target scene is valid and loaded
			if (targetScene.IsValid() && targetScene.isLoaded)
			{
				// Instantiate the object to spawn at the root of the scene
				GameObject spawnedObject = Instantiate(objectToSpawn, Vector3.zero, Quaternion.identity, targetScene.GetRootGameObjects()[0].transform);

				spawnedObject.transform.localRotation = Quaternion.Euler(-90, 0, 0);

				// Set the object to parent to the spawned object
				Camera.main.transform.parent = spawnedObject.transform;

				Camera.main.gameObject.AddComponent<FirstPersonCamera>();
				spawnedObject.transform.parent = null;
			}

			//Camera.main.GetComponent<LightingSystem>().enabled = false;



			var Follow = Camera.main.GetComponent<Camera2DFollow>();
			Follow.offsetZ = 0;
			Follow.yOffSet = 0;


			UIManager.Instance.OrNull()?.panelHudBottomController.OrNull()?.ClickOnSelfUI.OrNull()?.gameObject.OrNull()?.SetActive(true);


			var Tiles = FindObjectsByType<RegisterTile>(FindObjectsSortMode.InstanceID);

			foreach (var Tile in Tiles)
			{
				if (Tile.GetComponent<ConvertTo3D>() == null)
				{
					Tile.gameObject.AddComponent<ConvertTo3D>();
				}
			}

			var To3D = FindObjectsByType<ConvertTo3D>(FindObjectsSortMode.InstanceID);

			foreach (var I3D in To3D)
			{
				I3D.DoConvertTo3D();
			}

			var maps = FindObjectsByType<MetaTileMap>(FindObjectsSortMode.InstanceID);


			foreach (var map in maps)
			{
				var PresentTiles = map.PresentTilesNeedsLock;
				if (PresentTiles != null)
				{
					lock (PresentTiles)
					{
						foreach (var LayerV in map.Layers)
						{
							var Layer = PresentTiles[(int)LayerV.Key];
							if (Layer == null) continue;
							if (LayerV.Value.LayerType == LayerType.Walls || LayerV.Value.LayerType == LayerType.Windows)
							{
								foreach (var TileInfo in Layer)
								{
									var Sprite3D = Instantiate(CommonPrefabs.Instance.Cube3D,
										TileInfo.LocalPosition, new Quaternion(),
										LayerV.Value.transform).GetComponent<SetCubeSprite>();

									Sprite3D.gameObject.transform.localPosition = TileInfo.LocalPosition + new Vector3(0.5f, 0.5f, 0);

									if (TileInfo?.layerTile?.PreviewSprite != null)
									{
										Sprite3D.SetSprite(TileInfo.layerTile.PreviewSprite);
									}

									if (TileInfo != null)
									{
										TileInfo.AssociatedSetCubeSprite = Sprite3D;
									}
									else
									{
										Destroy(Sprite3D.gameObject);
									}
								}
								var Renderer = LayerV.Value.GetComponent<TilemapRenderer>();
								if (Renderer != null)
								{
									Renderer.enabled = false;
								}
							}
							else if (LayerV.Value.LayerType == LayerType.Floors && addCeilings)
							{
								foreach (var TileInfo in Layer)
								{
									var Sprite3D = Instantiate(CommonPrefabs.Instance.Cube3D,
										TileInfo.LocalPosition , new Quaternion(),
										LayerV.Value.transform).GetComponent<SetCubeSprite>();

									Sprite3D.gameObject.transform.localPosition = TileInfo.LocalPosition +  new Vector3(0.5f, 0.5f, -1f);

									TileInfo.AssociatedSetCubeSprite = Sprite3D;
									Sprite3D.SetSprite(TileInfo.layerTile.PreviewSprite);
								}
							}
							else if (LayerV.Value.LayerType != LayerType.Objects)
							{
								LayerV.Value.gameObject.transform.localPosition = new Vector3(0, 0, 0.5f);
							}
						}
					}
				}


				var MultilayerPresentTiles = map.MultilayerPresentTilesNeedsLock;
				if (MultilayerPresentTiles != null)
				{
					lock (MultilayerPresentTiles)
					{
						foreach (var LayerV in map.Layers)
						{
							var Layer = MultilayerPresentTiles[(int)LayerV.Key];
							if (Layer == null || LayerV.Key.IsMultilayer() == false) continue;

							if (LayerV.Value.LayerType != LayerType.Objects )
							{
								LayerV.Value.gameObject.transform.localPosition = new Vector3(0, 0, 0.5f);
							}
						}
					}
				}
			}

			var ParallaxControllers = FindObjectsByType<ParallaxController>(FindObjectsSortMode.InstanceID);

			foreach (var ParallaxController in ParallaxControllers)
			{
				foreach (var Column in ParallaxController.backgroundTiles)
				{
					foreach (var Tile in Column.rows)
					{
						Tile.gameObject.SetActive(false);
					}
				}
			}


			Camera.main.orthographic = false;
			Camera.main.fieldOfView = 90;
			Camera.main.nearClipPlane = 0.1f;
			Camera.main.useOcclusionCulling = true;
			UnityEngine.RenderSettings.fog = true;
			UnityEngine.RenderSettings.fogDensity = 0.25f;
			UnityEngine.RenderSettings.fogMode = FogMode.Linear;
			UnityEngine.RenderSettings.fogStartDistance = 1;
			UnityEngine.RenderSettings.fogEndDistance = 12;
			UnityEngine.RenderSettings.fogColor = Color.black;
		}
	}
}
