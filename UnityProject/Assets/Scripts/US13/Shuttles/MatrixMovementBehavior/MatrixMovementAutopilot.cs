using System;
using System.Collections.Generic;
using UnityEngine;
using US13.Core.Transform;
using US13.Managers.MatrixManager;
using US13.Managers.NetworkManagement;
using Util;

namespace US13.Shuttles
{
	[Serializable]
	public class MatrixMovementAutopilot : IMatrixMovementAutopilot
	{
		/// <summary>
		///     Monitors the autopilot state and updates velocity, RCS mode and target orientation.
		///     This method is the high-level entry point; detailed behaviors are delegated to smaller helpers.
		/// </summary>
		public void MonitorAutopilot(NetworkedMatrixMove movement)
		{
			if (!movement.HasMoveToTarget)
			{
				return;
			}

			if (!CustomNetworkManager.IsServer)
			{
				return;
			}

			movement.CheckMatrixRoute();
			// Calculate world difference to target (rounded center)
			Vector3 Different = movement.TravelToWorldPOS - movement.CentreOfAIMovementWorld.RoundToInt();
			// If very close, use RCS for fine movement and stop high-speed AI thrust
			if (Mathf.Abs(Different.x) < 1.5f && Mathf.Abs(Different.y) < 1.5f)
			{
				HandleCloseProximity(movement, Different);
			}
			else
			{
				HandleLongDistanceMovement(movement, Different);
			}
		}

		/// <summary>
		///     Handle very close distances: disable full speed, enable RCS and issue small RCS corrections.
		/// </summary>
		private void HandleCloseProximity(NetworkedMatrixMove movement, Vector3 Different)
		{
			if (movement.FullAISpeed)
			{
				movement.WorldCurrentVelocity = Vector3.zero;
				movement.FullAISpeed          = false;
			}

			movement.RCSModeActive = true;
			if (Different.magnitude > 0.5f)
			{
				movement.RcsMove(Different.normalized.ToOrientationEnum(), true);
			}
		}

		/// <summary>
		///     Handle longer-distance movement by choosing X or Y axis travel and updating velocity/orientation.
		/// </summary>
		private void HandleLongDistanceMovement(NetworkedMatrixMove movement, Vector3 Different)
		{
			movement.FullAISpeed   = true;
			movement.RCSModeActive = false;
			if (movement.ISMovingX)
			{
				HandleMovementX(movement, Different);
			}

			if (!movement.ISMovingX)
			{
				HandleMovementY(movement, Different);
			}
		}

		/// <summary>
		///     Compute velocity and orientation adjustments when moving along the X axis.
		/// </summary>
		private void HandleMovementX(NetworkedMatrixMove movement, Vector3 Different)
		{
			if (Mathf.Abs(Different.x) > 1)
			{
				bool  fast            = Mathf.Abs(Different.x) > 100;
				float SpeedMultiplier = 1f;
				if (Different.x > 30)
				{
					SpeedMultiplier = Mathf.Max(Different.y / 30, 0.3f);
				}

				float TravelSpeed = movement.AITravelSpeed * SpeedMultiplier;
				if (fast)
				{
					TravelSpeed = movement.AITravelSpeedFast;
				}

				movement.WorldCurrentVelocity =
					Different.x > 0 ? new Vector3(TravelSpeed, 0, 0) : new Vector3(-TravelSpeed, 0, 0);
				if (movement.TargetOrientation == OrientationEnum.Default)
				{
					UpdateOrientationForVelocity(movement);
				}
				else
				{
					movement.WorldCurrentVelocity = new Vector3(0, 0, 0);
				}
			}
			else
			{
				if (movement.ISMovingX)
				{
					movement.WorldCurrentVelocity = new Vector3(0, 0, 0);
				}

				movement.ISMovingX = false;
			}
		}

