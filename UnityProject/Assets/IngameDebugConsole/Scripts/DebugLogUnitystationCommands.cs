using System;
using System.Collections;
using System.Collections.Generic;
using System.Text;
using Logs;
using UnityEditor;
using UnityEngine;
using US13.Core.Chat;
using US13.Core.GameGizmos;
using US13.Core.Lifecycle;
using US13.Health.Objects;
using US13.HealthV2;
using US13.HealthV2.Living;
using US13.HealthV2.Living.PolymorphicSystems.Hunger;
using US13.Items.Implants.Organs;
using US13.Learning;
using US13.Managers;
using US13.Managers.MatrixManager;
using US13.Managers.NetworkManagement;
using US13.Messages.Client.Admin;
using US13.Messages.Server;
using US13.Messages.Server.HealthMessages;
using US13.Objects.Medical;
using US13.Player;
using US13.ScriptableObjects;
using US13.Shuttles;
using US13.Systems.Antagonists;
using US13.Systems.Inventory;
using US13.Systems.Lobby;
using US13.Systems.Occupations;
using US13.Systems.Score;
using US13.Systems.StatusesAndEffects;
using US13.Tilemaps;
using US13.Tilemaps.Tiles;
using US13.Tilemaps.Behaviours.Meta.Atmospherics;
using US13.Tilemaps.Behaviours.Meta.Atmospherics.Data;
using US13.UI.Systems;
using Util;
using Random = UnityEngine.Random;
using Matrix = US13.Tilemaps.Behaviours.Layers.Matrix;
using UniversalObjectPhysics = US13.Core.Physics.UniversalObjectPhysics;

namespace IngameDebugConsole.Scripts
{
	/// <summary>
	/// Contains all the custom defined commands for the IngameDebugLogger
	/// </summary>
	public class DebugLogUnitystationCommands : MonoBehaviour
	{
		public static bool IsAdmin()
		{
			return PlayerList.Instance.IsClientAdmin;
		}

#if UNITY_EDITOR
		[MenuItem("Tools/ConveyorBeltTool")]
#endif
		[ConsoleMethod("CBTool", "Allows users to quickly build conveyor belts.")]
		public static void EnableCBTool()
		{
			if(PlayerManager.LocalPlayerObject == null || PlayerManager.LocalPlayerScript == null)
			{
				Loggy.Info("Attempted to open the conveyor belt tool when the player has not joined the round yet.");
				return;
			}
			if (PlayerManager.LocalPlayerScript.IsDeadOrGhost)
			{
				Loggy.Info("Only alive players can use this.");
				return;
			}
			//TODO : Add a check to see which gamemode the player is on currently once sandbox is in instead of locking this behind for admins only.
			if(IsAdmin() == false) return;
			UIManager.BuildMenu.ShowConveyorBeltMenu();
		}
#if UNITY_EDITOR
		[MenuItem("Networking/ShowScoreUI")]
#endif
		public static void ShowScoreUI()
		{
			if (IsAdmin() == false) return;
			RoundEndScoreBuilder.Instance.CalculateScoresAndShow();
		}

		[ConsoleMethod("CloneSelf", "Allows user to test cloning quickly.")]
		public static void CloneSelf()
		{
			if (IsAdmin() == false) return;
			var mind = PlayerManager.LocalMindScript;
			var playerBody = PlayerSpawn.RespawnPlayer(mind, mind.occupation, mind.CurrentCharacterSettings).GetComponent<LivingHealthMasterBase>();
			playerBody.ApplyDamageAll(null, 2, AttackType.Internal, DamageType.Clone, false);
		}

		[ConsoleMethod("clear-protips", "Clears all saved states of protips.")]
		public static void ClearAllProtips()
		{
			ProtipManager.Instance.ClearSaveState();
		}

		[ConsoleMethod("show-first-time-exp-screen", "Shows the player experience screen.")]
		public static void ShowFirstTimeExpScreen()
		{
			UIManager.Instance.FirstTimePlayerExperienceScreen.SetActive(true);
		}

		[ConsoleMethod("check-objectives-status", "check the current status of your objectives")]
		public static void CheckObjectivesStatus()
		{
			bool playerSpawned = PlayerManager.LocalPlayerObject != null;
			if (playerSpawned == false)
			{
				Loggy.Error("Player has not spawned yet to be able to check for their objectives!");
				return;
			}
			if (PlayerManager.LocalMindScript.IsAntag == false)
			{
				Loggy.Error("Player is not an antagonist!");
				return;
			}

			Loggy.Info("Current player objectives :");
			foreach (var objective in PlayerManager.LocalMindScript.GetAntag().Objectives)
			{
				Loggy.Info($"{objective.ObjectiveName} -> {objective.IsComplete()}");
			}
		}

		[ConsoleMethod("suicide", "kill yo' self")]
		public static void RunSuicide()
		{
			if (PlayerManager.LocalMindScript == null || PlayerManager.LocalMindScript.IsGhosting)
			{
				Loggy.Error("You cannot kill yourself as a ghost!");
				return;
			}
			bool playerSpawned = (PlayerManager.LocalPlayerObject != null);
			if (playerSpawned == false)
			{
				Loggy.Info("Cannot commit suicide. Player has not spawned.", Category.DebugConsole);

			}
			else
			{
				PlayerManager.LocalPlayerScript.PlayerNetworkActions.HardSuicide();
			}
		}

		[ConsoleMethod("myid", "Prints your uuid for your player account")]
		public static void RunPrintUID()
		{
			Loggy.Info($"{PlayerManager.Account.Id}", Category.DebugConsole);
		}

		[ConsoleMethod("copyid", "Copies your uuid to your clipboard.")]
		public static void CopyUserID()
		{
			TextUtils.CopyTextToClipboard($"{PlayerManager.Account.Id}");
			Loggy.Info($"UUID Copied to clipboard.", Category.DebugConsole);
		}

