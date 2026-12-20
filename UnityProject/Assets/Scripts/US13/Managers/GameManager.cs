using Cysharp.Threading.Tasks;
using System;
using System.Collections;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Text;
using Logs;
using Mirror;
using Newtonsoft.Json;
using SecureStuff;
using UnityEditor;
using UnityEngine;
using UnityEngine.Profiling;
using UnityEngine.SceneManagement;
using UnityEngine.Serialization;
using UnityEngine.UI;
using US13.Core.Admin.Logs;
using US13.Core.Chat;
using US13.Core.Database;
using US13.Core.Initialisation;
using US13.Core.Lifecycle;
using US13.Core.Networking.AsyncMessageQueue;
using US13.Managers.NetworkManagement;
using US13.Managers.UpdateManager;
using US13.Messages.Server;
using US13.Objects.Machines.ServerMachines.Communications;
using US13.ScriptableObjects.Audio;
using US13.ScriptableObjects.Characters;
using US13.Shuttles;
using US13.Systems.GameModes;
using US13.Systems.Hacking.HackingProcesses;
using US13.Systems.Inventory;
using US13.Systems.Occupations;
using US13.Systems.Voting;
using US13.Tilemaps.Behaviours.Layers;
using US13.UI.Systems.Jobs;
using Util;

namespace US13.Managers
{
	public partial class GameManager : MonoBehaviour, IInitialise
	{
		public static GameManager Instance;
		public bool counting;

		/// <summary>
		/// The maximum amount of players which can join the server (Excludes admins and players who were already in the current round)
		/// </summary>
		public int PlayerLimit { get; set; } = 100;

		/// <summary>
		/// The minimum amount of players which triggers a lowPop status
		/// </summary>
		public int LowPopLimit { get; set; } = 25;

		/// <summary>
		/// The minimum number of players needed to start the pre-round countdown
		/// </summary>
		public int MinPlayersForCountdown { get; set; } = 1;

		/// <summary>
		/// The minimum number of ready players needed to start the pre-round countdown
		/// </summary>
		public int MinReadyPlayersForCountdown { get; set; } = 1;

		/// <summary>
		/// How long the pre-round stage should last
		/// </summary>
		public float PreRoundTime { get; set; } = 120f;

		/// <summary>
		/// How long to wait between ending the round and starting a new one
		/// </summary>
		public float RoundEndTime { get; set; } = 60f;


		/// <summary>
		/// Default How long to wait between ending the round and starting a new one
		/// </summary>
		public float DefaultRoundEndTime { get; set; } = 120f;


		/// <summary>
		/// How long to wait between ending the round and starting a new one
		/// </summary>
		public int ShuttleDepartTime { get; set; } = 30;

		/// <summary>
		/// The current time left on the countdown timer
		/// </summary>
		public float CountdownTime { get; private set; }

		public double CountdownEndTime { get; private set; }

		/// <summary>
		/// Is respawning currently allowed? Can be set during a game to disable, such as when a nuke goes off.
		/// Reset to the server setting of RespawnAllowed when the level loads.
		/// </summary>
		public bool RespawnCurrentlyAllowed { get; set; }

		[HideInInspector] public string NextGameMode = "Random";

		/// <summary>
		/// True if the server allows respawning at round start by default.
		/// </summary>
		public bool RespawnAllowed { get; set; }

		/// <summary>
		/// True if the server allows gibbing people when they receive enough post-mortem damage.
		/// </summary>
		public bool GibbingAllowed { get; set; }

		/// <summary>
		/// If true, it will allow shuttles from dealing 9001 damage and instantly gibbing people when crashed
		/// </summary>
		public bool ShuttleGibbingAllowed { get; set; }

		/// <summary>
		/// How long are character names are allowed to be?
		/// </summary>
		public int CharacterNameLimit { get; set; }

		/// <summary>
		/// ENABLE ON SERVERS THAT SUPPORT AUTO-RESTARTING ONLY VIA A MANAGER!
		/// </summary>
		public bool ServerShutsDownOnRoundEnd { get; set; } = true;

		/// <summary>
		/// If true, only admins who put http/https links in OOC will be allowed
		/// </summary>
		public bool AdminOnlyHtml { get; set; }

		/// <summary>
		/// The game mode that the server will switch to at round end if no mode or an invalid mode is selected.
		/// <summary>
		public string InitialGameMode { get; set; } = "Random";

		public bool AllowExtendedGameMode { get; set; }
		public bool ForceExtendedGameMode { get; set; }

		public Text roundTimer;
		public bool waitForStart;

