using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Linq;
using System.Threading;
using Chemistry;
using Logs;
using SecureStuff;
using UnityEngine;
using US13._3D;
using US13.Core.Physics;
using US13.Health.Objects;
using US13.Managers;
using US13.Managers.MatrixManager;
using US13.Managers.NetworkManagement;
using US13.Managers.UpdateManager;
using US13.Objects;
using US13.ScriptableObjects;
using US13.Shuttles;
using US13.Tilemaps.Behaviours.Objects;
using US13.Tilemaps.Tiles;
using US13.Tilemaps.Utils;
using Util;
using UniversalObjectPhysics = US13.Core.Physics.UniversalObjectPhysics;
#if UNITY_EDITOR
using Debug = UnityEngine.Debug;

#endif

namespace US13.Tilemaps.Behaviours.Layers
{
	[ExecuteInEditMode]
	public class MetaTileMap : MonoBehaviour
	{
		public int TargetMSpreFrame = 20;

		private Stopwatch stopwatch = new Stopwatch();

		private readonly ChunkedTileMap<TileLocation>[] PresentTiles =
			new ChunkedTileMap<TileLocation>[]
			{
				new ChunkedTileMap<TileLocation>(),
				new ChunkedTileMap<TileLocation>(),
				new ChunkedTileMap<TileLocation>(),
				new ChunkedTileMap<TileLocation>(),
				new ChunkedTileMap<TileLocation>(),
				new ChunkedTileMap<TileLocation>(),
				new ChunkedTileMap<TileLocation>(),
				new ChunkedTileMap<TileLocation>(),
				new ChunkedTileMap<TileLocation>(),
				new ChunkedTileMap<TileLocation>(),
				new ChunkedTileMap<TileLocation>(),
				new ChunkedTileMap<TileLocation>(),
				new ChunkedTileMap<TileLocation>(),
				new ChunkedTileMap<TileLocation>(),
			}; // == max Value + 1

		public ChunkedTileMap<TileLocation>[] PresentTilesNeedsLock => PresentTiles;

		private readonly ChunkedTileMap<List<TileLocation>>[] MultilayerPresentTiles =
			new ChunkedTileMap<List<TileLocation>>[]
			{
				new ChunkedTileMap<List<TileLocation>>(),
				new ChunkedTileMap<List<TileLocation>>(),
				new ChunkedTileMap<List<TileLocation>>(),
				new ChunkedTileMap<List<TileLocation>>(),
				new ChunkedTileMap<List<TileLocation>>(),
				new ChunkedTileMap<List<TileLocation>>(),
				new ChunkedTileMap<List<TileLocation>>(),
				new ChunkedTileMap<List<TileLocation>>(),
				new ChunkedTileMap<List<TileLocation>>(),
				new ChunkedTileMap<List<TileLocation>>(),
				new ChunkedTileMap<List<TileLocation>>(),
				new ChunkedTileMap<List<TileLocation>>(),
				new ChunkedTileMap<List<TileLocation>>(),
				new ChunkedTileMap<List<TileLocation>>(),
			}; // == max Value

		public ChunkedTileMap<List<TileLocation>>[] MultilayerPresentTilesNeedsLock => MultilayerPresentTiles;

		private BetterBoundsInt?[]
			BoundLocations = new BetterBoundsInt?[14]; //NOTE TODO UPATE When you add a new Layer!!!

		private bool Init = false;


		public List<string> MassAndCentreLock = new List<string>();
		public Vector3 LocalCentreOfMass = Vector3.zero;
		public Vector3 LocalTotalMasslocations = Vector3.zero;
		public float Mass = 0; //Nothing lighter!


		public bool ClientReceivedTiles = false;

		/// <summary>
		/// Use this dictionary only if performance isn't critical, otherwise try using arrays below
		/// </summary>This
		public Dictionary<LayerType, Layer> Layers { get; private set; }

		private static readonly Stack<TileLocation> PooledTileLocation = new Stack<TileLocation>();

		private static TileLocation GetPooledTile()
		{
			lock (PooledTileLocation)
			{
				return PooledTileLocation.Count > 0 ? PooledTileLocation.Pop() : new TileLocation();
			}
		}

		public Dictionary<Vector3Int, TileSaveRollback> TileSaveRollbacks =
			new Dictionary<Vector3Int, TileSaveRollback>();


		public Queue<TileLocation> QueuedChanges = new Queue<TileLocation>();

		//Using arrays for iteration speed
		public LayerType[] LayersKeys { get; private set; }
		public Layer[] LayersValues { get; private set; }
		public ObjectLayer ObjectLayer { get; private set; }

		//Determines the maximum amount of overlays allowed on a tile
		private const int OVERLAY_LIMIT = 20;

		public List<Layer> ffLayersValues;

		public Layer[] PassableAffecting { get; private set; }

		public Layer[] AtmosphericAffecting { get; private set; }

		/// <summary>
		/// Array of only layers that can ever contain solid stuff
		/// </summary>
		public Layer[] SolidLayersValues { get; private set; }

		/// <summary>
		/// Layers that contain TilemapDamage
		/// </summary>
		public Layer[] DamageableLayers { get; private set; }

		public Layer BaseLayer { get; private set; }

		public Matrix matrix = null;

		private Thread mainThread;

		private BetterBoundsInt? LocalCachedBounds;
		private BetterBounds? GlobalCachedBounds;

		private BetterBounds? GlobalCachedCollisionBounds;


		[NonSerialized] public Matrix4x4? localToWorldMatrix = null;
		[NonSerialized] public Matrix4x4? worldToLocalMatrix = null;

		//Vector3[4] {bottomLeft, bottomRight, topLeft, topRight}
		private Vector3[] globalPoints = new Vector3[4];

		public float Resistance(Vector3Int cellPos, bool includeObjects = true)
		{
			float resistance = 0;
			foreach (var damageableLayer in DamageableLayers)
			{
				resistance += damageableLayer.TilemapDamage.Integrity(cellPos);
			}

			if (includeObjects && ObjectLayer)
			{
				resistance += ObjectLayer.GetObjectResistanceAt(cellPos, true);
			}

			return resistance;
		}

		private void OnEnable()
		{
			Mass = 0;
			LocalTotalMasslocations = Vector3.zero;
			Layers = new Dictionary<LayerType, Layer>();
			var layersKeys = new List<LayerType>();
			var layersValues = new List<Layer>();
			var solidLayersValues = new List<Layer>();
			var damageableLayersValues = new List<Layer>();

			var PassableValues = new List<Layer>();
			var AtmosphericAffectingValues = new List<Layer>();

			foreach (Layer layer in GetComponentsInChildren<Layer>(true))
			{
				layer.metaTileMap = this;
				var type = layer.LayerType;
				Layers[type] = layer;
				layersKeys.Add(type);
				layersValues.Add(layer);
				if (type == LayerType.Base)
				{
					BaseLayer = layer;
				}


				if (type is LayerType.Walls or LayerType.Windows or LayerType.Grills or LayerType.Tables)
				{
					PassableValues.Add(layer);
				}

				if (type is LayerType.Walls or LayerType.Windows or LayerType.Floors or LayerType.Base)
				{
					AtmosphericAffectingValues.Add(layer);
				}

				if (layer.GetComponent<TilemapDamage>())
				{
					damageableLayersValues.Add(layer);
				}

				if (layer.LayerType == LayerType.Objects)
				{
					ObjectLayer = layer as ObjectLayer;
					continue;
				}

				BetterBoundsInt? InBoundLocations = null;

				if (layer.LayerType.IsMultilayer() == false)
				{
					var ToInsertDictionary = new ChunkedTileMap<TileLocation>();
					BoundsInt bounds = layer.Tilemap.cellBounds;
					TileLocation Tile = null;
					for (int n = bounds.xMin; n < bounds.xMax; n++)
					{
						for (int p = bounds.yMin; p < bounds.yMax; p++)
						{
							Vector3Int localPlace = (new Vector3Int(n, p, 0));
							var getTile = layer.Tilemap.GetTile(localPlace) as LayerTile;
							if (getTile != null)
							{
								if (layer.LayerType is LayerType.Base or LayerType.Walls)
								{
									lock (MassAndCentreLock)
									{
										LocalTotalMasslocations += (getTile.Mass * localPlace.To3());
										Mass += getTile.Mass;
										LocalCentreOfMass = LocalTotalMasslocations / Mass;
									}
								}

								Tile = GetPooledTile();
								Tile.LocalPosition = localPlace;
								Tile.metaTileMap = this;
								Tile.layer = layer;
								Tile.layerTile = getTile;
								Tile.Colour = layer.Tilemap.GetColor(localPlace);
								Tile.transformMatrix = layer.Tilemap.GetTransformMatrix(localPlace);


								ToInsertDictionary[localPlace] = Tile;
								if (InBoundLocations == null)
								{
									InBoundLocations = new BetterBoundsInt()
									{
										Maximum = Tile.LocalPosition,
										Minimum = Tile.LocalPosition
									};
								}

								InBoundLocations.Value.ExpandToPoint2D(localPlace);
							}
						}
					}

					lock (PresentTiles)
					{
						PresentTiles[(int) layer.LayerType] = ToInsertDictionary;
						if (layer.LayerType == LayerType.Base) navigationRects = null;
					}
				}


				if (type != LayerType.Effects
				    && type != LayerType.None
				    && type != LayerType.UnderObjectsEffects)
				{
					solidLayersValues.Add(layer);
					BoundLocations[(int) layer.LayerType] = InBoundLocations;
				}
				else
				{
					BoundLocations[(int) layer.LayerType] = null;
				}
			}

			lock (PresentTiles)
			{
				PresentTiles[(int) LayerType.Objects] = new ChunkedTileMap<TileLocation>();
			}


			layersKeys.Sort((layerOne, layerTwo) =>
				layerOne.GetOrder().CompareTo(layerTwo.GetOrder()));

			LayersKeys = layersKeys.ToArray();
			layersValues.Sort((layerOne, layerTwo) =>
				layerOne.LayerType.GetOrder().CompareTo(layerTwo.LayerType.GetOrder()));
			AtmosphericAffecting = AtmosphericAffectingValues.ToArray();
			LayersValues = layersValues.ToArray();

			PassableAffecting = PassableValues.ToArray();

			SolidLayersValues = solidLayersValues.ToArray();
			damageableLayersValues.Sort((layerOne, layerTwo) =>
				layerOne.LayerType.GetOrder().CompareTo(layerTwo.LayerType.GetOrder()));

			DamageableLayers = damageableLayersValues.ToArray();
			matrix = GetComponent<Matrix>();
			mainThread = Thread.CurrentThread;
			if (Application.isPlaying)
			{
				UpdateManager.Add(CallbackType.UPDATE, UpdateMe);
			}

			var transform1 = ObjectLayer.transform;
			localToWorldMatrix = transform1.localToWorldMatrix;
			worldToLocalMatrix = transform1.worldToLocalMatrix;
			CacheLocalBound();
			Init = true;
		}


		public void UpdateTransformMatrix()
		{
			var transform1 = ObjectLayer.transform;
			localToWorldMatrix = transform1.localToWorldMatrix;
			worldToLocalMatrix = transform1.worldToLocalMatrix;
			lock (matrix)
			{
				NullifyWorldBounds();
			}
		}

		private void OnDisable()
		{
			if (Application.isPlaying)
			{
				UpdateManager.Remove(CallbackType.UPDATE, UpdateMe);
			}
		}

		public void UpdateMe()
		{
			var transform1 = ObjectLayer.transform;
			localToWorldMatrix = transform1.localToWorldMatrix;
			worldToLocalMatrix = transform1.worldToLocalMatrix;
			if (QueuedChanges.Count == 0)
				return;

			stopwatch.Reset();
			stopwatch.Start();
			TileLocation tileLocation = null;
			lock (QueuedChanges)
			{
				while (stopwatch.ElapsedMilliseconds < TargetMSpreFrame)
				{
					if (QueuedChanges.Count == 0)
						break;
					tileLocation = QueuedChanges.Dequeue();

					MainThreadTileChange(tileLocation);
					tileLocation.InQueue = false;
				}
			}

			stopwatch.Stop();

			foreach (var layer in LayersValues)
			{
				layer.overlayStore.Clear();
			}
		}