		[ConsoleMethod("damage-self", "Server only cmd.\nUsage:\ndamage-self <bodyPart> <brute amount> <burn amount>\nExample: damage-self LeftArm 40 20.Insert")]
		public static void RunDamageSelf(string bodyPartString, int burnDamage, int bruteDamage)
		{
			if (CustomNetworkManager.IsServer == false)
			{
				Loggy.Info("Can only execute command from server.", Category.DebugConsole);
				return;
			}

			bool success = BodyPartType.TryParse(bodyPartString, true, out BodyPartType bodyPart);
			if (success == false)
			{
				Loggy.Info("Invalid body part '" + bodyPartString + "'", Category.DebugConsole);
				return;
			}

			bool playerSpawned = (PlayerManager.LocalPlayerObject != null);
			if (playerSpawned == false)
			{
				Loggy.Info("Cannot damage player. Player has not spawned.", Category.DebugConsole);
				return;
			}

			Loggy.Info($"Debugger inflicting {burnDamage} burn damage and {bruteDamage} brute damage on {bodyPart} of {PlayerManager.LocalPlayerScript.playerName}", Category.DebugConsole);
			HealthBodyPartMessage.Send(PlayerManager.LocalPlayerObject, PlayerManager.LocalPlayerObject, bodyPart, burnDamage, bruteDamage);
		}

#if UNITY_EDITOR
		[MenuItem("Networking/Restart round")]
#endif
		[ConsoleMethod("restart-round", "restarts the round immediately. Server only cmd.")]
		public static void RunRestartRound()
		{
			if (CustomNetworkManager.IsServer == false)
			{
				Loggy.Info("Can only execute command from server.", Category.DebugConsole);
				return;
			}

			Loggy.Info("Triggered round restart from DebugConsole.", Category.DebugConsole);
			VideoPlayerMessage.Send(VideoType.RestartRound);
			GameManager.Instance.RoundEndTime = 5f;
			GameManager.Instance.EndRound(GameManager.RoundID);
		}

#if UNITY_EDITOR
		[MenuItem("Networking/End round")]
#endif
		[ConsoleMethod("end-round", "ends the round, triggering normal round end logic, letting people see their greentext. Server only cmd.")]
		public static void RunEndRound()
		{
			if (CustomNetworkManager.IsServer == false)
			{
				Loggy.Info("Can only execute command from server.", Category.DebugConsole);
				return;
			}

			Loggy.Info("Triggered round end from DebugConsole.", Category.DebugConsole);
			VideoPlayerMessage.Send(VideoType.RestartRound);
			GameManager.Instance.EndRound(GameManager.RoundID);
		}

#if UNITY_EDITOR
		[MenuItem("Networking/Start now")]
#endif
		[ConsoleMethod("start-now", "Bypass start countdown and start immediately. Server only cmd.")]
		public static void StartNow()
		{
			if (CustomNetworkManager.IsServer == false)
			{
				Loggy.Info("Can only execute command from server.", Category.DebugConsole);
				return;
			}

			if (GameManager.Instance.CurrentRoundState == RoundState.PreRound && GameManager.Instance.waitForStart)
			{
				Loggy.Info("Triggered round countdown skip (start now) from DebugConsole.", Category.DebugConsole);
				GameManager.Instance.StartRound();
			}
			else
			{
				Loggy.Info("Can only execute during pre-round / countdown.", Category.DebugConsole);
				return;
			}

		}

#if UNITY_EDITOR
		[MenuItem("Networking/Call shuttle")]
#endif
		[ConsoleMethod("call-shuttle", "Calls the escape shuttle. Server only command")]
		public static void CallEscapeShuttle()
		{
			if (CustomNetworkManager.IsServer == false)
			{
				Loggy.Info("Can only execute command from server.", Category.DebugConsole);
				return;
			}

			if (GameManager.Instance.PrimaryEscapeShuttle.Status == EscapeShuttleStatus.DockedCentcom)
			{
				GameManager.Instance.PrimaryEscapeShuttle.CallShuttle(out var result, 40);
				Loggy.Info("Called Escape shuttle from DebugConsole: "+result, Category.DebugConsole);
			}
			else
			{
				Loggy.Info("Escape shuttle isn't docked at centcom to be called.", Category.DebugConsole);
			}
		}