		[field: SerializeField, FormerlySerializedAs("stationTime")]
		public DateTime RoundTime { get; private set; }

		/// <summary>
		/// Tracks the total number of minutes a round has had since it started. This is to avoid a bug with DateTime that resets
		/// numbers when rounds spend more than 24 hours being active.
		/// </summary>
		public int RoundTimeInMinutes { get; private set; }

		private int RoundsPerMap { get; set; } = 10;

		//Is dependent on number of results
		public static int RoundID;

		/// <summary>
		/// The chance of traitor AIs get the "Prevent all organic lifeforms from escpaing" objective.
		/// </summary>
		public int MalfAIRecieveTheirIntendedObjectiveChance { get; set; } = 100;

		//Space bodies in the solar system <Only populated ServerSide>:
		//---------------------------------
		public List<MatrixMove> SpaceBodies = new List<MatrixMove>();
		private Queue<MatrixMove> PendingSpaceBodies = new Queue<MatrixMove>();
		public float minDistanceBetweenSpaceBodies;

		private bool ShuttlePathsGenerated = false;

		[Header("Define the default size of all SolarSystems here:")]
		public float solarSystemRadius = 1500f;


		[Header("Define the Minimum distance")]
		public float minimumSolarSystemRadius = 500;
		//---------------------------------

		public CentComm CentComm;

		//whether the game was launched directly to a station, skipping lobby
		private bool loadedDirectlyToStation;
		public bool LoadedDirectlyToStation => loadedDirectlyToStation;

		public bool QuickLoad = false;
		public bool QuickJoinLoad = false;
		public InitialisationSystems Subsystem => InitialisationSystems.GameManager;

		[SerializeField] private AudioClipsArray endOfRoundSounds = null;

		[NonSerialized] public int ServerCurrentFPS;
		[NonSerialized] public int ServerAverageFPS;
		[NonSerialized] public int errorCounter;
		[NonSerialized] public int uniqueErrorCounter;

		public int LowPopCheckTimeAfterRoundStart = 300;

		public int RebootOnAverageFPSOrLower = 35;

		[NonSerialized] public bool DisconnectExpected = false;

		public List<CommsServer> CommsServers = new List<CommsServer>();

		[SerializeField] private RoundJoinAttributes roundJoinAttributes;
		public RoundJoinAttributes RoundJoinAttributes => roundJoinAttributes;

		public string AccountAPIHost = "dev-api.unitystation.org";

		void IInitialise.Initialise()
		{
			// Set up server defaults, needs to be loaded here to ensure gameConfigManager is load.
			LoadConfig();
			RespawnCurrentlyAllowed = RespawnAllowed;
			NextGameMode = ForceExtendedGameMode ? "Extended" : InitialGameMode;
		}

		private void Awake()
		{
			if (Instance == null)
			{
				Instance = this;
				//if loading directly to outpost station, need to call pre round start once CustomNetworkManager
				//starts because no scene change occurs to trigger it
				if (SceneManager.GetActiveScene().name != "Lobby")
				{
					loadedDirectlyToStation = true;
				}

#if UNITY_EDITOR
				var editorLoadPref = EditorPrefs.GetBool("quickLoad", false);
				QuickLoad = editorLoadPref;
				Loggy.Info($"Currently using editor pref for quick-load checkup. Current value is {editorLoadPref}. To change this, please head to tools -> Enable QuickLoad.");
#endif
			}
			else
			{
				Destroy(this);
			}
			RoundID = LoadRoundID();
			RoundID++;
			SaveRoundID();
		}


