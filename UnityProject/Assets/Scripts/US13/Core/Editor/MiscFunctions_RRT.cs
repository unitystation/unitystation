using System;
using System.Collections;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Net.Http;
using System.Text;
using System.Threading.Tasks;
using UnityEditor;
using UnityEngine;
using Newtonsoft.Json;
using Newtonsoft.Json.Linq;
using Logs;
using SecureStuff;
using US13.Clothing;
using US13.Core.Admin.Logs;
using US13.Core.Admin.Logs.Stores;
using US13.Core.Chat;
using US13.Core.Input_System;
using US13.Core.Lifecycle;
using US13.Core.Sprite_Handler;
using US13.Items;
using US13.Items.Botany;
using US13.Objects.Directionals;
using US13.Objects.Doors;
using US13.Player;
using US13.Player.MovementV2;
using US13.Systems.Lobby;
using US13.Tilemaps.Behaviours.Layers;
using US13.UI.Core;
using Random = System.Random;

namespace Util
{

	/// <summary>
	/// Used for random ass editor scripts, Has all the functions you need in a pinch
	/// </summary>
	public class MiscFunctions_RRT : EditorWindow
	{
		private static readonly List<string> ToDel = new List<string>();
		private static readonly Dictionary<string, SpriteDataSO> ToSeve = new Dictionary<string, SpriteDataSO>();

		public static SpriteCatalogue spriteCatalogue;

		[MenuItem("Tools/Scene/Delete All Root GameObjects ^#q")]
		public static void DeleteAllRootGameObjects()
		{
			// Get all root GameObjects in the scene
			var rootGameObjects = UnityEngine.SceneManagement.SceneManager.GetActiveScene().GetRootGameObjects();

			// Loop through each root GameObject and destroy it
			foreach (GameObject rootObject in rootGameObjects)
			{
				DestroyImmediate(rootObject);
			}

			UnityEngine.Debug.Log("All root GameObjects have been deleted.");
		}


		private static IEnumerator Do()
		{

			var Mind1 = PlayerSpawn.NewSpawnCharacterV2(null, new CharacterSheet());
			var Mind2 = PlayerSpawn.NewSpawnCharacterV2(null, new CharacterSheet());

			var Body1 = Mind1.Body.GetComponent<MovementSynchronisation>();
			var Body2 = Mind2.Body.GetComponent<MovementSynchronisation>();

			Body1.AppearAtWorldPositionServer(new Vector3(99, 106, 0));

			Body2.AppearAtWorldPositionServer(new Vector3(98, 106,0));

			yield return WaitFor.EndOfFrame;


			Body2.ReceivePlayerMoveAction(new PlayerAction()
			{
				moveActions = new[] {(int) MoveAction.MoveUp,(int) MoveAction.MoveLeft }
			});

			yield return WaitFor.EndOfFrame;

			Body1.ReceivePlayerMoveAction(new PlayerAction()
			{
				moveActions = new[] {(int) MoveAction.MoveLeft }
			});

			yield return WaitFor.Seconds(5);

			Destroy(Body2.gameObject);
			Destroy(Body1.gameObject);
			Destroy(Mind2.gameObject);
			Destroy(Mind1.gameObject);

		}