		[ConsoleMethod("log", "Adjust individual log levels\nUsage:\nloglevel <category> <level> \nExample: loglevel Health 0\n-1 = Off \n0 = Error \n1 = Warning \n2 = Info \n 3 = Trace")]
		public static void SetLogLevel(string logCategory, int level)
		{
			bool catFound = false;
			Category category = Category.Unknown;
			foreach (Category c in Enum.GetValues(typeof(Category)))
			{
				if (c.ToString().ToLower() == logCategory.ToLower())
				{
					catFound = true;
					category = c;
				}
			}

			if (!catFound)
			{
				Loggy.Info("Category not found", Category.DebugConsole);
				return;
			}

			LogLevel logLevel = LogLevel.Info;

			if (level > (int)LogLevel.Trace)
			{
				logLevel = LogLevel.Trace;
			}
			else
			{
				logLevel = (LogLevel)level;
			}

			Loggy.SetLogLevel(category, logLevel);
		}
#if UNITY_EDITOR
		[MenuItem("Networking/Push everyone up")]
#endif
		private static void PushEveryoneUp()
		{
			foreach (PlayerInfo player in PlayerList.Instance.InGamePlayers)
			{
				player.GameObject.GetComponent<PlayerScript>().PlayerSync.TryTilePush(Vector2Int.up, null);
			}
		}
#if UNITY_EDITOR
		[MenuItem("Networking/Spawn some meat")]
#endif
		private static void SpawnMeat()
		{
			foreach (PlayerInfo player in PlayerList.Instance.InGamePlayers) {
				Vector3 playerPos = player.Script.WorldPos;
				Vector3 spawnPos = playerPos + new Vector3( 0, 2, 0 );
				GameObject mealPrefab = CraftingManager.Meals.FindOutputMeal("Meat Steak");
				var slabs = new List<UniversalObjectPhysics>();
				for ( int i = 0; i < 5; i++ ) {
					slabs.Add( Spawn.ServerPrefab(mealPrefab, spawnPos).GameObject.GetComponent<UniversalObjectPhysics>() );
				}
				for ( var i = 0; i < slabs.Count; i++ ) {
					Vector3 vector3 = i%2 == 0 ? new Vector3(i,-i,0) : new Vector3(-i,i,0);
					slabs[i].ForceDrop( spawnPos + vector3/10 );
				}
			}
		}
#if UNITY_EDITOR
		[MenuItem("Networking/Print player positions")]
#endif
		private static void PrintPlayerPositions()
		{
			//For every player in the connected player list (this list is serverside-only)
			foreach (PlayerInfo player in PlayerList.Instance.InGamePlayers) {
				//Printing this the pretty way, example:
				//Bob (CAPTAIN) is located at (77,0, 52,0, 0,0)
				Loggy.Info().Format( "{0} ({1)} is located at {2}.", Category.DebugConsole, player.Name, player.Job, player.Script.WorldPos );
			}

		}
#if UNITY_EDITOR
		[MenuItem("Networking/Spawn dummy player")]
#endif
		[ConsoleMethod("spawn-dummy", "Spawn dummy player (Server)")]
		private static void SpawnDummyPlayer()
		{
			PlayerSpawn.NewSpawnCharacterV2(OccupationList.Instance.Occupations.PickRandom(),  CharacterSheet.GenerateRandomCharacter());
		}

#if UNITY_EDITOR
		[MenuItem("Networking/Spawn 20 dummy players")]
#endif
		[ConsoleMethod("spawn-dummy20", "Spawn 20 dummy players (Server)")]
		private static void SpawnDummyPlayer20()
		{
			for (int i = 0; i < 20; i++)
			{
				PlayerSpawn.NewSpawnCharacterV2(OccupationList.Instance.Occupations.PickRandom(),  CharacterSheet.GenerateRandomCharacter());
			}
		}


#if UNITY_EDITOR
		[MenuItem("Networking/Spawn 100 dummy players")]
#endif
		[ConsoleMethod("spawn-dummy100", "Spawn 100 dummy players (Server)")]
		private static void SpawnDummyPlayer100()
		{
			for (int i = 0; i < 100; i++)
			{
				PlayerSpawn.NewSpawnCharacterV2(OccupationList.Instance.Occupations.PickRandom(),  CharacterSheet.GenerateRandomCharacter());
			}
		}

#if UNITY_EDITOR
		[MenuItem("Networking/Transform Waltz (Server)")]
		private static void MoveAll()
		{
			CustomNetworkManager.Instance.MoveAll();
		}
#endif

#if UNITY_EDITOR
		[MenuItem("Networking/Gib All (Server)")]
#endif
		[ConsoleMethod("gib-all", "Gib All (Server)")]
		private static void GibAll()
		{
			GibMessage.Send();
		}
#if UNITY_EDITOR
		[MenuItem("Networking/Reset round time")]
#endif
		[ConsoleMethod("reset-time", "Reset round time")]
		private static void ExtendRoundTime()
		{
			GameManager.Instance.ResetRoundTime();
		}
#if UNITY_EDITOR
		[MenuItem("Networking/Kill local player (Server only)")]
#endif
		[ConsoleMethod("suicide", "Kill local player (Server only)")]
		private static void KillLocalPlayer()
		{
			if (CustomNetworkManager.IsServer)
			{
				PlayerManager.LocalPlayerScript.playerHealth.ApplyDamageToBodyPart(null, 99999f, AttackType.Internal, DamageType.Brute);
			}
		}
#if UNITY_EDITOR
		[MenuItem("Networking/Respawn local player (Server only)")]
#endif
		[ConsoleMethod("respawn", "Respawn local player (Server only)")]
		private static void RespawnLocalPlayer()
		{
			if (CustomNetworkManager.IsServer)
			{
				PlayerSpawn.RespawnPlayer(PlayerManager.LocalMindScript,PlayerManager.LocalMindScript.occupation, PlayerManager.LocalMindScript.CurrentCharacterSettings);
			}
		}

#if UNITY_EDITOR
		[MenuItem("Networking/Make players EVA-ready")]
#endif
		private static void MakeEvaReady()
		{
			if (CustomNetworkManager.IsServer)
			{
				foreach ( PlayerInfo player in PlayerList.Instance.InGamePlayers )
				{
					foreach (var itemSlot in player.Script.DynamicItemStorage.GetNamedItemSlots(NamedSlot.head))
					{


						var helmet = Spawn.ServerPrefab("MiningHardsuitHelmet").GameObject;
						Inventory.ServerAdd(helmet,itemSlot, ReplacementStrategy.DropOther);
					}

					foreach (var itemSlot in player.Script.DynamicItemStorage.GetNamedItemSlots(NamedSlot.outerwear))
					{
						var suit = Spawn.ServerPrefab("MiningHardsuit").GameObject;
						Inventory.ServerAdd(suit,itemSlot, ReplacementStrategy.DropOther);
					}


					foreach (var itemSlot in player.Script.DynamicItemStorage.GetNamedItemSlots(NamedSlot.mask))
					{
						var mask = Spawn.ServerPrefab(CommonPrefabs.Instance.Mask).GameObject;
						Inventory.ServerAdd(mask,itemSlot, ReplacementStrategy.DropOther);
					}

					foreach (var itemSlot in player.Script.DynamicItemStorage.GetPocketsSlots())
					{
						var oxyTank = Spawn.ServerPrefab(CommonPrefabs.Instance.EmergencyOxygenTank).GameObject;
						Inventory.ServerAdd(oxyTank,itemSlot, ReplacementStrategy.DropOther);
					}

					foreach (var itemSlot in player.Script.DynamicItemStorage.GetNamedItemSlots(NamedSlot.feet))
					{
						var MagBoots = Spawn.ServerPrefab("MagBoots").GameObject;
						Inventory.ServerAdd(MagBoots,itemSlot, ReplacementStrategy.DropOther);
					}

					player.Script.Equipment.IsInternalsEnabled = true;
				}

			}
		}

#if UNITY_EDITOR
		[MenuItem("Networking/Give me some AA!")]
#endif
		private static void MakeAA()
		{
			if (CustomNetworkManager.IsServer)
			{
				foreach ( PlayerInfo player in PlayerList.Instance.InGamePlayers )
				{
					foreach (var itemSlot in player.Script.DynamicItemStorage.GetNamedItemSlots(NamedSlot.id))
					{
						var ID = Spawn.ServerPrefab("IDCardCaptainsSpare").GameObject;
						Inventory.ServerAdd(ID,itemSlot, ReplacementStrategy.DropOther);
					}
				}
			}
		}

#if UNITY_EDITOR
		[MenuItem("Networking/Give me some goddamn Gloves!")]
#endif
		private static void GiveGloves()
		{
			if (CustomNetworkManager.IsServer)
			{
				foreach ( PlayerInfo player in PlayerList.Instance.InGamePlayers )
				{
					foreach (var itemSlot in player.Script.DynamicItemStorage.GetNamedItemSlots(NamedSlot.hands))
					{
						var InsulatedGloves = Spawn.ServerPrefab("InsulatedGloves").GameObject;
						Inventory.ServerAdd(InsulatedGloves,itemSlot, ReplacementStrategy.DropOther);
					}
				}

			}
		}

#if UNITY_EDITOR
		[MenuItem("Networking/Give me a tool belt!")]
#endif
		private static void GiveToolBelt()
		{
			if (CustomNetworkManager.IsServer)
			{
				foreach ( PlayerInfo player in PlayerList.Instance.InGamePlayers )
				{
					foreach (var itemSlot in player.Script.DynamicItemStorage.GetNamedItemSlots(NamedSlot.belt))
					{
						var InsulatedGloves = Spawn.ServerPrefab("ToolbeltCaravanFull").GameObject;
						Inventory.ServerAdd(InsulatedGloves,itemSlot, ReplacementStrategy.DropOther);
					}
				}

			}
		}

#if UNITY_EDITOR
		[MenuItem("Networking/Incinerate local player")]
#endif
		private static void Incinerate()
		{
			if (CustomNetworkManager.IsServer)
			{
				var playerScript = PlayerManager.LocalPlayerScript;
				var matrix = MatrixManager.Get(playerScript.RegisterPlayer.Matrix);

				foreach (var worldPos in playerScript.WorldPos.BoundsAround().allPositionsWithin)
				{
					var localPos = MatrixManager.WorldToLocalInt(worldPos, matrix);
					var gasMix = matrix.MetaDataLayer.Get(localPos).GasMixLocal;
					gasMix.AddGasWithTemperature(Gas.Plasma, 100, Kelvin.FromC(20f));
					gasMix.AddGasWithTemperature(Gas.Oxygen, 100, Kelvin.FromC(20f));
					matrix.ReactionManager.ExposeHotspot(localPos, 500);
				}
			}
		}

#if UNITY_EDITOR
		[MenuItem("Networking/Heal up local player")]
#endif
		private static void HealUp()
		{
			if (CustomNetworkManager.IsServer)
			{
				var playerScript = PlayerManager.LocalPlayerScript;
				var health = playerScript.playerHealth;
				health.ResetDamageAll();
				playerScript.RegisterPlayer.ServerStandUp();
			}
		}

#if UNITY_EDITOR
		[MenuItem("Networking/Spawn Rods")]
#endif
		private static void SpawnRods()
		{
			if (CustomNetworkManager.IsServer)
			{
				Spawn.ServerPrefab("Rods", PlayerManager.LocalPlayerScript.WorldPos + Vector3Int.up, cancelIfImpassable: true);
			}
		}
#if UNITY_EDITOR
		[MenuItem("Networking/Slip Local Player")]
#endif
		private static void SlipPlayer()
		{
			if (CustomNetworkManager.IsServer)
			{
				PlayerManager.LocalPlayerScript.RegisterPlayer.ServerSlip( true );
			}
		}
		// TODO: Removing this capability at the moment because some antags require an actual spawn (such as
		// syndicate. and can't just be assigned an antag after they've already spawned. If there really is
		// an actual need to be able to do this it will require refactoring GameMode system to support late reassignment.
		// [ConsoleMethod("spawn-antag", "Spawns a random antag. Server only command")]
		// public static void SpawnAntag()
		// {
		// 	if (CustomNetworkManager.IsServer == false)
		// 	{
		// 		Logger.LogError("Can only execute command from server.", Category.DebugConsole);
		// 		return;
		// 	}
		//
		// 	Antagonists.AntagManager.Instance.CreateAntag();
		// }
		[ConsoleMethod("antag-status", "System wide message, reports the status of all antag objectives to ALL players. Server only command")]
		public static void ShowAntagObjectives()
		{
			if (CustomNetworkManager.IsServer == false)
			{
				Loggy.Info("Can only execute command from server.", Category.DebugConsole);
				return;
			}

			AntagManager.Instance.ObjectiveEndAndShowAntagStatusReport();
		}

