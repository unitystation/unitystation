using System;
using System.Collections.Generic;
using UnityEngine;
using US13.Core.Transform;
using US13.Objects.Consoles;
using Util;

namespace US13.Shuttles
{
	[Serializable]
	public class MatrixMovementPropulsion : IMatrixMovementPropulsion
	{
		// Use the already collected matrices. SetThrusterStrength would rebuild the
		// shared movement set while the server is still simulating this step.
		public static void DriveAutopilot(NetworkedMatrixMove movement, HashSet<NetworkedMatrixMove> matrices, List<Thruster> driven)
		{
			Vector2 direction = movement.AutopilotRequestedVelocity.normalized;
			if (direction == Vector2.zero || movement.MoveCoolDown > 0) return;

			foreach (var part in matrices)
			{
				bool enabled = part != movement || part.ShuttleConsuls.Count == 0;
				foreach (var console in part.ShuttleConsuls)
				{
					if (part != movement && (!console.EngineSupport || console.shuttleConsoleState == ShuttleConsoleState.Off))
					{
						enabled = false;
						break;
					}
					if (console.CanDriveEngines) enabled = true;
				}
				if (!enabled) continue;

				foreach (var thruster in part.ConnectedThrusters)
				{
					if (thruster == null || !thruster.isActiveAndEnabled || thruster.Rotatable == null ||
					    thruster.pipeData == null || thruster.MaxMolesUseda <= 0) continue;

					// RCS uses the exhaust direction in world space.
					float throttle = Mathf.Clamp01(-Vector2.Dot(thruster.Rotatable.WorldDirection, direction));
					if (throttle < 0.00001f) continue;
					if (thruster.TryAutopilotThrottle(movement, throttle)) driven.Add(thruster);
				}
			}
		}

		public void TurnOffAllThrusters(NetworkedMatrixMove movement)
		{
			foreach (Thruster Thruster in movement.ConnectedThrusters)
			{
				Thruster.SetTargetMolesUsed(Thruster.MaxMolesUseda * 0);
			}
		}

		public void InternalSetThrusterStrength(NetworkedMatrixMove movement, Thruster.ThrusterDirectionClassification Direction, float Multiplier)
		{
			if (movement.SpinneyMode || Direction == Thruster.ThrusterDirectionClassification.Up ||
			    Direction == Thruster.ThrusterDirectionClassification.Down)
			{
				foreach (Thruster Thruster in movement.ConnectedThrusters)
				{
					if (Thruster.ThisThrusterDirectionClassification == Direction)
					{
						Thruster.SetTargetMolesUsed(Thruster.MaxMolesUseda * Multiplier);
					}
				}
			}
			else
			{
				foreach (Thruster Thruster in movement.ConnectedThrusters)
				{
					if (Thruster.ThisThrusterDirectionClassification != Thruster.ThrusterDirectionClassification.Up &&
					    Thruster.ThisThrusterDirectionClassification != Thruster.ThrusterDirectionClassification.Down)
					{
						Thruster.SetTargetMolesUsed(Thruster.MaxMolesUseda * 0);
					}
				}

				if (Multiplier < 0.9f)
				{
					return;
				}

				//var CurrentOrientation = TargetOrientation;
				// 1 — Calculate signed angle (ALWAYS CORRECT, handles 0–360 wrap)
				float currentZ = movement.TargetTransform.eulerAngles.z;
				float targetZ  = movement.TargetOrientation.To360Z();
				if (movement.TargetOrientation == OrientationEnum.Default)
				{
					targetZ = movement.TargetTransform.eulerAngles.z;
				}

				float zdiff = Mathf.DeltaAngle(currentZ, targetZ);
				if (zdiff > 10)
				{
					if (Direction == Thruster.ThrusterDirectionClassification.Left)
					{
						return;
					}
				}
				else if (zdiff < -10)
				{
					if (Direction == Thruster.ThrusterDirectionClassification.Right)
					{
						return;
					}
				}

				OrientationEnum CurrentOrientation = currentZ.Angle360ToOrientationEnum();
				// 2 — Determine current orientation enum
				if (movement.TargetOrientation != OrientationEnum.Default)
				{
					CurrentOrientation = movement.TargetOrientation;
				}

				movement.TargetOrientation = GetNextOrientation(CurrentOrientation, Direction);
			}
		}

