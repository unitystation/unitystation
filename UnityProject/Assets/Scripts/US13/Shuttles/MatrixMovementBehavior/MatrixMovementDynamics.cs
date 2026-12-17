using System;
using System.Collections.Generic;
using UnityEngine;
using US13.Core.Transform;
using US13.Managers;
using Util;

namespace US13.Shuttles
{
	[Serializable]
	public class MatrixMovementDynamics : IMatrixMovementDynamics
	{
		public bool Simulate(NetworkedMatrixMove movement, float DeltaTimeSeconds,
		                     HashSet<NetworkedMatrixMove> Matrixes, List<Thruster> Thrusters, float AllMass,
		                     Vector3 WoldCentreOfMass)
		{
			bool autopilot = movement.AutopilotControlsStep;
			Vector3 request = movement.AutopilotRequestedVelocity;
			if (autopilot && movement.AutopilotUsingFallback)
			{
				// A powered engine must not inherit the free-flight speed.
				movement.WorldCurrentVelocity = Vector3.zero;
				movement.AutopilotUsingFallback = false;
			}

			if (autopilot && (request == Vector3.zero || movement.MoveCoolDown > 0))
			{
				movement.WorldCurrentVelocity = Vector3.zero;
				if (movement.MoveCoolDown > 0)
				{
					movement.MoveCoolDown = Mathf.Max(0, movement.MoveCoolDown - DeltaTimeSeconds);
					return false;
				}

				if (movement.TargetOrientation != OrientationEnum.Default)
				{
					if (!movement.AutopilotCanTurn) return false;
					float remaining = Mathf.DeltaAngle(movement.TargetTransform.eulerAngles.z,
					                                  movement.TargetOrientation.ToQuaternion().eulerAngles.z);
					float limit = movement.rotationSpeed * DeltaTimeSeconds;
					movement.TransformUpdateRotate(movement.CentreOfAIMovementWorld,
					                               Mathf.Clamp(remaining, -limit, limit), false, Matrixes);
					if (Mathf.Abs(remaining) <= limit) movement.TargetOrientation = OrientationEnum.Default;
				}
				return false;
			}

			Vector3 WorldPivot       = Vector2.zero;
			float   sumThrust        = 0;
			if (!autopilot && movement.SpinneyMode)
			{
				foreach (Thruster Thruster in Thrusters)
				{
					float ThrusterMagnitude = Thruster.WorldThrustDirectionAndMagnitude.magnitude;
					if (Mathf.Abs(ThrusterMagnitude) > 0 && Mathf.Abs(sumThrust + ThrusterMagnitude) > float.Epsilon)
					{
						float ScalerThrusterMagnitude = ThrusterMagnitude / (ThrusterMagnitude + sumThrust);
						WorldPivot = Vector2.Lerp(WorldPivot, Thruster.transform.position, ScalerThrusterMagnitude);
					}

					sumThrust += ThrusterMagnitude;
				}

				float MassMagnitude = AllMass; //Because your mass doesn't like being moved and counterbalances it
				/*
			if (Mathf.Abs(MassMagnitude) > 0 && Mathf.Abs(sumThrust + MassMagnitude) > float.Epsilon)
			{
				var ScalerThrusterMagnitude =
					MassMagnitude
					/
					(MassMagnitude + sumThrust);


				WorldPivot = Vector2.Lerp(WorldPivot, WoldCentreOfMass, ScalerThrusterMagnitude);
			}
			*/
				float sumTorques    = 0;
				foreach (Thruster Thruster in Thrusters)
				{
					// Calculate the torque using the cross product to consider the position
					float torque = Vector3.Cross(WorldPivot - Thruster.transform.position,
					                             Thruster.WorldThrustDirectionAndMagnitude).z;
					sumTorques += torque;
				}

				sumTorques *= DeltaTimeSeconds;
				if (Mathf.Abs(sumTorques) > 0 && Mathf.Abs(movement.CurrentTorque + sumTorques) > float.Epsilon)
				{
					float ScalerSumTorques = sumTorques / (sumTorques + movement.CurrentTorque);
					movement.currentLocalPivot = Vector2.Lerp(movement.currentLocalPivot,
					                                          WorldPivot.ToLocal(movement.MetaTileMap.matrix),
					                                          ScalerSumTorques);
				}

				Vector3 PivotDifference =
					WoldCentreOfMass - movement.currentLocalPivot.ToWorld(movement.MetaTileMap.matrix);
				float MomentumStrength = PivotDifference.magnitude * movement.CurrentTorque * DeltaTimeSeconds;
				movement.CurrentTorque += sumTorques / AllMass;
				if (PivotDifference.magnitude > 0 && MomentumStrength > 0)
				{
					float TorquesDifference      = sumTorques / AllMass;
					float ScalerMomentumStrength = MomentumStrength / (MomentumStrength + TorquesDifference);
					movement.currentLocalPivot = Vector2.Lerp(movement.currentLocalPivot,
					                                          WoldCentreOfMass.ToLocal(movement.MetaTileMap.matrix),
					                                          ScalerMomentumStrength);
					//TODO Balance the WorldCurrentVelocity added Because it doesn't seem to be strong enough whenTwo shuttle split apart meybe 2x Faster?
					movement.WorldCurrentVelocity += new Vector3(-PivotDifference.y, PivotDifference.x, 0).normalized *
					                                 (ScalerMomentumStrength * (MomentumStrength / AllMass));
				}
			}
			else
			{
				movement.currentLocalPivot = WoldCentreOfMass.ToLocal(movement.MetaTileMap.matrix);
				if (movement.HasMoveToTarget)
				{
					movement.currentLocalPivot = movement.CentreOfAIMovementWorld.ToLocal(movement.MetaTileMap.matrix);
				}
			}

			Vector3 OverallthrustDirection = Vector3.zero;
			if (movement.MoveCoolDown == 0)
			{
				foreach (Thruster thruster in Thrusters)
				{
					// Calculate the vector from center of mass to force position
					Vector3 r   = thruster.transform.position - WoldCentreOfMass;
					// Prevent issues with extremely small r values
					float   mag = r.magnitude;
					if (mag < 1e-6)
						// Use a small threshold to check near-zero values
					{
						r = new Vector3(1, 0, 0); // Assign a reasonable default direction (arbitrary but consistent)
					}
					else if (mag < 1)
					{
						r = r.normalized; // Normalize if it's not zero
					}

					// Calculate the component of force along the line connecting force position to center of mass
					Vector3 forceComponent =
						Vector3.Dot(thruster.WorldThrustDirectionAndMagnitude, r) / r.sqrMagnitude * r;
					forceComponent.z       =  0;
					OverallthrustDirection -= forceComponent;
				}

				movement.WorldCurrentVelocity += OverallthrustDirection * DeltaTimeSeconds / AllMass;
			}
			else
			{
				movement.WorldCurrentVelocity *= 0;
				movement.MoveCoolDown         -= DeltaTimeSeconds;
				if (movement.MoveCoolDown < 0)
				{
					movement.MoveCoolDown = 0;
				}
			}

			bool Handbrake = false;
			bool AllRCSModeActive = false;
			foreach (NetworkedMatrixMove Matrix in Matrixes)
			{
				Handbrake |= Matrix.Handbrake;
				AllRCSModeActive |= Matrix.RCSModeActive;
				if (Handbrake && AllRCSModeActive) break;
			}

			if (Handbrake && movement.WorldCurrentVelocity.magnitude > movement.SpinneyThreshold - 1)
			{
				movement.WorldCurrentVelocity -=
					(movement.WorldCurrentVelocity.normalized * (movement.SpinneyThreshold - 1)
					 - movement.WorldCurrentVelocity) * movement.HandbrakeDrag;
			}

			bool DoUpdateLocalPosition = false;
			//HasMoveToTarget
			DoUpdateLocalPosition = movement.DragCalculations(DeltaTimeSeconds, AllRCSModeActive, movement.RCSModeActive || OverallthrustDirection.magnitude < 0.3);
			if (autopilot)
			{
				// Only use speed the engines actually produced along the validated segment.
				// Tile alignment and lateral drift can push a hull into a corridor wall.
				if (AlongRoute(OverallthrustDirection, request) > 0)
				{
					float speed = Mathf.Min(request.magnitude, AlongRoute(movement.WorldCurrentVelocity, request));
					movement.WorldCurrentVelocity = request.normalized * speed;
				}
				else
				{
					movement.StopAutopilotThrust();
					movement.AutopilotUsingFallback = GameConfigManager.GameConfig?.AllowShuttleAutopilotFreeMovementFallback == true;
					movement.WorldCurrentVelocity = movement.AutopilotUsingFallback
						? movement.Autopilot.GetFallbackVelocity(movement) : Vector2.zero;
					if (movement.WorldCurrentVelocity == Vector3.zero) movement.AutopilotBlocked = true;
				}
				if (movement.Autopilot is MatrixMovementAutopilot pilot && pilot.TurnBeforeTravel(movement))
				{
					movement.StopAutopilotThrust();
					movement.WorldCurrentVelocity = Vector3.zero;
					return false;
				}
			}
			else
			{
				movement.AligneToTiles(DeltaTimeSeconds, Matrixes);
			}
			movement.SetTransformPosition(movement.TargetTransform.position + movement.WorldCurrentVelocity * DeltaTimeSeconds, false, Matrixes);
			if (autopilot) return DoUpdateLocalPosition;

			if (movement.DragSpinneyCoolDown > 0)
			{
				movement.DragSpinneyCoolDown -= DeltaTimeSeconds;
				if (movement.DragSpinneyCoolDown < 0) movement.DragSpinneyCoolDown = 0;
			}

			if (movement.SpinneyMode)
			{
				movement.TargetOrientation = OrientationEnum.Default;
				Vector3 KeepMomentum = movement.TargetTransform.worldToLocalMatrix.MultiplyVector(movement.WorldCurrentVelocity * movement.SpinneyTurnVelocityBent);
				movement.WorldCurrentVelocity -= movement.SpinneyTurnVelocityBent * movement.WorldCurrentVelocity;
				movement.TransformUpdateRotate(movement.ObjectLayer.transform.TransformPoint(movement.currentLocalPivot), movement.CurrentTorque * DeltaTimeSeconds, false, Matrixes);
				movement.WorldCurrentVelocity += movement.TargetTransform.localToWorldMatrix.MultiplyVector(KeepMomentum);
				movement.CheckCollisions();
			}
			else if (movement.TargetOrientation != OrientationEnum.Default)
			{
				movement.CurrentTorque = 0;
				// Calculate the rotation step based on the rotation speed and time.deltaTime
				float step = movement.rotationSpeed * DeltaTimeSeconds;
				// Calculate the difference between the target rotation and current rotation
				float angleDifference = Mathf.DeltaAngle(movement.TargetTransform.eulerAngles.z,
				                                         movement.TargetOrientation.ToQuaternion().eulerAngles.z);
				// Determine the rotation direction (clockwise or anticlockwise)
				int direction = angleDifference < 0 ? -1 : 1;
				Vector3 KeepMomentum =
					movement.TargetTransform.worldToLocalMatrix.MultiplyVector(movement.WorldCurrentVelocity);
				bool UpdateConversion = movement.WorldCurrentVelocity.sqrMagnitude == 0;
				// If the difference is small, snap to the target rotation
				if (Mathf.Abs(angleDifference) < step)
				{
					movement.TransformUpdateRotate(movement.ObjectLayer.transform
					                                       .TransformPoint(movement.currentLocalPivot).RoundToInt(),
					                               angleDifference, UpdateConversion, Matrixes);
					movement.TargetOrientation = OrientationEnum.Default;
				}
				else
				{
					// Rotate the object around the pivot using transform.RotateAround
					movement.TransformUpdateRotate(movement.ObjectLayer.transform
					                                       .TransformPoint(movement.currentLocalPivot).RoundToInt(),
					                               direction * movement.rotationSpeed * DeltaTimeSeconds,
					                               UpdateConversion, Matrixes);
				}

				if (!movement.HasMoveToTarget)
				{
					movement.WorldCurrentVelocity =
						movement.TargetTransform.localToWorldMatrix.MultiplyVector(KeepMomentum);
				}
			}
			else
			{
				movement.CurrentTorque = 0;
				// Get the current rotation of the object
				float currentRotation = movement.TargetTransform.eulerAngles.z;
				// Round the current rotation to the nearest 90 degrees to determine the cardinal direction
				float roundedRotation = Mathf.Round(currentRotation / 90) * 90;
				// Determine the target rotation based on the cardinal direction
				float targetRotation  = roundedRotation;
				// Calculate the rotation step based on the rotation speed
				float step            = movement.ShuttleNonSpinneyModeRounding * DeltaTimeSeconds;
				// Calculate the difference between the target rotation and current rotation
				float angleDifference = Mathf.DeltaAngle(movement.TargetTransform.eulerAngles.z, targetRotation);
				// Determine the rotation direction (clockwise or anticlockwise)
				int   direction       = angleDifference < 0 ? -1 : 1;
				// If the difference is small, snap to the target rotation
				if (Mathf.Abs(angleDifference) < step)
				{
					movement.TransformSetEuler(new Vector3(0, 0, targetRotation), false, Matrixes);
				}
				else
					// Rotate the object around the pivot using transform.RotateAround
				{
					movement.TransformUpdateRotate(movement.ObjectLayer.transform
					                                       .TransformPoint(movement.currentLocalPivot),
					                               direction * movement.ShuttleNonSpinneyModeRounding *
					                               DeltaTimeSeconds, false, Matrixes);
				}
			}

			return DoUpdateLocalPosition;
		}

