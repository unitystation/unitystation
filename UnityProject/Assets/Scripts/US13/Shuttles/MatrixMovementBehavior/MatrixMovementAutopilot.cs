using System;
using System.Collections.Generic;
using UnityEngine;
using US13.Core.Transform;
using US13.Managers.MatrixManager;
using US13.Managers.NetworkManagement;
using US13.Tilemaps.Behaviours.Layers;
using Util;

namespace US13.Shuttles
{
	[Serializable]
	public class MatrixMovementAutopilot : IMatrixMovementAutopilot
	{
		private readonly ShuttleRoutePlanner planner = new();
		private          bool                turnClear;
		private          Vector2             turnRetreat;
		private          bool                turnRetreatActive;
		private          Vector2?            dockExit;
		private          bool                docking;
		private const    float               RcsDistance = 3f;
		private const    float               LookAhead = 0.35f;

		internal IReadOnlyList<Vector2> RemainingRoute => dockExit.HasValue ? null : planner.RemainingRoute;
		internal Vector2? EvasionTarget { get; private set; }
		internal Vector2? CardinalWaypoint => EvasionTarget ?? dockExit ?? planner.CardinalWaypoint;

		public void MonitorAutopilot(NetworkedMatrixMove movement)
		{
			if (movement.HasMoveToTarget == false || CustomNetworkManager.IsServer == false)
			{
				return;
			}

			movement.AutopilotControlsStep = true;
			EvasionTarget = null;
			movement.AutopilotRequestedVelocity = Vector3.zero;
			movement.CurrentTorque         = 0;
			movement.FullAISpeed           = false;
			movement.RCSModeActive         = true;
			CheckMatrixRoute(movement);
			if (turnClear || movement.TargetOrientation == OrientationEnum.Default)
			{
				turnRetreatActive = false;
			}
			if (movement.MoveCoolDown > 0 || movement.AutopilotDeltaTime <= 0)
			{
				movement.AutopilotBlocked = true;
				return;
			}

			if (dockExit.HasValue)
			{
				// Do not turn or take a detour through the host while leaving the berth.
				if (movement.AutopilotBlocked == false)
				{
					movement.AutopilotRequestedVelocity = Vector2.ClampMagnitude((dockExit.Value - (Vector2)movement.CentreOfAIMovementWorld) / movement.AutopilotDeltaTime, movement.AITravelSpeed);
				}

				return;
			}

			float   horizon = Mathf.Max(LookAhead, movement.AutopilotDeltaTime);
			Vector2 start   = movement.CentreOfAIMovementWorld;

			if ((movement.AutopilotBlocked || turnClear == false) && planner.TryEvade(start, movement.TravelToWorldPOSMatrixTraversall, movement.AITravelSpeedFast * horizon, out Vector2 escape))
			{
				EvasionTarget = escape;
				movement.AutopilotRequestedVelocity = (escape - start) / horizon;
				return;
			}

			Vector2 delta    = movement.TravelToWorldPOS - movement.CentreOfAIMovementWorld;
			float   distance = delta.magnitude;
			if (docking && movement.TargetFaceDirectionOverride != OrientationEnum.Default)
			{
				RequestFacing(movement, movement.TargetFaceDirectionOverride);
			}

			if (movement.TargetOrientation != OrientationEnum.Default)
			{
				if (turnClear)
				{
					movement.AutopilotCanTurn = true;
					return;
				}

				// At a tight waypoint a pending turn keeps IsMoving true forever.
				// Back out until the hull can rotate, then approach in the new orientation.
				if ((movement.AutopilotBlocked || movement.AtAutopilotDestination || turnRetreatActive) &&
				    turnRetreat != Vector2.zero && planner.IsClear(start, start + turnRetreat))
				{
					turnRetreatActive = true;
					EvasionTarget = start + turnRetreat;
					movement.AutopilotRequestedVelocity = Vector2.ClampMagnitude(turnRetreat / movement.AutopilotDeltaTime,
					                                                       movement.AITravelSpeed);
					return;
				}
			}

			if (movement.AutopilotBlocked || distance < 0.001f || (!movement.travelToWorldPOSOverride.HasValue && movement.AtAutopilotDestination))
			{
				return;
			}

			movement.FullAISpeed   = distance > RcsDistance;
			movement.RCSModeActive = !movement.FullAISpeed;
			float speed            = distance > 100 ? movement.AITravelSpeedFast : movement.AITravelSpeed;
			speed                  = Mathf.Clamp(speed, 0, distance / movement.AutopilotDeltaTime);

			movement.AutopilotRequestedVelocity = delta * (speed / distance);
		}

		private static bool RequestFacing(NetworkedMatrixMove movement, OrientationEnum facing)
		{
			if (movement.TargetOrientation != OrientationEnum.Default) return false;
			// The console defines the bow, which need not be local up.
			float forward = movement.ForwardsDirection.ToOrientationEnum().To360Z();
			var target = (movement.CurrentOrientation.To360Z() + facing.To360Z() - forward).Angle360ToOrientationEnum();
			if (target == movement.CurrentOrientation) return false;
			movement.TargetOrientation = target;
			return true;
		}

