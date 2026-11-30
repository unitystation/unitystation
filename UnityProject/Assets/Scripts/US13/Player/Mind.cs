using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.Linq;
using Logs;
using Mirror;
using SecureStuff;
using UnityEngine;
using US13.Actions;
using US13.Actions.V2;
using US13.Core.Admin.Logs;
using US13.Core.Chat;
using US13.Core.Lifecycle;
using US13.HealthV2.Living;
using US13.Items.PDA;
using US13.Managers;
using US13.Managers.NetworkManagement;
using US13.Managers.UpdateManager;
using US13.Messages.Client.Admin;
using US13.Messages.Server;
using US13.Messages.Server.LocalGuiMessages;
using US13.Objects.Medical;
using US13.ScriptableObjects.Audio;
using US13.Systems.Antagonists;
using US13.Systems.Antagonists.Antags;
using US13.Systems.Antagonists.Antags.BloodBrothers;
using US13.Systems.Lobby;
using US13.Systems.Occupations;
using US13.Systems.Spells;
using US13.UI.Systems;
using US13.UI.Systems.AdminTools;
using US13.UI.Systems.Lobby;
using Util;
using Util.Independent.FluentRichText;

namespace US13.Player
{
	/// <summary>
	/// IC character information (job role, antag info, real name, etc). A body and their ghost link to the same mind
	/// SERVER SIDE VALID ONLY, is not sync'd
	/// </summary>
	public class Mind : NetworkBehaviour
	{
		[SyncVar(hook = nameof(SyncActiveOn))] private uint IDActivelyControlling;

		[SyncVar] public bool isGhosting;

		public bool IsGhosting
		{
			get
			{
				if (isOwned || isServer)
				{
					return isGhosting;
				}
				else
				{
					return AllClientsObservableMind.IsGhosting;
				}
			}
			set
			{
				isGhosting = value;
				AllClientsObservableMind.IsGhosting = value;
			}

		}

		[SyncVar(hook = nameof(SyncPossessing))]
		private uint _idPossessing;

		public uint IDPoessing => _idPossessing;

		//TODO ondatesiss

		//Antag
		[SyncVar(hook = nameof(SyncIsAntag))] private bool NetworkedisAntag;

		[SyncVar] private bool nonImportantMind = false;


		public uint MindID = 0;

		/// <summary>
		/// True if this minds belong to an NPC
		/// </summary>
		public bool NonImportantMind
		{
			get
			{
				if (isOwned || isServer)
				{
					return nonImportantMind;
				}
				else
				{
					return AllClientsObservableMind.NonImportantMind;
				}
			}
			set
			{
				nonImportantMind = value;
				AllClientsObservableMind.NonImportantMind = value;
			}
		}

		//Type of Antagonist
		[field: SyncVar] public JobType NetworkedAntagJob { get; private set; }

		public GameObject CurrentlyControllingObject
		{
			set
			{
				var net = value.NetId();
				AllClientsObservableMind.IDActivelyControlling = net;
				IDActivelyControlling = net;
			}
			get
			{
				if (isOwned || isServer)
				{
					if (IDActivelyControlling is NetId.Invalid or NetId.Empty) return this.gameObject;
					if (CustomNetworkManager.Spawned.ContainsKey(IDActivelyControlling) == false) return this.gameObject;
					var Possessing = CustomNetworkManager.Spawned[IDActivelyControlling];

					var Possessable = Possessing.GetComponentOrBodyPartBehavior<IPlayerPossessable>();
					if (Possessable != null)
					{
						return 	Possessable.ControllingObject;
					}
					else
					{
						return 	Possessing.gameObject;
					}
				}
				else
				{
					return AllClientsObservableMind.ControllingObject;
				}
			}
		}

		public GameObject PossessingObject
		{
			get
			{
				var Spawned = SweetExtensions.GetSpawned();
				if (Spawned.TryGetValue(_idPossessing, out var returning))
				{
					if (returning != null && returning.gameObject)
					{
						return returning.gameObject;
					}
					Loggy.Warning($"Mind ({gameObject.name}) attempted to retrieve a null gameobject from {_idPossessing}");
					return null;
				}

				return null;
			}
		}

