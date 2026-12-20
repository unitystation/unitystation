using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Linq;
using Logs;
using Mirror;
using NaughtyAttributes;
using UnityEngine;
using US13.Core.Attributes;
using US13.Core.Chat;
using US13.Core.GameGizmos;
using US13.Core.Transform;
using US13.Managers;
using US13.Managers.MatrixManager;
using US13.Managers.UpdateManager;
using US13.Objects.Consoles;
using US13.Player;
using US13.Tilemaps.Behaviours.Layers;
using US13.Tilemaps.Behaviours.Objects;
using Util;

namespace US13.Shuttles
{
	/// <summary>
	/// Behavior which allows an entire matrix to move and rotate (and be synced over the network).
	/// This behavior must go on a gameobject that is the parent of the gameobject that has the actual Matrix component.
	/// </summary>
	public class NetworkedMatrixMove : NetworkBehaviour
	{
		// Movement implementations are selected in the Inspector. Keep settings and SyncVars here
		// so existing prefabs and network state retain their serialized layout.
		[SerializeReference] [SelectImplementation(typeof(IMatrixMovementConnections))]
		private IMatrixMovementConnections connections = new MatrixMovementConnections();

		public IMatrixMovementConnections Connections => connections ??= new MatrixMovementConnections();

		[SerializeReference] [SelectImplementation(typeof(IMatrixMovementPropulsion))]
		private IMatrixMovementPropulsion propulsion = new MatrixMovementPropulsion();

		public IMatrixMovementPropulsion Propulsion => propulsion ??= new MatrixMovementPropulsion();

		[SerializeReference] [SelectImplementation(typeof(IMatrixMovementAutopilot))]
		private IMatrixMovementAutopilot autopilot = new MatrixMovementAutopilot();

		public IMatrixMovementAutopilot Autopilot => autopilot ??= new MatrixMovementAutopilot();

		[SerializeReference] [SelectImplementation(typeof(IMatrixMovementCollisionSafety))]
		private IMatrixMovementCollisionSafety collisionSafety = new MatrixMovementCollisionSafety();

		public IMatrixMovementCollisionSafety CollisionSafety =>
			collisionSafety ??= new MatrixMovementCollisionSafety();

		[SerializeReference] [SelectImplementation(typeof(IMatrixMovementDynamics))]
		private IMatrixMovementDynamics dynamics = new MatrixMovementDynamics();

		public IMatrixMovementDynamics Dynamics => dynamics ??= new MatrixMovementDynamics();

		[SyncVar(hook = nameof(SynchronisePosition))]
		public Vector3 SynchronisedPosition;

		[SyncVar(hook = nameof(SynchroniseRotation))]
		public Vector3 SynchronisedRotation;

		[SyncVar(hook = nameof(SynchroniseSpin))]
		public float SynchronisedSpin;

		[SyncVar(hook = nameof(SynchroniseMass))]
		public float SynchronisedMass;

		[SyncVar(hook = nameof(SynchroniseVelocity))]
		public Vector3 SynchronisedVelocity;

		[SyncVar(hook = nameof(SynchronisePivotPoint))]
		public Vector3 SynchronisedPivotPoint;

		public Transform TargetTransform;


		//TODO Look at Commented out code <<<<<8

		//TODO 90► snap updates For layer and rotatable
		//TODO  fuelGauge??

		//---------------- Not so important -------------------

		//TODO Cable placement can't handle moving matrices


		public List<Thruster>         ConnectedThrusters         = new();
		public List<ShuttleConnector> ConnectedShuttleConnectors = new();


		public bool HasConnectedShuttle => ConnectedShuttleConnectors.Any(x => x.ConnectedToConnector != null);

		public bool Safety;


		[Range(0.0f, 5f)] public float Drag       = 0.001f;
		[Range(0.0f, 5f)] public float DragTorque = 0.05f;

		[Range(0.0f, 1f)] public float TileAlignmentSpeed = 0.5f;

		[Range(0.0f, 5f)] public float LowSpeedDrag = 0.3f;


		public float LowSpeedDragThreshold = 1f;

		public float HighSpeedDrag = 0.03f;

		public float HighSpeedDragMinimumThreshold = 65f;

		public float HighSpeedDrag100Threshold = 80f;

		[Range(0.0f, 1f)] public float SpinneyTurnVelocityBent = 0.75f;


		public bool IsNotPilotable = true;

		public Vector3 ForwardsDirection
		{
			get
			{
				Vector3 ForwardsVictor = Vector3.zero;
				if (ShuttleConsuls.Count == 0)
				{
					ForwardsVictor = TargetTransform.localToWorldMatrix.MultiplyVector(Vector3.up);
				}
				else
				{
					OrientationEnum Direction       = ShuttleConsuls[0].Rotatable.CurrentDirection.ToOpposite();
					Vector3         VectorDirection = Direction.ToLocalVector3();
					ForwardsVictor = TargetTransform.localToWorldMatrix.MultiplyVector(VectorDirection);
				}


				return ForwardsVictor;
			}
		}