		public bool TurnBeforeTravel(NetworkedMatrixMove movement)
		{
			if (docking || dockExit.HasValue || EvasionTarget.HasValue)
			{
				return false;
			}

			// Only propulsion knows whether this tick follows the powered segment
			// or a cardinal fallback leg. Face that leg before translating.
			Vector3 heading = movement.AutopilotRequestedVelocity;
			if (movement.AutopilotUsingFallback)
			{
				heading = movement.WorldCurrentVelocity;
				if (heading == Vector3.zero || !planner.CardinalWaypoint.HasValue) return false;
				Vector2 leg = planner.CardinalWaypoint.Value - (Vector2)movement.CentreOfAIMovementWorld;
				movement.FullAISpeed = leg.sqrMagnitude > RcsDistance * RcsDistance;
				movement.RCSModeActive = !movement.FullAISpeed;
			}
			return turnClear && !movement.RCSModeActive && RequestFacing(movement, heading.ToOrientationEnum());
		}

		public Vector2 GetFallbackVelocity(NetworkedMatrixMove movement)
		{
			Vector2 start = movement.CentreOfAIMovementWorld;
			float dt = movement.AutopilotDeltaTime;
			if (dt <= 0) return Vector2.zero;

			float speed = movement.AutopilotRequestedVelocity.magnitude;
			if (EvasionTarget.HasValue && planner.NeedsEvasion(start))
			{
				float horizon = Mathf.Max(LookAhead, dt);
				Vector2 travel = planner.CardinalEscape(start, movement.TravelToWorldPOSMatrixTraversall, speed * horizon);
				EvasionTarget = start + travel;
				return travel / horizon;
			}

			// Preserve explicit docking and avoidance targets. Ordinary graph corners
			// are hints for the cardinal planner, not mandatory stops.
			Vector2 target = EvasionTarget ?? dockExit ?? (planner.RemainingRoute.Count > 0
				? planner.RemainingRoute[0] : (Vector2)movement.TravelToWorldPOS);
			return planner.CardinalStep(start, target, speed * dt) / dt;
		}

		public void CheckMatrixRoute(NetworkedMatrixMove movement)
		{
			Vector2 start = movement.CentreOfAIMovementWorld;
			Vector2 goal  = movement.TravelToWorldPOSMatrixTraversall;
			planner.BeginFrame();
			turnClear = true;
			docking = movement.TravelToObject != null && movement.ApproachMatrix == null;
			turnRetreat = Vector2.zero;
			dockExit  = null;
			if (!movement.IgnorePotentialCollisions)
			{
				GatherObstacles(movement, start);
			}

			if (!dockExit.HasValue)
			{
				movement.DepartureMatrix = null;
			}

			Vector2 next = dockExit ?? goal;

			movement.AutopilotBlocked = dockExit.HasValue ?
				!planner.IsClear(start, next) : !planner.TryNext(start, goal, out next);

			Vector3? waypoint = !movement.AutopilotBlocked && (dockExit.HasValue || !next.Equals(goal)) ?
				(Vector3)next : null;

			if (movement.travelToWorldPOSOverride != waypoint)
			{
				movement.travelToWorldPOSOverride = waypoint;
			}
		}

		private static BetterBounds Hull(MatrixInfo matrix)
		{
			return matrix.WorldMatrixCollisionBounds ?? matrix.WorldBounds;
		}

		private static float TurnRadiusSquared(MatrixInfo part, Vector2 pivot)
		{
			MetaTileMap     map    = part.MetaTileMap;
			BetterBoundsInt bounds = map.GetLocalCollisionBounds() ?? map.GetLocalBounds();
			Vector2         local  = map.ObjectLayer.transform.InverseTransformPoint(pivot);
			Vector2 extent = Vector2.Max(local - (Vector2)(Vector3)bounds.min,
			                             (Vector2)(Vector3)bounds.max - local) + Vector2.one * 0.5f;
			return extent.sqrMagnitude;
		}

