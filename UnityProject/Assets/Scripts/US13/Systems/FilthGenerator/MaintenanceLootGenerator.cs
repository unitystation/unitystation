using System.Collections.Generic;
using Logs;
using UnityEngine;
using UnityEngine.Tilemaps;
using NaughtyAttributes;
using US13.Core.Lifecycle;
using US13.Managers.NetworkManagement;
using US13.Tilemaps.Tiles;
using US13.Tilemaps.Behaviours.Meta;
using US13.Shuttles;
using US13.Tilemaps.Utils;
using Util;

namespace US13.Systems.MaintenanceLoot
{
	public class MaintenanceLootGenerator : ItemMatrixSystemInit
	{
		public override int Priority => priority;

		public int priority = 100;

		private static readonly System.Random Random = new System.Random();

		[SerializeField] private bool runAutomatic = true;
		[SerializeField] private GameObject lootPrefab = null;

		[Tooltip("Loot only spawns on Base tiles that are in this list.")]
		[SerializeField] private List<LayerTile> allowedBaseTiles = new List<LayerTile>();

		[Tooltip("Minimum pressure (kPa) the tile's gas mix must have.")]
		[SerializeField] private float minPressure = 20f;

		[SerializeField, Range(0f, 100f)] private float lootDensityPercentage = 3f;
		[SerializeField] private int minLoot = 0;
		[SerializeField] private int maxLoot = 60;

		public override void Initialize()
		{
			if (CustomNetworkManager.IsServer == false) return;
			if (runAutomatic) RunLootGenerator();
		}

		[Button]
		public void RunLootGenerator()
		{
			if (lootPrefab == null) return;

			if (allowedBaseTiles.Count == 0)
			{
				Loggy.Warning($"{nameof(MaintenanceLootGenerator)} on {gameObject.name} has no allowed base tiles set.");
				return;
			}

			var baseTilemap = metaTileMap.Layers[LayerType.Base].GetComponent<Tilemap>();
			BoundsInt bounds = baseTilemap.cellBounds;

			var candidates = new List<Vector3Int>();

			for (int x = bounds.xMin; x < bounds.xMax; x++)
			{
				for (int y = bounds.yMin; y < bounds.yMax; y++)
				{
					var localPlace = new Vector3Int(x, y, 0);
					if (IsValidLootTile(localPlace)) candidates.Add(localPlace);
				}
			}

			int count = Mathf.RoundToInt(candidates.Count * (lootDensityPercentage / 100f));
			count = Mathf.Min(Mathf.Clamp(count, minLoot, maxLoot), candidates.Count);

			for (int i = 0; i < count; i++)
			{
				int j = Random.Next(i, candidates.Count);
				(candidates[i], candidates[j]) = (candidates[j], candidates[i]);

				Spawn.ServerPrefab(lootPrefab, candidates[i].ToWorld(tileChangeManager.MetaTileMap.matrix));
			}
		}

		private bool IsValidLootTile(Vector3Int localPlace)
		{
			if (metaTileMap.HasTile(localPlace) == false) return false;

			// Base tile must be one of the ones set in the inspector
			var baseTile = metaTileMap.GetTile(localPlace, LayerType.Base);
			if (baseTile == null || allowedBaseTiles.Contains(baseTile) == false) return false;

			// Nothing on the floor or wall layer
			if (metaTileMap.GetTile(localPlace, LayerType.Floors) != null) return false;
			if (metaTileMap.GetTile(localPlace, LayerType.Walls) != null) return false;
			if (metaTileMap.GetTile(localPlace, LayerType.Windows) != null) return false;
			return true;
		}
	}
}