		///<summary>
		/// Loads end user config settings for server defaults.
		/// If the JSON is configured incorrectly (null entry), uses default values.
		///</summary>
		// TODO: Currently, there is no data validation to ensure the config has reasonable values, need to configure setters.
		private void LoadConfig()
		{
			MinPlayersForCountdown = GameConfigManager.Get(GameConfigKeys.MinPlayersForCountdown);
			MinReadyPlayersForCountdown = GameConfigManager.Get(GameConfigKeys.MinReadyPlayersForCountdown);
			PreRoundTime = GameConfigManager.Get(GameConfigKeys.PreRoundTime);
			RoundEndTime = GameConfigManager.Get(GameConfigKeys.RoundEndTime);
			DefaultRoundEndTime = GameConfigManager.Get(GameConfigKeys.RoundEndTime);
			RoundsPerMap = GameConfigManager.Get(GameConfigKeys.RoundsPerMap);
			InitialGameMode = GameConfigManager.Get(GameConfigKeys.InitialGameMode);
			AllowExtendedGameMode = GameConfigManager.Get(GameConfigKeys.AllowExtendedGameMode);
			ForceExtendedGameMode = GameConfigManager.Get(GameConfigKeys.ForceExtendedGameMode);
			RespawnAllowed = GameConfigManager.Get(GameConfigKeys.RespawnAllowed);
			RespawnCurrentlyAllowed = RespawnAllowed;
			ShuttleDepartTime = GameConfigManager.Get(GameConfigKeys.ShuttleDepartTime);
			GibbingAllowed = GameConfigManager.Get(GameConfigKeys.GibbingAllowed);
			ShuttleGibbingAllowed = GameConfigManager.Get(GameConfigKeys.ShuttleGibbingAllowed);
			CharacterNameLimit = GameConfigManager.Get(GameConfigKeys.CharacterNameLimit);
			AdminOnlyHtml = GameConfigManager.Get(GameConfigKeys.AdminOnlyHtml);
			MalfAIRecieveTheirIntendedObjectiveChance =
				GameConfigManager.Get(GameConfigKeys.MalfAIRecieveTheirIntendedObjectiveChance);
			ServerShutsDownOnRoundEnd = GameConfigManager.Get(GameConfigKeys.ServerShutsDownOnRoundEnd);
			PlayerLimit = GameConfigManager.Get(GameConfigKeys.PlayerLimit);
			LowPopLimit = GameConfigManager.Get(GameConfigKeys.LowPopLimit);
			LowPopCheckTimeAfterRoundStart = GameConfigManager.Get(GameConfigKeys.LowPopCheckTimeAfterRoundStart);
			RebootOnAverageFPSOrLower = GameConfigManager.Get(GameConfigKeys.RebootOnAverageFPSOrLower);
			AccountAPIHost = GameConfigManager.Get(GameConfigKeys.AccountAPIHost);

			Physics.autoSimulation = false;
			Physics2D.simulationMode = SimulationMode2D.Update;
		}

		private void Start()
		{
			UpdateManager.UpdateManager.Add(UpdateMinutes, 60f);
			RpcMessageQueue.Instance.RegisterHandler(RequestHandlerConstants.REQUEST_ROUND_STATUS, CurrentRoundStatusToJson);
			RpcMessageQueue.Instance.RegisterHandler(RequestHandlerConstants.REQUEST_JOIN_UI_STRUCTURE, JoinUIStructureToJson);
		}

		private void OnEnable()
		{
			SceneManager.activeSceneChanged += OnSceneChange;
			UpdateManager.UpdateManager.Add(CallbackType.UPDATE, UpdateMe);
			EventManager.AddHandler(Event.Cleanup, ClientCleanupInbetweenScenes);
			EventManager.AddHandler(Event.CleanupEnd, ClientCleanupEndRoundCleanups);
			EventManager.AddHandler(Event.PostRoundStarted, ClientRoundStartCleanup);
			EventManager.AddHandler(Event.RoundEnded, ClientAndServerEndCleanup);
		}

		private void OnDisable()
		{
			SceneManager.activeSceneChanged -= OnSceneChange;
			UpdateManager.UpdateManager.Remove(CallbackType.UPDATE, UpdateMe);
			UpdateManager.UpdateManager.Remove(CallbackType.PERIODIC_UPDATE, UpdateMinutes);
			EventManager.RemoveHandler(Event.Cleanup, ClientCleanupInbetweenScenes);
			EventManager.RemoveHandler(Event.CleanupEnd, ClientCleanupEndRoundCleanups);
			EventManager.RemoveHandler(Event.PostRoundStarted, ClientRoundStartCleanup);
			EventManager.RemoveHandler(Event.RoundEnded, ClientAndServerEndCleanup);
			Manager3D.Is3D = false;
		}

		/// <summary>
		/// Only call this from the server.
		/// </summary>
		/// <returns></returns>
		private string CurrentRoundStatusToJson()
		{
			return JsonConvert.SerializeObject(CurrentRoundState);
		}

		private void ClientAndServerEndCleanup()
		{
			if (Manager3D.Is3D)
			{
				Manager3D.Is3D = false;
			}
		}

		public void PlayerLoadedIn(NetworkConnectionToClient Player)
		{
			Manager3D.Instance.OrNull()?.PlayerLoadedIn(Player);
		}

		private void UpdateMinutes()
		{
			if (counting == false || CustomNetworkManager.IsServer == false) return;
			RoundTimeInMinutes += 1;
		}

		///<summary>
		/// This is for any space object that needs to be randomly placed in the solar system
		/// (See Asteroid.cs for example of use)
		/// Please make sure matrixMove.State.position != TransformState.HiddenPos when calling this function
		///</summary>
		public void ServerSetSpaceBody(MatrixMove mm)
		{
			PendingSpaceBodies.Enqueue(mm);
		}