		private void ApplyTileChange(TileLocation tileLocation)
		{
			lock (QueuedChanges)
			{
				if (tileLocation.InQueue) return;
				tileLocation.InQueue = true;
				//cant modify the unity tilemap in a non main thread
				QueuedChanges.Enqueue(tileLocation);
			}
		}

		public void MainThreadTileChange(TileLocation tileLocation)
		{
			if (tileLocation.layerTile == null)
			{
				MainThreadRemoveTile(tileLocation);
			}
			else
			{
				MainThreadSetTile(tileLocation);
			}
		}

		private void MainThreadRemoveTile(TileLocation tileLocation)
		{
			//Remove before setting
			if (tileLocation.InternalLayerTile is FuncPlaceRemoveTile funcPlaceRemoveTile &&
			    CustomNetworkManager.IsServer)
			{
				funcPlaceRemoveTile.OnRemoved(tileLocation.LocalPosition, matrix, tileLocation, tileLocation.DropItems);
			}

			tileLocation.InternalLayerTile = null;
			tileLocation.layer.RemoveTile(tileLocation.LocalPosition);

			if (tileLocation.AssociatedSetCubeSprite != null)
			{
				Destroy(tileLocation.AssociatedSetCubeSprite.gameObject);
			}

			//TODO note Boundaries only recap later when tiles are added outside of it, so therefore it can only increase in size
			// remember update transforms and position and colour when removing On tile map I'm assuming It doesn't clear it?
			// Maybe it sets it to the correct ones when you set a tile idk
			var position = tileLocation.LocalPosition;
			var layer = tileLocation.layer;


			if (CustomNetworkManager.IsServer)
			{
				if (tileLocation.layer.LayerType.IsMultilayer()) //TODO Tilemap upgrade
				{
					matrix.TileChangeManager.AddToChangeList(tileLocation.LocalPosition, tileLocation.layer.LayerType,
						tileLocation.layer, null, true, true);
				}
				else
				{
					matrix.TileChangeManager.AddToChangeList(tileLocation.LocalPosition, tileLocation.layer.LayerType,
						tileLocation.layer, null, false, true);
				}
			}

			if (tileLocation.layer.LayerType == LayerType.Base)
			{
				tileLocation.layer.TilemapDamage.SwitchObjectsMatrixAt(tileLocation.LocalPosition);
			}

			lock (PooledTileLocation)
			{
				PooledTileLocation.Push(tileLocation);
			}

			tileLocation.Clean();

			layer.SubsystemManager.UpdateAt(position);
		}

		private void MainThreadSetTile(TileLocation tileLocation)
		{
			tileLocation.layer.SetTile(tileLocation.LocalPosition, tileLocation.layerTile,
				tileLocation.transformMatrix, tileLocation.Colour);

			if (Manager3D.Is3D && GameData.IsHeadlessServer == false)
			{
				if (tileLocation.layer.LayerType == LayerType.Walls ||
				    tileLocation.layer.LayerType == LayerType.Windows)
				{
					var Sprite3D = Instantiate(CommonPrefabs.Instance.Cube3D,
						tileLocation.LocalPosition + new Vector3(0.5f, 0.5f, 0), new Quaternion(),
						tileLocation.layer.transform).GetComponent<SetCubeSprite>();

					Sprite3D.gameObject.transform.localPosition =
						tileLocation.LocalPosition + new Vector3(0.5f, 0.5f, 0);

					tileLocation.AssociatedSetCubeSprite = Sprite3D;
					Sprite3D.SetSprite(tileLocation.layerTile.PreviewSprite);
				}
			}


			if (CustomNetworkManager.IsServer)
			{
				if (tileLocation.layerTile.LayerType.IsMultilayer()) //TODO Tilemap upgrade
				{
					matrix.TileChangeManager.AddToChangeList(tileLocation.LocalPosition,
						tileLocation.layerTile.LayerType, tileLocation.layer, tileLocation, true, false);
				}
				else
				{
					matrix.TileChangeManager.AddToChangeList(tileLocation.LocalPosition,
						tileLocation.layerTile.LayerType, tileLocation.layer, tileLocation, false, false);
				}

				if (tileLocation.NewTile)
				{
					MatrixManager.Instance.spaceMatrix.TilemapsDamage[0].SwitchObjectsMatrixAt(tileLocation
						.LocalPosition
						.ToWorld(tileLocation.metaTileMap.matrix)
						.ToLocal(MatrixManager.Instance.spaceMatrix).RoundToInt());
					tileLocation.NewTile = false;
				}
			}

			HandleBoundChange(tileLocation);

			tileLocation.layer.SubsystemManager.UpdateAt(tileLocation.LocalPosition);


			if (tileLocation.layerTile is FuncPlaceRemoveTile funcPlaceRemoveTile && CustomNetworkManager.IsServer)
			{
				funcPlaceRemoveTile.OnPlaced(tileLocation.LocalPosition, matrix, tileLocation);
			}
		}

		/// <summary>
		/// Apply damage to damageable layers, top to bottom.
		/// If tile gets destroyed, remaining damage is applied to the layer below
		/// Returns how much damage was absorbed
		/// </summary>
		public float ApplyDamage(Vector3Int cellPos, float damage, Vector3Int worldPos,
			AttackType attackType = AttackType.Melee)
		{
			float RemainingDamage = damage;
			foreach (var damageableLayer in DamageableLayers)
			{
				if (RemainingDamage <= 0f)
				{
					return (damage);
				}

				RemainingDamage -= damageableLayer.TilemapDamage.ApplyDamage(damage, attackType, worldPos);
			}

			if (RemainingDamage > damage)
			{
				return (damage);
			}

			return (damage - RemainingDamage);
		}

		public bool IsPassableAtOneTileMapV2(Vector3Int origin, Vector3Int to, CollisionType colliderType,
			List<IBumpableObject> Bumps, ICustomTilePassable ICustomTilePassable)
		{
			// Simple case: orthogonal travel
			if (origin.x == to.x || origin.y == to.y)
			{
				return IsPassableAtOrthogonalTileV2(origin, to, colliderType, Bumps, ICustomTilePassable);
			}
			else // diagonal travel
			{
				Vector3Int toX = new Vector3Int(to.x, origin.y, origin.z);


				bool isPassableIfHorizontalFirst =
					IsPassableTileMapHorizontal(origin, to, colliderType, Bumps, ICustomTilePassable);

				if (isPassableIfHorizontalFirst)
				{
					return true;
				}


				bool isPassableIfVerticalFirst =
					IsPassableTileMapVertical(origin, to, colliderType, Bumps, ICustomTilePassable);

				if (isPassableIfVerticalFirst)
				{
					return true;
				}


				return false;
			}
		}

		public bool IsPassableAtOneObjectsV2(Vector3Int localOrigin, Vector3Int localTo, UniversalObjectPhysics context,
			List<UniversalObjectPhysics> Pushings, List<IBumpableObject> Bumps,
			List<UniversalObjectPhysics> Hits = null)
		{
			// Simple case: orthogonal travel
			if (localOrigin.x == localTo.x || localOrigin.y == localTo.y)
			{
				return IsPassableAtOrthogonalObjectsV2(localOrigin, localTo, context, Pushings, Bumps, Hits: Hits);
			}
			else // diagonal travel
			{
				bool isPassableIfHorizontalFirst =
					IsPassableObjectsHorizontal(localOrigin, localTo, context, Pushings, Bumps, Hits);
				if (isPassableIfHorizontalFirst) return true;


				bool isPassableIfVerticalFirst =
					IsPassableObjectsVertical(localOrigin, localTo, context, Pushings, Bumps, Hits);
				if (isPassableIfVerticalFirst) return true;


				return false;
			}
		}

		public bool IsPassableObjectsHorizontal(Vector3Int origin, Vector3Int to, UniversalObjectPhysics context,
			List<UniversalObjectPhysics> Pushings, List<IBumpableObject> Bumps,
			List<UniversalObjectPhysics> Hits = null)
		{
			Vector3Int toX = new Vector3Int(to.x, origin.y, origin.z);
			bool isPassableIfHorizontalFirst =
				IsPassableAtOrthogonalObjectsV2(origin, toX, context, Pushings, Bumps, origin, to, Hits) &&
				IsPassableAtOrthogonalObjectsV2(toX, to, context, Pushings, Bumps, origin, to, Hits);

			return isPassableIfHorizontalFirst;
		}


		public bool IsPassableObjectsVertical(Vector3Int origin, Vector3Int to, UniversalObjectPhysics context,
			List<UniversalObjectPhysics> Pushings, List<IBumpableObject> Bumps,
			List<UniversalObjectPhysics> Hits = null)
		{
			Vector3Int toY = new Vector3Int(origin.x, to.y, origin.z);
			return IsPassableAtOrthogonalObjectsV2(origin, toY, context, Pushings, Bumps, origin, to, Hits) &&
			       IsPassableAtOrthogonalObjectsV2(toY, to, context, Pushings, Bumps, origin, to, Hits);
		}

		public bool IsPassableTileMapHorizontal(Vector3Int origin, Vector3Int to, CollisionType colliderType,
			List<IBumpableObject> Bumps, ICustomTilePassable ICustomTilePassable)
		{
			Vector3Int toX = new Vector3Int(to.x, origin.y, origin.z);
			bool isPassableIfHorizontalFirst =
				IsPassableAtOrthogonalTileV2(origin, toX, colliderType, Bumps, ICustomTilePassable) &&
				IsPassableAtOrthogonalTileV2(toX, to, colliderType, Bumps, ICustomTilePassable);

			return isPassableIfHorizontalFirst;
		}

		public bool IsPassableTileMapVertical(Vector3Int origin, Vector3Int to, CollisionType colliderType,
			List<IBumpableObject> Bumps, ICustomTilePassable ICustomTilePassable)
		{
			Vector3Int toY = new Vector3Int(origin.x, to.y, origin.z);
			return IsPassableAtOrthogonalTileV2(origin, toY, colliderType, Bumps, ICustomTilePassable) &&
			       IsPassableAtOrthogonalTileV2(toY, to, colliderType, Bumps, ICustomTilePassable);
		}


		public bool IsPassableAtOneTileMap(Vector3Int origin, Vector3Int to, bool isServer,
			CollisionType collisionType = CollisionType.Player, bool inclPlayers = true, GameObject context = null,
			List<LayerType> excludeLayers = null, List<TileType> excludeTiles = null, bool ignoreObjects = false,
			bool isReach = false, bool onlyExcludeLayerOnDestination = false)
		{
			// Simple case: orthogonal travel
			if (origin.x == to.x || origin.y == to.y)
			{
				return IsPassableAtOrthogonal(origin, to, isServer, collisionType, inclPlayers, context, excludeLayers,
					excludeTiles, ignoreObjects, isReach: isReach);
			}
			else // diagonal travel
			{
				Vector3Int toX = new Vector3Int(to.x, origin.y, origin.z);
				Vector3Int toY = new Vector3Int(origin.x, to.y, origin.z);

				List<LayerType> diagonalExcludes = onlyExcludeLayerOnDestination ? null : excludeLayers;

				bool isPassableIfHorizontalFirst = IsPassableAtOrthogonal(origin, toX, isServer, collisionType,
					                                   inclPlayers, context, diagonalExcludes,
					                                   excludeTiles, ignoreObjects, isReach: isReach) &&
				                                   IsPassableAtOrthogonal(toX, to, isServer, collisionType, inclPlayers,
					                                   context, excludeLayers, excludeTiles, ignoreObjects,
					                                   isReach: isReach);

				if (isPassableIfHorizontalFirst) return true;

				bool isPassableIfVerticalFirst = IsPassableAtOrthogonal(origin, toY, isServer, collisionType,
					                                 inclPlayers, context, diagonalExcludes,
					                                 excludeTiles, ignoreObjects, isReach: isReach) &&
				                                 IsPassableAtOrthogonal(toY, to, isServer, collisionType, inclPlayers,
					                                 context, excludeLayers, excludeTiles, ignoreObjects,
					                                 isReach: isReach);

				return isPassableIfVerticalFirst;
			}
		}