		public float Mass
		{
			get
			{
				if (!isServer)
				{
					return SynchronisedMass;
				}

				lock (MetaTileMap.MassAndCentreLock)
				{
					return MetaTileMap.Mass;
				}
			}
		}

		public float SpinneyThreshold = 20f;

		public Vector3 CentreOfMass
		{
			get
			{
				lock (MetaTileMap.MassAndCentreLock)
				{
					return MetaTileMap.LocalCentreOfMass;
				}
			}
		}

		public float MoveCoolDown;
		public float DragSpinneyCoolDown;

		public bool ApplyDrag => !SpinneyMode || DragSpinneyCoolDown == 0;

		private bool SecretSpinneyMode;

		public bool Handbrake;

		public bool SpinneyMode
		{
			get
			{
				bool NewSpinney = WorldCurrentVelocity.magnitude >= SpinneyThreshold;

				if (NewSpinney != SecretSpinneyMode)
				{
					SecretSpinneyMode = NewSpinney;
					if (!NewSpinney)
					{
						TheReusingSet.Clear();
						TheReusingSetVisited.Clear();
						HashSet<NetworkedMatrixMove> Matrixes =
							GetAllNetworkedMatrixMove(TheReusingSet, true, this, TheReusingSetVisited);
						foreach (NetworkedMatrixMove move in Matrixes)
						{
							move.InternalSetThrusterStrength(Thruster.ThrusterDirectionClassification.Right, 0);
							move.InternalSetThrusterStrength(Thruster.ThrusterDirectionClassification.Left, 0);
						}
					}
				}

				return NewSpinney;
			}
		}

		public Vector3 WorldCurrentVelocity;

		public float RCSDragMovement   = 0.4f;
		public float AIRCSDragMovement = 0.1f;
		public float HandbrakeDrag     = -0.5f;
		public float CurrentTorque;

		public Vector3 currentLocalPivot;

		public Stopwatch ElapsedTimeSinceLastUpdate = new();

		public ObjectLayer ObjectLayer;

		public MetaTileMap MetaTileMap;

		public SpriteDataSO X;

		public GameGizmoSprite GameGizmoSprite;
		public GameGizmoSprite AIGameGizmoSprite;

		public bool Debug;

		public float rotationSpeed = 30f; //TODO Range depending on mass of shuttle? Adjust the rotation speed as needed

		public float ShuttleNonSpinneyModeRounding = 30f;

		//NOTE This is not in respect to the Orientation of the Front of the shuttle or the direction of the Shuttle consul, Just to do with the rotation of target transform
		public OrientationEnum CurrentOrientation => TargetTransform.eulerAngles.z.Angle360ToOrientationEnum();

		[SerializeField] private OrientationEnum targetOrientation = OrientationEnum.Default;

		private float lastThrusterStrength;

		//NOTE This is not in respect to the Orientation of the Front of the shuttle or the direction of the Shuttle consul, Just to do with the rotation of target transform
		public OrientationEnum TargetOrientation
		{
			get => targetOrientation;
			set
			{
				if (MoveCoolDown > 0)
				{
					return;
				}

				StartOrientation  = CurrentOrientation;
				targetOrientation = value;
			}
		}

		//NOTE This is not in respect to the Orientation of the Front of the shuttle or the direction of the Shuttle consul, Just to do with the rotation of target transform
		public OrientationEnum StartOrientation = OrientationEnum.Default;

		public bool IsMoving;

		public event Action                  OnStartMovement;
		public event Action                  OnStopMovement;
		public event Action                  OnRotate;
		public event Action<OrientationEnum> OnRotate90;


		public bool RCSModeActive; //TODO Check With other stuff

		public PlayerScript playerControllingRcs;

		public bool UpdateHandled;

		public HashSet<NetworkedMatrixMove> TheReusingSet        = new();
		public HashSet<NetworkedMatrixMove> TheReusingSetVisited = new();


		public List<Thruster>       TheReusingConnectedThrusters = new();
		public bool                 RCSRequiresThrusters         = true;
		public List<ShuttleConsole> ShuttleConsuls               = new();

		public float AITravelSpeed     = 20;
		public float AITravelSpeedFast = 90;


		internal Vector3 TravelToWorldPOSMatrixTraversall =>
			TravelToObject != null && !TravelToObject.transform.IsChildOf(TargetTransform)
				? TravelToObject.transform.position
				: travelToWorldPOS;

		public Vector3 TravelToWorldPOS => travelToWorldPOSOverride ?? TravelToWorldPOSMatrixTraversall;