		void ProcessSpaceBody(MatrixMove mm)
		{
			minDistanceBetweenSpaceBodies = 200f;

			bool validPos = false;
			int tries = 0;

			while (validPos == false)
			{
				Vector3 proposedPosition = RandomPositionInSolarSystem();
				tries++;
				if (tries > 100)
				{
					break;
				}
				bool failedChecks =
					Vector3.Distance(proposedPosition,
						MatrixManager.MatrixManager.Instance.spaceMatrix.transform.parent.transform.position) <
					minDistanceBetweenSpaceBodies;

				//Make sure it is away from the middle of space matrix


				//Checks whether the other spacebodies are near
				for (int i = 0; i < SpaceBodies.Count; i++)
				{
					if (Vector3.Distance(proposedPosition, SpaceBodies[i].transform.position) <
					    minDistanceBetweenSpaceBodies)
					{
						failedChecks = true;
					}
				}

				if (failedChecks == false)
				{
					validPos = true;
					mm.NetworkedMatrixMove.TargetTransform.position = (proposedPosition);
					SpaceBodies.Add(mm);
				}

			}
		}

		public Vector3 RandomPositionInSolarSystem()
		{
			//TODO This Probably should be calculate it from the middle of the station
			var Position = Vector3.zero;
			while (minimumSolarSystemRadius > Position.magnitude)
			{
				Position = UnityEngine.Random.insideUnitCircle * solarSystemRadius;
			}

			return Position.RoundToInt();
		}

		private void OnSceneChange(Scene oldScene, Scene newScene)
		{
			if (CustomNetworkManager.IsServer && newScene.name != "Lobby")
			{
				PreRoundStart();
			}

			ResetStaticsOnNewRound();
		}

		/// <summary>
		/// Resets client and server side static fields to empty / round start values.
		/// If you have any static pools / caches / fields, add logic here to reset them to ensure they'll be properly
		/// cleared when a new round begins.
		/// </summary>
		public void ResetStaticsOnNewRound()
		{
			//reset pools
			Spawn._ClearPools();
			//clean up inventory system
			ItemSlot.Cleanup();
			//reset matrix init events
			NetworkedMatrix._ClearInitEvents();
		}

		public void SyncTime(string currentTime, int minutes)
		{
			if (string.IsNullOrEmpty(currentTime)) return;

			if (!CustomNetworkManager.IsServer)
			{
				RoundTime = DateTime.ParseExact(currentTime, "O", CultureInfo.InvariantCulture,
					DateTimeStyles.RoundtripKind);
				counting = true;
			}
		}

		public void ResetRoundTime()
		{
			RoundTimeInMinutes = 0;
			RoundTime = new DateTime().AddHours(12);
			counting = true;
			StartCoroutine(NotifyClientsRoundTime());
		}

		IEnumerator NotifyClientsRoundTime()
		{
			yield return WaitFor.EndOfFrame;
			UpdateRoundTimeMessage.Send(RoundTime.ToString("O"), RoundTimeInMinutes);
		}

		private void UpdateMe()
		{
			if (CustomNetworkManager.IsServer == false) return;
			if (PendingSpaceBodies.Count > 0)
			{
				ProcessSpaceBody(PendingSpaceBodies.Dequeue());
			}

			if (waitForStart)
			{
				if (NetworkTime.time >= CountdownEndTime)
				{
					//(Max): Hey shitass
					// If you're wondering why the round state is paused when the countdown ends, it's because of this stupid "feature"
					// It's probably used to save on the performance when no players are online, but can be confusing as fuck if you are working on the prelobby code
					// locally and suddenly cant figure out why stuff like the Join Round button doesn't want to update.
					// This honestly seems useless as shit, because many of the game's processes still continue working through
					// the UpdateManager regardless if there are players on the server or not.
					// My advice? hit F7 and use the admin round start tool to avoid the headaches of this.
					// Don't bother removing it, I know some bugs will unearth somehow from this.
					if (PlayerList.Instance.ReadyPlayers.Count >= MinReadyPlayersForCountdown)
					{
						StartRound();
					}
				}
			}
			else if (counting)
			{
				RoundTime = RoundTime.AddSeconds(Time.deltaTime);
				roundTimer.text = RoundTime.ToString("HH:mm:ss");
			}
		}