		[ConsoleMethod("antag-remind", "Remind all antags of their own objectives. Server only command")]
		public static void RemindAntagObjectives()
		{
			if (CustomNetworkManager.IsServer == false)
			{
				Loggy.Info("Can only execute command from server.", Category.DebugConsole);
				return;
			}

			AntagManager.Instance.RemindAntags();
		}

#if UNITY_EDITOR
		[MenuItem("Networking/Trigger Stranded Ending")]
#endif
		private static void PlayStrandedEnding()
		{
			if (CustomNetworkManager.IsServer)
			{
				//blow up the engines to trigger stranded ending for everyone
				var escapeShuttle = GameObject.FindObjectOfType<EscapeShuttle>();
				if (escapeShuttle != null)
				{
					foreach (var thruster in escapeShuttle.GetComponentsInChildren<ShipThruster>())
					{
						thruster.GetComponent<Integrity>().ApplyDamage(99999999, AttackType.Internal, DamageType.Brute);
					}
				}
			}
		}
#if UNITY_EDITOR
		[MenuItem("Networking/Spam chat")]
#endif
		private static void SpamChat()
		{
			if (!Application.isPlaying || !CustomNetworkManager.IsServer)
			{
				return;
			}
			isSpamming = true;
			Chat.Instance.StartCoroutine(SpamChatCoroutine());
			Chat.Instance.StartCoroutine(StopSpam());
		}

		private static IEnumerator StopSpam()
		{
			yield return WaitFor.Seconds(12);
			isSpamming = false;
		}

		private static bool isSpamming = false;

		private static IEnumerator SpamChatCoroutine()
		{
			if (isSpamming == false) yield break;

			var fakePlayer = PlayerInfo.Invalid;
			fakePlayer.Account = PlayerManager.Account;

			yield return WaitFor.Seconds(Random.Range(0.00001f, 0.01f));
			switch (Random.Range(1,4))
			{
				case 1:
					Chat.AddExamineMsgToClient($"Examination: {DateTime.Now.ToFileTimeUtc()}");
					break;
				case 2:
					Chat.AddChatMsgToChatServer(fakePlayer, DateTime.Now.ToFileTimeUtc().ToString(), ChatChannel.OOC, Loudness.NORMAL);
					break;
				default:
					Chat.AddLocalMsgToChat($"Local Message: {DateTime.Now.ToFileTimeUtc()}", new Vector2(Random.value*100,Random.value*100), null);
					break;
			}

			Chat.Instance.StartCoroutine(SpamChatCoroutine());
		}

		[ConsoleMethod("destroy-all-lights", "destroys all lights on the main station.")]
		public static void DestroyAllLights()
		{
			if(IsAdmin() == false) return;
			AdminCommandsManager.Instance.DestroyAllLights();
		}

		[ConsoleMethod("free-power", "gives free power to everything.")]
		public static void SelfSuficeAllMachines()
		{
			if(IsAdmin() == false) return;
			AdminCommandsManager.Instance.SelfSuficeAllMachines();
		}

		[ConsoleMethod("emergency-lights", "Turns on the emergency lights for all light fixtures on the staiton.")]
		public static void ActivateEmergencyLights()
		{
			if(IsAdmin() == false) return;
			AdminCommandsManager.Instance.TurnOnEmergencyLightsStationWide();
		}

#if UNITY_EDITOR
		[MenuItem("Networking/Give me a cyborg!")]
#endif
		private static void GenerateCyborg()
		{
			var Cyborg =  Spawn.ServerPrefab("test_cyborgTODO_dynamic", PlayerManager.LocalPlayerScript.gameObject.transform.position).GameObject;
			//Spawn.ServerPrefab()

			foreach (var slot in Cyborg.GetComponent<ItemStorage>().GetIndexedSlots())
			{
				if (slot.Item != null)
				{
					var Head = Spawn.ServerPrefab("Cyborg Head").GameObject;

					Head.GetComponent<ItemStorage>().ServerTryAdd(Spawn.ServerPrefab("Artificial Brain").GameObject);

					slot.Item.GetComponent<ItemStorage>().ServerTryAdd(Head);
					slot.Item.GetComponent<ItemStorage>().ServerTryAdd(Spawn.ServerPrefab("cyborg left arm").GameObject);
					slot.Item.GetComponent<ItemStorage>().ServerTryAdd(Spawn.ServerPrefab("cyborg leg left").GameObject);
					slot.Item.GetComponent<ItemStorage>().ServerTryAdd(Spawn.ServerPrefab("cyborg leg right").GameObject);
					slot.Item.GetComponent<ItemStorage>().ServerTryAdd(Spawn.ServerPrefab("cyborg right arm").GameObject);
					slot.Item.GetComponent<ItemStorage>().ServerTryAdd(Spawn.ServerPrefab("Cyborg Torso").GameObject);
					slot.Item.GetComponent<ItemStorage>().ServerTryAdd(Spawn.ServerPrefab("ToolCarousel").GameObject);
				}

			}

		}