		private void GatherObstacles(NetworkedMatrixMove movement, Vector2 pivot)
		{
			MatrixInfo   own           = movement.MetaTileMap.matrix.MatrixInfo;
			BetterBounds hull          = Hull(own);
			float        radiusSquared = TurnRadiusSquared(own, pivot);
			float        nearestSquared = float.PositiveInfinity;
			foreach (NetworkedMatrixMove part in movement.TheReusingSet)
			{
				if (part == movement)
				{
					continue;
				}

				MatrixInfo info = part.MetaTileMap.matrix.MatrixInfo;
				hull          = hull.Combine(Hull(info));
				radiusSquared = Mathf.Max(radiusSquared, TurnRadiusSquared(info, pivot));
			}

			if (movement.ApproachMatrix != null)
			{
				// Align before reaching the berth while there is still room to turn.
				float alignRange = Mathf.Sqrt(radiusSquared) + movement.AITravelSpeed * Mathf.Max(LookAhead, movement.AutopilotDeltaTime);
				docking = ((Vector2)movement.TravelToWorldPOSMatrixTraversall - pivot).sqrMagnitude <= alignRange * alignRange;
			}

			Vector2       min     = (Vector2)hull.min - pivot;
			Vector2       max     = (Vector2)hull.max - pivot;
			Vector2       goal    = movement.TravelToWorldPOSMatrixTraversall;
			MatrixManager manager = MatrixManager.Instance;
			float horizon = Mathf.Max(LookAhead, movement.AutopilotDeltaTime);
			MatrixInfo space = manager.spaceMatrix.MatrixInfo;
			foreach (KeyValuePair<int, MatrixInfo> pair in manager.ActiveMatrices)
			{
				MatrixInfo other = pair.Value;
				if (other == own || other == space || movement.IgnoreMatrixs.Contains(other))
				{
					continue;
				}

				NetworkedMatrixMove mover = other.MatrixMove == null ? null : other.MatrixMove.NetworkedMatrixMove;
				if (mover != null && movement.TheReusingSet.Contains(mover))
				{
					continue;
				}

				BetterBounds? bounds = other.WorldMatrixCollisionBounds;
				if (!bounds.HasValue && !other.Matrix.AIShuttleShouldAvoid)
				{
					continue;
				}

				BetterBounds box = bounds ?? other.WorldBounds;
				bool turning = mover != null && mover.TargetOrientation != OrientationEnum.Default;
				if (turning)
				{
					Vector2 center = mover.CentreOfAIMovementWorld;
					Vector2 radius = Vector2.one * Mathf.Sqrt(TurnRadiusSquared(other, center));
					box = new BetterBounds(center - radius, center + radius);
				}

				Vector2 velocity = mover == null ? Vector2.zero : mover.WorldCurrentVelocity;
				Vector2 travel   = velocity * horizon;
				Vector2 low      = (Vector2)box.min + Vector2.Min(Vector2.zero, travel);
				Vector2 high     = (Vector2)box.max + Vector2.Max(Vector2.zero, travel);
				Vector2 closest = Vector2.Max(low, Vector2.Min(high, pivot));
				IReadOnlyList<Rect> tiles = null;
				Matrix4x4 transform = default;
				if (bounds.HasValue && !turning &&
				    ((closest - pivot).sqrMagnitude <= radiusSquared ||
				     ShuttleRoutePlanner.CrossesBounds(pivot, goal, low - max, high - min)))
				{
					transform = other.MetaTileMap.localToWorldMatrix ?? Matrix4x4.identity;
					tiles = other.MetaTileMap.GetNavigationRects();

					// Preserve the special birth maneuver only when the mapped endpoint overlaps actual tiles.
					if (other == movement.DepartureMatrix || other == movement.ApproachMatrix)
					{
						Vector2 endpoint = other == movement.DepartureMatrix ? pivot : goal;
						for (int i = 0; i < tiles.Count; i++)
						{
							Rect tile = ShuttleRoutePlanner.WorldTileRect(tiles[i], transform);
							if (ShuttleRoutePlanner.CrossesBounds(endpoint, endpoint, tile.min - max, tile.max - min))
							{
								tiles = null;
								break;
							}
						}
					}
				}

				if (tiles == null)
				{
					if (other == movement.DepartureMatrix &&
					    ShuttleRoutePlanner.TryDockExit(pivot, (Vector2)box.min - max, (Vector2)box.max - min, out Vector2 exit))
					{
						dockExit = exit;
						continue;
					}

					if (other == movement.ApproachMatrix && planner.CanEnterDock(pivot, goal, low - max, high - min))
					{
						docking = true;
						continue;
					}
				}

				for (int i = 0; i < (tiles?.Count ?? 1); i++)
				{
					if (tiles == null)
					{
						planner.AddObstacle(box.min, box.max, min, max, travel);
					}
					else
					{
						Rect tile = ShuttleRoutePlanner.WorldTileRect(tiles[i], transform);
						planner.AddTileObstacle(tile, min, max, travel);
						low = tile.min + Vector2.Min(Vector2.zero, travel);
						high = tile.max + Vector2.Max(Vector2.zero, travel);
						closest = Vector2.Max(low, Vector2.Min(high, pivot));
					}

					Vector2 away = pivot - closest;
					if (away.sqrMagnitude <= radiusSquared && away.sqrMagnitude < nearestSquared)
					{
						turnClear = false;
						nearestSquared = away.sqrMagnitude;
						turnRetreat = away.normalized * (Mathf.Sqrt(radiusSquared) - away.magnitude + 0.125f);
					}
				}
			}
		}
	}
}