		/// <summary>
		/// Calls the start of the preround
		/// </summary>
		public void PreRoundStart()
		{
			if (CustomNetworkManager.IsServer == false) return;

			// Clear up any space bodies
			SpaceBodies.Clear();
			PendingSpaceBodies = new Queue<MatrixMove>();

			CurrentRoundState = RoundState.PreRound;
			EventManager.Broadcast(Event.PreRoundStarted, true);

			// Wait for the PlayerList instance to init before checking player count
			StartCoroutine(WaitToCheckPlayers());
		}

		public void MappedOnSpawnServer(IEnumerable<IServerSpawn> iServerSpawns)
		{
			foreach (var s in iServerSpawns)
			{
				try
				{
					s.OnSpawnServer(SpawnInfo.Mapped(((Component)s).gameObject));
				}
				catch (Exception e)
				{
					Loggy.Error().Format("Exception message on map loading: {0}", Category.Server, e);
				}
			}
		}

		private void SaveRoundID()
		{
			AccessFile.Save("RoundID.txt", RoundID.ToString(), FolderType.Data, true);
		}

		private int LoadRoundID()
		{
			if (AccessFile.Exists("RoundID.txt", true, FolderType.Data, true) == false)
			{
				AccessFile.Save("RoundID.txt", "0", FolderType.Data, true);
				return 0;
			}
			if (int.TryParse(AccessFile.Load("RoundID.txt", FolderType.Data, true), out var roundNumber))
			{
				return roundNumber;
			}
			return -1;
		}

		/// <summary>
		/// Setup the station and then begin the round for the selected game mode
		/// </summary>
		public void StartRound()
		{
			SaveRoundID();
			waitForStart = false;

			// Only do this stuff on the server
			if (CustomNetworkManager.IsServer == false) return;

			//Clear jobs for next round
			if (CrewManifestManager.Instance != null)
			{
				CrewManifestManager.Instance.ServerClearList();
			}

			try
			{
				LogPlayersAntagPref();
			}
			catch (Exception e)
			{
				Loggy.Error("Failed to log Players antagonist preferences" + e.ToString());
			}

			try
			{
				// Game mode specific setup
				GameMode.SetupRound();
			}
			catch (Exception e)
			{
				Loggy.Error("Failed to GameMode.SetupRound(); " + e.ToString());
			}


			// Standard round start setup
			InstanceGameModeData.RoundStartTime = DateTime.UtcNow;
			try
			{
				InstanceGameModeData.PopulateGameModeWeightings(AllowExtendedGameMode); //Since it's always added to even if it's not active, so when you swap to it it knows what's been heavily played and what's not

			}
			catch (Exception e)
			{
				Loggy.Error(e.ToString());
			}
			RoundTime = new DateTime().AddHours(12);
			RoundTimeInMinutes = 0;
			counting = true;
			RespawnCurrentlyAllowed = GameMode.CanRespawn;
			StartCoroutine(WaitToInitEscape());
			WaitToStartGameMode().Forget(e => Logs.Loggy.Error(e.ToString()));

			// Tell all clients that the countdown has finished
			UpdateCountdownMessage.Send(true, 0, CurrentRoundState);
			EventManager.Broadcast(Event.PostRoundStarted, true);
			CleanupUtil.RoundStartCleanup();
		}

		public void ChooseGameMode()
		{
			if (string.IsNullOrEmpty(NextGameMode) || NextGameMode == "Random")
			{
				SetRandomGameMode();
			}
			else if (NextGameMode == "Carousel")
			{
				PickFromCarouselGameMode();
			}
			else if (NextGameMode == "AppleShuffle")
			{
				PickFromAppleShuffleGameMode();
			}
			else
			{
				//Set game mode to the selected game mode
				SetGameMode(NextGameMode);
				//Then reset it to the default game mode set in the config for next round.
				NextGameMode = InitialGameMode;
			}

			DiscordWebhookMessage.Instance.AddWebHookMessageToQueue(DiscordWebhookURLs.DiscordWebhookAdminLogURL,
				$"{GameMode.Name} chosen", "[GameMode]");
		}

		/// <summary>
		/// Used to log how many of each antag preference the players in the ready queue have
		/// </summary>
		private void LogPlayersAntagPref()
		{
			var antagDict = new Dictionary<string, int>();

			foreach (var readyPlayer in PlayerList.Instance.ReadyPlayers)
			{
				if (readyPlayer.RequestedCharacterSettings?.AntagPreferences == null) continue;

				foreach (var antagPreference in readyPlayer.RequestedCharacterSettings.AntagPreferences)
				{
					//Only record enabled antags
					if (antagPreference.Value == false) continue;

					if (antagDict.TryGetValue(antagPreference.Key, out var antagNum))
					{
						antagNum++;
					}
					else
					{
						antagDict.Add(antagPreference.Key, 1);
					}
				}
			}

			var antagString = new StringBuilder();

			antagString.AppendLine($"There are {PlayerList.Instance.ReadyPlayers.Count} ready players");

			var count = PlayerList.Instance.ReadyPlayers.Count;

			foreach (var antag in antagDict)
			{
				antagString.AppendLine(
					$"{antag.Value} players have {antag.Key} enabled, {count - antag.Value} have it disabled");
			}

			DiscordWebhookMessage.Instance.AddWebHookMessageToQueue(DiscordWebhookURLs.DiscordWebhookAdminLogURL,
				antagString.ToString(), "[AntagPreferences]");
		}