		private bool IsPassableAtOrthogonalObjectsV2(Vector3Int localOrigin, Vector3Int localTo,
			UniversalObjectPhysics context,
			List<UniversalObjectPhysics> Pushings, List<IBumpableObject> Bumps, Vector3Int? originalFrom = null,
			Vector3Int? originalTo = null, List<UniversalObjectPhysics> Hits = null)
		{
			return ObjectLayer.IsPassableAtOnThisLayerV2(localOrigin, localTo, CustomNetworkManager.IsServer, context,
				Pushings,
				Bumps, originalFrom, originalTo, Hits);
		}


		private bool IsPassableAtOrthogonalTileV2(Vector3Int origin, Vector3Int to, CollisionType colliderType,
			List<IBumpableObject> Bumps, ICustomTilePassable ICustomTilePassable)
		{
			if (ICustomTilePassable != null)
			{
				var Result =
					ICustomTilePassable.IsCustomPassableAtOrthogonalTileV2(origin, to, colliderType, Bumps, this);
				if (Result == false)
				{
					return false;
				}
				else if (ICustomTilePassable.OverridesBehaviour)
				{
					return true;
				}
			}


			TileLocation tileLocation = null;
			for (var i = 0; i < PassableAffecting.Length; i++)
			{
				var solidLayer = PassableAffecting[i];

				tileLocation = GetCorrectTileLocationForLayer(to, solidLayer);

				if (tileLocation?.layerTile == null) continue;
				var tile = tileLocation.layerTile as BasicTile;

				if (tile.IsPassable(colliderType, origin, this) == false)
				{
					foreach (var interaction in tile.TileInteractions)
					{
						if (interaction is IBumpableObject bump)
						{
							if (Bumps.Contains(bump) == false)
							{
								Bumps.Add(bump);
							}
						}
					}

					return false;
				}
			}

			return true;
		}


		private bool IsPassableAtOrthogonal(Vector3Int origin, Vector3Int to, bool isServer,
			CollisionType collisionType = CollisionType.Player, bool inclPlayers = true, GameObject context = null,
			List<LayerType> excludeLayers = null, List<TileType> excludeTiles = null, bool ignoreObjects = false,
			bool isReach = false)
		{
			if (ignoreObjects == false &&
			    ObjectLayer.IsPassableAtOnThisLayer(origin, to, isServer, collisionType, inclPlayers, context,
				    excludeTiles, isReach: isReach) == false)
			{
				return false;
			}

			TileLocation tileLocation = null;
			for (var i = 0; i < PassableAffecting.Length; i++)
			{
				var solidLayer = PassableAffecting[i];

				// Skip floor & base collisions if this is not a shuttle
				if (collisionType != CollisionType.Shuttle)
				{
					if ((solidLayer.LayerType == LayerType.Grills || solidLayer.LayerType == LayerType.Tables ||
					     solidLayer.LayerType == LayerType.Walls || solidLayer.LayerType == LayerType.Windows) == false)
					{
						continue;
					}
				}

				// Skip if the current tested layer is being excluded.
				if (excludeLayers != null && excludeLayers.Contains(solidLayer.LayerType))
				{
					continue;
				}

				tileLocation = GetCorrectTileLocationForLayer(to, solidLayer);

				if (tileLocation?.layerTile == null) continue;
				var tile = tileLocation.layerTile as BasicTile;

				// Return passable if the tile type is being excluded from checks.
				if (excludeTiles != null && excludeTiles.Contains(tile.TileType))
					continue;

				if (tile.IsPassable(collisionType, origin, this) == false)
				{
					return false;
				}
			}

			return true;
		}

		public bool IsAtmosPassableAt(Vector3Int position, bool isServer)
		{
			return IsAtmosPassableAt(position, position, isServer);
		}

		public bool IsAtmosPassableAt(Vector3Int origin, Vector3Int to, bool isServer)
		{
			Vector3Int toX = new Vector3Int(to.x, origin.y, origin.z);
			Vector3Int toY = new Vector3Int(origin.x, to.y, origin.z);

			return _IsAtmosPassableAt(origin, toX, isServer) && _IsAtmosPassableAt(toX, to, isServer) ||
			       _IsAtmosPassableAt(origin, toY, isServer) && _IsAtmosPassableAt(toY, to, isServer);
		}

		private bool _IsAtmosPassableAt(Vector3Int origin, Vector3Int to, bool isServer) //TODO needs Object Passable
		{
			if (ObjectLayer.IsAtmosPassableAt(origin, to, isServer) == false)
			{
				return false;
			}


			TileLocation tileLocation = null;
			foreach (var layer in LayersValues)
			{
				if (layer.LayerType == LayerType.Walls || layer.LayerType == LayerType.Windows)
				{
					lock (PresentTiles)
					{
						PresentTiles[(int) layer.LayerType].TryGetValue(to, out tileLocation);
					}

					if (tileLocation?.layerTile == null) continue;
					if ((tileLocation.layerTile as BasicTile)?.IsAtmosPassable() == false)
					{
						return false;
					}
				}
			}

			return true;
		}

		public bool IsConstructable(Vector3Int position)
		{
			bool canConstruct = false;
			foreach (var layer in LayersValues)
			{
				TileLocation tileLocation = null;
				ChunkedTileMap<TileLocation> tiles;
				if (layer.LayerType == LayerType.Objects)
					continue;

				lock (PresentTiles)
				{
					PresentTiles[(int) layer.LayerType].TryGetValue(position, out tileLocation);
				}

				if (tileLocation?.layerTile == null)
					continue;

				if ((tileLocation.layerTile as BasicTile)?.constructable == false)
				{
					canConstruct = false;
					break;
				}

				canConstruct = true;
			}

			return canConstruct;
		}


		public bool IsSpaceAt(Vector3Int position, bool isServer, bool UseExactForMultilayer = false)
		{
			TileLocation tileLocation = null;
			foreach (var layer in AtmosphericAffecting)
			{
				tileLocation = GetCorrectTileLocationForLayer(position, layer, UseExactForMultilayer);

				if (tileLocation?.layerTile == null) continue;
				if ((tileLocation.layerTile as BasicTile)?.IsSpace() == false)
				{
					return false;
				}
			}

			return true;
		}


		public TileLocation GetCorrectTileLocationForLayer(Vector3Int position, Layer layer,
			bool UseExactForMultilayer = false)
		{
			TileLocation tileLocation = null;
			if (layer.LayerType.IsMultilayer()) //TODO Tile map upgrade
			{
				if (UseExactForMultilayer)
				{
					tileLocation = GetTileExactLocationMultilayer(position, layer);
				}
				else
				{
					tileLocation = GetTileLocationMultilayer(position, layer);
				}
			}
			else
			{
				lock (PresentTiles)
				{
					PresentTiles[(int) layer.LayerType].TryGetValue(position, out tileLocation);
				}
			}

			return tileLocation;
		}

		public bool IsTableAt(Vector3Int position)
		{
			if (Layers.TryGetValue(LayerType.Tables, out var layer))
			{
				TileLocation tileLocation = null;
				lock (PresentTiles)
				{
					PresentTiles[(int) layer.LayerType].TryGetValue(position, out tileLocation);
				}

				return tileLocation?.layerTile;
			}

			return false;
		}

		public bool IsTableAt(Vector3Int position, out LayerTile table)
		{
			table = null;
			if (Layers.TryGetValue(LayerType.Tables, out var layer))
			{
				TileLocation tileLocation = null;
				lock (PresentTiles)
				{
					PresentTiles[(int) layer.LayerType].TryGetValue(position, out tileLocation);
				}

				table = tileLocation?.layerTile;
				return tileLocation?.layerTile;
			}

			return false;
		}

		public Vector3Int SetTile(Vector3Int position, TileType TileType, string tileName,
			Matrix4x4? matrixTransform = null,
			Color? color = null,
			bool isPlaying = true
			, bool MapSaveRecord = false,
			bool useExactForMultilayer = false)
		{
			return SetTile(position, TileManager.GetTile(TileType, tileName), matrixTransform, color, isPlaying,
				useExactForMultilayer, MapSaveRecord: MapSaveRecord);
		}

		private const int MaxDepth = 50;

		public Vector3Int SetTile(Vector3Int position, LayerTile tile, Matrix4x4? matrixTransform = null,
			Color? color = null,
			bool isPlaying = true, bool useExactForMultilayer = false, bool MapSaveRecord = false)
		{
			if (MapSaveRecord)
			{
				if (TileSaveRollbacks.ContainsKey(position))
				{
					TileSaveRollbacks[position].ChangedToLayerTile = tile;
				}
				else
				{
					TileSaveRollback TileSaveRollback = new TileSaveRollback();
					TileSaveRollback.LocalPosition = position;
					TileSaveRollback.ChangedToLayerTile = tile;
					TileSaveRollback.InitialLayerTile = GetTile(position, tile.LayerType);


					TileSaveRollbacks[position] = TileSaveRollback;
				}
			}

			if (Layers.TryGetValue(tile.LayerType, out var layer))
			{
				if (isPlaying == false) //is the game playing or is this the levelbrush?
				{
					if (tile.LayerType.IsMultilayer() && useExactForMultilayer == false) //TODO Tile map upgrade
					{
						var found = false;
						for (int i = 0; i < MaxDepth; i++)
						{
							position.z = 1 - i;
							if (layer.GetTile(position) == null)
							{
								layer.SetTile(position, tile,
									matrixTransform.GetValueOrDefault(Matrix4x4.identity),
									color.GetValueOrDefault(Color.white));

								found = true;
								break;
							}
						}

						if (found == false)
						{
							Loggy.Error(
								$"Tile has reached maximum Meta data system depth {MaxDepth}, This could be from accidental placing of multiple tiles",
								Category.Editor);
						}
					}
					else
					{
						layer.SetTile(position, tile,
							matrixTransform.GetValueOrDefault(Matrix4x4.identity),
							color.GetValueOrDefault(Color.white));
					}
				}


				TileLocation tileLocation = null;

				if (tile.LayerType.IsMultilayer()) //TODO Tile map upgrade
				{
					lock (MultilayerPresentTiles)
					{
						var tileLocations = GetTileLocationsNeedLockSurrounding(position, layer);
						tileLocations ??= new List<TileLocation>();

						int index = 0;
						if (useExactForMultilayer == false)
						{
							index = FindFirstEmpty(tileLocations);
							position.z = 1 - index;
						}
						else
						{
							index = 1 - position.z;
							while (tileLocations.Count < (index + 1))
							{
								tileLocations.Add(null);
							}
						}


						if (tileLocations[index] == null)
						{
							tileLocations[index] = GetPooledTile();
							tileLocations[index].layer = layer;

							tileLocations[index].metaTileMap = this;
							tileLocations[index].LocalPosition = position;
							tileLocations[index].NewTile = true;
						}

						tileLocation = tileLocations[index];
					}
				}
				else
				{
					lock (PresentTiles)
					{
						PresentTiles[(int) layer.LayerType].TryGetValue(position, out tileLocation);
					}

					if (tileLocation == null)
					{
						tileLocation = GetPooledTile();
						tileLocation.layer = layer;
						tileLocation.metaTileMap = this;
						tileLocation.LocalPosition = position;
						tileLocation.NewTile = true;
						lock (PresentTiles)
						{
							PresentTiles[(int) layer.LayerType][position] = tileLocation;
							if (layer.LayerType == LayerType.Base) navigationRects = null;
						}
					}
				}


				LayerTile preExistingTile = tileLocation.layerTile;

				tileLocation.layerTile = tile;
				tileLocation.transformMatrix = matrixTransform.GetValueOrDefault(Matrix4x4.identity);

				// If a colour was provided, apply it. If the colour is translucent and the tile is an overlay/effects
				// type, average its alpha with the average alpha of its immediate 4-neighbour tiles to produce a blended opacity.
				Color assignedColor = color.GetValueOrDefault(Color.white);

				// Only blend alpha for overlay/effects-type layers where transparency makes visual sense
				assignedColor = MixLocalOverlayColors(position, assignedColor, tileLocation);

				tileLocation.Colour = assignedColor;

				if (preExistingTile != null)
				{
					if (tileLocation.layer.LayerType is LayerType.Base or LayerType.Walls)
					{
						lock (MassAndCentreLock)
						{
							if (Mass != 0)
							{
								LocalTotalMasslocations -= (preExistingTile.Mass * position.To3());
								Mass -= preExistingTile.Mass;
								LocalCentreOfMass = LocalTotalMasslocations / Mass;
							}
						}
					}
				}


				if (tileLocation.layer.LayerType is LayerType.Base or LayerType.Walls)
				{
					lock (MassAndCentreLock)
					{
						LocalTotalMasslocations += (tile.Mass * position.To3());
						Mass += tile.Mass;
						LocalCentreOfMass = LocalTotalMasslocations / Mass;
					}
				}

				HandleBoundChange(tileLocation);

				ApplyTileChange(tileLocation);

				return position;
			}
			else
			{
				LogMissingLayer(position, tile.LayerType);
			}

			return position;
		}