		[MenuItem("Tools/Debug/------------ Debug function -----------")]
		public static void Generate()
		{


			//LoadManager.Instance.StartCoroutine(Do());
			AssetDatabase.StartAssetEditing();
			//var AaAA = FindAssetsByType<SeedPacket>();
			var AaAA = LoadAllPrefabsOfType<SeedPacket>(Application.dataPath).ToHashSet();
			foreach (var a in AaAA)
			{
				foreach(var PD in a.plantData.ReagentProduction)
				{
					if (PD.ChemistryReagent.name is "Nutriment" or "Vitamin")
					{
						PD.percentage = PD.percentage * 10;
					}
				}

				EditorUtility.SetDirty(a);
			}

			AssetDatabase.StopAssetEditing();
			AssetDatabase.SaveAssets();

			return;
			AdminLogsManager.AddNewLog("bob Murdered irrelevant", LogCategory.Admin);
			AdminLogsManager.AddNewLog("cat Attacked bob", LogCategory.Admin);
			AdminLogsManager.AddNewLog("bob Attacked cat", LogCategory.Admin);
			AdminLogsManager.AddNewLog("Bob murdered cat", LogCategory.Admin, BubbleUpToChatAdmin: true);
			AdminLogsManager.AddNewLog("Banana house six was set on fire by Jimbo", LogCategory.Admin, Severity.IMMEDIATE_ATTENTION);
			AdminLogsManager.AddNewLog("Bob HID cat in Disposal bin 67", LogCategory.Admin, BubbleUpToChatAdmin: true);

			Loggy.Error(JsonConvert.SerializeObject(SearchCAP.ParseSearch("NOT bob")), LogOption:LogOption.NoStacktrace);

			//AdminLogsStorage.ParseSearch("bob AND cat");
			//AdminLogsStorage.ParseSearch("bob OR cat");
			//AdminLogsStorage.ParseSearch("bob AND cat OR car");
			//AdminLogsStorage.ParseSearch("bob OR cat AND car");
			//AdminLogsStorage.ParseSearch("{bob AND cat} OR car");

			//AdminLogsStorage.ParseSearch("NOT bob2 AND {{cat OR bob} AND NOT Mike} OR NOT car");

			//AdminLogsStorage.ParseSearch("1 OR 2 AND 3 OR 4 AND 5 AND 6 OR NOT 7");

			//AdminLogsStorage.ParseSearch("{1 OR {{2 AND 3} OR 4} AND {5 AND 6 OR NOT 7}}");

			return;
			AdminLogsManager.AddNewLog("log1 sdaasfdfgh fdg dfdfgdfg dfgd fgd oje", LogCategory.Admin);
			AdminLogsManager.AddNewLog("log2 sdaasfdfgh fdg dfdfgdfg dfgd fgd oje", PlayerManager.LocalPlayerObject , LogCategory.Admin);
			AdminLogsManager.AddNewLog("log3 sdaasfdfgh fdg dfdfgdfg dfgd fgd oje", PlayerManager.LocalPlayerObject,
				" dasjhk ads jhkgasdhmgjshkadnhjkgsadhjsak gjh hjgsad jhasd",
			PlayerManager.LocalPlayerScript.RegisterPlayer.Matrix.GetComponentInChildren<Rotatable>().gameObject
				, LogCategory.Admin);

			return;
			System.Diagnostics.Stopwatch t1 = new Stopwatch();
			t1.Start();
			for (int i = 0; i < 1000; i++)
			{
				var randomChatEnum = ChatChannel.Action | ChatChannel.Admin;
				if (randomChatEnum.HasFlagFast(ChatChannel.Action))
				{
					continue;
				}
				else
				{
					break;
				}
			}
			t1.Stop();
			UnityEngine.Debug.Log($"[HasFlagFast] - Ticks taken: {t1.ElapsedTicks}");

			System.Diagnostics.Stopwatch t2 = new Stopwatch();
			t2.Start();
			for (int i = 0; i < 1000; i++)
			{
				var randomChatEnum = ChatChannel.Action | ChatChannel.Admin;
				if (randomChatEnum.HasFlag(ChatChannel.Action))
				{
					continue;
				}
				else
				{
					break;
				}
			}
			t2.Stop();
			UnityEngine.Debug.Log($"[HasFlag] - Ticks taken: {t2.ElapsedTicks}");

			// AssetDatabase.StartAssetEditing();
			// var AAAa = FindAssetsByType<Chemistry.Reaction>();
			// foreach (var a in AAAa)
			// {
			// 	if (a.effects == null) continue;
			// 	foreach (var effect in a.effects)
			// 	{
			// 		if (effect == null) continue;
			// 		if (a.effectDict.Contains(effect) == false)
			// 		{
			// 			a.effectDict[effect] = 1;
			// 		}
			// 	}
			// 	EditorUtility.SetDirty(a);
			// }
			//
			// AssetDatabase.StopAssetEditing();
			// AssetDatabase.SaveAssets();

			return;

			var ChunkedTileMap = new ChunkedTileMap<coolClass>();
			var url = new Uri( "https://dev-api.unitystation.org/accounts/login-credentials");
			var coiol = new HttpClient();
			var ree = new HttpRequestMessage();
			ree.Content = new StringContent(JsonConvert.SerializeObject(new LoginBody()
			{
				email = "AAA",
				password = "bbbbb"
			}), Encoding.UTF8, "application/json");

			ree.Method = HttpMethod.Post;
			ree.RequestUri = url;
			ree.Headers.Add("Accept", "application/json");
		 	var tt = coiol.SendAsync(ree);
		    var data = tt.Result.Content.ReadAsStringAsync().Result;
			// AssetDatabase.StartAssetEditing();
			                     			// AssetDatabase.ForceReserializeAssets();
			                     		// AssetDatabase.StopAssetEditing();
			                             			// AssetDatabase.SaveAssets();

			string aa = @"0​
UnityEngine";
			string Text = "0\u200b";
			Loggy.Error("Text > " + Text);
			var nub = float.Parse(Text);

			var OldTileMap = new Dictionary<Vector3, coolClass>();

			for (int i = 0; i < 1000; i++)
			{
				for (int j = 0; j < 1000; j++)
				{

					var TheValue = new coolClass()
					{
						val = j
					};

					ChunkedTileMap[new Vector3Int(i, j)] = TheValue;
					OldTileMap[new Vector3Int(i, j)] = TheValue;
				}
			}

			var RNG = new Random();

			var Stopwatch = new Stopwatch();
			Stopwatch.Start();
			for (int i = 0; i < 1000; i++)
			{
				for (int j = 0; j < 1000; j++)
				{

					var cool = ChunkedTileMap[new Vector3Int(RNG.Next(0,1000), RNG.Next(0,1000))];
				}
			}
			Stopwatch.Stop();
			Loggy.Error("ChunkedTileMap > " + Stopwatch.ElapsedTicks);
			Stopwatch.Reset();
			Stopwatch.Start();
			for (int i = 0; i < 1000; i++)
			{
				for (int j = 0; j < 1000; j++)
				{
					var cool = OldTileMap[new Vector3Int(RNG.Next(0,1000), RNG.Next(0,1000))];

				}
			}
			Stopwatch.Stop();

			Loggy.Error("OldTileMap > " + Stopwatch.ElapsedTicks);

			return;
			//
			//
			//Loggy.LogError("nub > " + nub);
			 // AssetDatabase.StartAssetEditing();
			 //                     			AssetDatabase.ForceReserializeAssets();
			 //                     		AssetDatabase.StopAssetEditing();
			 //                             			AssetDatabase.SaveAssets();



			// Get the type (class) that contains the method
			// Type type = typeof(MiscFunctions_RRT);
			//
			// // Get the method information
			// MethodInfo methodInfo = type.GetMethod("Dothing");
			//
			// var Info = methodInfo.GetCustomAttributes();

			return;


			EditorPrefs.SetInt("kAutoRefreshMode", (int) 1);
			EditorPrefs.SetInt("kAutoRefresh", 1); //older unity versions
			//var SGen = new SudokuGenerator();

			//Loggy.LogError(SGen.generate("hard"));
			return;
			AssetDatabase.StartAssetEditing();
			AssetDatabase.ForceReserializeAssets();
			//FindInGo
			var doors = LoadAllPrefabsOfType<DoorMasterController>("");

			foreach (var door in doors)
			{
				FindInGo(door.gameObject);
				EditorUtility.SetDirty(door.gameObject);
			}
			// var stuff = FindAssetsByType<PlayerSlotStoragePopulator>();
			//
			// foreach (var PSSP in stuff)
			// {
			// 	bool NOID = true;
			// 	foreach (var Entry in PSSP.Entries)
			// 	{
			// 		if (Entry.NamedSlot == NamedSlot.id)
			// 		{
			// 			NOID = false;
			// 		}
			//
			// 		if (Entry.NamedSlot == NamedSlot.uniform)
			// 		{
			// 			Entry.ReplacementStrategy = ReplacementStrategy.DespawnOther;
			// 		}
			//
			// 		if (Entry.NamedSlot == NamedSlot.back)
			// 		{
			// 			Entry.ReplacementStrategy = ReplacementStrategy.DespawnOther;
			// 		}
			//
			// 		if (Entry.NamedSlot == NamedSlot.ear)
			// 		{
			// 			Entry.ReplacementStrategy = ReplacementStrategy.DespawnOther;
			// 		}
			// 	}
			//
			// 	if (NOID)
			// 	{
			// 		var ID = Spawn.GetPrefabByName("IDCardAutoInit");
			// 		var all = new SlotPopulatorEntry();
			// 		all.Prefab = ID;
			// 		all.NamedSlot = NamedSlot.id;
			// 		PSSP.Entries.Add(all);
			// 	}
			// 	EditorUtility.SetDirty( PSSP);
			// }

			// DirSearch_ex3(Application.dataPath + "/Textures");
			AssetDatabase.StopAssetEditing();
			AssetDatabase.SaveAssets();
			//return;

			// TODO The following code is unreachable! Remove it or make it usable. 😣
			var pathe = Application.dataPath + "/Resources/Prefabs";
			var aDDll = LoadAllPrefabsOfType<SpriteHandler>(pathe);
			foreach (var SH in aDDll)
			{
				//foreach (var Sprite in SH.Sprites)
				//{
				//var SO = PullOutSO(Sprite.Texture);
				//if (SH.SubCatalogue.Contains(SO) == false)
				//{
				//SH.SubCatalogue.Add(SO);
				//}
				//}

				var SR = SH.GetComponent<SpriteRenderer>();
				if (SR != null)
				{
					if (SR.sprite != null)
					{
						//SH.PresentSpriteSet = PullOutSO(SR.sprite.texture);
					}
				}

				try
				{
					PrefabUtility.SavePrefabAsset(GetRoot(SH.gameObject));
				}
				catch
				{
					Loggy.Info(GetRoot(SH.gameObject).name + "Not root apparently", Category.Editor);
				}
			}


			//return;
			AssetDatabase.StartAssetEditing();
			var AAA = FindAssetsByType<SpriteCatalogue>();
			foreach (var a in AAA)
			{
				EditorUtility.SetDirty(a);
			}

			AssetDatabase.StopAssetEditing();
			AssetDatabase.SaveAssets();

			return;
			var DD = LoadAllPrefabsOfType<SeedPacket>(Application.dataPath + "/Resources/Prefabs/Items/Botany");
			//AssetDatabase.StartAssetEditing();
			/*
			var DDD = LoadAllPrefabsOfType<SeedPacket>(Application.dataPath + "/Resources/Prefabs/Items/Botany");
			foreach (var d in DDD)
			{
				if (d == null ) continue;
				if (d.plantData?.DeadSpriteSO == null && d.defaultPlantData != null)
				{

					d.plantData = d.defaultPlantData.plantData;
					d.plantData.DeadSpriteSO = PullOutSO(d.plantData.DeadSprite.Texture);
					d.plantData.FullyGrownSpriteSO = PullOutSO(d.plantData.FullyGrownSprite.Texture);

					d.plantData.GrowthSpritesSOs.Clear();
					foreach (var TT in d.plantData.GrowthSprites)
					{
						d.plantData.GrowthSpritesSOs.Add(PullOutSO(TT.Texture));
					}

					foreach (var Mutates in d.plantData.MutatesInTo)
					{
						if (Mutates.plantData.ProduceObject == null)
						{
							var Seepak = FindSeedPacket(Mutates);
							if (Seepak == null)
							{
								Seepak = GenerateDummySeedPacket(Mutates);
							}

							Mutates.plantData.ProduceObject = GenerateDummyProduce(Mutates.plantData, Seepak);
						}

						var foodit = Mutates.plantData.ProduceObject.GetComponent<GrownFood>();


						if (foodit != null)
						{
							var DSeepak = FindSeedPacket(Mutates);
							if (DSeepak == null)
							{
								DSeepak = GenerateDummySeedPacket(Mutates);
							}

							foodit.seedPacket = DSeepak;
							PrefabUtility.SavePrefabAsset(foodit.gameObject);
						}

						if (foodit != null && d.plantData.MutatesInToGameObject.Contains(foodit.seedPacket) == false)
						{
							d.plantData.MutatesInToGameObject.Add(Mutates.plantData.ProduceObject.GetComponent<GrownFood>().seedPacket);
						}
					}




					PrefabUtility.SavePrefabAsset(d.gameObject);

				}


			}





			foreach (var d in DD)
			{
				if (d.defaultPlantData == null) continue;
				d.plantData.MutatesInToGameObject.Clear();
				d.plantData = d.defaultPlantData.plantData;

				d.plantData.DeadSpriteSO = PullOutSO(d.plantData.DeadSprite.Texture);
				d.plantData.FullyGrownSpriteSO = PullOutSO(d.plantData.FullyGrownSprite.Texture);

				d.plantData.GrowthSpritesSOs.Clear();
				foreach (var TT in d.plantData.GrowthSprites)
				{
					d.plantData.GrowthSpritesSOs.Add(PullOutSO(TT.Texture));
				}


				foreach (var Mutates in d.plantData.MutatesInTo)
				{
					if (Mutates.plantData.ProduceObject == null)
					{
						var Seepak = FindSeedPacket(Mutates);
						if (Seepak == null)
						{
							Seepak = GenerateDummySeedPacket(Mutates);
						}

						Mutates.plantData.ProduceObject = GenerateDummyProduce(Mutates.plantData, Seepak);
					}

					var foodit = Mutates.plantData.ProduceObject.GetComponent<GrownFood>();


					if (foodit != null)
					{
						var DSeepak = FindSeedPacket(Mutates);
						if (DSeepak == null)
						{
							DSeepak = GenerateDummySeedPacket(Mutates);
						}

						foodit.seedPacket = DSeepak;
						PrefabUtility.SavePrefabAsset(foodit.gameObject);
					}

					if (foodit != null && d.plantData.MutatesInToGameObject.Contains(foodit.seedPacket) == false)
					{
						d.plantData.MutatesInToGameObject.Add(Mutates.plantData.ProduceObject.GetComponent<GrownFood>().seedPacket);
					}
				}

				PrefabUtility.SavePrefabAsset(d.gameObject);
			}

			//AssetDatabase.StopAssetEditing();
			return;


			foreach (var oDe in ToDel)
			{
				AssetDatabase.DeleteAsset(oDe);
			}

			foreach (var Seve in ToSeve)
			{
				AssetDatabase.CreateAsset(Seve.Value, Seve.Key);
				spriteCatalogue.Catalogue.Add(Seve.Value);
			}
			*/
		}