		public IPlayerPossessable PlayerPossessable
		{
			get
			{
				return PossessingObject.OrNull()?.GetComponentOrBodyPartBehavior<IPlayerPossessable>();
				//TODO Looking to optimising some time
			}
		}

		private AllClientsObservableMind allClientsObservableMind;

		private AllClientsObservableMind AllClientsObservableMind
		{

			get
			{
				if (allClientsObservableMind == null)
				{
					allClientsObservableMind = this.GetComponent<AllClientsObservableMind>();
				}

				return allClientsObservableMind;
			}

		}

		public Occupation occupation;

		public PlayerScript ghost { private set; get; }
		public PlayerScript Body => GetDeepestBody()?.GetComponent<PlayerScript>();
		private SpawnedAntag antagContainer = null;

		public SpawnedAntag AntagPublic => antagContainer;
		public bool IsAntag => CustomNetworkManager.IsServer ? antagContainer.Antagonist != null : NetworkedisAntag;

		public bool DenyCloning;
		public int bodyMobID;
		public FloorSounds StepSound; //Why is this on the mind!!!, Should be on the body
		public FloorSounds SecondaryStepSound;

		private string pdaUplinkCode = "";

		// Current way to check if it's not actually a ghost but a spectator, should set this not have it be the below.

		public PlayerInfo ControlledBy;

		/// <summary>A player is supplying input to this body, rather than ghosting or controlling another body.</summary>
		public bool IsActivelyControlling(GameObject body) => body != null && ControlledBy != null &&
			!IsGhosting && CurrentlyControllingObject == body;


		[SyncVar] public CharacterSheet CurrentCharacterSettings;

		public PlayerScript CurrentPlayScript => IsGhosting ? ghost : Body;

		public bool IsSpectator => PossessingObject == null;

		public bool ghostLocked;

		private ObservableCollection<Spell> spells = new ObservableCollection<Spell>();
		public ObservableCollection<Spell> Spells => spells;

		public ActionManager PlayerButtonedActions;

		/// <summary>
		/// General purpose properties storage for misc stuff like job-specific flags
		/// </summary>
		private Dictionary<string, object> properties = new Dictionary<string, object>();

		public bool IsMute
		{
			get
			{
				if (IsMiming) return true;
				var Health = GetDeepestBody().GetComponent<LivingHealthMasterBase>();
				//TODO Problem here what about if you're in an Mech, you should be able to speak but Mech Doesn't have voice?

				if (Health != null)
				{
					return Health.IsMute;
				}

				return IsMiming;
			}
		}

		public float SpeechCharacterLimit
		{
			get
			{
				var health = GetDeepestBody().GetComponent<LivingHealthMasterBase>();
				return health != null ? health.SpeakCharacterLimit : 1600f;
			}
		}


		public bool IsMiming
		{
			get => GetPropertyOrDefault("vowOfSilence", false);
			set => SetProperty("vowOfSilence", value);
		}
		public GhostMove Move;

		// use Create to create a mind.
		public void Awake()
		{
			antagContainer = GetComponent<SpawnedAntag>();
			Move = GetComponent<GhostMove>();
			// add spell to the UI bar as soon as they're added to the spell list
			spells.CollectionChanged += (sender, e) =>
			{
				if (e == null)
				{
					return;
				}

				if (e.NewItems != null)
				{
					foreach (Spell x in e.NewItems)
					{
						UIActionManager.ToggleServer(this.gameObject, x, true);
					}
				}

				if (e.OldItems != null)
				{
					foreach (Spell y in e.OldItems)
					{
						UIActionManager.ToggleServer(this.gameObject, y, false);
					}
				}
			};
		}

		public void Start()
		{
			if (NonImportantMind)
			{
				UpdateManager.Add(CheckNonImportantMind, 30f);
			}
			MindID = MindManager.Instance.MindID;
			MindManager.Instance.minds[MindID] = this;
			MindManager.Instance.MindID++;
		}

		public void OnDestroy()
		{
			if (NonImportantMind)
			{
				UpdateManager.Remove(CallbackType.PERIODIC_UPDATE, CheckNonImportantMind);
			}
			MindManager.Instance?.minds?.Remove(MindID);
		}