		private Color MixLocalOverlayColors(Vector3Int position, Color assignedColor, TileLocation tileLocation)
		{
			if (tileLocation.layer.LayerType is not LayerType.Effects or LayerType.UnderObjectsEffects)
				return assignedColor;
			if (assignedColor.a is >= 1f or < Reagent.MINIMUM_PUDDLE_OPACITY) return assignedColor;
			float neighborAlphaSum = 0f;
			int neighborCount = 0;
			var neighborDirs = new[]
				{new Vector3Int(1, 0, 0), new Vector3Int(-1, 0, 0), new Vector3Int(0, 1, 0), new Vector3Int(0, -1, 0)};
			foreach (var d in neighborDirs)
			{
				var nPos = position + d;
				var neighborCol = GetColour(nPos, tileLocation.layer.LayerType, useExactForMultilayer: false);
				if (neighborCol != null)
				{
					neighborAlphaSum += neighborCol.Value.a;
					neighborCount++;
				}
			}

			if (neighborCount > 0)
			{
				float neighborAvg = neighborAlphaSum / neighborCount;
				assignedColor.a = (assignedColor.a + neighborAvg) * 0.5f;
			}

			return assignedColor;
		}

		private void HandleBoundChange(TileLocation tileLocation)
		{
			if (LocalCachedBounds == null)
			{
				LocalCachedBounds = new BetterBoundsInt()
				{
					Maximum = tileLocation.LocalPosition,
					Minimum = tileLocation.LocalPosition
				};
				lock (matrix)
				{
					NullifyWorldBounds();
				}
			}

			if (LocalCachedBounds.Value.Contains(tileLocation.LocalPosition) == false)
			{
				var bounds = LocalCachedBounds.Value; // struct funnies With references
				bounds.ExpandToPoint2D(tileLocation.LocalPosition);
				LocalCachedBounds = bounds;

				lock (matrix)
				{
					NullifyWorldBounds();
				}
			}

			var Type = tileLocation.layer.LayerType;
			if (Type is not
			    (LayerType.Effects
			    or LayerType.None
			    or LayerType.UnderObjectsEffects)
			   )
			{
				var BoundsN = BoundLocations[(int) Type];
				if (BoundsN == null)
				{
					BoundsN = new BetterBoundsInt()
					{
						Maximum = tileLocation.LocalPosition,
						Minimum = tileLocation.LocalPosition
					};
					BoundLocations[(int) Type] = BoundsN;
				}

				var Bounds = BoundLocations[(int) Type].Value;

				if (Bounds.Contains(tileLocation.LocalPosition) == false)
				{
					Bounds.ExpandToPoint2D(tileLocation.LocalPosition);
					BoundLocations[(int) Type] = Bounds;
					// Base tiles can extend the hull inside another layer's existing bounds.
					if (Type == LayerType.Base)
					{
						lock (matrix) GlobalCachedCollisionBounds = null;
					}
				}
			}
		}

		public void ClearAtPos(Vector3Int position)
		{
			foreach (var layer in Layers)
			{
				layer.Value.Tilemap.SetTile(position, null);
			}
		}

		private void LogMissingLayer(Vector3Int position, LayerType layerType)
		{
			Loggy.Error().Format("Modifying tile at cellPos {0} for layer type {1} failed because matrix {2} " +
			                     "has no layer of that type. Please add this layer to this matrix in" +
			                     " the scene.", Category.TileMaps, position, layerType, name);
		}

		/// <summary>
		/// Gets the tile with the specified layer type at the specified world position
		/// </summary>
		/// <param name="worldPosition">world position to check</param>
		/// <param name="layerType"></param>
		/// <param name="useExactForMultilayer"></param>
		/// <returns></returns>
		public LayerTile GetTileAtWorldPos(Vector3 worldPosition, LayerType layerType,
			bool useExactForMultilayer = false)
		{
			return GetTileAtWorldPos(worldPosition.RoundToInt(), layerType, useExactForMultilayer);
		}

		/// <summary>
		/// Gets the tile with the specified layer type at the specified world position
		/// </summary>
		/// <param name="worldPosition">world position to check</param>
		/// <param name="layerType"></param>
		/// <param name="useExactForMultilayer"></param>
		/// <returns></returns>
		public LayerTile GetTileAtWorldPos(Vector3Int worldPosition, LayerType layerType,
			bool useExactForMultilayer = false)
		{
			var cellPos = WorldToCell(worldPosition);
			return GetTile(cellPos, layerType, useExactForMultilayer: useExactForMultilayer);
		}

		/// <summary>
		/// Gets the tile with the specified layer type at the specified cell position
		/// </summary>
		/// <param name="cellPosition">cell position within the tilemap to get the tile of. NOT the same
		/// as world position.</param>
		/// <param name="layerType"></param>
		/// <param name="useExactForMultilayer"></param>
		/// <returns></returns>
		public LayerTile GetTile(Vector3Int cellPosition, LayerType layerType, bool useExactForMultilayer = false)
		{
			return GetTileLocation(cellPosition, layerType, useExactForMultilayer)?.layerTile;
		}

		/// <summary>
		/// Gets the tile with the specified layer type at the specified cell position
		/// </summary>
		/// <param name="cellPosition">cell position within the tilemap to get the tile of. NOT the same
		/// as world position.</param>
		/// <param name="layerType"></param>
		/// <param name="useExactForMultilayer"></param>
		/// <returns></returns>
		public TileLocation GetTileLocation(Vector3Int cellPosition, LayerType layerType,
			bool useExactForMultilayer = false)
		{
			if (layerType == LayerType.Objects) return null;
			if (Layers.TryGetValue(layerType, out var layer))
			{
				TileLocation tileLocation = null;
				tileLocation = GetCorrectTileLocationForLayer(cellPosition, layer, useExactForMultilayer);

				return tileLocation;
			}

			LogMissingLayer(cellPosition, layerType);
			return null;
		}


		private TileLocation GetTileExactLocationMultilayer(Vector3Int cellPosition, Layer layer, bool Remove = false)
		{
			//TODO Tile map upgrade , z Is used as a depth but that needs to be moved to vector4int where it would turn into w
			//This you would just cast to vector3int
			//And use the w for depth Instead of z

			lock (MultilayerPresentTiles)
			{
				var tileLocations = GetTileLocationsNeedLockSurrounding(cellPosition, layer);
				if (tileLocations != null)
				{
					if (tileLocations.Count > Math.Abs(1 - cellPosition.z))
					{
						var Tile = tileLocations[Math.Abs(1 - cellPosition.z)];
						if (Remove)
						{
							tileLocations[Math.Abs(1 - cellPosition.z)] = null;
						}

						return Tile;
					}
				}
			}

			return null;
		}

		private List<TileLocation> GetTileLocationsNeedLockSurrounding(Vector3Int cellPosition, Layer layer)
		{
			//TODO Tile map upgrade , z Is used as a depth but that needs to be moved to vector4int where it would turn into w
			var ZZeroposition = cellPosition;
			ZZeroposition.z = 0;

			if (MultilayerPresentTiles[(int) layer.LayerType].TryGetValue(ZZeroposition, out var TileLocations))
			{
				return TileLocations;
			}
			else
			{
				var Value = new List<TileLocation>();
				MultilayerPresentTiles[(int) layer.LayerType][ZZeroposition] = Value;
				return Value;
			}

			return null;
		}


		private TileLocation GetTileLocationMultilayer(Vector3Int cellPosition, Layer layer)
		{
			//TODO Tile map upgrade , z Is used as a depth but that needs to be moved to vector4int where it would turn into w
			//This you would just cast to vector3int
			//And use the w for depth Instead of z

			lock (MultilayerPresentTiles)
			{
				var tileLocations = GetTileLocationsNeedLockSurrounding(cellPosition, layer);
				if (tileLocations != null)
				{
					for (int i = 0; i < tileLocations.Count; i++)
					{
						if (tileLocations[i] != null && tileLocations[i].layerTile != null)
						{
							return tileLocations[i];
						}
					}
				}
			}

			return null;
		}

		/// <summary>
		/// Gets the colour of the tile with the specified layer type at the specified cell position
		/// </summary>
		/// <param name="cellPosition">cell position within the tilemap to get the tile of. NOT the same
		/// as world position.</param>
		/// <param name="layerType"></param>
		/// <param name="useExactForMultilayer"></param>
		/// <returns></returns>
		public Color? GetColour(Vector3Int cellPosition, LayerType layerType, bool useExactForMultilayer = false)
		{
			if (layerType == LayerType.Objects) return null;
			if (Layers.TryGetValue(layerType, out var layer))
			{
				TileLocation tileLocation = null;
				tileLocation = GetCorrectTileLocationForLayer(cellPosition, layer, useExactForMultilayer);
				return tileLocation?.Colour;
			}

			LogMissingLayer(cellPosition, layerType);
			return null;
		}

		/// <summary>
		/// Sets the colour of the tile with the specified layer type at the specified cell position
		/// </summary>
		/// <param name="cellPosition">cell position within the tilemap to get the tile of. NOT the same
		/// as world position.</param>
		/// <param name="layerType"></param>
		/// <param name="colour">Colour to set tile</param>
		/// <param name="useExactForMultilayer"></param>
		/// <returns></returns>
		public void SetColour(Vector3Int cellPosition, LayerType layerType, Color? colour,
			bool useExactForMultilayer = false)
		{
			var tile = GetTileLocation(cellPosition, layerType, useExactForMultilayer);
			if (tile == null || tile.layerTile == null) return;

			SetTile(cellPosition, tile.layerTile, tile.transformMatrix, colour,
				useExactForMultilayer: useExactForMultilayer);
		}