		// SerializedObject serializedObject = new UnityEditor.SerializedObject(transform);

		// foreach (var ob in serializedObject.GetIterator())
		// {
		// 	Loggy.LogError(ob.ToString()); // You can use this to reset every property on a scene object/Prefab object
		// }
		// var localRotation = serializedObject.FindProperty("m_LocalRotation");
		// PrefabUtility.RevertPropertyOverride(localRotation, InteractionMode.AutomatedAction);

		[MenuItem("Tools/Audio/Refresh Sound Catalogue")]
		public static void RefreshSoundCatalogue()
		{
			AddressablePicker.Refresh();
		}

		[MenuItem("Tools/Assets/Regenerate ID Parents of Prefabs")]
		public static void RegenerateIDparents()
		{
			var prefabs = LoadAllPrefabsOfType<PrefabTracker>("");
			foreach (var prefab in prefabs)
			{

				if (prefab.TryGetComponent<PrefabTracker>(out var prefabTracker) == false) continue;

				var OLdv = prefabTracker.GetUnmodifiedParentID();
				if (string.IsNullOrEmpty(OLdv))
				{
					var PID = prefabTracker.ParentID;
					Loggy.Error($"{prefabTracker.name} or {prefabTracker.OrNull()?.name} NEEDS to be committed with it's Parent ID.");
					continue;
				}

				prefabTracker.ReassignParentID();

				if (prefabTracker.ParentID != OLdv)
				{
					Loggy.Error($"{prefabTracker.name} or {prefabTracker.OrNull()?.name} NEEDS to be committed with it's Parent ID.");
				}
			}

		}

