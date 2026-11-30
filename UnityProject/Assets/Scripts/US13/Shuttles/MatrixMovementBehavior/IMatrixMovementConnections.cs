using System.Collections.Generic;
using UnityEngine;

namespace US13.Shuttles
{
	/// <summary>
	///     Discovers connected matrices and aggregates their mass, centre of mass and thrusters.
	///     Implementations receive the owning movement component so they can share its existing state.
	/// </summary>
	public interface IMatrixMovementConnections
	{
		bool IsConnectedToShuttle(NetworkedMatrixMove movement, NetworkedMatrixMove NetMove);

		HashSet<NetworkedMatrixMove> GetAllNetworkedMatrixMove(NetworkedMatrixMove movement,
		                                                       HashSet<NetworkedMatrixMove> ToUse, bool RespectConsuls,
		                                                       NetworkedMatrixMove OriginMove,
		                                                       HashSet<NetworkedMatrixMove> Visited);

		Vector3 GetAllCentreOfMass(NetworkedMatrixMove movement, HashSet<NetworkedMatrixMove> ToUseMatrixMove);
		float   GetAllMass(NetworkedMatrixMove movement, HashSet<NetworkedMatrixMove> ToUseMatrixMove);

		List<Thruster> GetThrusters(NetworkedMatrixMove movement, HashSet<NetworkedMatrixMove> ToUseMatrixMove,
		                            List<Thruster> thrusters);

		void AddConnector(NetworkedMatrixMove movement, ShuttleConnector ShuttleConnector);
		void RemoveConnector(NetworkedMatrixMove movement, ShuttleConnector ShuttleConnector);
	}
}