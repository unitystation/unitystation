using System;
using System.Collections.Generic;
using UnityEngine;
using US13.Core.Transform;
using Util;

namespace US13.Shuttles
{
	[Serializable]
	public class MatrixMovementPropulsion : IMatrixMovementPropulsion
	{
		public void TurnOffAllThrusters(NetworkedMatrixMove movement)
		{
			foreach (Thruster Thruster in movement.ConnectedThrusters)
			{
				Thruster.SetTargetMolesUsed(Thruster.MaxMolesUseda * 0);
			}
		}

		public void InternalSetThrusterStrength(NetworkedMatrixMove movement,
		                                        Thruster.ThrusterDirectionClassification Direction, float Multiplier)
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
				if (movement.TargetOrientation != OrientationEnum.Default)
					// 2 — Determine current orientation enum
				{
					CurrentOrientation = movement.TargetOrientation;
				}

				movement.TargetOrientation = GetNextOrientation(CurrentOrientation, Direction);
			}
		}

		private static OrientationEnum GetNextOrientation(OrientationEnum current,
		                                                  Thruster.ThrusterDirectionClassification dir)
		{
			if (dir == Thruster.ThrusterDirectionClassification.Right)
			{
				switch (current)
				{
					case OrientationEnum.Up_By0:
						return OrientationEnum.Right_By270;
					case OrientationEnum.Right_By270:
						return OrientationEnum.Down_By180;
					case OrientationEnum.Down_By180:
						return OrientationEnum.Left_By90;
					default:
						return OrientationEnum.Up_By0;
				}
			}

			// LEFT
			switch (current)
			{
				case OrientationEnum.Up_By0:
					return OrientationEnum.Left_By90;
				case OrientationEnum.Left_By90:
					return OrientationEnum.Down_By180;
				case OrientationEnum.Down_By180:
					return OrientationEnum.Right_By270;
				default:
					return OrientationEnum.Up_By0;
			}
		}

		public void SetThrusterStrength(NetworkedMatrixMove movement,
		                                Thruster.ThrusterDirectionClassification Direction, float Multiplier,
		                                bool RespectConsuls)
		{
			movement.TheReusingSet.Clear();
			movement.TheReusingSetVisited.Clear();
			HashSet<NetworkedMatrixMove> Matrixes =
				movement.GetAllNetworkedMatrixMove(movement.TheReusingSet, RespectConsuls, movement,
				                                   movement.TheReusingSetVisited);
			foreach (NetworkedMatrixMove move in Matrixes)
			{
				move.InternalSetThrusterStrength(Direction, Multiplier);
			}

			movement.KnockdownFromThrusterStrength(Multiplier, Matrixes);
		}

		public void AddThruster(NetworkedMatrixMove movement, Thruster Thruster)
		{
			if (!movement.ConnectedThrusters.Contains(Thruster))
			{
				movement.ConnectedThrusters.Add(Thruster);
			}
		}

		public void RemoveThruster(NetworkedMatrixMove movement, Thruster Thruster)
		{
			if (movement.ConnectedThrusters.Contains(Thruster))
			{
				movement.ConnectedThrusters.Remove(Thruster);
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
			HashSet<NetworkedMatrixMove> Matrixes =
				movement.GetAllNetworkedMatrixMove(movement.TheReusingSet, true, movement,
				                                   movement.TheReusingSetVisited);
			List<Thruster> Thrusters = movement.GetThrusters(Matrixes, movement.TheReusingConnectedThrusters);
			if (movement.RCSRequiresThrusters)
			{
				foreach (Thruster Thruster in Thrusters)
				{
					if (((Vector3)Thruster.Rotatable.WorldDirection).ToOrientationEnum() ==
					    GlobalMoveDirection.ToOpposite())
					{
						HasThrusterDirection = true;
						break;
					}
				}
			}
			else
			{
				HasThrusterDirection = true;
			}

			if (HasThrusterDirection)
			{
				foreach (NetworkedMatrixMove Matrix in Matrixes)
				{
					Matrix.WorldCurrentVelocity += GlobalMoveDirection.ToLocalVector3();
				}
			}
		}
	}
}