		[MenuItem("Tools/Build/Force Recompile #&q")]
		public static void CompiledDammit()
		{
			EditorPrefs.SetInt("kAutoRefresh", 1);
			UnityEditor.Compilation.CompilationPipeline.RequestScriptCompilation();

		}


		public static List<string> FilesToKeepInManaged
		{
			get
			{
				using (var client = new HttpClient { Timeout = TimeSpan.FromSeconds(30) })
				{
					var json = client.GetStringAsync("https://raw.githubusercontent.com/unitystation/codescan/main/FilesToMoveToManaged.json")
						.GetAwaiter().GetResult();
					return JsonConvert.DeserializeObject<List<string>>(json);
				}
			}
		}


		[MenuItem("Tools/Build/Convert Build To Good Files")]
		public static void ConvertBuildToGoodFiles()
		{
			PrepareWindows();
			PrepareMac();
			PrepareLinux();
		}

		[MenuItem("Tools/Build/Generate Good Files")]
		public static void GenGoodFiles()
		{


			string path = Application.dataPath;
			path = path.Replace("/Assets", "");
			path = Path.Combine(path, "Build");
			var Directory = new DirectoryInfo(path);
			if (Directory.Exists)
			{
				Directory.Delete(true);
			}
			Directory.Create();

			BuildWindows();
			BuildLinux();
			BuildMac();
		}