		/// <summary>
		/// Calls the end of the round which plays a sound and shows the round report. Server only
		/// </summary>
		public void EndRound(int TriggeredOnID)
		{
			if (TriggeredOnID != GameManager.RoundID)
			{
				return;
			}

			if (CustomNetworkManager.IsServer == false) return;

			if (CurrentRoundState != RoundState.Started &&
			    CurrentRoundState != RoundState.PreRound)
				//PreRound If the round didn't even start at all and because of an error
			{
				if (CurrentRoundState == RoundState.Ended)
				{
					Loggy.Error("Cannot end round, round has already ended!", Category.Round);
				}
				else
				{
					Loggy.Error("Cannot end round, round has not started yet!", Category.Round);
				}

				return;
			}


			CurrentRoundState = RoundState.Ended;
			try
			{
				InstanceGameModeData.PopulateGameModeWeightings(AllowExtendedGameMode); //Since it's always added to even if it's not active, so when you swap to it it knows what's been heavily played and what's not
				var RoundTime = (DateTime.UtcNow - InstanceGameModeData.RoundStartTime).Minutes;
				var GameModeNonInstants = GameModeData.GameModeWeightings.Keys.FirstOrDefault(x => x.Name == GameMode.Name);
				foreach (var gameMode in GameModeData.GameModeWeightings.Keys.ToArray())
				{
					if (GameModeNonInstants == gameMode) continue;
					GameModeData.GameModeWeightings[gameMode] =- Mathf.CeilToInt( RoundTime * 0.1f);
					if (GameModeData.GameModeWeightings[gameMode] < 0)
					{
						GameModeData.GameModeWeightings[gameMode] = 0;
					}
				}



				GameModeData.GameModeWeightings[GameModeNonInstants] +=
					(DateTime.UtcNow - InstanceGameModeData.RoundStartTime).Minutes;

				if (GameModeData.GameModeWeightings[GameModeNonInstants] > 240f)
				{
					GameModeData.GameModeWeightings[GameModeNonInstants] = 240;
				}
			}
			catch (Exception e)
			{
				Loggy.Error(e.ToString());
			}

			try
			{
				GameMode.EndRoundReport();
			}
			catch (Exception e)
			{
				Loggy.Error(e.ToString());
			}

			counting = false;
			try
			{
				if (RoundEndTime > 10)
				{
					VotingManager.Instance.SetupVote(VotingManager.VoteType.NextMap, VotingManager.VotePolicy.MajorityRules,
						Mathf.FloorToInt(RoundEndTime - 1), this.gameObject, null);
				}


				HackingProcessBase.CleanData(); //yeah I know Is hardcoded but There's no static manager for HackingProcessBase And Doing some word stuff to add to event manager doesn't work
			}
			catch (Exception e)
			{
				Loggy.Error(e.ToString());
			}

			try
			{
				EventManager.Broadcast(Event.RoundEnded, true);
			}
			catch (Exception e)
			{
				Loggy.Error(e.ToString());
			}

			StartCoroutine(WaitForRoundRestart());

			_ = SoundManager.PlayNetworked(endOfRoundSounds.GetRandomClip());
			AdminLogsManager.AddNewLog(null, $"Round {RoundID} has ended.", LogCategory.World);
		}

		/// <summary>
		///  Waits for the specified round end time before restarting.
		/// </summary>
		private IEnumerator WaitForRoundRestart()
		{
			Loggy.Error($"Waiting {RoundEndTime} seconds to restart...", Category.Round);
			yield return WaitFor.Seconds(RoundEndTime);
			RoundEndTime = DefaultRoundEndTime;

			RestartRound();
		}

		/// <summary>
		/// Wait for the PlayerList Instance to init before checking
		/// </summary>
		private IEnumerator WaitToCheckPlayers()
		{
			while (PlayerList.Instance == null)
			{
				yield return WaitFor.EndOfFrame;
			}

			// Clear the list of ready players so they have to ready up again
			PlayerList.Instance.ClearReadyPlayers();
			CheckPlayerCount();
		}