		[Command]
		public void CmdRequestPossess(uint ID)
		{
			if (AdminCommandsManager.HasPermission(this.connectionToClient, out var _, TAG.ADMIN_POSSESS_BODY))
			{
				SetPossessingObject(CustomNetworkManager.Spawned[ID].gameObject);
			}
		}


		public void CheckNonImportantMind()
		{
			var Deepestbody = GetDeepestBody();
			if (Deepestbody.gameObject == this.gameObject && ControlledBy == null)
			{
				_ = Despawn.ServerSingle(this.gameObject);
			}
		}

		public void ApplyOccupation(Occupation requestedOccupation)
		{
			if (requestedOccupation == null) return;
			this.occupation = requestedOccupation;
			foreach (var spellData in occupation.Spells)
			{
				var spellScript = spellData.AddToPlayer(this);
				Spells.Add(spellScript);
			}

			foreach (var pair in occupation.CustomProperties)
			{
				SetProperty(pair.Key, pair.Value);
			}

			if (occupation.JobType == JobType.AI)
			{
				SetPermanentName(CurrentCharacterSettings.AiName ?? "H.A.L.E");
			}


		}


		public bool IsRelatedToObject(GameObject Object)
		{
			if (Object == null) return false;
			if (this.gameObject == Object)
			{
				return true;
			}

			if (this.PossessingObject == Object)
			{
				return true;
			}

			if (PlayerPossessable != null && PlayerPossessable.IsRelatedToObject(Object))
			{
				return true;
			}

			return false;
		}

		/// <summary>
		/// Sets the IC name for this player and refreshes the visible name. Name will be kept if respawned.
		/// </summary>
		/// <param name="newName">The new name to give to the player.</param>
		public void SetPermanentName(string newName)
		{
			if (CurrentCharacterSettings != null)
			{
				CurrentCharacterSettings.Name = newName;
			}
			else
			{
				CurrentCharacterSettings = CharacterSheet.GenerateRandomCharacter();
				CurrentCharacterSettings.PlayerPronoun = PlayerPronoun.They_them;
				CurrentCharacterSettings.Species = ""; //(Max): This will cause some issues. Too bad!
				CurrentCharacterSettings.Name = newName;
			}

			this.name = newName;
		}

		public void UpdateAntagButtons(bool oldState, bool newState)
		{
			if (newState) PlayerButtonedActions?.RegisterNewAction(antagonistObjectivesButton.ButtonData, antagonistObjectivesButton.ToTrigger.Invoke);
			else PlayerButtonedActions?.UnregisterAction(antagonistObjectivesButton.ButtonData);
		}

		public void SyncIsAntag(bool oldState, bool newState)
		{
			NetworkedisAntag = newState;
			UpdateAntagButtons(oldState, newState);
		}

		/// <summary>
		/// Make this mind a specific spawned antag
		/// </summary>
		public SpawnedAntag InitAntag(Antagonist antagonist, IEnumerable<Objective> objectives)
		{
			antagContainer.Init(antagonist, this, objectives);
			SyncIsAntag(NetworkedisAntag, antagonist != null);
			NetworkedAntagJob = antagonist.AntagJobType;
			return antagContainer;
		}


		public void SetPossessingObject(GameObject obj)
		{
			Ghost();
			var InPossessing = obj.OrNull()?.GetComponentOrBodyPartBehavior<IPlayerPossessable>();
			List<NetworkIdentity> gaining = new List<NetworkIdentity>();
			if (InPossessing != null)
			{
				InPossessing.GetRelatedBodies(gaining);
			}
			else if (obj != null)
			{
				gaining.Add(obj.NetWorkIdentity());
			}

			List<NetworkIdentity> losing = new List<NetworkIdentity>();
			if (PlayerPossessable != null)
			{
				PlayerPossessable.GetRelatedBodies(losing);
			}
			else if (PossessingObject != null)
			{
				losing.Add(PossessingObject.NetWorkIdentity());
			}

			HandleOwnershipChangeMulti(losing, gaining);

			var intID = this.netId;
			if (obj != null)
			{
				intID = obj.NetId();
			}

			SyncPossessing(_idPossessing, intID);
			AdminLogsManager.AddNewLog(gameObject, $" has possesed ", obj, LogCategory.Ghost);
		}