		// Allow sub-tile rounding error at distant map coordinates. Steering and
		// the buoy chain must agree on when the final destination has been reached.
		public bool AtAutopilotDestination =>
			((Vector2)(CentreOfAIMovementWorld - TravelToWorldPOSMatrixTraversall)).sqrMagnitude <= 0.0001f;

		public GameObject TravelToObject;

		public Vector3? mtravelToWorldPOSOverride;

		public Vector3? travelToWorldPOSOverride
		{
			get => mtravelToWorldPOSOverride;
			set
			{
				mtravelToWorldPOSOverride = value;
				if (Debug && mtravelToWorldPOSOverride.HasValue)
				{
					if (AIGameGizmoSprite == null)
					{
						AIGameGizmoSprite =
							GameGizmomanager.AddNewSpriteStaticClient(null, mtravelToWorldPOSOverride.Value,
							                                          new Color(0.0f, 0.3921569f, 0.0f, 1f), X);
					}

					if (mtravelToWorldPOSOverride.HasValue)
					{
						AIGameGizmoSprite.Position = mtravelToWorldPOSOverride.Value;
					}
				}
				else if (AIGameGizmoSprite != null)
				{
					AIGameGizmoSprite.Remove();
					AIGameGizmoSprite = null;
				}
			}
		}

		private Vector3 travelToWorldPOS = new(-999999999, -9999999, 0);

		[SyncVar] public bool HasMoveToTarget;

		public OrientationEnum TargetFaceDirectionOverride;

		public bool FullAISpeed;

		[NonSerialized] public bool AutopilotControlsStep;
		[NonSerialized] internal Vector3 AutopilotRequestedVelocity;
		[NonSerialized] internal bool AutopilotUsingFallback;
		private readonly List<Thruster> autopilotThrusters = new();
		[NonSerialized] public bool AutopilotCanTurn;
		[NonSerialized] public bool AutopilotBlocked;
		[NonSerialized] internal MatrixInfo DepartureMatrix;
		[NonSerialized] internal MatrixInfo ApproachMatrix;
		[NonSerialized] public float AutopilotDeltaTime;

		public List<MatrixInfo> IgnoreMatrixs = new();
		public bool             IgnorePotentialCollisions;


		public Vector3 CentreOfAIMovementWorld
		{
			get
			{
				if (CentreObjectOverride != null)
				{
					return CentreObjectOverride.transform.position;
				}

				return CentreOfMass.ToWorld(MetaTileMap.matrix);
			}
		}

		public GameObject CentreObjectOverride;

		//Used to tell if rotatable need an update

		public OrientationEnum previousDirectionFacing { get; private set; }

		public MatrixSync MatrixSync;

		private readonly Dictionary<RegisterPlayer, float> lastKnockdownTimes = new();

		public void Awake()
		{
			if (TargetTransform == null)
			{
				TargetTransform = transform.parent;
			}

			MatrixSync ??= GetComponent<MatrixSync>();
			if (MatrixSync == null)
			{
				Loggy.Error($"Please remove this {name}");
				Destroy(this);
				return;
			}

			if (TargetTransform == null)
			{
				TargetTransform = transform.parent;
			}


			MetaTileMap = TargetTransform.GetComponentInChildren<MetaTileMap>();
			ObjectLayer = TargetTransform.GetComponentInChildren<ObjectLayer>();


			UpdateManager.Add(CallbackType.EARLY_UPDATE, UpdateMe);
			ElapsedTimeSinceLastUpdate.Reset();
			ElapsedTimeSinceLastUpdate.Start();
			OnRotate?.Invoke();
			var FacedDirection = ForwardsDirection.ToOrientationEnum();
			if (previousDirectionFacing != FacedDirection)
			{
				previousDirectionFacing = FacedDirection;
				OnRotate90?.Invoke(TargetTransform.localToWorldMatrix.MultiplyVector(Vector3.up).ToOrientationEnum());
			}

			OnStartMovement += KnockDownPlayers;
			OnRotate90      += KnockDownPlayers;
			SetGizmoPosition(currentLocalPivot);
		}

		public void OnDestroy()
		{
			StopAutopilotThrust();
			OnRotate        = null;
			OnRotate90      = null;
			OnStartMovement = null;
			OnStopMovement  = null;
			UpdateManager.Remove(CallbackType.EARLY_UPDATE, UpdateMe);
			ElapsedTimeSinceLastUpdate.Stop();
		}

		private void KnockDownPlayers(OrientationEnum OrientationEnum)
		{
			KnockDownPlayers(true);
		}


		private void KnockDownPlayers()
		{
			KnockDownPlayers(false);
		}