		[ConsoleMethod("reset-movement", "Resets all movement values. Helpful if you get stuck for no reason.")]
		public static void ResetMovementStats()
		{
			if (PlayerManager.LocalPlayerScript == null)
			{
				Loggy.Error("[Console Command] - Cannot Reset movement due to null player.", Category.DebugConsole);
				return;
			}
			PlayerManager.LocalPlayerScript.PlayerNetworkActions.CmdResetMovementForSelf();
			Loggy.Info("[Console Command] - Movement Reset Successfully. " +
			           "If you're still stuck, please report this and any errors you might find in the console on github/discord.", Category.DebugConsole);
		}

		[ConsoleMethod("bodyfat.becomeskinny", "Sets the body fat absorbed amount to 0 for everything.")]
		public static void MakeEveryoneSkinny()
		{
			if (CustomNetworkManager.IsServer == false)
			{
				Loggy.Error("Cannot execute this command from client.", Category.DebugConsole);
				return;
			}
			var fats = System.Linq.Enumerable.ToArray(System.Linq.Enumerable.OfType<BodyFat>(System.Linq.Enumerable.SelectMany(GameObject.FindObjectsByType<BodyPartBehaviors>(sortMode: FindObjectsSortMode.InstanceID), host => host.Behaviors)));
			foreach (var fat in fats)
			{
				if (fat == null) continue;
				fat.BecomeSkinny();
			}
			Loggy.Info($"{fats.Length} BodyFat components have executed BecomeSkinny()", Category.DebugConsole);
		}

		[ConsoleMethod("check-all-status-effects", "Prints all status effects on the StatusEffectsManager on MobV2s.")]
		public static void CheckAllStatusEffects()
		{
			if (CustomNetworkManager.IsServer == false)
			{
				Loggy.Error("Cannot execute this command from client.", Category.DebugConsole);
				return;
			}
			var managers = GameObject.FindObjectsByType<StatusEffectManager>(sortMode: FindObjectsSortMode.InstanceID);
			StringBuilder sb = new StringBuilder();
			foreach (var effectManager in managers)
			{
				if (effectManager == null) continue;
				sb.AppendLine($"Status effects on {effectManager.gameObject.name} (ID: {effectManager.gameObject.GetInstanceID()}):");
				if (effectManager.Statuses.Count == 0)
				{
					sb.AppendLine("- None");
					continue;
				}
				foreach (var statusEffect in effectManager.Statuses)
				{
					sb.AppendLine($"- {statusEffect.name}");
				}
			}
			Loggy.Info($"{sb}", Category.DebugConsole);
		}

		[ConsoleMethod("starve", "Sets stomach contests, blood contents, and fat contents to 0.")]
		public static void MakeLocalPlayerStarving()
		{
			var health = PlayerManager.LocalPlayerScript?.playerHealth;
			if (health == null)
			{
				Loggy.Error("Cannot execute this command due to null health component.", Category.DebugConsole);
				return;
			}
			if (health.ActiveSystems.Find(x => x is HungerSystem) is HungerSystem hunger)
			{
				hunger.MakeStarving();
			}
		}
#if UNITY_EDITOR
		[ConsoleMethod("replace-hunger-calc", "Replaces the hunger calculation method with a new one.")]
		public static void ReplaceHungerSystem(string newHungerSystem)
		{
			var health = PlayerManager.LocalPlayerScript?.playerHealth;
			if (health == null)
			{
				Loggy.Error("Cannot execute this command due to null health component.", Category.DebugConsole);
				return;
			}

			if (health.ActiveSystems.Find(x => x is HungerSystem) is HungerSystem hunger)
			{
				hunger.HungerCalculationMethod = null;
				var newMethod = Type.GetType(newHungerSystem);
				if (newMethod == null)
				{
					Loggy.Error($"Could not find type {newHungerSystem}. Make sure you include the namespace and assembly if it's not in the default assembly.", Category.DebugConsole);
					return;
				}
				hunger.HungerCalculationMethod = newMethod as IHungerCalculation;
			}
		}
#endif
		/// <summary>
		///	Console method that logs the list of available commands
		/// </summary>
		[ConsoleMethod("help", "Prints all commands")]
		public static void LogAllCommands()
		{
			int length = 20;
			foreach (var entry in DebugLogConsole.RegisteredMethodInfos)
			{
				if (entry.Value.IsValid())
					length += 3 + entry.Value.signature.Length;
			}

			StringBuilder stringBuilder = new StringBuilder(length);
			stringBuilder.Append("Available commands:");

			foreach (var entry in DebugLogConsole.RegisteredMethodInfos)
			{
				if (entry.Value.IsValid())
					stringBuilder.Append("\n- ").Append(entry.Value.signature);
			}

			Loggy.Info(stringBuilder.Append("\n").ToString(), Category.DebugConsole);
		}

		/// <summary>
		///	Console method that logs system information
		/// </summary>
		[ConsoleMethod("sysinfo", "Prints system information")]
		public static void LogSystemInfo()
		{
			StringBuilder stringBuilder = new StringBuilder(1024);
			stringBuilder.Append("Rig: ").AppendSysInfoIfPresent(SystemInfo.deviceModel)
				.AppendSysInfoIfPresent(SystemInfo.processorType)
				.AppendSysInfoIfPresent(SystemInfo.systemMemorySize, "MB RAM").Append(SystemInfo.processorCount)
				.Append(" cores\n");
			stringBuilder.Append("OS: ").Append(SystemInfo.operatingSystem).Append("\n");
			stringBuilder.Append("GPU: ").Append(SystemInfo.graphicsDeviceName).Append(" ")
				.Append(SystemInfo.graphicsMemorySize)
				.Append("MB ").Append(SystemInfo.graphicsDeviceVersion)
				.Append(SystemInfo.graphicsMultiThreaded ? " multi-threaded\n" : "\n");
			stringBuilder.Append("Data Path: ").Append(Application.dataPath).Append("\n");
			stringBuilder.Append("Persistent Data Path: ").Append(Application.persistentDataPath).Append("\n");
			stringBuilder.Append("StreamingAssets Path: ").Append(Application.streamingAssetsPath).Append("\n");
			stringBuilder.Append("Temporary Cache Path: ").Append(Application.temporaryCachePath).Append("\n");
			stringBuilder.Append("Device ID: ").Append(SystemInfo.deviceUniqueIdentifier).Append("\n");
			stringBuilder.Append("Max Texture Size: ").Append(SystemInfo.maxTextureSize).Append("\n");
			stringBuilder.Append("Max Cubemap Size: ").Append(SystemInfo.maxCubemapSize).Append("\n");
			stringBuilder.Append("Accelerometer: ")
				.Append(SystemInfo.supportsAccelerometer ? "supported\n" : "not supported\n");
			stringBuilder.Append("Gyro: ").Append(SystemInfo.supportsGyroscope ? "supported\n" : "not supported\n");
			stringBuilder.Append("Location Service: ")
				.Append(SystemInfo.supportsLocationService ? "supported\n" : "not supported\n");
			// Image effects not checked, is always true on newer Unity versions.
			stringBuilder.Append("Compute Shaders: ")
				.Append(SystemInfo.supportsComputeShaders ? "supported\n" : "not supported\n");
			stringBuilder.Append("Shadows: ").Append(SystemInfo.supportsShadows ? "supported\n" : "not supported\n");
			stringBuilder.Append("Instancing: ")
				.Append(SystemInfo.supportsInstancing ? "supported\n" : "not supported\n");
			stringBuilder.Append("Motion Vectors: ")
				.Append(SystemInfo.supportsMotionVectors ? "supported\n" : "not supported\n");
			stringBuilder.Append("3D Textures: ")
				.Append(SystemInfo.supports3DTextures ? "supported\n" : "not supported\n");
			stringBuilder.Append("3D Render Textures: ")
				.Append(SystemInfo.supports3DRenderTextures ? "supported\n" : "not supported\n");
			stringBuilder.Append("2D Array Textures: ")
				.Append(SystemInfo.supports2DArrayTextures ? "supported\n" : "not supported\n");
			stringBuilder.Append("Cubemap Array Textures: ")
				.Append(SystemInfo.supportsCubemapArrayTextures ? "supported" : "not supported");

			Loggy.Info(stringBuilder.Append("\n").ToString(), Category.DebugConsole);
		}

