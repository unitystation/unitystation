using System.Collections.Generic;
using System.Linq;
using Logs;
using UnityEngine;
using US13.Managers.MatrixManager;
using US13.Managers.NetworkManagement;
using US13.NPC.AI;
using US13.Objects;
using US13.Systems.Ai;
using US13.UI.Core.Windows.TeleportWindow;
using Util;
using Random = UnityEngine.Random;
using UniversalObjectPhysics = US13.Core.Physics.UniversalObjectPhysics;

namespace US13.Player
{
	/// <summary>
	/// Class to help with teleportation.
	/// </summary>
	public static class TeleportUtils
	{
		/// <summary>
		/// Gets teleport destinations for all objects with PlayerScript.
		/// </summary>
		/// <returns>TeleportInfo, with name, position and object</returns>
		public static IEnumerable<TeleportInfo> GetMobDestinations()
		{
			var playerBodies = Object.FindObjectsByType<Mind>(FindObjectsSortMode.InstanceID);

			if (playerBodies == null)//If list of PlayerScripts is empty dont run rest of code.
			{
				yield break;
			}

			IOrderedEnumerable<Mind> sortedStr = from name in playerBodies
				orderby name.name
				select name;

			foreach (Mind player in sortedStr)
			{

				//Don't add to the list the same player consulting it and ghosts.
				if (player == PlayerManager.LocalMindScript || player.NonImportantMind)
				{
					continue;
				}

				//Gets Name of Player
				string nameOfObject = player.name;

				if (string.IsNullOrEmpty(player.gameObject.name))
				{
					nameOfObject = "Spectator";
				}

				string status = "";

				if (player.IsGhosting)
				{
					status = "(Ghost)";
				}
				else
				{
					status = "";
				}

				var teleportInfo = new TeleportInfo(nameOfObject + "\n" + status, player.CurrentlyControllingObject.AssumedWorldPosServer().RoundToInt(), player.CurrentlyControllingObject);

				yield return teleportInfo;
			}
		}

		/// <summary>
		/// Gets teleport destinations via all spawn points.
		/// </summary>
		/// <returns>TeleportInfo, with name, position and object</returns>
		public static IEnumerable<TeleportInfo> GetSpawnDestinations()
		{
			var placeGameObjects = Object.FindObjectsByType<SpawnPoint>(FindObjectsSortMode.InstanceID);

			if (placeGameObjects == null)//If list of SpawnPoints is empty dont run rest of code.
			{
				yield break;
			}

			foreach (SpawnPoint place in placeGameObjects)
			{
				var nameOfPlace = place.name;

				if (nameOfPlace.Length == 0)
				{
					nameOfPlace = "Has No Name";
				}

				var placePosition = place.transform.position;// Only way to get position of this object.

				var teleportInfo = new TeleportInfo(nameOfPlace, placePosition.CutToInt(), place.gameObject);

				yield return teleportInfo;
			}
		}

		/// <summary>
		/// Gets teleport destinations via all security cameras.
		/// For AI use only
		/// </summary>
		/// <returns>TeleportInfo, with name, position and object</returns>
		public static IEnumerable<TeleportInfo> GetCameraDestinations()
		{
			if (PlayerManager.LocalPlayerObject.TryGetComponent<AiPlayer>(out var aiPlayer) == false) yield break;

			var securityCameras = UnityEngine.Object.FindObjectsByType<SecurityCamera>(FindObjectsSortMode.InstanceID);

			if (securityCameras == null)
			{
				yield break;
			}

			foreach (var camera in securityCameras)
			{
				if(aiPlayer.OpenNetworks.Contains(camera.SecurityCameraChannel) == false) continue;

				var placePosition = camera.transform.position;// Only way to get position of this object.

				var name = camera.CameraName + " - SecCam";

				if (camera.CameraActive == false)
				{
					name += " INACTIVE";
				}

				var teleportInfo = new TeleportInfo(name, placePosition.CutToInt(), camera.gameObject);

				yield return teleportInfo;
			}
		}

		/// <summary>
		/// Gets teleport destinations via all players in security camera vision.
		/// For AI use only
		/// </summary>
		/// <returns>TeleportInfo, with name, position and object</returns>
		public static IEnumerable<TeleportInfo> GetCameraTrackPlayerDestinations()
		{
			if (PlayerManager.LocalPlayerObject.TryGetComponent<AiPlayer>(out var aiPlayer) == false) yield break;

			//Check for players
			var playerScripts = UnityEngine.Object.FindObjectsByType<PlayerScript>(FindObjectsSortMode.InstanceID);

			if (playerScripts != null)
			{
				foreach (var playerScript in playerScripts)
				{
					if(aiPlayer.CanSeeObject(playerScript.gameObject) == null) continue;

					var placePosition = playerScript.transform.position;// Only way to get position of this object.

					var teleportInfo = new TeleportInfo(playerScript.gameObject.ExpensiveName(), placePosition.CutToInt(), playerScript.gameObject);

					yield return teleportInfo;
				}
			}

			//Check for mobs
			var mobScripts = UnityEngine.Object.FindObjectsByType<MobAI>(FindObjectsSortMode.InstanceID);

			if (mobScripts != null)
			{
				foreach (var mobAI in mobScripts)
				{
					if(aiPlayer.CanSeeObject(mobAI.gameObject) == null) continue;

					var placePosition = mobAI.transform.position;// Only way to get position of this object.

					var teleportInfo = new TeleportInfo(mobAI.gameObject.ExpensiveName(), placePosition.CutToInt(), mobAI.gameObject);

					yield return teleportInfo;
				}
			}
		}