		private void KnockDownPlayers(bool IgnoreRCS)
		{
			if (!isServer || (!IgnoreRCS && RCSModeActive))
			{
				return;
			}

			MatrixSync.MatrixMove.NetworkedMatrixMove.KnockdownUnseatedPlayers(
				GameConfigManager.Get(GameConfigKeys.MinimumThrustStrengthToKnockdownPlayers) +
				1,
				GetAllNetworkedMatrixMove(TheReusingSet,
				true, this, TheReusingSetVisited)
				);
		}

		public bool IsConnectedToShuttle(NetworkedMatrixMove NetMove)
		{
			return Connections.IsConnectedToShuttle(this, NetMove);
		}

		[Button]
		public void StartUpdating()
		{
			UpdateManager.Add(CallbackType.EARLY_UPDATE, UpdateMe);
			ElapsedTimeSinceLastUpdate.Reset();
			ElapsedTimeSinceLastUpdate.Start();
		}

		[Button]
		public void StopUpdating()
		{
			UpdateManager.Remove(CallbackType.EARLY_UPDATE, UpdateMe);
			ElapsedTimeSinceLastUpdate.Stop();
		}

		public void SetGizmoPosition(Vector3 Position)
		{
			if (Debug)
			{
				if (GameGizmoSprite == null)
				{
					GameGizmoSprite =
						GameGizmomanager.AddNewSpriteStaticClient(ObjectLayer.gameObject, Position, Color.green, X);
				}

				GameGizmoSprite.Position = Position;
			}
			else if (GameGizmoSprite != null)
			{
				GameGizmoSprite.Remove();
				GameGizmoSprite = null;
			}
		}


		public HashSet<NetworkedMatrixMove> GetAllNetworkedMatrixMove(HashSet<NetworkedMatrixMove> ToUse,
		                                                              bool RespectConsuls,
		                                                              NetworkedMatrixMove OriginMove,
		                                                              HashSet<NetworkedMatrixMove> Visited)
		{
			return Connections.GetAllNetworkedMatrixMove(this, ToUse, RespectConsuls, OriginMove, Visited);
		}

		public Vector3 GetAllCentreOfMass(HashSet<NetworkedMatrixMove> ToUseMatrixMove)
		{
			return Connections.GetAllCentreOfMass(this, ToUseMatrixMove);
		}

		public float GetAllMass(HashSet<NetworkedMatrixMove> ToUseMatrixMove)
		{
			return Connections.GetAllMass(this, ToUseMatrixMove);
		}

		public List<Thruster> GetThrusters(HashSet<NetworkedMatrixMove> ToUseMatrixMove, List<Thruster> thrusters)
		{
			return Connections.GetThrusters(this, ToUseMatrixMove, thrusters);
		}

		public void TurnOffAllThrusters()
		{
			Propulsion.TurnOffAllThrusters(this);
		}

		internal void StopAutopilotThrust()
		{
			foreach (var thruster in autopilotThrusters)
			{
				if (thruster != null) thruster.ReleaseAutopilot(this);
			}
			autopilotThrusters.Clear();
		}

		private float SignedAngleZ(Vector3 a, Vector3 b)
		{
			// Drop Z component — use only XY
			Vector2 a2 = new Vector2(a.x, a.y).normalized;
			Vector2 b2 = new Vector2(b.x, b.y).normalized;

			float angle = Mathf.Atan2(b2.y, b2.x) - Mathf.Atan2(a2.y, a2.x);
			angle = Mathf.Rad2Deg * angle;

			// Normalize to -180..180
			if (angle > 180)
			{
				angle -= 360;
			}

			if (angle < -180)
			{
				angle += 360;
			}

			return angle;
		}

		internal void InternalSetThrusterStrength(Thruster.ThrusterDirectionClassification Direction, float Multiplier)
		{
			Propulsion.InternalSetThrusterStrength(this, Direction, Multiplier);
		}

		public void SetThrusterStrength(Thruster.ThrusterDirectionClassification Direction, float Multiplier,
		                                bool RespectConsuls)
		{
			Propulsion.SetThrusterStrength(this, Direction, Multiplier, RespectConsuls);
		}

		internal void KnockdownFromThrusterStrength(float strength, HashSet<NetworkedMatrixMove> matrixMoves)
		{
			KnockdownUnseatedPlayers(strength - lastThrusterStrength, matrixMoves);
		}

