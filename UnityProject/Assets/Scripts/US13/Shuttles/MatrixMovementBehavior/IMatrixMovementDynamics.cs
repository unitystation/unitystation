using System.Collections.Generic;
using UnityEngine;

namespace US13.Shuttles
{
	/// <summary>
	///  Integrates thrust, momentum, drag, tile alignment and rotation for a connected group.
	/// </summary>
	public interface IMatrixMovementDynamics
	{
		/// <returns>
		/// Whether the connected matrices need their local/world conversion refreshed.
		/// </returns>
		bool    Simulate(NetworkedMatrixMove movement, float DeltaTimeSeconds, HashSet<NetworkedMatrixMove> Matrixes, List<Thruster> Thrusters, float AllMass, Vector3 WoldCentreOfMass);

		void    AligneToTiles   (NetworkedMatrixMove movement, float DeltaTimeSeconds, HashSet<NetworkedMatrixMove> Matrixes);
		bool    DragCalculations(NetworkedMatrixMove movement, float DeltaTimeSeconds, bool AllRCSModeActive, bool SlowDrag);
		Vector3 ApplyDragTo     (NetworkedMatrixMove movement, Vector3 CurrentMomentum, float Drag, float deltaTimeSeconds);
		float   ApplyDragTo     (NetworkedMatrixMove movement, float CurrentMomentum, float Drag, float deltaTimeSeconds);
	}
}