		/// <summary>
		/// Checks if there are enough players to start the pre-round countdown
		/// </summary>
		[Server]
		public void CheckPlayerCount()
		{
			if (CustomNetworkManager.IsServer && PlayerList.Instance.ConnectionCount >= MinPlayersForCountdown)
			{
				StartCountdown();
			}
		}

		[Server]
		public void StartCountdown()
		{
			// Calculate when the countdown will end relative to the NetworkTime
			CountdownEndTime = NetworkTime.time + PreRoundTime;
			waitForStart = true;

			string msg = GameManager.Instance.SecretGameMode ? "Secret" : $"{GameManager.Instance.GameMode}";

			string message =
				$"A new round is starting on {ServerData.ServerConfig.ServerName}.\nThe current gamemode is: {msg}\nThe current map is: {SubSceneManager.SubSceneManager.ServerChosenMainStation}\n";

			var playerNumber = PlayerList.Instance.ConnectionCount > PlayerList.LastRoundPlayerCount
				? PlayerList.Instance.ConnectionCount
				: PlayerList.LastRoundPlayerCount;

			if (playerNumber == 1)
			{
				message += "There is 1 player online.\n";
			}
			else
			{
				message += $"There are {playerNumber} players online.\n";
			}

			DiscordWebhookMessage.Instance.AddWebHookMessageToQueue(DiscordWebhookURLs.DiscordWebhookAnnouncementURL,
				message, "");

			DiscordWebhookMessage.Instance.AddWebHookMessageToQueue(DiscordWebhookURLs.DiscordWebhookOOCURL,
				"`A new round countdown has started`", "");

			DiscordWebhookMessage.Instance.AddWebHookMessageToQueue(DiscordWebhookURLs.DiscordWebhookErrorLogURL,
				"```A new round countdown has started```", "");

			UpdateCountdownMessage.Send(waitForStart, PreRoundTime, currentRoundState);
		}

		[Server]
		public bool TrySpawnPlayer(PlayerSpawnRequest spawnRequest)
		{
			//regardless of their chosen occupation, they might spawn as an antag instead.
			//If they do, bypass the normal spawn logic.
			if (Instance.GameMode.TrySpawnAntag(spawnRequest)) return false;

			int slotsTaken = Instance.ServerGetOccupationsCount(spawnRequest.RequestedOccupation.JobType);
			int slotsMax = Instance.GetOccupationMaxCount(spawnRequest.RequestedOccupation.JobType);
			if (slotsTaken >= slotsMax)
			{
				SendClientLogMessage.SendErrorToClient(spawnRequest.Player,
					$"Occupation {spawnRequest.RequestedOccupation.JobType} is full. Cannot spawn you.");
				Loggy.Error($"Occupation {spawnRequest.RequestedOccupation.JobType} is full. Cannot spawn player.");
				return false;
			}

			return PlayerSpawn.NewSpawnCharacterV2(spawnRequest.Player, spawnRequest.RequestedOccupation,
				spawnRequest.CharacterSettings) != null;
		}

		/// <summary>
		/// Gets the occupation counts for only crew job
		/// </summary>
		[Client]
		public int ClientGetOccupationsCount(JobType jobType)
		{
			if (jobType == JobType.NULL ||
			    CrewManifestManager.Instance == null ||
			    CrewManifestManager.Instance.Jobs.Count == 0)
			{
				return 0;
			}

			var count = CrewManifestManager.Instance.GetJobAmount(jobType);

			if (count != 0)
			{
				Loggy.Info($"{jobType} count: {count}", Category.Jobs);
			}

			return count;
		}

		/// <summary>
		/// Gets the total occupation count for all crew jobs
		/// </summary>
		[Client]
		public int ClientGetNanoTrasenCount()
		{
			if (CrewManifestManager.Instance == null || CrewManifestManager.Instance.Jobs.Count == 0)
			{
				return 0;
			}

			int startCount = 0;

			foreach (var job in CrewManifestManager.Instance.Jobs)
			{
				startCount += job.Value;
			}

			return startCount;
		}

		/// <summary>
		/// Gets the occupation counts for any job
		/// </summary>
		[Server]
		public int ServerGetOccupationsCount(JobType jobType)
		{
			int count = 0;

			if (PlayerList.Instance == null)
			{
				return 0;
			}

			var players = PlayerList.Instance.GetAllPlayers();
			if (players.Count == 0)
			{
				return 0;
			}

			for (var i = 0; i < players.Count; i++)
			{
				var player = players[i];
				if (player.Job == jobType)
				{
					count++;
				}
			}

			if (count != 0)
			{
				Loggy.Info($"{jobType} count: {count}", Category.Jobs);
			}

			return count;
		}