		public void KnockdownUnseatedPlayers(float multiplier, HashSet<NetworkedMatrixMove> matrixMoves)
		{
			if (multiplier < GameConfigManager.Get(GameConfigKeys.MinimumThrustStrengthToKnockdownPlayers))
			{
				return;
			}

			if (multiplier < lastThrusterStrength)
			{
				return;
			}

			float now = Time.time;

			// Drop entries for destroyed players and expired cooldowns so the dictionary doesn't grow forever
			CleanupKnockdownTimes(now);

			foreach (NetworkedMatrixMove networkedMatrixMove in matrixMoves)
			{
				foreach (RegisterPlayer mob in networkedMatrixMove.MetaTileMap.matrix.PresentPlayers)
				{
					if (mob == null || mob.IsLayingDown || mob?.PlayerScript?.ObjectPhysics?.IsBuckled == true ||
					    mob?.PlayerScript?.playerMove?.CanBeWindPushed == false)
					{
						return;
					}

					if (lastKnockdownTimes.TryGetValue(mob, out float lastTime) && now - lastTime <
					    GameConfigManager.Get(GameConfigKeys.ThrusterKnockdownImmunityCooldown))
					{
						continue;
					}

					lastKnockdownTimes[mob] = now;
					mob.ServerStun(
					               Mathf.Clamp(multiplier * 2, 0.25f,
					                           GameConfigManager.Get(GameConfigKeys.MaximumKnockDownTimeFromThrusters)),
					               checkForArmor: false
					              );
					Chat.AddExamineMsg(mob.gameObject, "A sudden jolt from below throws you off your feet!");
				}
			}

			lastThrusterStrength = multiplier;
		}

		private void CleanupKnockdownTimes(float now)
		{
			List<RegisterPlayer> toRemove = null;

			foreach (KeyValuePair<RegisterPlayer, float> kvp in lastKnockdownTimes)
			{
				if (kvp.Key == null ||
				    now - kvp.Value >= GameConfigManager.Get(GameConfigKeys.ThrusterKnockdownImmunityCooldown))
				{
					toRemove ??= new List<RegisterPlayer>();
					toRemove.Add(kvp.Key);
				}
			}

			if (toRemove == null)
			{
				return;
			}

			foreach (RegisterPlayer key in toRemove)
			{
				lastKnockdownTimes.Remove(key);
			}
		}

		public void AddConnector(ShuttleConnector ShuttleConnector)
		{
			Connections.AddConnector(this, ShuttleConnector);
		}


		public void RemoveConnector(ShuttleConnector ShuttleConnector)
		{
			Connections.RemoveConnector(this, ShuttleConnector);
		}


		public void AddThruster(Thruster Thruster)
		{
			Propulsion.AddThruster(this, Thruster);
		}


		public void RemoveThruster(Thruster Thruster)
		{
			Propulsion.RemoveThruster(this, Thruster);
		}

		public void RcsMove(Orientation GlobalMoveDirection)
		{
			Propulsion.RcsMove(this, GlobalMoveDirection);
		}

		public void RcsMove(OrientationEnum GlobalMoveDirection, bool ISAImove = false)
		{
			Propulsion.RcsMove(this, GlobalMoveDirection, ISAImove);
		}


		public void UpdateMe()
		{
			//Updates needed for
			//humm, active thrusters, MatrixMove.ConnectedThrusters
			//Current momentum -> WorldCurrentVelocity and CurrentTorque
			//has AI -> HasMoveToTarget
			//if Shuttle connectors then find the biggest one and update that, Connected skip this test? yeah

			UpdateSyncVars();

			if (ConnectedShuttleConnectors.Count > 0)
			{
				UpdateLoop();
				return;
			}

			if (ConnectedThrusters.Count == 0 && WorldCurrentVelocity.magnitude == 0 &&
			    CurrentTorque == 0 && !HasMoveToTarget && !AutopilotControlsStep &&
			    !ServerSyncDoesntMatch() && TargetOrientation == OrientationEnum.Default &&
			    TargetTransform.position == TargetTransform.position.RoundToIntFloat())
			{
				ElapsedTimeSinceLastUpdate.Stop();
				ElapsedTimeSinceLastUpdate.Reset(); //TODO Editor pausing??
				return;
			}

			UpdateLoop();
		}