		public void InternalSetControllingObject(GameObject obj)
		{
			if (obj == this.gameObject)
			{
				IsGhosting = true;
			}
			else
			{
				IsGhosting = false;
			}

			if (PlayerPossessable != null)
			{
				PlayerPossessable.InternalOnPlayerLeave(this);
			}

			SyncActiveOn(IDActivelyControlling, obj.NetId());


			if (ControlledBy != null)
			{
				if (PlayerPossessable != null)
				{
					ControlledBy.GameObject = PlayerPossessable.GetDeepestBody().gameObject; //TODO Better system
				}
				else
				{
					ControlledBy.GameObject = PossessingObject; //TODO Better system
				}
			}
		}

		public void AddObjectiveToAntag(Objective objectiveToAdd)
		{
			//TODO : Notify the player that a new objective has been added automatically.
			var list = new List<Objective>();
			antagContainer.Objectives.CopyTo<Objective>(list);
			list.Add(objectiveToAdd);
			antagContainer.Objectives = list;
		}

		/// <summary>
		/// Remove the antag status from this mind
		/// </summary>
		public void RemoveAntag()
		{
			antagContainer.Clear();
			SyncIsAntag(NetworkedisAntag, antagContainer.Antagonist != null);
			NetworkedAntagJob = JobType.NULL;
		}

		public GameObject GetCurrentMob()
		{
			return GetDeepestBody().gameObject;
		}

		public void SetGhost(PlayerScript newGhost)
		{
			ghost = newGhost;
		}


		[Command]
		public void CmdAGhost()
		{
			if (AdminCommandsManager.HasPermission(connectionToClient, out _, TAG.ADMIN_AGHOST))
			{
				if (IsGhosting)
				{
					StopGhosting();
				}
				else
				{
					Ghost();
				}
			}
		}

		[Command]
		public void CmdForceAGhost()
		{
			if (AdminCommandsManager.HasPermission(connectionToClient, out _, TAG.ADMIN_AGHOST))
			{
				if (IsGhosting == false) Ghost();
			}
		}

		public void Ghost()
		{
			var Body = GetDeepestBody();
			if (CurrentPlayScript != null)
			{
				CurrentPlayScript.OnBodyUnControlledByPlayer?.Invoke();
			}
			Move.ForcePositionClient(Body.gameObject.AssumedWorldPosServer(), Smooth: false);
			IsGhosting = true;
			InternalSetControllingObject(GetDeepestBody().gameObject);
		}

		/// <summary>
		/// Spawn the ghost for this player and tell the client to switch input / camera to it
		/// </summary>
		[Command]
		public void CmdSpawnPlayerGhost()
		{
			ServerSpawnPlayerGhost();
		}

		[Server]
		public void ServerSpawnPlayerGhost(bool skipCheck = false)
		{
			//Only force to ghost if the mind belongs in to that body
			if (skipCheck)
			{
				Ghost();
				return;
			}

			var deepest = GetDeepestBody();

			var deepestPlayer = deepest.GetComponent<PlayerScript>();

			var livingHealth = deepest.GetComponent<LivingHealthMasterBase>();

			if (livingHealth != null)
			{
				if (deepest.GetComponent<LivingHealthMasterBase>().IsDead && deepestPlayer.IsGhost == false)
				{
					Ghost();
				}
			}
			else
			{
				Ghost();
			}
		}

		/// <summary>
		/// Asks the server to let the client rejoin into a logged off character.
		/// </summary>
		///
		[Command]
		public void CmdGhostCheck() // specific check for if you want value returned
		{
			GhostEnterBody();
		}

		//TODO
		//Right clicking when just a Brain Causing errors

		[Server]
		public void GhostEnterBody()
		{
			if (IsSpectator) return;

			if (ghostLocked) return;

			StopGhosting();

			if (IsGhosting) Chat.AddExamineMsgFromServer(gameObject, "You have no body!".Color(Color.red));
		}