		private static void BuildWindows()
		{
			string[] levels = new string[] {};

			string path = Application.dataPath;
			path = path.Replace("/Assets", "");

			path = Path.Combine(path, "Build");

			// Build player.
			BuildPipeline.BuildPlayer(levels, Path.Combine(path, "Windows", "Unitystation.exe") , BuildTarget.StandaloneWindows64, BuildOptions.None);

			PrepareWindows();
		}

		private static void PrepareWindows()
		{
			string path = Application.dataPath;
			path = path.Replace("/Assets", "");

			path = Path.Combine(path, "Build");

			var Directory = new DirectoryInfo(Path.Combine(path, "Windows", @"Unitystation_Data\Managed"));

			var GoodFilesToKeepInManaged = FilesToKeepInManaged;

			foreach (var file in Directory.GetFiles())
			{
				if (GoodFilesToKeepInManaged.Contains(file.Name.Replace(file.Extension, ""))) continue;
				file.Delete();
			}
			Directory = new DirectoryInfo(Path.Combine(path, "Windows", @"Unitystation_Data\Resources"));
			Directory.Delete(true);
			Directory = new DirectoryInfo(Path.Combine(path, "Windows", @"Unitystation_Data\StreamingAssets"));
			Directory.Delete(true);

			Directory = new DirectoryInfo(Path.Combine(path, "Windows", @"Unitystation_Data"));
			foreach (var file in Directory.GetFiles())
			{
				file.Delete();
			}
		}


		private static void BuildLinux()
		{
			string[] levels = new string[] {};

			string path = Application.dataPath;
			path = path.Replace("/Assets", "");

			path = Path.Combine(path, "Build");

			// Build player.
			BuildPipeline.BuildPlayer(levels, Path.Combine(path, "Linux", "Unitystation.x86_64") , BuildTarget.StandaloneLinux64, BuildOptions.None);

			PrepareLinux();
		}

		private static void PrepareLinux()
		{
			string path = Application.dataPath;
			path = path.Replace("/Assets", "");

			path = Path.Combine(path, "Build");

			var Directory = new DirectoryInfo(Path.Combine(path, "Linux", @"Unitystation_Data\Managed"));
			var GoodFilesToKeepInManaged = FilesToKeepInManaged;
			foreach (var file in Directory.GetFiles())
			{
				if (GoodFilesToKeepInManaged.Contains(file.Name.Replace(file.Extension, ""))) continue;
				file.Delete();
			}
			Directory = new DirectoryInfo(Path.Combine(path, "Linux", @"Unitystation_Data\Resources"));
			Directory.Delete(true);
			Directory = new DirectoryInfo(Path.Combine(path, "Linux", @"Unitystation_Data\StreamingAssets"));
			Directory.Delete(true);

			Directory = new DirectoryInfo(Path.Combine(path, "Linux", @"Unitystation_Data"));
			foreach (var file in Directory.GetFiles())
			{
				file.Delete();
			}
		}