		public void UpdateLoop(bool DoneMasterAlready = false)
		{
			ElapsedTimeSinceLastUpdate.Stop();
			float DeltaTimeSeconds = (float)ElapsedTimeSinceLastUpdate.Elapsed.TotalSeconds;
			ElapsedTimeSinceLastUpdate.Reset(); //TODO Editor pausing??
			ElapsedTimeSinceLastUpdate.Start();

			if (UpdateHandled)
			{
				UpdateHandled = false;
				return;
			}

			TheReusingSet.Clear();
			TheReusingSetVisited.Clear();
			HashSet<NetworkedMatrixMove> Matrixes = GetAllNetworkedMatrixMove(TheReusingSet, false, this, TheReusingSetVisited);

			if (!DoneMasterAlready)
			{
				NetworkedMatrixMove ControllingMatrix  = null;
				bool                hasActiveConsulToo = false;

				foreach (NetworkedMatrixMove Matrix in Matrixes) //Find the biggest  in control matrix
				{
					if (ControllingMatrix == null)
					{
						ControllingMatrix = Matrix;
						foreach (ShuttleConsole Consul in Matrix.ShuttleConsuls)
						{
							if (Consul.EngineOn)
							{
								hasActiveConsulToo = true;
							}
						}
					}


					if (hasActiveConsulToo)
					{
						if (!(Matrix.Mass > ControllingMatrix.Mass))
						{
							continue;
						}

						foreach (ShuttleConsole Consul in Matrix.ShuttleConsuls)
						{
							if (Consul.EngineOn)
							{
								ControllingMatrix = Matrix;
							}
						}
					}
					else
					{
						if (Matrix.Mass > ControllingMatrix.Mass)
						{
							ControllingMatrix = Matrix;
						}
						else
						{
							foreach (ShuttleConsole Consul in Matrix.ShuttleConsuls)
							{
								if (!Consul.EngineOn)
								{
									continue;
								}

								hasActiveConsulToo = true;
								ControllingMatrix  = Matrix;
							}
						}
					}
				}

				if (ControllingMatrix != this && ControllingMatrix)
				{
					StopAutopilotThrust();
					//Basically quit out since this matrix here should be the one doing the updates
					ControllingMatrix.UpdateLoop(true); //note Technically recursive And a bit messy
					//But it's better than each matrix going through the update and then finally reaching the biggest one
					return;
				}
			}


			TheReusingConnectedThrusters.Clear();
			List<Thruster> Thrusters        = TheReusingConnectedThrusters;
			float          AllMass          = GetAllMass(Matrixes);
			if (AllMass == 0)
			{
				StopAutopilotThrust();
				return;
			}

			Vector3 WoldCentreOfMass = GetAllCentreOfMass(Matrixes);
			bool wasAutopiloting = AutopilotControlsStep;
			AutopilotControlsStep = false;
			AutopilotCanTurn = false;
			AutopilotBlocked = false;
			AutopilotDeltaTime = DeltaTimeSeconds;
			MonitorAutopilot();
			if (AutopilotControlsStep)
			{
				MatrixMovementPropulsion.DriveAutopilot(this, Matrixes, Thrusters);
				foreach (var previous in autopilotThrusters)
				{
					if (previous != null && !Thrusters.Contains(previous)) previous.ReleaseAutopilot(this);
				}
				autopilotThrusters.Clear();
				autopilotThrusters.AddRange(Thrusters);
			}
			else
			{
				if (wasAutopiloting)
				{
					StopAutopilotThrust();
					if (AutopilotUsingFallback) WorldCurrentVelocity = Vector3.zero;
					AutopilotUsingFallback = false;
					RCSModeActive = playerControllingRcs != null;
				}
				Thrusters = GetThrusters(Matrixes, Thrusters);
			}

			Vector3 positionBeforeMovement = TargetTransform.position;
			Quaternion rotationBeforeMovement = TargetTransform.rotation;
			bool DoUpdateLocalPosition = Dynamics.Simulate(this, DeltaTimeSeconds, Matrixes, Thrusters, AllMass, WoldCentreOfMass);

			// Coasting and autopilot can move without applying drag. Refresh bounds and
			// conversions here once, rather than relying on server SyncVar hooks to do it.
			if (DoUpdateLocalPosition || !positionBeforeMovement.Equals(TargetTransform.position) ||
			    !rotationBeforeMovement.Equals(TargetTransform.rotation))
			{
				foreach (NetworkedMatrixMove Matrixe in Matrixes)
				{
					Matrixe.UpdateLocalAndWorldConversion();
				}
			}

			// A clamped step can reach the destination with a nonzero commanded speed.
			// Publish the stop now, before movement events and the buoy update run.
			if (AutopilotControlsStep && !AutopilotBlocked && !travelToWorldPOSOverride.HasValue &&
			    TargetOrientation == OrientationEnum.Default && AtAutopilotDestination)
			{
				WorldCurrentVelocity = Vector3.zero;
				StopAutopilotThrust();
			}

			if (WorldCurrentVelocity.magnitude > 0.001f || Mathf.Abs(CurrentTorque) > 0.001f ||
			    TargetOrientation != OrientationEnum.Default)
			{
				if (!IsMoving)
				{
					foreach (NetworkedMatrixMove Matrixe in Matrixes)
					{
						Matrixe.OnStartMovement?.Invoke();
						Matrixe.IsMoving = true;
					}
				}

				IsMoving = true;
			}
			else
			{
				if (IsMoving)
				{
					foreach (NetworkedMatrixMove Matrixe in Matrixes.ToList())
					{
						Matrixe.OnStopMovement?.Invoke();
						Matrixe.IsMoving = false;
					}
				}

				IsMoving = false;
			}

			foreach (NetworkedMatrixMove Matrixe in Matrixes)
			{
				Matrixe.WorldCurrentVelocity = WorldCurrentVelocity;
				Matrixe.CurrentTorque        = CurrentTorque;
				Matrixe.UpdateSyncVars();
				Matrixe.SetGizmoPosition(currentLocalPivot.ToWorld(MetaTileMap.matrix).ToLocal(Matrixe.MetaTileMap.matrix));

				if (Matrixe != this)
				{
					Matrixe.StopAutopilotThrust();
					Matrixe.UpdateHandled = true;
				}
			}
		}