		private static OrientationEnum GetNextOrientation(OrientationEnum current, Thruster.ThrusterDirectionClassification dir)
		{
			if (dir == Thruster.ThrusterDirectionClassification.Right)
			{
				return current switch
				{
					OrientationEnum.Up_By0      => OrientationEnum.Right_By270,
					OrientationEnum.Right_By270 => OrientationEnum.Down_By180,
					OrientationEnum.Down_By180  => OrientationEnum.Left_By90,
					_                           => OrientationEnum.Up_By0
				};
			}

			// LEFT
			return current switch
			{
				OrientationEnum.Up_By0     => OrientationEnum.Left_By90,
				OrientationEnum.Left_By90  => OrientationEnum.Down_By180,
				OrientationEnum.Down_By180 => OrientationEnum.Right_By270,
				_                          => OrientationEnum.Up_By0
			};
		}

		public void SetThrusterStrength(NetworkedMatrixMove movement, Thruster.ThrusterDirectionClassification Direction, float Multiplier, bool RespectConsuls)
		{
			movement.TheReusingSet.Clear();
			movement.TheReusingSetVisited.Clear();
			HashSet<NetworkedMatrixMove> Matrixes = movement.GetAllNetworkedMatrixMove(movement.TheReusingSet, RespectConsuls, movement, movement.TheReusingSetVisited);

			foreach (NetworkedMatrixMove move in Matrixes)
			{
				move.InternalSetThrusterStrength(Direction, Multiplier);
			}

			movement.KnockdownFromThrusterStrength(Multiplier, Matrixes);
		}

		public void AddThruster(NetworkedMatrixMove movement, Thruster thruster)
		{
			if (movement.ConnectedThrusters.Contains(thruster) == false)
			{
				movement.ConnectedThrusters.Add(thruster);
			}
		}

		public void RemoveThruster(NetworkedMatrixMove movement, Thruster thruster)
		{
			if (movement.ConnectedThrusters.Contains(thruster))
			{
				movement.ConnectedThrusters.Remove(thruster);
			}
		}

		public void RcsMove(NetworkedMatrixMove movement, Orientation GlobalMoveDirection)
		{
			movement.RcsMove(GlobalMoveDirection.LocalVector.ToOrientationEnum());
		}

		public void RcsMove(NetworkedMatrixMove movement, OrientationEnum GlobalMoveDirection, bool ISAImove = false)
		{
			if (ISAImove)
			{
				if (movement.WorldCurrentVelocity.magnitude > movement.AIRCSDragMovement ||
				    Mathf.Abs(movement.CurrentTorque) > movement.AIRCSDragMovement ||
				    movement.TargetOrientation != OrientationEnum.Default)
				{
					return;
				}
			}
			else
			{
				if (movement.WorldCurrentVelocity.magnitude > movement.RCSDragMovement ||
				    Mathf.Abs(movement.CurrentTorque) > movement.RCSDragMovement ||
				    movement.TargetOrientation != OrientationEnum.Default)
				{
					return;
				}
			}

			bool HasThrusterDirection = false;
			movement.TheReusingSet.Clear();
			movement.TheReusingSetVisited.Clear();
			HashSet<NetworkedMatrixMove> Matrixes = movement.GetAllNetworkedMatrixMove(movement.TheReusingSet, true, movement, movement.TheReusingSetVisited);
			movement.TheReusingConnectedThrusters.Clear();

			List<Thruster> thrusters = movement.GetThrusters(Matrixes, movement.TheReusingConnectedThrusters);
			if (movement.RCSRequiresThrusters)
			{
				foreach (Thruster thruster in thrusters)
				{
					if (((Vector3)thruster.Rotatable.WorldDirection).ToOrientationEnum() != GlobalMoveDirection.ToOpposite()) continue;

					HasThrusterDirection = true;
					break;
				}
			}
			else
			{
				HasThrusterDirection = true;
			}

			if (HasThrusterDirection == false) return;
			foreach (NetworkedMatrixMove Matrix in Matrixes)
			{
				Matrix.WorldCurrentVelocity += GlobalMoveDirection.ToLocalVector3();
			}
		}
	}
}