		public static float AlongRoute(Vector3 available, Vector3 request)
		{
			Vector3 direction = request.normalized;
			if (direction == Vector3.zero) return 0;
			float x = Mathf.Abs(direction.x) < 0.00001f ? float.PositiveInfinity : available.x / direction.x;
			float y = Mathf.Abs(direction.y) < 0.00001f ? float.PositiveInfinity : available.y / direction.y;
			return Mathf.Max(0, Mathf.Min(x, y));
		}

		public void AligneToTiles(NetworkedMatrixMove movement, float DeltaTimeSeconds,
		                          HashSet<NetworkedMatrixMove> Matrixes)
		{
			if (!movement.SpinneyMode && movement.TargetOrientation == OrientationEnum.Default)
			{
				Vector3 currentPosition = movement.TargetTransform.position;
				Vector3 alignedPosition = currentPosition;
				if (Mathf.Abs(movement.WorldCurrentVelocity.x) < 0.50f)
				{
					Vector3 Position = currentPosition;
					if (movement.WorldCurrentVelocity.x > 0f)
					{
						Position.x += 0.45f;
					}
					else
					{
						Position.x -= 0.45f;
					}

					Position.x = Mathf.Round(Position.x);
					alignedPosition.x = Mathf.Lerp(currentPosition.x, Position.x,
					                               2 * movement.TileAlignmentSpeed * DeltaTimeSeconds);
				}

				if (Mathf.Abs(movement.WorldCurrentVelocity.y) < 0.50f)
				{
					Vector3 Position = currentPosition;
					if (movement.WorldCurrentVelocity.y > 0)
					{
						Position.y += 0.45f;
					}
					else
					{
						Position.y -= 0.45f;
					}

					Position.y = Mathf.Round(Position.y);
					alignedPosition.y = Mathf.Lerp(currentPosition.y, Position.y,
					                               2 * movement.TileAlignmentSpeed * DeltaTimeSeconds);
				}

				movement.SetTransformPosition(alignedPosition, false, Matrixes);
			}
		}