		private static void BuildMac()
		{
			string[] levels = new string[] {};

			string path = Application.dataPath;
			path = path.Replace("/Assets", "");

			path = Path.Combine(path, "Build");

			// Build player.
			BuildPipeline.BuildPlayer(levels, Path.Combine(path, "Mac", "Unitystation.app") , BuildTarget.StandaloneOSX, BuildOptions.None);

			PrepareMac();
		}

		private static void PrepareMac()
		{
			string path = Application.dataPath;
			path = path.Replace("/Assets", "");

			path = Path.Combine(path, "Build");
			var Directory = new DirectoryInfo(Path.Combine(path, "Mac", @"Unitystation.app\Contents\Resources\Data\Managed"));
			var GoodFilesToKeepInManaged = FilesToKeepInManaged;
			foreach (var file in Directory.GetFiles())
			{
				if (GoodFilesToKeepInManaged.Contains(file.Name.Replace(file.Extension, ""))) continue;
				file.Delete();
			}
			Directory = new DirectoryInfo(Path.Combine(path, "Mac", @"Unitystation.app\Contents\Resources\Data\StreamingAssets"));
			Directory.Delete(true);

			Directory = new DirectoryInfo(Path.Combine(path, "Mac", @"Unitystation.app\Contents\Resources\Data"));
			foreach (var file in Directory.GetFiles())
			{
				file.Delete();
			}
		}