		public int GetOccupationMaxCount(JobType jobType)
		{
			return OccupationList.Instance.Get(jobType).Limit;
		}

		// Attempts to request job else assigns random occupation in order of priority
		[Server]
		public Occupation GetRandomFreeOccupation(JobType jobTypeRequest)
		{
			// Try to assign specific job
			if (jobTypeRequest != JobType.NULL)
			{
				var occupation = OccupationList.Instance.Get(jobTypeRequest);

				if (occupation != null)
				{
					if (occupation.Limit > ServerGetOccupationsCount(occupation.JobType) || occupation.Limit == -1)
					{
						return occupation;
					}
				}
			}

			// No job found, get random via priority
			foreach (Occupation occupation in OccupationList.Instance.Occupations.OrderBy(o => o.Priority))
			{
				if (occupation.Limit == -1 || occupation.Limit > ServerGetOccupationsCount(occupation.JobType))
				{
					return occupation;
				}
			}

			return OccupationList.Instance.Get(JobType.ASSISTANT);
		}

		/// <summary>
		/// Immediately restarts the round. Use RoundEnd instead to trigger normal end of round.
		/// Only called on the server.
		/// </summary>
		public void RestartRound()
		{
			if (CustomNetworkManager.IsServer == false)
			{
				Loggy.Error("Cannot restart round, Is not server!", Category.Round);
				return;
			}

			if (CurrentRoundState == RoundState.Restarting)
			{
				Loggy.Error("Cannot restart round, round is already restarting!", Category.Round);
				return;
			}

			CurrentRoundState = RoundState.Restarting;

			RoundID++;
			StartCoroutine(ServerRoundRestart());
		}

		private float GetMemeoryUsagePrecentage()
		{
			return ((Profiler.GetTotalAllocatedMemoryLong() / 1048576) / SystemInfo.systemMemorySize) * 100;
		}

		IEnumerator ServerRoundRestart()
		{
			bool reboot = true;
			try
			{
				string[] args = Environment.GetCommandLineArgs();
				if ((ServerShutsDownOnRoundEnd == false || args.Contains("-NoReboot"))
				    && (ServerAverageFPS >= RebootOnAverageFPSOrLower || GetMemeoryUsagePrecentage() <= 75f) ||
				    args.Contains("-AlwaysReboot") == false)
				{
					reboot = false;
				}
			}
			catch (Exception e)
			{
				Loggy.Error(" Failed to determine if the Server should restart , Restarting " + e.ToString());
				reboot = true;
			}

			if (reboot == false)
			{
				Loggy.Info("Server restarting round now.", Category.Round);
				Chat.AddGameWideSystemMsgToChat("<b>The round is now restarting...</b>");
				// Notify all clients that the round has ended
				EventManager.Broadcast(Event.RoundEnded, true);
				EventManager.Broadcast(Event.SceneUnloading, true);

				try
				{
					CleanupUtil.EndRoundCleanup();
				}
				catch (Exception e)
				{
					Loggy.Error(e.ToString());
				}

				EventManager.Broadcast(Event.CleanupEnd, true);
				yield return WaitFor.Seconds(0.2f);

				try
				{
					CleanupUtil.CleanupInbetweenScenes();
				}
				catch (Exception e)
				{
					Loggy.Error(e.ToString());
				}

				EventManager.Broadcast(Event.Cleanup, true);

				CustomNetworkManager.Instance.ServerChangeScene("OnlineScene");

				StopAllCoroutines();
				yield break;
			}
			else
			{
				Loggy.Error("Server is rebooting now. If you don't have a way to automatically restart the " +
				            "Unitystation process such as systemctl the server won't be able to restart!",
					Category.Round);
				Chat.AddGameWideSystemMsgToChat("<size=72><b>The server is now restarting!</b></size>");
				yield return WaitFor.Seconds(4f);
				Application.Quit();
			}
		}

		public void ClientCleanupInbetweenScenes()
		{
			if (CustomNetworkManager.IsServer == false)
			{
				CleanupUtil.CleanupInbetweenScenes();
			}
		}

		public void ClientCleanupEndRoundCleanups()
		{
			if (CustomNetworkManager.IsServer == false)
			{
				CleanupUtil.EndRoundCleanup();
			}
		}


		public void ClientRoundStartCleanup()
		{
			if (CustomNetworkManager.IsServer == false)
			{
				CleanupUtil.RoundStartCleanup();
			}
		}
	}
}