		public bool DragCalculations(NetworkedMatrixMove movement, float DeltaTimeSeconds, bool AllRCSModeActive,
		                             bool SlowDrag)
		{
			bool DoUpdateLocalPosition = false;
			bool AINoDrag              = movement.HasMoveToTarget && !movement.AutopilotControlsStep && movement.WorldCurrentVelocity.magnitude > 2;
			if (movement.WorldCurrentVelocity.magnitude > 0 && movement.ApplyDrag && !AINoDrag && SlowDrag)
			{
				DoUpdateLocalPosition = true;
				movement.WorldCurrentVelocity =
					movement.ApplyDragTo(movement.WorldCurrentVelocity, movement.Drag, DeltaTimeSeconds);
			}

			if (movement.WorldCurrentVelocity.magnitude > 0 &&
			    movement.WorldCurrentVelocity.magnitude < movement.LowSpeedDragThreshold && !AINoDrag && SlowDrag)
			{
				DoUpdateLocalPosition = true;
				movement.WorldCurrentVelocity =
					movement.ApplyDragTo(movement.WorldCurrentVelocity, movement.LowSpeedDrag, DeltaTimeSeconds);
			}

			if (Mathf.Abs(movement.WorldCurrentVelocity.x) > movement.HighSpeedDragMinimumThreshold &&
			    movement.ApplyDrag && !AINoDrag)
			{
				float MomentumDifference =
					Mathf.Abs(movement.WorldCurrentVelocity.x) - movement.HighSpeedDragMinimumThreshold;
				float DragMultiplier = MomentumDifference /
				                       (movement.HighSpeedDrag100Threshold - movement.HighSpeedDragMinimumThreshold);
				movement.WorldCurrentVelocity.x = movement.ApplyDragTo(movement.WorldCurrentVelocity.x,
				                                                       movement.HighSpeedDrag * DragMultiplier,
				                                                       DeltaTimeSeconds);
			}

			if (Mathf.Abs(movement.WorldCurrentVelocity.y) > movement.HighSpeedDragMinimumThreshold &&
			    movement.ApplyDrag && !AINoDrag)
			{
				float MomentumDifference =
					Mathf.Abs(movement.WorldCurrentVelocity.y) - movement.HighSpeedDragMinimumThreshold;
				float DragMultiplier = MomentumDifference /
				                       (movement.HighSpeedDrag100Threshold - movement.HighSpeedDragMinimumThreshold);
				movement.WorldCurrentVelocity.y = movement.ApplyDragTo(movement.WorldCurrentVelocity.y,
				                                                       movement.HighSpeedDrag * DragMultiplier,
				                                                       DeltaTimeSeconds);
			}

			if (Mathf.Abs(movement.CurrentTorque) > 0 && movement.ApplyDrag && !AINoDrag)
			{
				DoUpdateLocalPosition = true;
				movement.CurrentTorque =
					movement.ApplyDragTo(movement.CurrentTorque, movement.DragTorque, DeltaTimeSeconds);
			}

			//No drifting drag at slow Speed
			if (!movement.AutopilotControlsStep && !movement.SpinneyMode && !AllRCSModeActive &&
			    movement.TargetFaceDirectionOverride == OrientationEnum.Default && !AINoDrag)
			{
				float dotProduct = Vector3.Dot(movement.WorldCurrentVelocity.normalized,
				                               movement.ForwardsDirection.normalized);
				movement.WorldCurrentVelocity =
					movement.ForwardsDirection * (dotProduct * movement.WorldCurrentVelocity.magnitude);
			}

			return DoUpdateLocalPosition;
		}

		public Vector3 ApplyDragTo(NetworkedMatrixMove movement, Vector3 CurrentMomentum, float Drag,
		                           float deltaTimeSeconds)
		{
			float Multiplier = Drag * deltaTimeSeconds;
			if (Drag * deltaTimeSeconds > 1)
			{
				Multiplier = 1;
			}

			CurrentMomentum -= CurrentMomentum * Multiplier;
			return CurrentMomentum;
		}

		public float ApplyDragTo(NetworkedMatrixMove movement, float CurrentMomentum, float Drag,
		                         float deltaTimeSeconds)
		{
			float Multiplier = Drag * deltaTimeSeconds;
			if (Drag * deltaTimeSeconds > 1)
			{
				Multiplier = 1;
			}

			CurrentMomentum -= CurrentMomentum * Multiplier;
			return CurrentMomentum;
		}
	}
}