		public void AligneToTiles(float DeltaTimeSeconds, HashSet<NetworkedMatrixMove> Matrixes)
		{
			Dynamics.AligneToTiles(this, DeltaTimeSeconds, Matrixes);
		}

		public bool DragCalculations(float DeltaTimeSeconds, bool AllRCSModeActive, bool SlowDrag)
		{
			return Dynamics.DragCalculations(this, DeltaTimeSeconds, AllRCSModeActive, SlowDrag);
		}

		public Vector3 ApplyDragTo(Vector3 CurrentMomentum, float Drag, float deltaTimeSeconds)
		{
			return Dynamics.ApplyDragTo(this, CurrentMomentum, Drag, deltaTimeSeconds);
		}

		public float ApplyDragTo(float CurrentMomentum, float Drag, float deltaTimeSeconds)
		{
			return Dynamics.ApplyDragTo(this, CurrentMomentum, Drag, deltaTimeSeconds);
		}

		public void UpdateLocalAndWorldConversion()
		{
			MetaTileMap.UpdateTransformMatrix();
		}

		public bool ServerSyncDoesntMatch()
		{
			if (!isServer)
			{
				return false;
			}

			if (Mathf.Approximately(SynchronisedSpin, CurrentTorque) == false)
			{
				return true;
			}

			if (Mathf.Approximately(SynchronisedMass, Mass) == false)
			{
				return true;
			}

			if (SynchronisedVelocity != WorldCurrentVelocity)
			{
				return true;
			}

			if (SynchronisedPivotPoint != currentLocalPivot)
			{
				return true;
			}

			if (SynchronisedPosition != TargetTransform.position)
			{
				return true;
			}

			if (SynchronisedRotation != TargetTransform.rotation.eulerAngles)
			{
				return true;
			}

			return false;
		}


		public void UpdateSyncVars()
		{
			if (!isServer)
			{
				return;
			}

			// Publishing a server pose must not apply that pose back to the hierarchy.
			// Mirror handles dirty tracking and invokes the hooks on receiving clients.
			float mass = Mass;
			Vector3 position = TargetTransform.position;
			Vector3 rotation = TargetTransform.rotation.eulerAngles;
			if (SynchronisedSpin != CurrentTorque) SynchronisedSpin = CurrentTorque;
			if (SynchronisedMass != mass) SynchronisedMass = mass;
			if (SynchronisedVelocity != WorldCurrentVelocity) SynchronisedVelocity = WorldCurrentVelocity;
			if (SynchronisedPivotPoint != currentLocalPivot) SynchronisedPivotPoint = currentLocalPivot;
			if (SynchronisedPosition != position) SynchronisedPosition = position;
			if (SynchronisedRotation != rotation) SynchronisedRotation = rotation;
		}

		public void SynchronisePosition(Vector3 OldPosition, Vector3 NewPosition)
		{
			SynchronisedPosition = NewPosition;
			if (!TargetTransform.position.Equals(NewPosition)) SetTransformPosition(NewPosition);
		}


		public void SynchroniseSpin(float OldSpin, float NewSpin)
		{
			SynchronisedSpin = NewSpin;
			CurrentTorque    = NewSpin;
		}


		public void SynchroniseMass(float OldMass, float NewMass)
		{
			SynchronisedMass = NewMass;
		}


		public void SynchroniseVelocity(Vector3 OldVelocity, Vector3 NewVelocity)
		{
			SynchronisedVelocity = NewVelocity;
			WorldCurrentVelocity = NewVelocity;
		}

		public void SynchronisePivotPoint(Vector3 OldPivotPoint, Vector3 NewPivotPoint)
		{
			SynchronisedPivotPoint = NewPivotPoint;
			currentLocalPivot      = NewPivotPoint;
		}

		public void SynchroniseRotation(Vector3 OldRotation, Vector3 NewRotation)
		{
			SynchronisedRotation = NewRotation;
			if (!TargetTransform.eulerAngles.Equals(NewRotation))
			{
				TransformSetQuaternion(Quaternion.Euler(NewRotation));
			}
		}