		public void StopGhosting()
		{
			IsGhosting = false;
			if (GetDeepestBody().netId == this.netId)
			{
				IsGhosting = true; //Basically is not able to possess anything
				return;
			}

			InternalSetControllingObject(PossessingObject.gameObject);
		}

		private void SyncActiveOn(uint oldID, uint newID)
		{


			AllClientsObservableMind.IDActivelyControlling = newID;
			IDActivelyControlling = newID;
			if (isOwned)
			{
				PlayerManager.SetMind(this);
			}

			HandleActiveOnChange(oldID, newID);
			if (isServer == false)
			{
				UIManager.Display.DetermineUI();
			}
		}

		private void SyncPossessing(uint oldID, uint newID)
		{
			_idPossessing = newID;
			HandlePossessingChange(oldID, newID);
			//This is to handle The game object being spawned in and data being provided before Owner message
			//s sent owner, This means the game object it's told it's in charge of is not actually in charge of Until later on in that frame is Dumb,
			//Plus this handles server player funnies with the same thing Just stretched over another frame so that's why it's 2
		}

		private void HandlePossessingChange(uint oldID, uint newID)
		{
			var spawned = CustomNetworkManager.IsServer ? NetworkServer.spawned : NetworkClient.spawned;

			if (spawned.ContainsKey(oldID))
			{
				var oldPossessable = spawned[oldID].GetComponentOrBodyPartBehavior<IPlayerPossessable>();
				oldPossessable?.InternalOnLosePossess(this);
			}

			if (spawned.ContainsKey(newID))
			{
				var Possessable = spawned[newID].GetComponentOrBodyPartBehavior<IPlayerPossessable>();
				Possessable?.InternalOnPossessPlayer(this, null);
			}
		}


		private void HandleActiveOnChange(uint oldID, uint newID)
		{
			var spawned = CustomNetworkManager.IsServer ? NetworkServer.spawned : NetworkClient.spawned;
			if ((oldID is NetId.Invalid or NetId.Empty) == false )
			{
				if (spawned.ContainsKey(oldID))
				{
					var possessableOld = spawned[oldID].GetComponentOrBodyPartBehavior<IPlayerPossessable>();
					if (possessableOld != null)
					{
						possessableOld.InternalOnPlayerLeave(this);
					}
				};
			}

			if (spawned.ContainsKey(newID) == false) return;

			if (ControlledBy != null) //TODO Remove
			{
				ControlledBy.GameObject = spawned[newID].gameObject;
			}

			var possessable = spawned[newID].GetComponentOrBodyPartBehavior<IPlayerPossessable>();

			if (possessable != null)
			{
				possessable.InternalOnControlPlayer(this, isServer);
			}
		}

		public void AccountLeavingMind(PlayerInfo account)
		{
			ControlAndLoseControlMessage.Send(account.GameObject, null, gameObject);
			account.SetMind(null);
			// Remove account from being observer of ghost and stuff
			var relatedBodies = GetRelatedBodies();
			foreach (var body in relatedBodies)
			{
				PlayerSpawn.TransferOwnershipFromToConnection(account, body, null);
			}


		}

		public void AccountEnteringMind(PlayerInfo account)
		{
			account.SetMind(this);

			var RelatedBodies = GetRelatedBodies();
			foreach (var Body in RelatedBodies)
			{
				PlayerSpawn.TransferOwnershipFromToConnection(ControlledBy, null, Body);
			}


			if (ControlledBy?.Connection is LocalConnectionToClient) //Server host  client
			{
				PlayerManager.SetMind(this);
			}

			UpdateMind.SendTo(ControlledBy?.Connection, this);

			if (PlayerPossessable != null)
			{
				PlayerPossessable.PlayerRejoin();
			}
			SyncPossessing(_idPossessing, _idPossessing);
			SyncActiveOn(IDActivelyControlling, IDActivelyControlling);

			if (isServer)
			{
				SpawnBannerMessage.Send(
					this.gameObject,
					occupation.DisplayName,
					occupation.SpawnSound.AssetAddress,
					occupation.TextColor,
					occupation.BackgroundColor,
					occupation.PlaySound);
			}
		}