		[ConsoleMethod("GCVar", "set a game config variable value")]
		public static void SetGameConfigVariable(string variableName, string value)
		{
			if (IsAdmin() == false)
			{
				Loggy.Warning("Unauthorized attempt to set game config variable.");
				return;
			}
			AdminRequestUpdateGameConfigVariableMessage.Send(new AdminRequestUpdateGameConfigVariableMessage.NetMessage
			{
				Value = value,
				VariableName = variableName
			});
		}

		[ConsoleMethod("UnlockAllDNAConsoles", "Looks up all DNA consoles on the main station and unlocks all available mutations on them.")]
		public static void UnlockAllDNAConsoles()
		{
			if (IsAdmin() == false)
			{
				Loggy.Warning("Unauthorized attempt to set game config variable.");
				return;
			}
			foreach (var stationObject in MatrixManager.MainStationMatrix.Objects.GetComponentsInChildren<DNAConsole>())
			{
				stationObject.UnlockAll();
			}
		}

		#region Shuttle testing

		private static          GameGizmomanager                               pathOwner;
		private static          Coroutine                                      pathRoutine;
		private static readonly List<GameGizmoLine>                            pathLines = new();
		private static          Coroutine                                      shuttleTestRoutine;
		private static          MatrixManager                                  shuttleTestOwner;
		private static readonly Dictionary<NetworkedMatrixMove, ShuttleCourse> shuttleCourses = new();

		private static bool ShuttleDebugReady()
		{
			if (CustomNetworkManager.IsServer && MatrixManager.Instance != null &&
			    MatrixManager.IsInitialized && MatrixManager.Instance.spaceMatrix != null) return true;

			Loggy.Info("Run this command on the server after the map has loaded.", Category.DebugConsole);
			return false;
		}

		[ConsoleMethod("shuttle-obstacles", "Server only. Spawn a 5x5 plating matrix ahead of each moving autopilot. Example: shuttle-obstacles 100")]
		public static void SpawnShuttleObstacles(int distance)
		{
			if (!ShuttleDebugReady()) return;
			if (distance <= 0)
			{
				Loggy.Info("Enter a positive distance in tiles, for example shuttle-obstacles 100.", Category.DebugConsole);
				return;
			}

			var plating = TileManager.GetTile("Plating");
			if (plating == null) return;

			// Spawning registers new matrices immediately. Finish enumeration first.
			var sites = new List<Vector3Int>();
			var manager = MatrixManager.Instance;
			const int radius = 2;
			foreach (var info in manager.ActiveMatrices.Values)
			{
				if (info.MatrixMove == null) continue;
				var move = info.MatrixMove.NetworkedMatrixMove;
				if (move == null || !move.HasMoveToTarget || move.IgnorePotentialCollisions) continue;
				Vector2 velocity = move.WorldCurrentVelocity;
				if (velocity.sqrMagnitude < 0.0001f) continue;

				Vector2 start = move.CentreOfAIMovementWorld;
				Vector2 direction = velocity.normalized;
				Vector2 leg = (Vector2)move.TravelToWorldPOS - start;
				if (Vector2.Dot(leg, direction) <= distance) continue;

				Vector3Int site = ((Vector3)(start + direction * distance)).RoundToInt();
				// Leave room for the hull at the waypoint as well as at its current position.
				BetterBounds hull = info.WorldMatrixCollisionBounds ?? info.WorldBounds;
				var arrival = new BetterBounds(hull.min + (Vector3)leg, hull.max + (Vector3)leg);
				if (OverlapsSite(site, arrival, radius) || !SiteIsClear(site, sites, radius)) continue;
				sites.Add(site);
			}

			foreach (Vector3Int site in sites)
			{
				var obstacle = MatrixManager.MakeNewMatrix("Shuttle avoidance test");
				obstacle.MatrixMove.NetworkedMatrixMove.SetTransformPosition(site);
				obstacle.AIShuttleShouldAvoid = true;
				for (int x = -radius; x <= radius; x++)
				for (int y = -radius; y <= radius; y++)
					obstacle.MetaTileMap.SetTile(new Vector3Int(x, y, 0), plating);
				Loggy.Info($"Placed shuttle obstacle at {site}.", Category.DebugConsole);
			}

			if (sites.Count == 0)
			{
				Loggy.Info("No clear site on a moving autopilot's current leg. Try another distance.",
				           Category.DebugConsole);
			}
		}

		private static bool SiteIsClear(Vector3Int site, List<Vector3Int> sites, int radius)
		{
			var manager = MatrixManager.Instance;
			foreach (var info in manager.ActiveMatrices.Values)
			{
				if (info == manager.spaceMatrix.MatrixInfo) continue;
				if (OverlapsSite(site, info.WorldMatrixCollisionBounds ?? info.WorldBounds, radius)) return false;
			}

			foreach (Vector3Int other in sites)
			{
				if (Mathf.Abs(other.x - site.x) <= 2 * radius + 1 &&
				    Mathf.Abs(other.y - site.y) <= 2 * radius + 1) return false;
			}
			return true;
		}

		private static bool OverlapsSite(Vector3Int site, BetterBounds bounds, int radius)
		{
			float extent = radius + 0.5f;
			return site.x + extent >= bounds.xMin && site.x - extent <= bounds.xMax &&
			       site.y + extent >= bounds.yMin && site.y - extent <= bounds.yMax;
		}