		/// <summary>
		/// used to check if the tiles are same for networking
		/// </summary>
		/// <param name="position"></param>
		/// <param name="layerTile"></param>
		/// <param name="transformMatrix"></param>
		/// <param name="color"></param>
		/// <returns></returns>
		public bool IsDifferent(Vector3Int cellPosition, LayerTile layerTile, LayerType layerType,
			Matrix4x4? transformMatrix = null,
			Color? color = null, bool UseExactForMultilayer = false)
		{
			if (layerType == LayerType.Objects) return true;
			if (Layers.TryGetValue(layerType, out var layer))
			{
				TileLocation tileLocation = null;
				tileLocation = GetCorrectTileLocationForLayer(cellPosition, layer, UseExactForMultilayer);

				if (tileLocation?.layerTile != layerTile) return true;

				if (color != null)
				{
					if (tileLocation.Colour != color.GetValueOrDefault(Color.white)) return true;
				}

				if (transformMatrix != null)
				{
					if (tileLocation.transformMatrix != transformMatrix.GetValueOrDefault(Matrix4x4.identity))
						return true;
				}

				return false;
				//return layer.IsDifferent(cellPosition, layerTile, transformMatrix, color);
			}

			LogMissingLayer(cellPosition, layerType);
			return true;
		}

		/// <summary>
		/// Gets the topmost tile at the specified cell position
		/// </summary>
		/// <param name="cellPosition">cell position within the tilemap to get the tile of. NOT the same
		/// as world position.</param>
		public LayerTile GetTile(Vector3Int cellPosition, bool ignoreEffectsLayer = true,
			bool useExactForMultilayer = false, bool excludeNonIntractable = false)
		{
			return GetTileLocation(cellPosition, ignoreEffectsLayer, useExactForMultilayer, excludeNonIntractable)
				?.layerTile;
		}

		/// <summary>
		/// Gets the topmost tile location at the specified cell position
		/// </summary>
		/// <param name="cellPosition">cell position within the tilemap to get the tile of. NOT the same
		/// as world position.</param>
		public TileLocation GetTileLocation(Vector3Int cellPosition, bool ignoreEffectsLayer = true,
			bool useExactForMultilayer = false, bool excludeNonIntractable = false)
		{
			TileLocation tileLocation = null;
			foreach (var layer in LayersValues)
			{
				if (layer.LayerType == LayerType.Objects) continue;

				if (ignoreEffectsLayer &&
				    (layer.LayerType is LayerType.Effects or LayerType.UnderObjectsEffects)) continue;

				tileLocation = GetCorrectTileLocationForLayer(cellPosition, layer, useExactForMultilayer);

				if (tileLocation != null && tileLocation.layerTile != null)
				{
					if (excludeNonIntractable)
					{
						var basicTile = tileLocation.layerTile as BasicTile;
						if (basicTile != null &&
						    (basicTile.BlocksTileInteractionsUnder || basicTile.TileInteractions.Count > 0))
						{
							break;
						}
					}
					else
					{
						break;
					}
				}
			}

			return tileLocation;
		}

		/// <summary>
		/// Gets all the tile location at the specified cell position
		/// </summary>
		/// <param name="cellPosition">cell position within the tilemap to get the tile of. NOT the same
		/// as world position.</param>
		public List<TileLocation> GetTileLocations(Vector3Int cellPosition, bool ignoreEffectsLayer = false,
			bool useExactForMultilayer = false)
		{
			List<TileLocation> tileLocations = new List<TileLocation>();
			foreach (var layer in LayersValues)
			{
				if (layer.LayerType == LayerType.Objects) continue;

				if (ignoreEffectsLayer && layer.LayerType == LayerType.Effects) continue;

				var tileLocation = GetCorrectTileLocationForLayer(cellPosition, layer, useExactForMultilayer);

				if (tileLocation != null && tileLocation.layerTile != null)
				{
					tileLocations.Add(tileLocation);
				}
			}

			return tileLocations;
		}

		/// <summary>
		/// Gets the topmost tile at the specified cell position , Whilst ignoring the specified tiles in the ExcludedLayers
		/// </summary>
		/// <param name="cellPosition">cell position within the tilemap to get the tile of. NOT the same
		/// as world position.</param>
		/// <returns></returns>
		public LayerTile GetTile(Vector3Int cellPosition, LayerTypeSelection ExcludedLayers,
			bool useExactForMultilayer = false)
		{
			TileLocation tileLocation = null;
			foreach (var layer in LayersValues)
			{
				if (layer.LayerType == LayerType.Objects) continue;

				if (LTSUtil.IsLayerIn(ExcludedLayers, layer.LayerType)) continue;

				tileLocation = GetCorrectTileLocationForLayer(cellPosition, layer, useExactForMultilayer);

				if (tileLocation != null)
				{
					break;
				}
			}

			return tileLocation?.layerTile;
		}


		/// <summary>
		/// Checks if tile is empty of Tiles (only solid by default)
		/// </summary>
		public bool IsEmptyAt(Vector3Int position, bool isServer, bool IncludeItems)
		{
			for (var index = 0; index < LayersValues.Length; index++)
			{
				var layer = LayersValues[index];
				if (layer.LayerType != LayerType.Objects && HasTile(position, layer))
				{
					return false;
				}
			}

			if (IncludeItems)
			{
				return ObjectLayer.HasObject(position, isServer) == false;
			}

			return true;
		}

		public bool IsNoGravityAt(Vector3Int position, bool isServer)
		{
			for (var i = 0; i < LayersKeys.Length; i++)
			{
				LayerType layer = LayersKeys[i];
				if (layer != LayerType.Objects && HasTile(position, layer))
				{
					return false;
				}

				if (layer == LayerType.Objects)
				{
					foreach (RegisterTile o in ((ObjectLayer) LayersValues[i]).ServerObjects.Get(position))
					{
						if (o is RegisterObject)
						{
							var pushPull = o.GetComponent<UniversalObjectPhysics>();
							if (pushPull == null && o.IsPassable(isServer) == false)
							{
								return false;
							}

							if (pushPull != null && pushPull.CausesGravity())
							{
								return false;
							}
						}
					}
				}
			}

			return true;
		}

		public bool HasGrabbleTileMap(Vector3Int position, bool isServer)
		{
			if (HasTile(position, LayerType.Walls))
			{
				return true;
			}

			if (HasTile(position, LayerType.Windows))
			{
				return true;
			}

			if (HasTile(position, LayerType.Grills))
			{
				return true;
			}

			return false;
		}

		public bool IsEmptyTileMap(Vector3Int position)
		{
			for (var i1 = 0; i1 < LayersKeys.Length; i1++)
			{
				LayerType layer = LayersKeys[i1];
				if (layer != LayerType.Objects && HasTile(position, layer))
				{
					return false;
				}
			}

			return true;
		}

		public bool IsObjectPresent(GameObject[] context, Vector3Int position, bool isServer, out RegisterTile Object)
		{
			foreach (RegisterTile o in ObjectLayer.ServerObjects.Get(position))
			{
				if (context.Contains(o.gameObject)) continue;
				if (o.IsPassable(isServer) == false)
				{
					Object = o;
					return true;
				}
			}

			Object = null;
			return false;
		}

		public bool IsEmptyAt(GameObject[] context, Vector3Int position, bool isServer)
		{
			for (var i1 = 0; i1 < LayersKeys.Length; i1++)
			{
				LayerType layer = LayersKeys[i1];
				if (layer != LayerType.Objects && HasTile(position, layer))
				{
					return false;
				}

				if (layer == LayerType.Objects)
				{
					foreach (RegisterTile o in ((ObjectLayer) LayersValues[i1]).ServerObjects.Get(position))
					{
						if (o.IsPassable(isServer) == false)
						{
							bool isExcluded = false;
							for (var index = 0; index < context.Length; index++)
							{
								if (o.gameObject == context[index])
								{
									isExcluded = true;
									break;
								}
							}

							if (isExcluded == false)
							{
								return false;
							}
						}
					}
				}
			}

			return true;
		}

		public bool HasObject(Vector3Int position, bool IsServer)
		{
			return ObjectLayer.HasObject(position, IsServer);
		}

		/// <summary>
		/// Cheap method to check if there's a tile, Do not use for objects
		/// </summary>
		/// <param name="position"></param>
		/// <returns></returns>
		public bool HasTile(Vector3Int position, Layer Layer)
		{
			TileLocation tileLocation = null;

			if (Layer.LayerType == LayerType.Objects) return false;
			if (Layer.LayerType == LayerType.Effects) return false;

			tileLocation = GetCorrectTileLocationForLayer(position, Layer);

			return tileLocation?.layerTile;
		}


		/// <summary>
		/// Cheap method to check if there's a tile, Do not use for objects
		/// </summary>
		/// <param name="position"></param>
		/// <returns></returns>
		public bool HasTile(Vector3Int position, bool UseExactForMultilayer = false)
		{
			TileLocation tileLocation = null;
			foreach (var layer in LayersValues)
			{
				if (layer.LayerType == LayerType.Objects) continue;
				if (layer.LayerType == LayerType.Effects) continue;

				tileLocation = GetCorrectTileLocationForLayer(position, layer, UseExactForMultilayer);

				if (tileLocation != null)
				{
					break;
				}
			}

			return tileLocation?.layerTile;
		}

		/// <summary>
		/// ues has object if you want to search for objects this only finds a tile
		/// </summary>
		/// <param name="position"></param>
		/// <param name="layerType"></param>
		/// <returns></returns>
		public bool HasTile(Vector3Int position, LayerType layerType)
		{
			if (layerType == LayerType.Objects)
			{
				Loggy.Error("Please use get objects instead of get tile", Category.TileMaps);
				return false;
			}

			if (Layers.TryGetValue(layerType, out var layer))
			{
				if (Application.isPlaying == false)
				{
					return layer.HasTile(position);
				}

				if (layer.LayerType.IsMultilayer())
				{
					return layer.HasTile(position);
				}

				TileLocation tileLocation = null;
				tileLocation = GetCorrectTileLocationForLayer(position, layer);

				if (tileLocation != null)
				{
					return true;
				}

				//return layer.HasTile(position, isServer);
			}
			else
			{
				LogMissingLayer(position, layerType);
			}

			return false;
		}

		/// <summary>
		/// Gets the next free overlay position
		/// </summary>
		/// <param name="position"></param>
		/// <param name="layerType"></param>
		/// <param name="overlayName"></param>
		/// <returns></returns>
		public Vector3Int? GetFreeOverlayPos(Vector3Int position, LayerType layerType)
		{
			if (layerType == LayerType.Objects)
			{
				Loggy.Error("Please use get objects instead of get tile");
				return null;
			}

			List<TileLocation> tileLocations = null;
			TileLocation tileLocation = null;
			position.z = 1;

			bool Multilayer = layerType.IsMultilayer();


			if (Layers.TryGetValue(layerType, out var layer))
			{
				if (Multilayer)
				{
					lock (MultilayerPresentTiles)
					{
						MultilayerPresentTiles[(int) layer.LayerType].TryGetValue(position, out tileLocations);
					}
				}

				//Go through overlays under the overlay limit. The first overlay checked will be at z = 1.
				var count = 0;
				while (count < OVERLAY_LIMIT)
				{
					if (Multilayer)
					{
						bool IsNull = true;
						if (tileLocations != null)
						{
							IsNull = false;
							if (tileLocations.Count <= count)
							{
								tileLocations.Add(null);
							}
						}

						if ((IsNull || tileLocations[count] == null) && layer.overlayStore.Contains(position) == false)
						{
							layer.overlayStore.Add(position);
							return position;
						}

						position.z++;
						count++;
					}
					else
					{
						if ((tileLocation == null || tileLocation.layerTile == null) &&
						    layer.overlayStore.Contains(position) == false)
						{
							layer.overlayStore.Add(position);
							return position;
						}

						position.z++;
						count++;
					}
				}
			}
			else
			{
				LogMissingLayer(position, layerType);
			}

			return null;
		}