		public void ReLog()
		{
			if (ControlledBy?.Connection == null)
			{
				Loggy.Error("oh god!, Somehow there's no connection to client when ReLog Code has Been called");
				return;
			}

			PlayerSpawn.TransferAccountToSpawnedMind(ControlledBy, this);
		}

		public void HandleOwnershipChangeMulti(List<NetworkIdentity> Losing, List<NetworkIdentity> Gaining)
		{
			if (ControlledBy == null) return;
			foreach (var Lost in Losing)
			{
				PlayerSpawn.TransferOwnershipFromToConnection(ControlledBy, Lost, null);

				var playerPositionable = Lost.GetComponentOrBodyPartBehavior<IPlayerPossessable>();
				if (playerPositionable != null)
				{
					playerPositionable.InternalOnLosePossess(this);
				}
			}

			foreach (var gained in Gaining)
			{
				PlayerSpawn.TransferOwnershipFromToConnection(ControlledBy, null, gained);
			}
		}


		//Gets all Bodies that are related to this mind,  Mind-> Brain-> Body
		public List<NetworkIdentity> GetRelatedBodies()
		{
			var returnList = new List<NetworkIdentity>
			{
				this.netIdentity
			};

			if (PlayerPossessable != null)
			{
				PlayerPossessable.GetRelatedBodies(returnList);
			}
			else
			{
				if (PossessingObject != null)
				{
					returnList.Add(PossessingObject.NetWorkIdentity());
				}
			}

			return returnList;
		}

		public NetworkIdentity GetDeepestPhysicalBody()
		{
			if (PlayerPossessable != null)
			{
				return PlayerPossessable.GetDeepestBody();
			}
			else
			{
				if (PossessingObject != null)
				{
					return PossessingObject.NetWorkIdentity();
				}
			}

			return this.netIdentity;
		}


		public NetworkIdentity GetDeepestBody()
		{
			if (IsGhosting)
			{
				return this.netIdentity;
			}

			return GetDeepestPhysicalBody();
		}


		/// <summary>
		/// Get the cloneable status of the player's mind, relative to the passed mob ID.
		/// </summary>
		public CloneableStatus GetCloneableStatus(int recordMobID)
		{
			if (bodyMobID != recordMobID)
			{
				// an old record might still exist even after several body swaps
				return CloneableStatus.OldRecord;
			}

			if (DenyCloning)
			{
				return CloneableStatus.DenyingCloning;
			}

			var currentMob = GetCurrentMob();
			if (IsGhosting == false)
			{
				var livingHealthBehaviour = currentMob.GetComponent<LivingHealthMasterBase>();
				if (livingHealthBehaviour.IsDead == false)
				{
					return CloneableStatus.StillAlive;
				}
			}

			if (IsOnline() == false)
			{
				return CloneableStatus.Offline;
			}

			return CloneableStatus.Cloneable;
		}

		public bool IsOnline()
		{
			NetworkConnection connection = GetCurrentMob().GetComponent<NetworkIdentity>().connectionToClient;
			return PlayerList.Instance.Has(connection);
		}

		[System.Serializable]
		private struct ActionTriggerPair
		{
			public ActionButtonData ButtonData;
			public SerializedAction ToTrigger;
		}

		[SerializeField] private ActionTriggerPair antagonistObjectivesButton; //Antagonist show objectives button

