using System.Collections;
using SecureStuff;
using UnityEngine;
using US13.Core.Transform;
using US13.Managers.NetworkManagement;
using US13.Managers.UpdateManager;
using US13.MapSaver;
using US13.Tilemaps.Behaviours.Meta;
using Util;

namespace US13.Shuttles
{
	public class AutopilotShipMachine : MonoBehaviour, IInitialiseSystem
	{
		public int Priority => priority;

		public int priority = 90;

		[PlayModeOnly]
		public GuidanceBuoy CurrentTarget;

		[HideInInspector]
		public MatrixMove mm;

		public ShuttleConnector ShuttlesMainConnector;

		[PlayModeOnly]
		public bool MoveDirectionIn = false;

		[PlayModeOnly]
		public GuidanceBuoy MovedToAfterFinishingChain;

		[PlayModeOnly]
		public GuidanceBuoy StartOfChain;

		private GuidanceBuoy PreviouslyReached = null;

		[PlayModeOnly]
		public bool HasPositionTarget = false;

		[PlayModeOnly]
		public Vector3 CurrentTargetPosition;

		public GuidanceBuoy InItAsIfDockedToBuoy;

		private MatrixSystemManager MatrixSystemManager;
		private bool hasStarted;

		protected bool CanUpdate => hasStarted && !MapLoader.IsLoadingMap &&
			MatrixSystemManager != null && MatrixSystemManager.IsInitialized &&
			mm != null && mm.NetworkedMatrixMove != null;

		[PlayModeOnly] public OrientationEnum DirectionOverride = OrientationEnum.Default;

		protected virtual void OnEnable()
		{
			if (CustomNetworkManager.IsServer == false || hasStarted == false) return;
			UpdateManager.Add(CallbackType.UPDATE, UpdateMe);
		}

		protected virtual void OnDisable()
		{
			if (CustomNetworkManager.IsServer == false) return;
			UpdateManager.Remove(CallbackType.UPDATE, UpdateMe);
		}

		/// <summary>
		/// Travel to a world position instead of a guidance buoy.
		/// Server only.
		/// </summary>
		public void MoveToPosition(Vector3 worldPosition, bool ignoreCollisions = false)
		{
			if (CustomNetworkManager.IsServer == false) return;
			ShuttlesMainConnector?.Disconnect();

			//Drop any buoy chain state so Reached() / MoveToTargetBuoy don't interfere
			if (CurrentTarget != null)
				mm.NetworkedMatrixMove.DepartureMatrix = CurrentTarget.metaTileMap.matrix.MatrixInfo;
			PreviouslyReached = null;
			CurrentTarget = null;
			StartOfChain = null;
			MovedToAfterFinishingChain = null;
			MoveDirectionIn = false;

			var rounded = worldPosition.RoundToInt();
			HasPositionTarget = true;
			CurrentTargetPosition = rounded;

			mm.NetworkedMatrixMove.HasMoveToTarget = true;
			mm.NetworkedMatrixMove.CentreObjectOverride = null;
			mm.NetworkedMatrixMove.TargetFaceDirectionOverride = OrientationEnum.Default;
			mm.NetworkedMatrixMove.IgnoreMatrixs.Clear();
			mm.NetworkedMatrixMove.IgnorePotentialCollisions = ignoreCollisions;

			mm.NetworkedMatrixMove.SetAITravelToPosition(rounded, null);
		}

		public virtual void Start()
		{
			MatrixSystemManager = GetComponentInParent<MatrixSystemManager>();
			MatrixSystemManager.Register(this);
			mm = this.GetComponentInParent<MatrixMove>();
			mm.NetworkedMatrixMove.SpinneyThreshold = 9999;
			mm.NetworkedMatrixMove.rotationSpeed = 90;
			mm.NetworkedMatrixMove.ShuttleNonSpinneyModeRounding = 90;
			hasStarted = true;
			if (isActiveAndEnabled) OnEnable();
		}

		public virtual void Initialize()
		{
			if (InItAsIfDockedToBuoy != null)
			{
				MoveDirectionIn = true;
				InItAsIfDockedTo(InItAsIfDockedToBuoy);
			}
		}

		public void InItAsIfDockedTo(GuidanceBuoy Buoy)
		{
			if (CustomNetworkManager.IsServer == false) return;
			PreviouslyReached = null;
			MovedToAfterFinishingChain = null;
			HasPositionTarget = false;
			StartOfChain = Buoy;
			CurrentTarget = Buoy;
			while (CurrentTarget.In.NextInLine != null)
			{
				CurrentTarget = CurrentTarget.In.NextInLine;
			}
			MoveToInternal(CurrentTarget);
		}


		public void MoveToTargetBuoy(GuidanceBuoy Buoy)
		{
			if (CustomNetworkManager.IsServer == false) return;
			HasPositionTarget = false;
			StartOfChain = Buoy;
			if (CurrentTarget != null)
			{
				BeginDeparture(Buoy);
			}
			else
			{
				PreviouslyReached = null;
				MoveDirectionIn = true;
				MoveToInternal(Buoy);
			}
		}