		/// <summary>
		///     Compute velocity and orientation adjustments when moving along the Y axis.
		/// </summary>
		private void HandleMovementY(NetworkedMatrixMove movement, Vector3 Different)
		{
			if (Mathf.Abs(Different.y) > 1)
			{
				bool  fast            = Mathf.Abs(Different.y) > 100;
				float SpeedMultiplier = 1f;
				if (Different.y > 30)
				{
					SpeedMultiplier = Mathf.Max(Different.y / 30, 0.3f);
				}

				float TravelSpeed = movement.AITravelSpeed * SpeedMultiplier;
				if (fast)
				{
					TravelSpeed = movement.AITravelSpeedFast;
				}

				movement.WorldCurrentVelocity =
					Different.y > 0 ? new Vector3(0, TravelSpeed, 0) : new Vector3(0, -TravelSpeed, 0);
				if (movement.TargetOrientation == OrientationEnum.Default)
				{
					UpdateOrientationForVelocity(movement);
				}
				else
				{
					movement.WorldCurrentVelocity = new Vector3(0, 0, 0);
				}
			}
			else
			{
				if (!movement.ISMovingX)
				{
					movement.WorldCurrentVelocity = new Vector3(0, 0, 0);
				}

				movement.ISMovingX = true;
			}
		}

		/// <summary>
		///     Update TargetOrientation based on current WorldCurrentVelocity and configured face overrides.
		///     Shared by both X and Y movement handlers.
		/// </summary>
		private void UpdateOrientationForVelocity(NetworkedMatrixMove movement)
		{
			float OrientationZ     = movement.TargetTransform.rotation.eulerAngles.z;
			float DesiredDirection = 0;
			if (movement.TargetFaceDirectionOverride == OrientationEnum.Default)
			{
				DesiredDirection = movement.WorldCurrentVelocity.normalized.ToOrientationEnum().ToQuaternion()
				                           .eulerAngles.z;
			}
			else
			{
				DesiredDirection = movement.TargetFaceDirectionOverride.ToQuaternion().eulerAngles.z;
			}

			float CurrentForwards = movement.ForwardsDirection.ToOrientationEnum().ToQuaternion().eulerAngles.z;
			OrientationEnum MovingDirection =
				(OrientationZ + (DesiredDirection - CurrentForwards)).Angle360ToOrientationEnum();
			OrientationEnum Orientation = OrientationZ.Angle360ToOrientationEnum();
			if (Orientation != MovingDirection)
			{
				// Only change orientation if movement is significant; threshold kept from original logic.
				float compareComponent =
					Mathf.Abs(movement.WorldCurrentVelocity.x) > Mathf.Abs(movement.WorldCurrentVelocity.y)
						? Mathf.Abs(movement.WorldCurrentVelocity.x)
						: Mathf.Abs(movement.WorldCurrentVelocity.y);
				if (compareComponent > 10)
				{
					movement.TargetOrientation = MovingDirection;
				}
			}
		}