		/// <summary>
		/// Show the player their current objectives if they have any
		/// </summary>
		public void ShowObjectives(Vector2 worldMousePosition)
		{
			if (IsAntag == false) return;
			var playerMob = GetCurrentMob();

			//Send Objectives
			Chat.AddExamineMsgFromServer(playerMob, antagContainer.GetObjectivesForPlayer());

			if (CodeWordManager.Instance.CodeWordRoles.Contains(NetworkedAntagJob) == true)
			{
				string codeWordsString = "Code Words:";
				for (int i = 0; i < CodeWordManager.WORD_COUNT; i++)
				{
					codeWordsString += $"\n-{CodeWordManager.Instance.Words[i]}";
				}

				codeWordsString += "\n\nResponses:";
				for (int i = 0; i < CodeWordManager.WORD_COUNT; i++)
				{
					codeWordsString += $"\n-{CodeWordManager.Instance.Responses[i]}";
				}

				Chat.AddExamineMsgFromServer(playerMob, codeWordsString);
			}

			if (playerMob.TryGetComponent<PlayerScript>(out var body) == false) return;

			if (CodeWordManager.Instance.CodeWordRoles.Contains(NetworkedAntagJob) == true || antagContainer.Antagonist is BloodBrother == true)
			{
				if (body.OrNull()?.DynamicItemStorage == null) return;
				var playerInventory = body.DynamicItemStorage.GetItemSlots();
				foreach (var item in playerInventory)
				{
					if (item.IsEmpty) continue;
					if (item.ItemObject.TryGetComponent<PDALogic>(out var PDA) == false) continue;
					if (PDA.ItemUplink.IsUplinkCapable == false) continue;

					//Send Uplink code
					Chat.AddExamineMsgFromServer(playerMob, $"PDA uplink code retrieved: {PDA.ItemUplink.UplinkUnlockCode}");
					pdaUplinkCode = PDA.ItemUplink.UplinkUnlockCode;
					//TODO Store same place as objectives it's Dumb being here,
					//Means you can View the code of Any PDA If you're an antagonist
				}
			}
		}

		public string GetObjectives()
		{
			var objectives = "";
			if (IsAntag == false) return "";
			var playerMob = GetCurrentMob();

			//Send Objectives
			objectives += antagContainer.GetObjectivesForPlayer();

			if (playerMob.TryGetComponent<PlayerScript>(out var body) == false) return "";
			if (antagContainer.Antagonist.AntagJobType == JobType.TRAITOR || antagContainer.Antagonist.AntagJobType == JobType.SYNDICATE || antagContainer.Antagonist is BloodBrother)
			{
				string codeWordsString = "\nCode Words:";
				for (int i = 0; i < CodeWordManager.WORD_COUNT; i++)
				{
					codeWordsString += $"\n-{CodeWordManager.Instance.Words[i]}";
				}

				codeWordsString += "\nResponses:";
				for (int i = 0; i < CodeWordManager.WORD_COUNT; i++)
				{
					codeWordsString += $"\n-{CodeWordManager.Instance.Responses[i]}";
				}

				objectives += codeWordsString;

				objectives += $"\nPDA uplink code retrieved:{pdaUplinkCode}";
			}
			return objectives;
		}

		/// <summary>
		/// Simply returns what antag the player is, if any
		/// </summary>
		public SpawnedAntag GetAntag()
		{
			return antagContainer;
		}

		/// <summary>
		/// Returns true if the given mind is of the given Antagonist type.
		/// </summary>
		/// <typeparam name="T">The type of antagonist to check against</typeparam>
		public bool IsOfAntag<T>()
		{
			if (IsAntag == false) return false;

			return antagContainer.Antagonist is T;
		}

		public void AddSpell(Spell spell)
		{
			if (spells.Contains(spell))
			{
				return;
			}

			spells.Add(spell);
		}

		public void RemoveSpell(Spell spell)
		{
			if (spells.Contains(spell))
			{
				spells.Remove(spell);
			}
		}

		public Spell GetSpellInstance(SpellData spellData)
		{
			foreach (Spell spell in Spells)
			{
				if (spell.SpellData == spellData)
				{
					return spell;
				}
			}

			return default;
		}

		public bool HasSpell(SpellData spellData)
		{
			return GetSpellInstance(spellData) != null;
		}

		public void SetProperty(string key, object value)
		{
			if (properties.ContainsKey(key))
			{
				properties[key] = value;
			}
			else
			{
				properties.Add(key, value);
			}
		}

		public T GetPropertyOrDefault<T>(string key, T defaultValue)
		{
			return properties.GetOrDefault(key, defaultValue) is T typedProperty ? typedProperty : defaultValue;
		}

		public AdminMindEntryData GetAdminMindEntryData()
		{
			return new AdminMindEntryData()
			{
				MindUID =  MindID,
				IsAntag = IsAntag,
				ControlledByID = ControlledBy?.AccountId,
				nonImportantMind = nonImportantMind,
				PossessingObject = PossessingObject.NetId(),
				occupationName = occupation?.name,
				CurrentCharacterSettings = CurrentCharacterSettings
			};

		}
	}
}
