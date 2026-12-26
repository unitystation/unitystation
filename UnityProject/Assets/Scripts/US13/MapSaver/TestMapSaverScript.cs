using Cysharp.Threading.Tasks;
using System.Collections.Generic;
using System.Linq;
using Newtonsoft.Json;
using UnityEngine;
using US13.Tilemaps.Behaviours.Layers;

namespace US13.MapSaver
{
	public class TestMapSaverScript : MonoBehaviour
	{
		public MetaTileMap MetaTileMap;

		public List<MetaTileMap> MapMatrices = new List<MetaTileMap>();

		public Vector3Int Vector3Int1 = Vector3Int.zero;
		public Vector3Int Vector3Int2 = Vector3Int.zero;


		public bool SAVETONormal = false;

		public bool Compact = false;

		public bool CompactJson = false;

		[NaughtyAttributes.Button()]
		public void SaveMatrix()
		{
			//Loggy.Log(JsonConvert.SerializeObject(MapSaver.MapSaver.SaveObjects(MetaTileMap)));
			//Loggy.Log(JsonConvert.SerializeObject(MapSaver.MapSaver.SaveTileMap(MetaTileMap)));
			//, UseInstance: true
			var map = MapSaver.SaveMatrix(Compact, MetaTileMap, true);

			JsonSerializerSettings settings = new JsonSerializerSettings
			{
				NullValueHandling = NullValueHandling.Ignore, // Ignore null values
				DefaultValueHandling = DefaultValueHandling.IgnoreAndPopulate, // Ignore default values
				Formatting = Formatting.Indented
			};

			if (CompactJson)
			{
				settings.Formatting = Formatting.None;
			}

			//TODO Add a category for maps and blueprints
			//File.WriteAllText("R:/tests/SaveMatrix.txt", JsonConvert.SerializeObject(map, settings));
		}

		[NaughtyAttributes.Button()]
		public void SaveMatrixSubsection()
		{
			//Loggy.Log(JsonConvert.SerializeObject(MapSaver.MapSaver.SaveObjects(MetaTileMap)));
			//Loggy.Log(JsonConvert.SerializeObject(MapSaver.MapSaver.SaveTileMap(MetaTileMap)));
			Vector3 Vector1 = (Vector3) Vector3Int1 + new Vector3(0.5f, 0.5f, 0); //TODO Tile map upgrade
			Vector3 Vector2 = (Vector3) Vector3Int2 + new Vector3(-0.5f, -0.5f, 0);

			JsonSerializerSettings settings = new JsonSerializerSettings
			{
				NullValueHandling = NullValueHandling.Ignore, // Ignore null values
				DefaultValueHandling = DefaultValueHandling.IgnoreAndPopulate, // Ignore default values
				Formatting = Formatting.Indented
			};

			if (CompactJson)
			{
				settings.Formatting = Formatting.None;
			}

			//TODO Add a category for maps and blueprints
			//File.WriteAllText("R:/tests/SaveMatrixSubsection.txt", JsonConvert.SerializeObject(MapSaver.MapSaver.SaveMatrix(Compact, MetaTileMap, true, new List<BetterBounds>() {new BetterBounds(Vector1, Vector2)}), settings));
		}


		[NaughtyAttributes.Button()]
		public void SaveMap()
		{
			//Loggy.Log(JsonConvert.SerializeObject(MapSaver.MapSaver.SaveObjects(MetaTileMap)));
			//Loggy.Log(JsonConvert.SerializeObject(MapSaver.MapSaver.SaveTileMap(MetaTileMap)));

			JsonSerializerSettings settings = new JsonSerializerSettings
			{
				NullValueHandling = NullValueHandling.Ignore, // Ignore null values
				DefaultValueHandling = DefaultValueHandling.IgnoreAndPopulate, // Ignore default values
				Formatting = Formatting.Indented
			};

			if (CompactJson)
			{
				settings.Formatting = Formatting.None;
			}

			//Logger.Log(JsonConvert.SerializeObject(MapSaver.MapSaver.SaveObjects(MetaTileMap)));
			//Logger.Log(JsonConvert.SerializeObject(MapSaver.MapSaver.SaveTileMap(MetaTileMap)));
			var Map = MapSaver.SaveMap(MapMatrices, Compact, "COOL MAP");
			//TODO Add a category for maps and blueprints
			if (SAVETONormal)
			{
				//File.WriteAllText("R:/tests/SaveMap.txt", JsonConvert.SerializeObject(Map, settings ));
			}
			else
			{
				//File.WriteAllText("J:/SuperFast Programs/ss13 development/unitystation/SaveMapCompare.txt", JsonConvert.SerializeObject(Map, settings ));
			}

		}


		[NaughtyAttributes.Button()]
		public void SaveALLMap()
		{
			MapMatrices =  FindObjectsByType<MetaTileMap>(FindObjectsSortMode.InstanceID).ToList();
			MapMatrices.Reverse();
			SaveMap();
		}

		[NaughtyAttributes.Button()]
		public void LoadMap()
		{
			// Read the file content
			//string json = File.ReadAllText("R:/tests/SaveMap.txt");
			var json = "";
			MapSaver.CodeClass.ThisCodeClass.Reset();
			// Deserialize the JSON content to a MapData object
			MapSaver.MapData mapData = JsonConvert.DeserializeObject<MapSaver.MapData>(json);
			MapLoader.ServerLoadMap(Vector3.zero, Vector3.zero, mapData).Forget(e => Logs.Loggy.Error(e.ToString()));
		}
	}
}