		/// <summary>
		/// Gets all positions with a specific overlay type
		/// </summary>
		/// <param name="position"></param>
		/// <param name="layerType"></param>
		/// <param name="overlayName"></param>
		/// <returns></returns>
		public List<Vector3Int> GetOverlayPosByType(Vector3Int position, LayerType layerType, OverlayType overlayType)
		{
			if (layerType == LayerType.Objects)
			{
				Loggy.Error("Please use get objects instead of get tile");
				return null;
			}

			bool Multilayer = layerType.IsMultilayer();
			List<TileLocation> tileLocations = null;
			TileLocation tileLocation = null;

			OverlayTile overlayTile = null;
			List<Vector3Int> pos = new List<Vector3Int>();
			position.z = 1;

			if (Layers.TryGetValue(layerType, out var layer))
			{
				if (Multilayer)
				{
					lock (MultilayerPresentTiles)
					{
						MultilayerPresentTiles[(int) layer.LayerType].TryGetValue(position, out tileLocations);
					}

					if (tileLocations == null)
					{
						return pos;
					}

					if (tileLocations.Count == 0)
					{
						return pos;
					}
				}

				//Go through overlays under the overlay limit. The first overlay checked will be at z = 1.
				var count = 0;
				while (count < OVERLAY_LIMIT)
				{
					if (Multilayer)
					{
						if (tileLocations.Count <= count)
						{
							break;
						}

						overlayTile = tileLocations[count]?.layerTile as OverlayTile;

						if (overlayTile != null && overlayTile.OverlayType == overlayType)
						{
							pos.Add(position);
						}

						position.z++;
						count++;
					}
					else
					{
						lock (PresentTiles)
						{
							PresentTiles[(int) layer.LayerType].TryGetValue(position, out tileLocation);
						}

						if (tileLocation != null)
						{
							overlayTile = tileLocation.layerTile as OverlayTile;

							if (overlayTile != null && overlayTile.OverlayType == overlayType)
							{
								pos.Add(position);
							}
						}

						position.z++;
						count++;
					}
				}
			}
			else
			{
				LogMissingLayer(position, layerType);
			}

			return pos;
		}

		/// <summary>
		/// Get all overlay positions
		/// </summary>
		/// <param name="position"></param>
		/// <param name="layerType"></param>
		/// <param name="overlayName"></param>
		/// <returns></returns>
		public List<Vector3Int> GetAllOverlayPos(Vector3Int position, LayerType layerType)
		{
			if (layerType == LayerType.Objects)
			{
				Loggy.Error("Please use get objects instead of get tile");
				return null;
			}

			TileLocation tileLocation = null;
			OverlayTile overlayTile = null;
			List<Vector3Int> pos = new List<Vector3Int>();
			position.z = 1;

			bool Multilayer = layerType.IsMultilayer();
			List<TileLocation> tileLocations = null;

			if (Layers.TryGetValue(layerType, out var layer))
			{
				if (Multilayer)
				{
					lock (MultilayerPresentTiles)
					{
						MultilayerPresentTiles[(int) layer.LayerType].TryGetValue(position, out tileLocations);
					}

					if (tileLocations == null)
					{
						return pos;
					}

					if (tileLocations.Count == 0)
					{
						return pos;
					}
				}


				//Go through overlays under the overlay limit. The first overlay checked will be at z = 1.
				var count = 0;
				while (count < OVERLAY_LIMIT)
				{
					if (Multilayer)
					{
						if (tileLocations.Count <= count)
						{
							break;
						}

						overlayTile = tileLocations[count]?.layerTile as OverlayTile;

						if (overlayTile != null)
						{
							pos.Add(position);
						}

						position.z++;
						count++;
					}
					else
					{
						lock (PresentTiles)
						{
							PresentTiles[(int) layer.LayerType].TryGetValue(position, out tileLocation);
						}

						if (tileLocation != null)
						{
							overlayTile = tileLocation.layerTile as OverlayTile;

							if (overlayTile != null)
							{
								pos.Add(position);
							}
						}

						position.z++;
						count++;
					}
				}
			}
			else
			{
				LogMissingLayer(position, layerType);
			}

			return pos;
		}

		/// <summary>
		/// Gets all OverlayTiles with a specific overlay type at the cell position
		/// </summary>
		/// <param name="position"></param>
		/// <param name="layerType"></param>
		/// <param name="overlayType"></param>
		/// <returns></returns>
		public List<OverlayTile> GetOverlayTilesByType(Vector3Int position, LayerType layerType,
			OverlayType overlayType)
		{
			if (layerType == LayerType.Objects)
			{
				Loggy.Error("Please use get objects instead of get tile");
				return null;
			}

			TileLocation tileLocation = null;
			OverlayTile overlayTile = null;
			List<OverlayTile> overlayTiles = new List<OverlayTile>();
			position.z = 1;


			bool Multilayer = layerType.IsMultilayer();
			List<TileLocation> tileLocations = null;

			if (Layers.TryGetValue(layerType, out var layer))
			{
				if (Multilayer)
				{
					lock (MultilayerPresentTiles)
					{
						MultilayerPresentTiles[(int) layer.LayerType].TryGetValue(position, out tileLocations, true);
					}

					if (tileLocations == null)
					{
						return overlayTiles;
					}

					if (tileLocations.Count == 0)
					{
						return overlayTiles;
					}
				}

				//Go through overlays under the overlay limit. The first overlay checked will be at z = 1.
				var count = 0;
				while (count < OVERLAY_LIMIT)
				{
					if (Multilayer)
					{
						if (tileLocations.Count <= count)
						{
							break;
						}

						overlayTile = tileLocations[count]?.layerTile as OverlayTile;

						if (overlayTile != null && overlayTile.OverlayType == overlayType)
						{
							overlayTiles.Add(overlayTile);
						}

						position.z++;
						count++;
					}
					else
					{
						lock (PresentTiles)
						{
							PresentTiles[(int) layer.LayerType].TryGetValue(position, out tileLocation);
						}

						if (tileLocation != null)
						{
							overlayTile = tileLocation.layerTile as OverlayTile;

							if (overlayTile != null && overlayTile.OverlayType == overlayType)
							{
								overlayTiles.Add(overlayTile);
							}
						}

						position.z++;
						count++;
					}
				}
			}
			else
			{
				LogMissingLayer(position, layerType);
			}

			return overlayTiles;
		}

		/// <summary>
		/// Whether a tile has this overlay already
		/// </summary>
		public bool HasOverlay(Vector3Int position, LayerType layerType, OverlayTile overlayTileWanted)
		{
			if (layerType == LayerType.Objects)
			{
				Loggy.Error("Please use get objects instead of get tile");
				return false;
			}

			bool Multilayer = layerType.IsMultilayer();
			List<TileLocation> tileLocations = null;

			TileLocation tileLocation = null;
			OverlayTile overlayTile = null;
			position.z = 1;

			if (Layers.TryGetValue(layerType, out var layer))
			{
				if (Multilayer)
				{
					lock (MultilayerPresentTiles)
					{
						MultilayerPresentTiles[(int) layer.LayerType].TryGetValue(position, out tileLocations, true);
					}

					if (tileLocations == null)
					{
						return false;
					}

					if (tileLocations.Count == 0)
					{
						return false;
					}
				}
				else
				{
					Loggy.Error("Overlay tiles are not supported for non-multilayered layers for " +
					            overlayTileWanted?.name);
					return true;
				}


				//Go through overlays under the overlay limit. The first overlay checked will be at z = 1.
				var count = 0;
				while (count < OVERLAY_LIMIT)
				{
					if (tileLocations.Count <= count)
					{
						break;
					}

					overlayTile = tileLocations[count]?.layerTile as OverlayTile;

					if (overlayTile != null && overlayTile.Equals(overlayTileWanted))
					{
						return true;
					}

					position.z++;
					count++;
				}
			}
			else
			{
				LogMissingLayer(position, layerType);
			}

			return false;
		}

		/// <summary>
		/// Whether a tile has this overlay already
		/// </summary>
		public bool HasOverlayOfType(Vector3Int position, LayerType layerType, OverlayType overlayTypeWanted)
		{
			if (layerType == LayerType.Objects)
			{
				Loggy.Error("Please use get objects instead of get tile");
				return false;
			}

			TileLocation tileLocation = null;
			OverlayTile overlayTile = null;
			position.z = 1;

			bool Multilayer = layerType.IsMultilayer();
			List<TileLocation> tileLocations = null;

			if (Layers.TryGetValue(layerType, out var layer))
			{
				if (Multilayer)
				{
					lock (MultilayerPresentTiles)
					{
						MultilayerPresentTiles[(int) layer.LayerType].TryGetValue(position, out tileLocations, true);
					}

					if (tileLocations == null)
					{
						return false;
					}

					if (tileLocations.Count == 0)
					{
						return false;
					}
				}


				//Go through overlays under the overlay limit. The first overlay checked will be at z = 1.
				var count = 0;
				while (count < OVERLAY_LIMIT)
				{
					if (Multilayer)
					{
						if (tileLocations.Count <= count)
						{
							break;
						}

						overlayTile = tileLocations[count]?.layerTile as OverlayTile;

						if (overlayTile != null && overlayTile.OverlayType == overlayTypeWanted)
						{
							return true;
						}

						position.z++;
						count++;
					}
					else
					{
						lock (PresentTiles)
						{
							PresentTiles[(int) layer.LayerType].TryGetValue(position, out tileLocation);
						}

						if (tileLocation != null)
						{
							overlayTile = tileLocation.layerTile as OverlayTile;

							if (overlayTile != null && overlayTile.OverlayType == overlayTypeWanted)
							{
								return true;
							}
						}

						position.z++;
						count++;
					}
				}
			}
			else
			{
				LogMissingLayer(position, layerType);
			}

			return false;
		}

		//Use TileChangeManager Instead if you want to me networked
		public void RemoveTile(Vector3Int position, bool DropItems = true, bool isPlaying = true)
		{
			TileLocation tileLocation = null;
			foreach (var layer in LayersValues)
			{
				if (layer.LayerType == LayerType.Objects) continue;

				if (isPlaying == false)
				{
					if (layer.gameObject.activeInHierarchy == false) continue;
					if (layer.LayerType.IsMultilayer())
					{
						//TODO Tile map upgrade , xyz z = is the z The level so We need one more xyzw w = what w Coordinate on the z Coordinate on the layer the tile is
						//so, Upgrade messages and the entire system to use vector4int
						//but For now since the z is left hanging is ok
						//If it was vector4int then Use that directlydddd
						var positionnew = position;

						bool Tile = false;
						for (int i = 0; i < 50; i++)
						{
							positionnew.z = 1 - i;
							if (layer.RemoveTile(positionnew))
							{
								Tile = true;
								break;
							}
						}

						if (Tile)
						{
							break;
						}
					}
					else
					{
						if (layer.RemoveTile(position))
						{
						}
					}
				}

				if (layer.LayerType.IsMultilayer()) //TODO Tile map upgrade
				{
					tileLocation = GetTileExactLocationMultilayer(position, layer, true);
				}
				else
				{
					lock (PresentTiles)
					{
						PresentTiles[(int) layer.LayerType].TryGetValue(position, out tileLocation);
						PresentTiles[(int) layer.LayerType][position] = null;
						if (layer.LayerType == LayerType.Base) navigationRects = null;
					}
				}

				if (tileLocation != null)
				{
					var refLayer = tileLocation.layerTile.LayerType;
					if (tileLocation.layer.LayerType is LayerType.Base or LayerType.Walls)
					{
						if (tileLocation.layerTile != null)
						{
							lock (MassAndCentreLock)
							{
								if (Mass != 0)
								{
									LocalTotalMasslocations -= (tileLocation.layerTile.Mass * position.To3());
									Mass -= tileLocation.layerTile.Mass;
									LocalCentreOfMass = LocalTotalMasslocations / Mass;
								}
							}
						}
					}

					tileLocation.layerTile = null;
					tileLocation.DropItems = DropItems;
					ApplyTileChange(tileLocation);
					if (refLayer != LayerType.Effects)
					{
						RemoveOverlaysOfType(tileLocation.LocalPosition, LayerType.Effects, OverlayType.Damage);
					}

					return;
				}
			}
		}