		[ConsoleMethod("shuttle-test", "Server only. Update autopilot obstacles every 3 seconds. Use obstacles, maze, both or stop.")]
		public static void ShuttleTest(string mode)
		{
			mode = mode.ToLowerInvariant();
			if (mode == "stop")
			{
				StopShuttleTest();
				Loggy.Info("Shuttle test stopped and temporary matrices cleared.", Category.DebugConsole);
				return;
			}
			if (mode != "obstacles" && mode != "maze" && mode != "both")
			{
				Loggy.Info("Usage: shuttle-test obstacles | maze | both | stop", Category.DebugConsole);
				return;
			}
			if (!ShuttleDebugReady()) return;
			var plating = TileManager.GetTile("Plating");
			if (plating == null) return;

			StopShuttleTest();
			shuttleTestOwner = MatrixManager.Instance;
			EventManager.AddHandler(US13.Managers.Event.RoundEnded, StopShuttleTest);
			shuttleTestRoutine = shuttleTestOwner.StartCoroutine(RunShuttleTest(mode, plating));
			Loggy.Info($"Shuttle test ({mode}) running every 3 seconds. Use shuttle-test stop to clear it.", Category.DebugConsole);
		}

		private static void StopShuttleTest()
		{
			EventManager.RemoveHandler(US13.Managers.Event.RoundEnded, StopShuttleTest);
			if (shuttleTestOwner != null && shuttleTestRoutine != null)
				shuttleTestOwner.StopCoroutine(shuttleTestRoutine);
			shuttleTestRoutine = null;
			shuttleTestOwner = null;
			foreach (var course in shuttleCourses.Values) course.Clear();
			shuttleCourses.Clear();
		}

		private static IEnumerator RunShuttleTest(string mode, LayerTile plating)
		{
			var interval = new WaitForSeconds(3);
			var active = new List<NetworkedMatrixMove>();
			var finished = new List<NetworkedMatrixMove>();
			while (CustomNetworkManager.IsServer && shuttleTestOwner != null && shuttleTestOwner == MatrixManager.Instance)
			{
				// Take a snapshot before spawning or removing any matrices.
				active.Clear();
				foreach (var info in shuttleTestOwner.ActiveMatrices.Values)
				{
					if (info.MatrixMove == null) continue;
					var move = info.MatrixMove.NetworkedMatrixMove;
					if (move != null && move.HasMoveToTarget && !move.IgnorePotentialCollisions) active.Add(move);
				}

				finished.Clear();
				foreach (var pair in shuttleCourses)
				{
					if (pair.Key != null && active.Contains(pair.Key)) continue;
					pair.Value.Clear();
					finished.Add(pair.Key);
				}
				foreach (var move in finished) shuttleCourses.Remove(move);

				foreach (var move in active)
				{
					if (!shuttleCourses.TryGetValue(move, out var course))
						shuttleCourses.Add(move, course = new ShuttleCourse());
					course.Update(move, plating, mode != "obstacles", mode != "maze");
				}
				yield return interval;
			}
			shuttleTestRoutine = null;
			StopShuttleTest();
		}

		private sealed class ShuttleCourse
		{
			private Matrix maze;
			private readonly Matrix[] obstacles = new Matrix[3];
			private int nextObstacle;
			private Vector3Int center;
			private int radius;
			private int phase;
			private readonly HashSet<Vector3Int> walls = new();
			private readonly HashSet<Vector3Int> layout = new();
			private readonly List<BetterBounds> occupied = new();

			public void Update(NetworkedMatrixMove move, LayerTile plating, bool buildMaze, bool placeObstacle)
			{
				var info = move.MetaTileMap.matrix.MatrixInfo;
				BetterBounds hull = info.WorldMatrixCollisionBounds ?? info.WorldBounds;
				foreach (var part in move.TheReusingSet)
				{
					if (part == null || part == move) continue;
					var other = part.MetaTileMap.matrix.MatrixInfo;
					hull = hull.Combine(other.WorldMatrixCollisionBounds ?? other.WorldBounds);
				}

				Vector2 start = move.CentreOfAIMovementWorld;
				Vector2 goal = move.TravelToWorldPOSMatrixTraversall;
				var arrival = new BetterBounds(hull.min + (Vector3)(goal - start), hull.max + (Vector3)(goal - start));
				if (buildMaze) UpdateMaze(move, hull, arrival, plating);
				if (!placeObstacle) return;

				// Rotate through a bounded set so old blockers expire even when stuck.
				ref Matrix obstacle = ref obstacles[nextObstacle];
				nextObstacle = (nextObstacle + 1) % obstacles.Length;
				Vector2 velocity = move.WorldCurrentVelocity;
				Vector2 heading = velocity.normalized;
				Vector2 waypoint = move.TravelToWorldPOS;
				if (move.AutopilotUsingFallback && move.Autopilot is MatrixMovementAutopilot pilot)
					waypoint = pilot.CardinalWaypoint ?? waypoint;
				float remaining = Vector2.Dot(waypoint - start, heading);
				float distance = Mathf.Min(remaining * 0.5f, Mathf.Clamp(velocity.magnitude * 1.5f, 16, 100));
				Vector3Int site = ((Vector3)(start + heading * distance)).RoundToInt();
				var legEnd = new BetterBounds(hull.min + (Vector3)(waypoint - start), hull.max + (Vector3)(waypoint - start));
				if (distance <= 3 || OverlapsSite(site, legEnd, 2) || OverlapsSite(site, arrival, 2) ||
				    !ClearObstacleSite(site, obstacle))
				{
					Remove(ref obstacle);
					return;
				}

				if (obstacle == null)
				{
					obstacle = Create("Shuttle test obstacle", site);
					for (int x = -2; x <= 2; x++)
					for (int y = -2; y <= 2; y++)
						obstacle.MetaTileMap.SetTile(new Vector3Int(x, y, 0), plating);
				}
				else obstacle.MatrixMove.NetworkedMatrixMove.SetTransformPosition(site);
			}

			private bool ClearObstacleSite(Vector3Int site, Matrix existing)
			{
				// The maze bounds include its empty corridors. Check the actual walls there.
				if (maze != null)
				{
					Vector3Int local = site - center;
					for (int x = -2; x <= 2; x++)
					for (int y = -2; y <= 2; y++)
						if (walls.Contains(local + new Vector3Int(x, y, 0))) return false;
				}
				var manager = MatrixManager.Instance;
				foreach (var info in manager.ActiveMatrices.Values)
				{
					if (info.Matrix == manager.spaceMatrix || info.Matrix == existing || info.Matrix == maze) continue;
					if (OverlapsSite(site, info.WorldMatrixCollisionBounds ?? info.WorldBounds, 2)) return false;
				}
				return true;
			}

