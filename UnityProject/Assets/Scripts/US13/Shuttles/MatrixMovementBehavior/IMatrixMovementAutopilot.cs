using UnityEngine;

namespace US13.Shuttles
{
	/// <summary>
	/// Steers toward the owner's destination and plans routes around other matrices.
	/// Runs on the controlling matrix after its connected hulls and simulation interval are recorded.
	/// </summary>
	public interface IMatrixMovementAutopilot
	{
		/// <summary>
		/// Issue the current step's velocity and facing commands.
		/// </summary>
		void MonitorAutopilot(NetworkedMatrixMove movement);

		/// <summary>
		/// Choose a collision-checked world-axis velocity when thrusts are unavailable.
		/// </summary>
		Vector2 GetFallbackVelocity(NetworkedMatrixMove movement);

		/// <summary>
		/// Recheck the route against current world bounds without advancing the simulation.
		/// </summary>
		void CheckMatrixRoute(NetworkedMatrixMove movement);
	}
}