		public static void TeleportLocalGhostTo(TeleportInfo teleportInfo)
		{
			var latestPosition = teleportInfo.gameObject.AssumedWorldPosServer();
			var playerPosition = PlayerManager.LocalPlayerObject.AssumedWorldPosServer();//Finds current player coords

			if (latestPosition != playerPosition)//Spam Prevention
			{
				TeleportGhostToWorldPosition(latestPosition);
			}
		}

		public static void TeleportLocalGhostTo(Vector3 vector)
		{
			var ghost = PlayerManager.LocalPlayerObject.GetComponent<GhostMove>();
			ghost.CMDSetServerPosition(vector);
		}

		public static void TeleportGhostToWorldPosition(Vector3 vector)
		{
			var ghost = PlayerManager.LocalPlayerObject.GetComponent<GhostMove>();
			ghost.CMDSetServerPosition(vector);
		}

		/// <summary>
		/// Server: instantly teleports the given object to a random point on a circle centred on the object's current position.
		/// </summary>
		/// <param name="objectToTeleport">The object that is being teleported.</param>
		/// <param name="minRadius">The minimum distance the object could teleprot to.</param>
		/// <param name="maxRadius">The maximum distance the object could teleport to.</param>
		/// <param name="tryAvoidSpace">Will perform (limited) rerolling of the random vector generation
		/// until a tile that is not space is found. If the limit is reached, will default to the last space roll.</param>
		/// <param name="tryAvoidImpassable">Like tryAvoidSpace, but checks to see if the tile is passable (not a wall, machine).</param>
		/// <returns>The teleported object's new position.</returns>
		public static Vector3Int ServerTeleportRandom(
				GameObject objectToTeleport, int minRadius = 0, int maxRadius = 16,
				bool tryAvoidSpace = false, bool tryAvoidImpassable = false)
		{
			var registerTile = objectToTeleport.RegisterTile();
			Vector3Int originalPosition = registerTile.WorldPositionServer;
			Vector3Int newPosition = GetTeleportPos(originalPosition, minRadius, maxRadius, tryAvoidSpace, tryAvoidImpassable, registerTile.Matrix.MatrixInfo);

			if (objectToTeleport.TryGetComponent(out UniversalObjectPhysics netTransform))
			{
				netTransform.AppearAtWorldPositionServer(newPosition);
			}
			else
			{
				Loggy.Error($"No transform on {objectToTeleport} - can't teleport!", Category.Movement);
				return originalPosition;
			}

			return newPosition;
		}

		private static Vector3Int GetTeleportPos(Vector3Int centrePoint, float minRadius, float maxRadius, bool avoidSpace, bool avoidImpassable, MatrixInfo possibleMatrix)
		{
			Vector3Int randomVector;
			Vector3Int newPosition = Vector3Int.zero;

			for (int i = 0; i < 8; i++)
			{
				randomVector = (Vector3Int) RandomUtils.RandomAnnulusPoint(minRadius, maxRadius).RoundTo2Int();
				newPosition = centrePoint + randomVector;

				if (avoidSpace && MatrixManager.IsSpaceAt(newPosition, CustomNetworkManager.IsServer, possibleMatrix))
				{
					continue;
				}

				if (avoidImpassable && !MatrixManager.IsPassableAtAllMatricesOneTile(newPosition, CustomNetworkManager.IsServer))
				{
					continue;
				}

				return newPosition;
			}

			return newPosition;
		}

		/// <summary>
		/// Gets a random position on the x and y axis for teleportation.
		/// Has re-reconfigurable range. All ranges must be added by one.
		/// </summary>
		public static Vector3Int RandomTeleportLocation(int xRange = 11, int yRange = 11)
		{
			//Get random x from -10 to 10
			var xCoord = Random.Range(0, xRange) * (DMMath.Prob(50) ? -1 : 1);

			//Get random y from -10 to 10 but not 0 if x is 0 so to not spawn two portals on player
			var yCoord = Random.Range((xCoord == 0 ? 1 : 0), yRange) * (DMMath.Prob(50) ? -1 : 1);
			return new Vector3Int(xCoord, yCoord);
		}
	}
}