			private void UpdateMaze(NetworkedMatrixMove move, BetterBounds hull, BetterBounds arrival, LayerTile plating)
			{
				// Both gates and the corridor between the rings must fit the whole hull.
				if (maze == null || !OverlapsSite(center, hull, radius * 3))
				{
					var site = hull.center.RoundToInt();
					int inner = Mathf.CeilToInt(Mathf.Max(hull.size.x, hull.size.y) / 2) + 3;
					if (inner > 64 || OverlapsSite(site, arrival, inner * 3) ||
					    !ClearSite(site, inner * 3, maze, move))
					{
						Remove(ref maze);
						walls.Clear();
						return;
					}
					center = site;
					radius = inner;
					phase = 0;
					if (maze == null)
					{
						walls.Clear();
						maze = Create("Shuttle test maze", center);
					}
					else maze.MatrixMove.NetworkedMatrixMove.SetTransformPosition(center);
				}

				// Seal for one interval, then rotate staggered openings even if
				// the enclosed autopilot has stopped moving entirely.
				layout.Clear();
				AddRing(radius, phase == 0 ? -1 : phase - 1);
				AddRing(radius * 3, phase == 0 ? -1 : (phase + 1) % 4);
				phase = (phase + 1) % 5;

				foreach (var cell in walls)
				{
					if (!layout.Contains(cell)) maze.MetaTileMap.RemoveTileWithlayer(cell, plating.LayerType, DropItems: false);
				}
				walls.IntersectWith(layout);
				// Snapshot nearby hulls once so closing a gate can't build through a passing ship.
				occupied.Clear();
				occupied.Add(hull);
				occupied.Add(arrival);
				var manager = MatrixManager.Instance;
				foreach (var info in manager.ActiveMatrices.Values)
				{
					if (info.Matrix == manager.spaceMatrix || info.Matrix == maze) continue;
					var bounds = info.WorldMatrixCollisionBounds ?? info.WorldBounds;
					if (OverlapsSite(center, bounds, radius * 3)) occupied.Add(bounds);
				}
				foreach (var cell in layout)
				{
					if (walls.Contains(cell) || IsOccupied(center + cell)) continue;
					maze.MetaTileMap.SetTile(cell, plating);
					walls.Add(cell);
				}
			}

			private bool IsOccupied(Vector3Int site)
			{
				foreach (var bounds in occupied)
					if (OverlapsSite(site, bounds, 0)) return true;
				return false;
			}

			private void AddRing(int extent, int gate)
			{
				for (int i = -extent; i <= extent; i++)
				{
					bool edge = Mathf.Abs(i) >= radius;
					if (gate != 0 || edge) layout.Add(new Vector3Int(i, extent, 0));
					if (gate != 1 || edge) layout.Add(new Vector3Int(extent, i, 0));
					if (gate != 2 || edge) layout.Add(new Vector3Int(i, -extent, 0));
					if (gate != 3 || edge) layout.Add(new Vector3Int(-extent, i, 0));
				}
			}

			private static bool ClearSite(Vector3Int site, int extent, Matrix existing, NetworkedMatrixMove enclosed)
			{
				var manager = MatrixManager.Instance;
				foreach (var info in manager.ActiveMatrices.Values)
				{
					if (info.Matrix == manager.spaceMatrix || info.Matrix == existing) continue;
					if (enclosed != null && info.MatrixMove != null &&
					    (info.MatrixMove.NetworkedMatrixMove == enclosed || enclosed.TheReusingSet.Contains(info.MatrixMove.NetworkedMatrixMove))) continue;
					if (OverlapsSite(site, info.WorldMatrixCollisionBounds ?? info.WorldBounds, extent)) return false;
				}
				return true;
			}

			private static Matrix Create(string name, Vector3Int site)
			{
				var matrix = MatrixManager.MakeNewMatrix(name);
				matrix.NetworkedMatrix.MatrixSync.IsSpecial = true;
				matrix.MatrixMove.NetworkedMatrixMove.SetTransformPosition(site);
				matrix.AIShuttleShouldAvoid = true;
				return matrix;
			}

			public void Clear()
			{
				for (int i = 0; i < obstacles.Length; i++) Remove(ref obstacles[i]);
				Remove(ref maze);
			}

			private static void Remove(ref Matrix matrix)
			{
				if (matrix == null) return;
				var frame = matrix.NetworkedMatrix;
				if (Mirror.NetworkServer.active && frame.MatrixSync != null)
					Mirror.NetworkServer.Destroy(frame.MatrixSync.gameObject);
				Destroy(frame.gameObject);
				matrix = null;
			}
		}

		[ConsoleMethod("shuttle-paths", "Toggle live autopilot paths on the host. Green is active, cyan is planned, yellow is evasion, red is blocked.")]
		public static void ToggleShuttlePaths()
		{
			if (pathOwner != null && pathRoutine != null)
			{
				pathOwner.StopCoroutine(pathRoutine);
				ClearPathLines(0);
				pathRoutine = null;
				Loggy.Info("Shuttle paths off.", Category.DebugConsole);
				return;
			}

			if (!ShuttleDebugReady()) return;
			pathOwner = GameGizmomanager.Instance;
			if (pathOwner == null)
			{
				Loggy.Info("The in-game gizmo renderer is unavailable.", Category.DebugConsole);
				return;
			}

			pathRoutine = pathOwner.StartCoroutine(ShowShuttlePaths());
			Loggy.Info("Shuttle paths on. Green = active, cyan = planned, yellow = evasion, red = blocked.", Category.DebugConsole);
		}

		private static IEnumerator ShowShuttlePaths()
		{
			while (CustomNetworkManager.IsServer && MatrixManager.Instance != null)
			{
				int used = 0;
				foreach (var info in MatrixManager.Instance.ActiveMatrices.Values)
				{
					if (info.MatrixMove == null) continue;
					var move = info.MatrixMove.NetworkedMatrixMove;
					if (move == null || !move.HasMoveToTarget) continue;

					Vector2 start = move.CentreOfAIMovementWorld;
					var pilot = move.Autopilot as MatrixMovementAutopilot;
					if (pilot?.EvasionTarget is Vector2 escape)
					{
						DrawPathLine(used++, start, escape, Color.yellow);
						continue;
					}

					Vector2 next = move.TravelToWorldPOS;
					DrawPathLine(used++, start, next, move.AutopilotBlocked ? Color.red : Color.green);
					var route = pilot?.RemainingRoute;
					if (move.AutopilotBlocked || !move.travelToWorldPOSOverride.HasValue || route == null) continue;
					// The planner stores the destination first and the current turn last.
					for (int i = route.Count - 2; i >= 0; i--)
					{
						DrawPathLine(used++, next, route[i], Color.cyan);
						next = route[i];
					}
				}
				ClearPathLines(used);
				yield return null;
			}
			ClearPathLines(0);
			pathRoutine = null;
		}

		private static void DrawPathLine(int index, Vector2 from, Vector2 to, Color color)
		{
			if (index == pathLines.Count) pathLines.Add(null);
			if (pathLines[index] == null)
				pathLines[index] = GameGizmomanager.AddNewLineStaticClient(null, from, null, to, color, 0.2f);
			else
				pathLines[index].SetUp(null, from, null, to, color, 0.2f);
		}

		private static void ClearPathLines(int used)
		{
			for (int i = pathLines.Count - 1; i >= used; i--)
			{
				if (pathLines[i] != null) pathLines[i].Remove();
				pathLines.RemoveAt(i);
			}
		}

		#endregion
	}
}