		public void SetTransformPosition(Vector3 NewPosition, bool UpdateConversion = true, HashSet<NetworkedMatrixMove> Matrixs = null)
		{
			Vector3 displacement = NewPosition - TargetTransform.position;
			if (Matrixs != null)
			{
				foreach (NetworkedMatrixMove matrix in Matrixs)
				{
					if (matrix == this)
					{
						continue;
					}

					matrix.SetTransformPosition(matrix.TargetTransform.position + displacement, UpdateConversion);
				}
			}

			// A redundant parent write still dirties the transforms of all children.
			if (!TargetTransform.position.Equals(NewPosition)) TargetTransform.position = NewPosition;
			if (UpdateConversion)
			{
				UpdateLocalAndWorldConversion();
			}
		}

		public void TransformUpdateRotate(Vector3 RotateAround, float By, bool UpdateConversion = true, HashSet<NetworkedMatrixMove> Matrixs = null)
		{
			if (Matrixs != null)
			{
				foreach (NetworkedMatrixMove matrix in Matrixs)
				{
					if (matrix == this)
					{
						continue;
					}

					matrix.TransformUpdateRotate(RotateAround, By, UpdateConversion);
				}
			}

			if (By != 0)
			{
				var rotation = Quaternion.AngleAxis(By, Vector3.forward);
				var position = RotateAround + rotation * (TargetTransform.position - RotateAround);
				// RotateAround writes position and rotation separately. Commit both together
				// to avoid invalidating a large child hierarchy twice for one rotation.
				TargetTransform.SetPositionAndRotation(position, rotation * TargetTransform.rotation);
				OnRotate?.Invoke();
			}

			var facedDirection = ForwardsDirection.ToOrientationEnum();
			if (previousDirectionFacing != facedDirection)
			{
				previousDirectionFacing = facedDirection;
				OnRotate90?.Invoke(TargetTransform.localToWorldMatrix.MultiplyVector(Vector3.up).ToOrientationEnum());
			}

			if (UpdateConversion)
			{
				UpdateLocalAndWorldConversion();
			}
		}

		public void TransformSetEuler(Vector3 Euler, bool UpdateConversion = true,
		                              HashSet<NetworkedMatrixMove> Matrixs = null)
		{
			var setQuaternion = new Quaternion();
			setQuaternion.eulerAngles = Euler;
			TransformSetQuaternion(setQuaternion, UpdateConversion, Matrixs);
		}

		public void TransformSetQuaternion(Quaternion SetTO, bool UpdateConversion = true,
		                                   HashSet<NetworkedMatrixMove> Matrixs = null)
		{
			if (Matrixs != null)
			{
				foreach (NetworkedMatrixMove matrix in Matrixs)
				{
					if (matrix == this)
					{
						continue;
					}

					Quaternion Offset = Quaternion.Inverse(TargetTransform.rotation) * matrix.TargetTransform.rotation;
					matrix.TransformSetQuaternion(SetTO * Offset, UpdateConversion);
				}
			}

			float difference = TargetTransform.rotation.eulerAngles.z - SetTO.eulerAngles.z;

			if (!TargetTransform.rotation.Equals(SetTO)) TargetTransform.rotation = SetTO;

			if (difference != 0)
			{
				OnRotate?.Invoke();
			}

			var FacedDirection = ForwardsDirection.ToOrientationEnum();
			if (previousDirectionFacing != FacedDirection)
			{
				previousDirectionFacing = FacedDirection;
				OnRotate90?.Invoke(TargetTransform.localToWorldMatrix.MultiplyVector(Vector3.up).ToOrientationEnum());
			}


			if (UpdateConversion)
			{
				UpdateLocalAndWorldConversion();
			}
		}


		#region ShuttleCollision

		public void CheckCollisions()
		{
			CollisionSafety.CheckCollisions(this);
		}

		#endregion

		#region AIMOVE

		public void SetAITravelToPosition(Vector3 Position, GameObject ObjectToTravelTo = null)
		{
			ApproachMatrix = null;
			AutopilotBlocked = false;
			travelToWorldPOSOverride = null;
			travelToWorldPOS         = Position;
			TravelToObject           = ObjectToTravelTo;
			if (Debug)
			{
				if (AIGameGizmoSprite == null)
				{
					AIGameGizmoSprite = GameGizmomanager.AddNewSpriteStaticClient(null, Position, Color.blue, X);
				}

				AIGameGizmoSprite.Position = Position;
			}
			else if (AIGameGizmoSprite != null)
			{
				AIGameGizmoSprite.Remove();
				AIGameGizmoSprite = null;
			}
		}

		public void CheckMatrixRoute()
		{
			Autopilot.CheckMatrixRoute(this);
		}

		/// <summary>
		///     Monitors the autopilot state and updates velocity, RCS mode and target orientation.
		///     This method is the high-level entry point; detailed behaviors are delegated to smaller helpers.
		/// </summary>
		public void MonitorAutopilot()
		{
			Autopilot.MonitorAutopilot(this);
		}

		#endregion
	}

	public enum UIType
	{
		Default    = 0,
		Nanotrasen = 1,
		Syndicate  = 2
	}
}
