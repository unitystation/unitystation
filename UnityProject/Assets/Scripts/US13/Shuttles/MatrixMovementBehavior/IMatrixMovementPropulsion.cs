using US13.Core.Transform;

namespace US13.Shuttles
{
	/// <summary>
	/// Controls thruster registration, thrust commands and RCS movement across connected matrices.
	/// </summary>
	public interface IMatrixMovementPropulsion
	{
		void TurnOffAllThrusters(NetworkedMatrixMove movement);
		void InternalSetThrusterStrength(NetworkedMatrixMove movement, Thruster.ThrusterDirectionClassification Direction, float Multiplier);
		void SetThrusterStrength(NetworkedMatrixMove movement, Thruster.ThrusterDirectionClassification Direction, float Multiplier, bool RespectConsuls);
		void AddThruster(NetworkedMatrixMove movement, Thruster Thruster);
		void RemoveThruster(NetworkedMatrixMove movement, Thruster Thruster);
		void RcsMove(NetworkedMatrixMove movement, Orientation GlobalMoveDirection);
		void RcsMove(NetworkedMatrixMove movement, OrientationEnum GlobalMoveDirection, bool ISAImove = false);
	}
}