		[MenuItem("Tools/Audio/Get Music keys")]
		public static void GetMusicKeys()
		{
			var path = Application.dataPath.Remove(Application.dataPath.IndexOf("/Assets"));
			path = path + "/AddressablePackingProjects/SoundAndMusic/ServerData"; //Make OS agnostic
			Loggy.Info(path, Category.Editor);
			var Files = Directory.GetFiles(path);
			string FoundFile = "";
			foreach (var File in Files)
			{
				Loggy.Info(File, Category.Editor);
				if (File.EndsWith(".json"))
				{
					FoundFile = File;
				}
			}

			if (FoundFile == "")
			{
				Loggy.Warning("missing json file", Category.Editor);
				return;
			}

			JObject o1 = JObject.Parse(File.ReadAllText((@FoundFile.Replace("/", @"\"))));
			var IDs = o1.GetValue("m_InternalIds");
			var ListIDs = IDs.ToObject<List<string>>().Where(x => x.Contains(".bundle") == false);
			foreach (var ListID in ListIDs)
			{
				Loggy.Info(ListID, Category.Editor);
			}
		}

		[MenuItem("Tools/Assets/Stop Asset Editing")]
		public static void StopAssetEditing()
		{
			AssetDatabase.StopAssetEditing();
		}

		[MenuItem("Tools/Assets/Start Asset Editing")]
		public static void StartAssetEditing()
		{
			AssetDatabase.StartAssetEditing();
		}

		[MenuItem("Tools/Sprites/SetUpClothingSprites")]
		public static void SetSpriteDataForClothing()
		{
			AssetDatabase.StartAssetEditing();
			var ClothingPefabs = LoadAllPrefabsOfType<ClothingV2>(Application.dataPath);
			foreach (var ClothingPefab in ClothingPefabs)
			{
				var DataToUse = ClothingPefab.CurrentClothData;
				if (DataToUse == null) continue;
				var Data = ClothingPefab.GenItemsSprites(DataToUse);
				if (Data == null) continue;
				var att = ClothingPefab.GetComponent<ItemAttributesV2>();
				att.SetSprites(Data);

				EditorUtility.SetDirty(ClothingPefab.gameObject);
				Undo.RecordObject(ClothingPefab.gameObject, "set SetSprites");
			}
			AssetDatabase.StopAssetEditing();
			AssetDatabase.SaveAssets();
		}


		[MenuItem("Tools/Sprites/Convert Json Sprites")]
		public static void ConvertJsonSprites()
		{
			spriteCatalogue =
				AssetDatabase.LoadAssetAtPath<SpriteCatalogue>(
					"Assets/Resources/ScriptableObjectsSingletons/SpriteCatalogueSingleton.asset");
			ToSeve.Clear();
			ToDel.Clear();
			DirSearch_ex3(Application.dataPath + "/SpriteJsonToSO");

			foreach (var oDe in ToDel)
			{
				AssetDatabase.DeleteAsset(oDe);
			}

			var AAA = FindAssetsByType<SpriteCatalogue>();
			foreach (var Seve in ToSeve)
			{
				AssetDatabase.CreateAsset(Seve.Value, Seve.Key);
				AAA[0].AddToCatalogue(Seve.Value);
			}

			ToSeve.Clear();
			ToDel.Clear();
			EditorUtility.SetDirty(AAA[0]);
			AssetDatabase.SaveAssets();
		}

		[MenuItem("Tools/Sprites/Reset SO index")]
		public static void Reset()
		{
			AssetDatabase.StartAssetEditing();
			var AAA = FindAssetsByType<SpriteCatalogue>();
			foreach (var AA in AAA)
			{
				AA.Catalogue = new List<LazyLoadReference<SpriteDataSO>>();
				EditorUtility.SetDirty(AA);
			}

			var SOs = FindAssetsByType<SpriteDataSO>();
			foreach (var SO in SOs)
			{
				AAA[0].AddToCatalogue(SO);
			}

			EditorUtility.SetDirty(AAA[0]);
			AssetDatabase.StopAssetEditing();
			AssetDatabase.SaveAssets();
		}

		[MenuItem("Tools/Debug/CheckURLHubValidation")]
		public static async Task Dothing()
		{
			var data = await HubValidation.RequestOpenURL(new Uri("https://old.reddit.com"), " because lol ", false);
			data = await HubValidation.RequestAPIURL(new Uri("https://old.reddit.com"), " Because I needed ", false);
			data = await HubValidation.RequestTrustedMode("AAAAAAAAAAAAAAAA");
			Loggy.Error(data.ToString());
		}

		public class coolClass
		{
			public int val = 0;
		}

		class LoginBody
		{
			public string email { get; set; }
			public string password { get; set; }
		}


		private static void FindInGo(GameObject g)
		{
			var components = g.GetComponents<Component>();

			var r = 0;

			for (var i = 0; i < components.Length; i++)
			{
				if (components[i] != null) continue;
				var s = g.name;
				var t = g.transform;
				while (t.parent != null)
				{
					s = t.parent.name + "/" + s;
					t = t.parent;
				}

				UnityEngine.Debug.Log($"{s} has a missing script at {i}", g);

				var serializedObject = new SerializedObject(g);

				var prop = serializedObject.FindProperty("m_Component");

				prop.DeleteArrayElementAtIndex(i - r);
				r++;

				serializedObject.ApplyModifiedProperties();
			}
		}

		public static List<T> FindAssetsByType<T>() where T : UnityEngine.Object
		{
			List<T> assets = new List<T>();
			string[] guids = AssetDatabase.FindAssets(string.Format("t:{0}", typeof(T)));
			for (int i = 0; i < guids.Length; i++)
			{
				string assetPath = AssetDatabase.GUIDToAssetPath(guids[i]);
				T asset = AssetDatabase.LoadAssetAtPath<T>(assetPath);
				if (asset != null)
				{
					assets.Add(asset);
				}
			}

			return assets;
		}

		/*
			var COols = FindAssetsByType<ClothingData>();
			//AssetDatabase.StartAssetEditing();
			foreach (var COol in COols)
			{
				PullOutEquippedData(COol.Base);
				PullOutEquippedData(COol.Base_Adjusted);
				//PullOutEquippedData(COol.DressVariant);
				//foreach (var ariant in COol.Variants)
				//{
					//PullOutEquippedData(ariant);
				//}

				EditorUtility.SetDirty(COol);

			}
			var COolsBeltData = FindAssetsByType<BeltData>();
			//AssetDatabase.StartAssetEditing();
			foreach (var COol in COolsBeltData)
			{
				PullOutEquippedData(COol.sprites);
				EditorUtility.SetDirty(COol);

			}

			var HeadsetDatas = FindAssetsByType<HeadsetData>();

			foreach (var COol in HeadsetDatas)
			{
				PullOutEquippedData(COol.Sprites);
				EditorUtility.SetDirty(COol);

			}

			var  ContainerDatas= FindAssetsByType<ContainerData>();
			foreach (var COol in ContainerDatas)
			{
				PullOutEquippedData(COol.Sprites);
				EditorUtility.SetDirty(COol);
			}
		 */

		/*
		public static EquippedData PullOutEquippedData(EquippedData ToProcess)
		{
			//ToProcess.SpriteEquipped = PullOutSO(ToProcess.Equipped.Texture);
			//ToProcess.SpriteItemIcon = PullOutSO(ToProcess.ItemIcon.Texture);
			//ToProcess.SpriteInHandsLeft = PullOutSO(ToProcess.InHandsLeft.Texture);
			//ToProcess.SpriteInHandsRight = PullOutSO(ToProcess.InHandsRight.Texture);
			return ToProcess;
		}
		*/

		public static SpriteDataSO PullOutSO(Texture2D In2D)
		{
			var path = AssetDatabase.GetAssetPath(In2D);
			return AssetDatabase.LoadAssetAtPath<SpriteDataSO>(path.Replace(".png", ".asset"));
		}

		public static GameObject GetRoot(GameObject gameObject)
		{
			if (gameObject.transform.parent != null)
			{
				return GetRoot(gameObject.transform.parent.gameObject);
			}
			else
			{
				return gameObject;
			}
		}

		public static void DirSearch_ex3Prefab(string sDir)
		{
			//Console.WriteLine("DirSearch..(" + sDir + ")");

			//Loggy.Log(sDir);
			var aDDll = LoadAllPrefabsOfType<ItemAttributesV2>(sDir);
			foreach (var f in aDDll)
			{
				//f.ItemSprites.SpriteInventoryIcon =
				//	PullOutSO(f.ItemSprites.InventoryIcon.Texture);

				//f.ItemSprites.SpriteLeftHand =
				//	PullOutSO(f.ItemSprites.LeftHand.Texture);

				//f.ItemSprites.SpriteRightHand =
				//	PullOutSO(f.ItemSprites.RightHand.Texture);
				PrefabUtility.SavePrefabAsset(f.gameObject);
				//Loggy.Log(f);
			}
		}

		public static List<T> LoadAllPrefabsOfType<T>(string path) where T : MonoBehaviour
		{
			if (path != "")
			{
				if (path.EndsWith("/"))
				{
					path = path.TrimEnd('/');
				}
			}

			DirectoryInfo dirInfo = new DirectoryInfo(path);
			FileInfo[] fileInf = dirInfo.GetFiles("*.prefab", SearchOption.AllDirectories);

			//loop through directory loading the game object and checking if it has the component you want
			List<T> prefabComponents = new List<T>();
			foreach (FileInfo fileInfo in fileInf)
			{
				string fullPath = fileInfo.FullName.Replace(@"\", "/");
				string assetPath = "Assets" + fullPath.Replace(Application.dataPath, "");
				GameObject prefab = AssetDatabase.LoadAssetAtPath(assetPath, typeof(GameObject)) as GameObject;

				if (prefab != null)
				{
					T hasT = prefab.GetComponent<T>();
					if (hasT != null)
					{
						prefabComponents.Add(hasT);
					}

					var hasTT = prefab.GetComponentsInChildren<T>();

					foreach (var S in hasTT)
					{
						prefabComponents.Add(S);
					}
				}
			}

			return prefabComponents;
		}

		public static void DirSearch_ex3(string sDir)
		{
			//Console.WriteLine("DirSearch..(" + sDir + ")");

			//Loggy.Log(sDir);

			var Files = Directory.GetFiles(sDir);
			foreach (string f in Files)
			{
				if (f.Contains(".png") && f.Contains(".meta") == false)
				{
					//if (Files.Contains(f.Replace(".json", ".png")) == false) return;

					var path = f;
					var TT = path.Replace(Application.dataPath, "Assets");
					var Sprites = AssetDatabase.LoadAllAssetsAtPath(TT).OfType<Sprite>().ToArray();
					if (Sprites.Length > 1)
					{
						Sprites = Sprites.OrderBy(x => int.Parse(x.name.Substring(x.name.LastIndexOf('_') + 1)))
							.ToArray();
					}

					//yeah If you named your sub sprites rip, have to find another way of ordering them correctly since the editor doesnt want to do that		E
					var EquippedData = (TextAsset) AssetDatabase.LoadAssetAtPath(
						path.Replace(".png", ".json").Replace(Application.dataPath, "Assets"), typeof(TextAsset));
					var SpriteData = ScriptableObject.CreateInstance<SpriteDataSO>();


					//SpriteData.
					SpriteData = FilloutData(EquippedData, Sprites, SpriteData);

					var saev = f.Replace(".png", ".asset").Replace(Application.dataPath, "Assets");
					ToSeve[saev] = SpriteData;
					ToDel.Add(path.Replace(".png", ".json").Replace(Application.dataPath, "Assets"));

					//Gizmos.DrawIcon();
					//DrawIcon(SpriteData,  Sprites[0].texture);
					//https://forum.unity.com/threads/editor-changing-an-items-icon-in-the-project-window.272061/
				}

				//Loggy.Log(f);
			}


			foreach (string d in Directory.GetDirectories(sDir))
			{
				DirSearch_ex3(d);
			}
		}

		public static SpriteDataSO FilloutData(TextAsset EquippedData, Sprite[] Sprites, SpriteDataSO SpriteData)
		{
			SpriteJson spriteJson = null;

			if (EquippedData != null)
			{
				spriteJson = JsonConvert.DeserializeObject<SpriteJson>(EquippedData.text);
			}
			else
			{
				if (Sprites.Length > 1)
				{
					Loggy.Error("OH NO json File wasn't found for " + Sprites[0].name, Category.Editor);
				}

				var Variant = new SpriteDataSO.Variant();
				Variant.Frames = new List<SpriteDataSO.Frame>();
				SpriteData.Variance.Add(Variant);
				SpriteData.Variance[0].Frames.Add(new SpriteDataSO.Frame());
				SpriteData.Variance[0].Frames[0].sprite = Sprites[0];
				return SpriteData;
			}

			int variance = 0;
			int frame = 0;
			for (int J = 0; J < spriteJson.Number_Of_Variants; J++)
			{
				var Variant = new SpriteDataSO.Variant();
				Variant.Frames = new List<SpriteDataSO.Frame>();
				SpriteData.Variance.Add(Variant);
			}

			foreach (var SP in Sprites)
			{
				var info = new SpriteDataSO.Frame();
				info.sprite = SP;
				if (spriteJson.Delays.Count > 0)
				{
					info.secondDelay = spriteJson.Delays[variance][frame];
				}

				SpriteData.Variance[variance].Frames.Add(info);
				if (variance >= (spriteJson.Number_Of_Variants - 1))
				{
					variance = 0;
					frame++;
				}
				else
				{
					variance++;
				}
			}

			return SpriteData;
		}
	}
}