		public void RemoveTileWithlayer(Vector3Int position, LayerType refLayer, bool exactPosition = true,
			bool DropItems = true, bool removeAllMulti = false)
		{
			if (refLayer == LayerType.Objects) return;

			if (Layers.TryGetValue(refLayer, out var layer))
			{
				TileLocation tileLocation = null;

				if (layer.LayerType.IsMultilayer()) //TODO Tile map upgrade
				{
					if (exactPosition)
					{
						tileLocation = GetTileExactLocationMultilayer(position, layer, true);
					}
					else
					{
						lock (MultilayerPresentTiles)
						{
							var tileLocations = GetTileLocationsNeedLockSurrounding(position, layer);

							foreach (var Location in tileLocations)
							{
								tileLocation = Location;

								if (tileLocation != null && tileLocation.layerTile != null)
								{
									tileLocation.layerTile = null;
									ApplyTileChange(tileLocation);
									if (refLayer != LayerType.Effects)
									{
										RemoveOverlaysOfType(tileLocation.LocalPosition, LayerType.Effects,
											OverlayType.Damage);
									}

									if (removeAllMulti == false)
									{
										return;
									}
								}
							}
						}
					}
				}
				else
				{
					lock (PresentTiles)
					{
						PresentTiles[(int) layer.LayerType].TryGetValue(position, out tileLocation);
						PresentTiles[(int) layer.LayerType][position] = null;
						if (layer.LayerType == LayerType.Base) navigationRects = null;
					}
				}

				if (tileLocation != null)
				{
					if (tileLocation.layer?.LayerType is LayerType.Base or LayerType.Walls)
					{
						if (tileLocation.layerTile != null)
						{
							lock (MassAndCentreLock)
							{
								if (Mass != 0)
								{
									LocalTotalMasslocations -= (tileLocation.layerTile.Mass * position.To3());
									Mass -= tileLocation.layerTile.Mass;
									LocalCentreOfMass = LocalTotalMasslocations / Mass;
								}
							}
						}
					}

					tileLocation.layerTile = null;
					tileLocation.DropItems = DropItems;
					ApplyTileChange(tileLocation);
					if (refLayer != LayerType.Effects)
					{
						RemoveOverlaysOfType(tileLocation.LocalPosition, LayerType.Effects, OverlayType.Damage);
					}
				}
			}
			else
			{
				LogMissingLayer(position, refLayer);
			}
		}

		public Vector3 LocalToWorld(Vector3 localPos) => LayersValues[0].LocalToWorld(localPos);
		public Vector3 CellToWorld(Vector3Int cellPos) => LayersValues[0].CellToWorld(cellPos);
		public Vector3 WorldToLocal(Vector3 worldPos) => LayersValues[0].WorldToLocal(worldPos);

		private List<Rect> navigationRects;

		// Local space keeps the cached shape valid as the matrix moves.
		internal IReadOnlyList<Rect> GetNavigationRects()
		{
			lock (PresentTiles)
			{
				if (navigationRects != null) return navigationRects;

				var cells = new List<Vector2Int>();
				foreach (var tile in PresentTiles[(int)LayerType.Base])
				{
					if (tile != null) cells.Add((Vector2Int)tile.LocalPosition);
				}

				navigationRects = ShuttleRoutePlanner.MergeTiles(cells);
				return navigationRects;
			}
		}

		public BetterBoundsInt? GetLocalCollisionBounds()
		{
			return BoundLocations[(int) LayerType.Base];
		}


		public BetterBoundsInt GetLocalBounds()
		{
			lock (matrix)
			{
				if (LocalCachedBounds == null)
				{
					CacheLocalBound();
					if (LocalCachedBounds == null)
					{
						return new BetterBoundsInt()
						{
							Maximum = new Vector3Int(1, 1, 0),
							Minimum = Vector3Int.zero
						};
					}
				}

				return LocalCachedBounds.Value;
			}
		}

		public void NullifyWorldBounds()
		{
			GlobalCachedBounds = null;
			GlobalCachedCollisionBounds = null;
		}

		public BetterBounds GetWorldBounds()
		{
			lock (matrix)
			{
				if (GlobalCachedBounds == null)
				{
					if (CacheGlobalBound() == null)
					{
						return new BetterBounds()
						{
							Maximum = new Vector3(1, 1, 0),
							Minimum = Vector3.zero
						};
					}
				}

				return GlobalCachedBounds.Value;
			}
		}

		public BetterBounds? GeWorldMatrixCollisionBounds()
		{
			lock (matrix)
			{
				if (GlobalCachedCollisionBounds == null)
				{
					return CacheGlobalCollisionBound();
				}

				return GlobalCachedCollisionBounds.Value;
			}
		}


		public void CacheLocalBound()
		{
			Vector3Int? minPosition = null;
			Vector3Int? maxPosition = null;


			foreach (var layerBounds in BoundLocations)
			{
				if (layerBounds == null) continue;
				if (minPosition == null)
				{
					minPosition = layerBounds.Value.min;
					maxPosition = layerBounds.Value.max;
				}
				else
				{
					minPosition = Vector3Int.Min(layerBounds.Value.min, minPosition.Value);
					maxPosition = Vector3Int.Max(layerBounds.Value.max, maxPosition.Value);
				}
			}

			if (maxPosition == null)
			{
				LocalCachedBounds = null;
			}
			else
			{
				LocalCachedBounds = new BetterBoundsInt()
				{
					Maximum = maxPosition.Value,
					Minimum = minPosition.Value,
				};
			}
		}

		public BetterBounds? CacheGlobalBound()
		{
			var localBound = GetLocalBounds();

			if (localToWorldMatrix == null)
			{
				Loggy.Error(
					"humm, localToWorldMatrix  tried to be excess before being set humm, Setting to identity matrix, Please fix this ");
				localToWorldMatrix = Matrix4x4.identity;
			}

			var newGlobalBounds = localBound.ConvertToWorld(localToWorldMatrix.Value);

			newGlobalBounds = newGlobalBounds.ExpandAllDirectionsBy(2);

			GlobalCachedBounds = newGlobalBounds;

			return newGlobalBounds;
		}

		public BetterBounds? CacheGlobalCollisionBound()
		{
			var localBound = GetLocalCollisionBounds();

			if (localBound == null)
			{
				return null;
			}

			if (localToWorldMatrix == null)
			{
				Loggy.Error(
					"humm, localToWorldMatrix  tried to be excess before being set humm, Setting to identity matrix, Please fix this ");
				localToWorldMatrix = Matrix4x4.identity;
			}

			var newGlobalBounds = localBound.Value.ConvertToWorld(localToWorldMatrix.Value);

			GlobalCachedCollisionBounds = newGlobalBounds;

			return newGlobalBounds;
		}

		public Vector3Int WorldToCell(Vector3 worldPosition)
		{
			return LayersValues[0].WorldToCell(worldPosition);
		}


#if UNITY_EDITOR
		public void SetPreviewTile(Vector3Int position, LayerTile tile, Matrix4x4 transformMatrix)
		{
			for (var i = 0; i < LayersValues.Length; i++)
			{
				Layer layer = LayersValues[i];
				if (layer.LayerType < tile.LayerType)
				{
					if (layer.LayerType == LayerType.Objects) continue;
					Layers[layer.LayerType].SetPreviewTile(position, LayerTile.EmptyTile, Matrix4x4.identity);
				}
			}

			if (Layers.ContainsKey(tile.LayerType) == false)
			{
				Loggy.Error().Format($"LAYER TYPE: {0} not found!", Category.TileMaps, tile.LayerType);
				return;
			}

			Layers[tile.LayerType].SetPreviewTile(position, tile, transformMatrix);
		}

		public void ClearPreview()
		{
			for (var i = 0; i < LayersValues.Length; i++)
			{
				if (LayersValues[i].LayerType == LayerType.Objects) continue;
				LayersValues[i].ClearPreview();
			}
		}
#endif

		#region Physics

		//Gets the first hit
		public MatrixManager.CustomPhysicsHit? Raycast(
			Vector2 origin,
			Vector2 direction,
			float distance,
			LayerTypeSelection layerMask, Vector2? To = null,
			LayerTile[] tileNamesToIgnore = null, bool DEBUG = false)
		{
			if (To == null)
			{
				To = direction.normalized * distance;
			}

			if (direction.x == 0 && direction.y == 0)
			{
				direction = (To.Value - origin).normalized;
				distance = (To.Value - origin).magnitude;
			}
#if UNITY_EDITOR
			if (DEBUG)
			{
				var Beginning = (new Vector3((float) origin.x, (float) origin.y, 0).ToWorld(matrix));
				// Debug.DrawLine(Beginning + (Vector3.right * 0.09f), Beginning + (Vector3.left * 0.09f), Color.yellow,
				// 30);
				// Debug.DrawLine(Beginning + (Vector3.up * 0.09f), Beginning + (Vector3.down * 0.09f), Color.yellow, 30);

				var end = (new Vector3((float) To.Value.x, (float) To.Value.y, 0).ToWorld(matrix));
				// Debug.DrawLine(end + (Vector3.right * 0.09f), end + (Vector3.left * 0.09f), Color.red, 30);
				// Debug.DrawLine(end + (Vector3.up * 0.09f), end + (Vector3.down * 0.09f), Color.red, 30);

				Debug.DrawLine(Beginning, end, Color.magenta, 30);
			}
#endif
			double RelativeX = 0;
			double RelativeY = 0;


			double gridOffsetx = 0;
			double gridOffsety = 0;

			int xSteps = 0;
			int ySteps = 0;

			int stepX = 0;
			int stepY = 0;

			double Offsetuntouchx = (origin.x - Math.Round(origin.x));
			double Offsetuntouchy = (origin.y - Math.Round(origin.y));

			if (direction.x < 0)
			{
				gridOffsetx =
					-(-0.5d +
					  Offsetuntouchx); //0.5f  //this is So when you multiply it gives you 0.5 that some tile borders
				stepX = -1; //For detecting which Tile it hits
			}
			else
			{
				gridOffsetx = -0.5d - Offsetuntouchx; //-0.5f
				stepX = 1;
			}

			if (direction.y < 0)
			{
				gridOffsety = -(-0.5d + Offsetuntouchy); // 0.5f
				stepY = -1;
			}
			else
			{
				gridOffsety = -0.5d - Offsetuntouchy; //-0.5f
				stepY = 1;
			}


			var vec = Vector3Int.zero; //Tile it hit Local  Coordinates
			var vecHit = Vector3.zero; //Coordinates of Edge tile hit
			TileLocation tileLocation = null;

			var vexinvX = (1d / (direction.x)); //Editions need to be done here for Working offset
			var vexinvY = (1d / (direction.y)); //Needs to be conditional

			double calculationFloat = 0;

			bool LeftFaceHit = true;

			var Layers = LTSUtil.GetLayersBack(layerMask, new List<LayerType>());

			while (Math.Abs((xSteps + gridOffsetx + stepX) * vexinvX) < distance ||
			       Math.Abs((ySteps + gridOffsety + stepY) * vexinvY) < distance)
			{
				if ((xSteps + gridOffsetx + stepX) * vexinvX < (ySteps + gridOffsety + stepY) * vexinvY
				   ) // which one has a lesser multiplication factor since that will give a less Magnitude
				{
					xSteps += stepX;

					calculationFloat = ((xSteps + gridOffsetx) * vexinvX);

					RelativeX = direction.x * calculationFloat; //Remove offset here maybe?
					RelativeY = direction.y * calculationFloat;

					LeftFaceHit = true;
				}
				else
				{
					ySteps += stepY;
					calculationFloat = ((ySteps + gridOffsety) * vexinvY);

					RelativeX = direction.x * calculationFloat;
					RelativeY = direction.y * calculationFloat;

					LeftFaceHit = false;
				}


				vec.x = (int) Mathf.Round(origin.x) + xSteps;
				vec.y = (int) Mathf.Round(origin.y) + ySteps;

				vecHit.x = origin.x + (float) RelativeX; //+ offsetX;
				vecHit.y = origin.y + (float) RelativeY; // + offsetY;
				//Check point here

				for (var i = 0; i < Layers.Count; i++)
				{
					if (LTSUtil.IsLayerIn(layerMask, Layers[i]))
					{
						lock (PresentTiles)
						{
							PresentTiles[(int) Layers[i]].TryGetValue(vec, out tileLocation);
						}

#if UNITY_EDITOR
						if (DEBUG)
						{
							var wold = (vecHit.ToWorld(matrix));
							Debug.DrawLine(wold + (Vector3.right * 0.09f), wold + (Vector3.left * 0.09f), Color.green,
								30);
							Debug.DrawLine(wold + (Vector3.up * 0.09f), wold + (Vector3.down * 0.09f), Color.green, 30);

							// if (LeftFaceHit)
							// {
							// 	Debug.DrawLine(wold + (Vector3.up * 4f), wold + (Vector3.down * 4), Color.blue, 30);
							// }
							// else
							// {
							// 	Debug.DrawLine(wold + (Vector3.right * 4), wold + (Vector3.left * 4), Color.blue, 30);
							// }

							ColorUtility.TryParseHtmlString("#ea9335", out var Orange);
							var map = ((Vector3) vec).ToWorld(matrix);
							Debug.DrawLine(map + (Vector3.right * 0.09f), map + (Vector3.left * 0.09f), Orange, 30);
							Debug.DrawLine(map + (Vector3.up * 0.09f), map + (Vector3.down * 0.09f), Orange, 30);
						}
#endif
						if (tileLocation != null)
						{
							if (tileNamesToIgnore != null &&
							    tileNamesToIgnore.Any(c => c != null && c.name == tileLocation?.layerTile.name))
								continue;

							Vector2 normal;

							if (LeftFaceHit)
							{
								normal = Vector2.left * stepX;
							}
							else
							{
								normal = Vector2.down * stepY;
							}

							Vector3 AdjustedNormal = ((Vector3) normal).ToWorld(matrix);
							AdjustedNormal = AdjustedNormal - (Vector3.zero.ToWorld(matrix));

							return new MatrixManager.CustomPhysicsHit(((Vector3) vec).ToWorld(matrix),
								(vecHit).ToWorld(matrix), AdjustedNormal,
								new Vector2((float) RelativeX, (float) RelativeY).magnitude, tileLocation);
						}
					}
				}
			}

			return null;
		}