		protected void BeginDeparture(GuidanceBuoy destination)
		{
			if (CurrentTarget == null) return;
			bool docked = PreviouslyReached == CurrentTarget && !mm.NetworkedMatrixMove.HasMoveToTarget;
			MovedToAfterFinishingChain = destination;
			MoveDirectionIn = false;
			PreviouslyReached = null;

			// A docked shuttle may be moving with its host or have shifted during
			// tile alignment. Its arrival was already confirmed on the inbound leg.
			if (docked) Reached(CurrentTarget);
		}

		protected void MoveToInternal(GuidanceBuoy pos)
		{
			if (CustomNetworkManager.IsServer == false) return;
			ShuttlesMainConnector?.Disconnect();
			CurrentTarget = pos;
			var movement = mm.NetworkedMatrixMove;
			movement.IgnorePotentialCollisions = false;
			movement.IgnoreMatrixs.Clear();
			bool approaching = MoveDirectionIn && pos == StartOfChain && pos.In.ConnectTo == null;
			if (!approaching)
			{
				movement.DepartureMatrix = null;
				movement.IgnoreMatrixs.Add(pos.metaTileMap.matrix.MatrixInfo);
			}

			GuidanceBuoyMoveStep step = MoveDirectionIn ? pos.In : pos.Out;
			movement.CentreObjectOverride = step.UseConnectorAsCentreOfShuttle ? ShuttlesMainConnector?.gameObject : null;
			movement.TargetFaceDirectionOverride = OrientationEnum.Default;
			if (step.DesiredFaceDirection != OrientationEnum.Default)
			{
				var direction = DirectionOverride == OrientationEnum.Default ? step.DesiredFaceDirection : DirectionOverride;
				movement.TargetFaceDirectionOverride = pos.MatrixMove.NetworkedMatrixMove.CurrentOrientation.AddDirectionsTogether(direction);
			}

			movement.HasMoveToTarget = true;
			movement.SetAITravelToPosition(pos.transform.position.RoundToInt(), pos.gameObject);
			if (approaching) movement.ApproachMatrix = pos.metaTileMap.matrix.MatrixInfo;
		}

		protected void Reached(GuidanceBuoy pos)
		{
			if (MoveDirectionIn)
			{
				if (CurrentTarget.In.NextInLine == null)
				{
					if (PreviouslyReached == pos) return;
					PreviouslyReached = pos;
					if (CurrentTarget.In.ConnectTo != null && ShuttlesMainConnector != null &&
					    ShuttlesMainConnector.ConnectedToConnector == null)
					{
						ShuttlesMainConnector.TryConnectAdjacent();
					}
					mm.NetworkedMatrixMove.IgnoreMatrixs.Clear();
					mm.NetworkedMatrixMove.HasMoveToTarget = false;
					ReachedEndOfInBuoyChain(CurrentTarget, StartOfChain);
				}
				else
				{
					PreviouslyReached = pos;
					MoveToInternal(CurrentTarget.In.NextInLine);
				}
			}
			else
			{
				if (CurrentTarget.Out.NextInLine == null)
				{

					if (PreviouslyReached == pos) return;
					PreviouslyReached = pos;

					var Backup = CurrentTarget;
					mm.NetworkedMatrixMove.DepartureMatrix = Backup.metaTileMap.matrix.MatrixInfo;
					CurrentTarget = null;
					mm.NetworkedMatrixMove.TargetFaceDirectionOverride = OrientationEnum.Default;
					DirectionOverride = OrientationEnum.Default;
					mm.NetworkedMatrixMove.HasMoveToTarget = false;
					MoveDirectionIn = true;
					mm.NetworkedMatrixMove.IgnorePotentialCollisions = false;
					mm.NetworkedMatrixMove.IgnoreMatrixs.Clear();
					var destination = MovedToAfterFinishingChain;
					MovedToAfterFinishingChain = null;
					PreviouslyReached = null;
					if (destination != null) MoveToInternal(destination);

					ReachedEndOfOutBuoyChain(Backup);

				}
				else
				{
					PreviouslyReached = pos;
					MoveToInternal(CurrentTarget.Out.NextInLine);
				}
			}
		}

		protected void ReachedPosition()
		{
			HasPositionTarget = false;
			mm.NetworkedMatrixMove.HasMoveToTarget = false;
			mm.NetworkedMatrixMove.IgnorePotentialCollisions = false;
			mm.NetworkedMatrixMove.IgnoreMatrixs.Clear();

			ReachedEndOfPositionTravel(CurrentTargetPosition);
		}

		public virtual void ReachedEndOfOutBuoyChain(GuidanceBuoy GuidanceBuoy)
		{

		}

		public virtual void ReachedEndOfInBuoyChain(GuidanceBuoy GuidanceBuoy, GuidanceBuoy StartOfChain)
		{

		}

		public virtual void ReachedEndOfPositionTravel(Vector3 position)
		{

		}
		public virtual void UpdateMe()
		{
			if (!CanUpdate) return;
			var movement = mm.NetworkedMatrixMove;
			if (!movement.HasMoveToTarget || movement.IsMoving || movement.AutopilotBlocked ||
			    movement.travelToWorldPOSOverride.HasValue) return;
			if (!HasPositionTarget && CurrentTarget == null) return;

			if (!movement.AtAutopilotDestination) return;
			if (HasPositionTarget) ReachedPosition();
			else Reached(CurrentTarget);
		}
	}
}