		public void CheckMatrixRoute(NetworkedMatrixMove movement)
		{
			if (movement.TargetOrientation != OrientationEnum.Default)
			{
				return;
			}

			if (movement.IgnorePotentialCollisions)
			{
				return;
			}

			if (movement.isMovingAroundMatrix)
			{
				float Difference = (movement.CentreOfAIMovementWorld.RoundToInt() - movement.TravelToWorldPOS)
					.magnitude;
				if (Difference < 0.5f)
				{
					movement.MatrixMoveAroundCurrentTargetCorner++;
					if (movement.MatrixMoveAroundCurrentTargetCorner > 3)
					{
						movement.MatrixMoveAroundCurrentTargetCorner = 0;
					}

					//Loggy.Error("going to MatrixMoveAroundCurrentTargetCorner " + MatrixMoveAroundCurrentTargetCorner);
					Vector3Int Position = movement.NavigatingAroundBetterBounds.Value
					                              .GetCorner(movement.MatrixMoveAroundCurrentTargetCorner.Value)
					                              .RoundToInt();
					Position.z                        = 0;
					movement.travelToWorldPOSOverride = Position;
				}
				else
				{
					Vector3 currentPosition = movement.CentreOfAIMovementWorld;
					bool    Breakout        = false;
					if ((movement.PointIsWithinMatrixPerimeterPoint.Value - currentPosition).magnitude < 7)
					{
						Breakout = true;
					}

					//IgnoreMatrixs.Clear();
					//IgnoreMatrixs.AddRange(MovingAroundMatrixs);
					if (Breakout)
					{
						movement.isMovingAroundMatrix     = false;
						movement.travelToWorldPOSOverride = null;
						movement.IgnoreMatrixs.Clear();
						movement.IgnoreMatrixs.AddRange(movement.MovingAroundMatrixs);
						movement.ClosestCashed                       = null;
						movement.MatrixMoveAroundCurrentTargetCorner = null;
						movement.MovingAroundMatrixs.Clear();
						movement.PointIsWithinMatrixPerimeterPoint = null;
						return;
					}
				}
			}

			BetterBounds
				thisBigBound =
					movement.MetaTileMap.matrix.MatrixInfo.WorldBounds
					        .ExpandAllDirectionsBy(10); //TODO Handle if there are connected matrixes
			foreach (KeyValuePair<int, MatrixInfo> Matrix in MatrixManager.Instance.ActiveMatrices)
			{
				if ((Matrix.Value.WorldBounds.center - movement.CentreOfAIMovementWorld).magnitude > 1000)
				{
					continue;
				}

				if (Matrix.Value == MatrixManager.Instance.spaceMatrix.MatrixInfo)
				{
					continue;
				}

				if (Matrix.Value == movement.MetaTileMap.matrix.MatrixInfo)
				{
					continue;
				}

				if (movement.IgnoreMatrixs.Contains(Matrix.Value))
				{
					continue;
				}

				if (!Matrix.Value.Matrix.AIShuttleShouldAvoid)
				{
					continue;
				}

				if (movement.MovingAroundMatrixs.Contains(Matrix.Value))
				{
					continue;
				}

				BetterBounds OtherBigBound = Matrix.Value.WorldBounds.ExpandAllDirectionsBy(10);
				if (thisBigBound.Intersects(OtherBigBound, out BetterBounds Overlap))
				{
					if (movement.MovingAroundMatrixs.Count == 0) //reset
					{
						movement.IgnoreMatrixs.Clear();
					}

					movement.MovingAroundMatrixs.Add(Matrix.Value);
					foreach (MatrixInfo NavigatingMatrix in movement.MovingAroundMatrixs)
					{
						OtherBigBound = OtherBigBound.Combine(NavigatingMatrix.WorldBounds.ExpandAllDirectionsBy(10));
					}

					//SO
					//now How to pick a corner to go to
					OtherBigBound = OtherBigBound.ExpandAllDirectionsBy(40);
					movement.SetMatrixCorners(OtherBigBound);
					Vector3 Closest       = OtherBigBound.Minimum;
					Vector3 DistanceToUse = movement.CentreOfAIMovementWorld;
					if (movement.ClosestCashed != null)
					{
						DistanceToUse = movement.ClosestCashed.Value;
					}

					float BestDistance = (DistanceToUse - Closest).magnitude;
					int   tempCorner   = 0;
					movement.MatrixMoveAroundCurrentTargetCorner = 0;
					foreach (Vector3 Corner in OtherBigBound.Corners())
					{
						float Distance = (DistanceToUse - Corner).magnitude;
						if (BestDistance > Distance)
						{
							BestDistance                                 = Distance;
							Closest                                      = Corner;
							movement.MatrixMoveAroundCurrentTargetCorner = tempCorner;
						}

						tempCorner++;
					}

					movement.MatrixMoveAroundCurrentTargetCorner--;
					if (movement.MatrixMoveAroundCurrentTargetCorner < 0)
					{
						movement.MatrixMoveAroundCurrentTargetCorner = 3;
					}

					//Loggy.Error("matrix corner" + MatrixMoveAroundCurrentTargetCorner);
					Closest = OtherBigBound.GetClosestPerimeterPoint(DistanceToUse);
					movement.PointIsWithinMatrixPerimeterPoint =
						OtherBigBound.GetClosestPerimeterPoint(movement.TravelToWorldPOSMatrixTraversall);
					//SO is The closest if it's big, may result in the Side swapping, the problem is and that means going through a matrix
					//If it's a step configurations
					movement.NavigatingAroundBetterBounds = OtherBigBound;
					Vector3Int Position = Closest.RoundToInt();
					if (movement.ClosestCashed == null)
					{
						movement.ClosestCashed = Closest;
					}

					Position.z                        = 0;
					movement.travelToWorldPOSOverride = Position;
					movement.isMovingAroundMatrix     = true;
				}
			}
		}
	}
}