		#endregion


		public bool UnderFloorUtilitiesInitialised { get; private set; } = false;

		public void InitialiseUnderFloorUtilities(bool isServer)
		{
			if (Layers.TryGetValue(LayerType.Underfloor, out var layer))
			{
				InitialiseLayer(isServer, layer);
			}

			if (Layers.TryGetValue(LayerType.Electrical, out var electricalLayer))
			{
				InitialiseLayer(isServer, electricalLayer);
			}

			if (Layers.TryGetValue(LayerType.Pipe, out var pipeLayer))
			{
				InitialiseLayer(isServer, pipeLayer);
			}

			if (Layers.TryGetValue(LayerType.Disposals, out var disposals))
			{
				InitialiseLayer(isServer, disposals);
			}

			UnderFloorUtilitiesInitialised = true;
		}

		private void InitialiseLayer(bool isServer, Layer layer)
		{
			var ToInsertDictionary = new ChunkedTileMap<List<TileLocation>>();
			BoundsInt bounds = layer.Tilemap.cellBounds;
			TileLocation Tile = null;
			for (int n = bounds.xMin; n < bounds.xMax; n++)
			{
				for (int p = bounds.yMin; p < bounds.yMax; p++)
				{
					Vector3Int localPlace = (new Vector3Int(n, p, 0));
					bool[] PipeDirCheck = new bool[4];

					for (int i = 0; i < 50; i++)
					{
						localPlace.z = 1 - i;
						var getTile = layer.Tilemap.GetTile(localPlace) as LayerTile;
						Tile = null;
						var localPlacezzero = localPlace;
						localPlacezzero.z = 0;
						if (getTile != null)
						{
							Tile = GetPooledTile();
							Tile.LocalPosition = localPlace;
							Tile.metaTileMap = this;
							Tile.layer = layer;
							Tile.layerTile = getTile;
							Tile.Colour = layer.Tilemap.GetColor(localPlace);
							Tile.transformMatrix = layer.Tilemap.GetTransformMatrix(localPlace);

							if (isServer && Application.isPlaying)
							{
								var Functional = getTile as FuncPlaceRemoveTile;
								if (Functional != null)
								{
									Functional.OnPlaced(localPlace, matrix, Tile);
								}
							}
						}

						if (ToInsertDictionary[localPlacezzero] == null)
						{
							ToInsertDictionary[localPlacezzero] = new List<TileLocation>();
						}


						var Value = ToInsertDictionary[localPlacezzero];
						Value.Add(Tile);
					}


					var AlocalPlacezzero = localPlace;
					AlocalPlacezzero.z = 0;
					bool remove = true;
					int LastIndex = 0;
					int L = 0;
					foreach (var TL in ToInsertDictionary[AlocalPlacezzero])
					{
						if (TL != null)
						{
							remove = false;
							LastIndex = L;
						}

						L++;
					}

					if (remove)
					{
						ToInsertDictionary[AlocalPlacezzero] = null;
					}
					else
					{
						ToInsertDictionary[AlocalPlacezzero].RemoveRange(LastIndex + 1,
							ToInsertDictionary[AlocalPlacezzero].Count - (LastIndex + 1));
					}
				}
			}

			lock (MultilayerPresentTiles)
			{
				MultilayerPresentTiles[(int) layer.LayerType] = ToInsertDictionary;
			}
		}

		public IEnumerable<T> GetAllTilesByType<T>(Vector3Int position, LayerType LayerType) where T : LayerTile
		{
			List<T> tiles = new List<T>();

			if (Layers.TryGetValue(LayerType, out var layer))
			{
				if (layer.LayerType.IsMultilayer())
				{
					lock (MultilayerPresentTiles)
					{
						var tileLocations = GetTileLocationsNeedLockSurrounding(position, layer);
						if (tileLocations != null)
						{
							foreach (var tileLocation in tileLocations)
							{
								var tile = tileLocation?.layerTile;
								if (tile is T) tiles.Add(tile as T);
							}
						}
					}
				}
				else
				{
					TileLocation tileLocation = null;
					lock (PresentTiles)
					{
						PresentTiles[(int) layer.LayerType].TryGetValue(position, out tileLocation);
					}

					if (tileLocation == null) return tiles;

					var tile = tileLocation.layerTile;
					if (tile is T) tiles.Add(tile as T);
				}
			}

			return tiles;
		}

		private int FindFirstEmpty(List<TileLocation> LookThroughList)
		{
			int NewIndex = LookThroughList.Count;
			for (var i = 0; i < NewIndex; i++)
			{
				if (LookThroughList[i]?.layerTile == null)
				{
					return (i);
				}
			}

			LookThroughList.Add(null);
			return (NewIndex);
		}

		public Matrix4x4? GetMatrix4x4(Vector3Int cellPosition, LayerType layerType, bool UseExactForMultilayer = false)
		{
			if (layerType == LayerType.Objects) return null;
			if (Layers.TryGetValue(layerType, out var layer))
			{
				TileLocation tileLocation = null;
				tileLocation = GetCorrectTileLocationForLayer(cellPosition, layer, UseExactForMultilayer);

				return tileLocation?.transformMatrix;
			}
			else
			{
				LogMissingLayer(cellPosition, layerType);
			}

			return null;
		}

		public void RemoveOverlaysOfType(Vector3Int cellPosition, LayerType layerType, OverlayType overlayType,
			bool onlyIfCleanable = false, Color? matchColour = null)
		{
			cellPosition.z = 0;

			var overlayPos = GetOverlayPosByType(cellPosition, layerType, overlayType);
			if (overlayPos == null || overlayPos.Count == 0) return;

			foreach (var overlay in overlayPos)
			{
				cellPosition = overlay;

				if (onlyIfCleanable)
				{
					//only remove it if it's a cleanable tile
					var tile = GetTile(cellPosition, layerType) as OverlayTile;
					//it's not an overlay tile or it's not cleanable so don't remove it
					if (tile == null || !tile.IsCleanable) continue;
				}

				if (matchColour != null)
				{
					var tileColour = GetColour(cellPosition, layerType);
					if (matchColour != tileColour) continue;
				}

				RemoveTileWithlayer(cellPosition, layerType);
			}
		}


		/// <summary>
		/// Dynamically adds overlays to tile position
		/// </summary>
		public Vector3Int AddOverlay(Vector3Int cellPosition, OverlayTile overlayTile,
			Matrix4x4? transformMatrix = null,
			Color? color = null, bool allowMultiple = false)
		{
			//use remove methods to remove overlay instead
			if (overlayTile == null) return cellPosition;

			cellPosition.z = 0;

			//Dont add the same overlay twice
			if (HasOverlay(cellPosition, overlayTile.LayerType, overlayTile) && allowMultiple == false)
				return cellPosition;

			var overlayPos = GetFreeOverlayPos(cellPosition, overlayTile.LayerType);
			if (overlayPos == null) return cellPosition;

			cellPosition = overlayPos.Value;

			return SetTile(cellPosition, overlayTile, transformMatrix, color);
		}

		public void AddOverlay(Vector3Int cellPosition, TileType tileType, string tileName,
			Matrix4x4? transformMatrix = null, Color? color = null)
		{
			var overlayTile = TileManager.GetTile(tileType, tileName) as OverlayTile;
			AddOverlay(cellPosition, overlayTile, transformMatrix, color);
		}

		public Color? GetColourOfFirstTile(Vector3Int cellPosition, OverlayType overlayType, LayerType layerType)
		{
			var overlays = GetOverlayPosByType(cellPosition, layerType, overlayType);
			if (overlays.Count == 0) return null;

			return GetColour(overlays.First(), layerType);
		}

		public void RemoveFloorWallOverlaysOfType(Vector3Int cellPosition, OverlayType overlayType,
			bool onlyIfCleanable = false)
		{
			RemoveOverlaysOfType(cellPosition, LayerType.Effects, overlayType, onlyIfCleanable);
			RemoveOverlaysOfType(cellPosition, LayerType.UnderObjectsEffects, overlayType, onlyIfCleanable);
		}

		public void RemoveAllOverlays(Vector3Int cellPosition, LayerType layerType, bool onlyIfCleanable = false)
		{
			cellPosition.z = 0;

			var overlayPos = GetAllOverlayPos(cellPosition, layerType);
			if (overlayPos == null || overlayPos.Count == 0) return;

			foreach (var overlay in overlayPos)
			{
				cellPosition = overlay;

				if (onlyIfCleanable)
				{
					//only remove it if it's a cleanable tile
					var tile = GetTile(cellPosition, layerType) as OverlayTile;
					//it's not an overlay tile or it's not cleanable so don't remove it
					if (tile == null || !tile.IsCleanable) continue;
				}

				RemoveTileWithlayer(cellPosition, layerType);
			}
		}

		public bool HasOverlay(Vector3Int cellPosition, TileType tileType, string overlayName)
		{
			var overlayTile = TileManager.GetTile(tileType, overlayName) as OverlayTile;
			if (overlayTile == null) return false;

			return HasOverlay(cellPosition, overlayTile.LayerType, overlayTile);
		}
	}


	public enum OverlayType
	{
		//none is used to say there is no overlay, add new category if you need a new type
		None,
		Gas,
		Damage,
		Cleanable,
		Fire,
		Mining,
		KineticAnimation,
		Plasma,
		NO2,
		WaterVapour,
		Miasma,
		Nitryl,
		Tritium,
		Freon,
		FireSparkles,
		FireOverCharged,
		FireFusion,
		FireRainbow,
		Ash,
		EMP,
		EMPCenter,
		Foam,
		Smoke,
		Liquid,
		DarkMatter,
		Reagents
	}
}
