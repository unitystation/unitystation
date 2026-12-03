using System;
using System.Collections.Generic;
using UnityEngine;
using US13.Objects.Consoles;
using Util;

namespace US13.Shuttles
{
	[Serializable]
	public class MatrixMovementConnections : IMatrixMovementConnections
	{
		public bool IsConnectedToShuttle(NetworkedMatrixMove movement, NetworkedMatrixMove NetMove)
		{
			movement.TheReusingSet.Clear();
			movement.TheReusingSetVisited.Clear();
			HashSet<NetworkedMatrixMove> Matrixes =
				movement.GetAllNetworkedMatrixMove(movement.TheReusingSet, false, movement,
				                                   movement.TheReusingSetVisited);
			return Matrixes.Contains(NetMove);
		}

		public HashSet<NetworkedMatrixMove> GetAllNetworkedMatrixMove(NetworkedMatrixMove movement, HashSet<NetworkedMatrixMove> ToUse, bool RespectConsuls, NetworkedMatrixMove OriginMove, HashSet<NetworkedMatrixMove> Visited)
		{
			if (Visited.Contains(movement))
			{
				return ToUse;
			}

			bool AddThisMatrix = true;
			if (OriginMove != movement)
			{
				if (RespectConsuls)
				{
					foreach (ShuttleConsole Consul in movement.ShuttleConsuls)
					{
						if (!Consul.EngineSupport)
						{
							AddThisMatrix = false;
						}
					}
				}
			}

			if (AddThisMatrix)
			{
				ToUse.Add(movement);
			}

			Visited.Add(movement);
			foreach (ShuttleConnector ConnectedShuttleConnector in movement.ConnectedShuttleConnectors)
			{
				if (ConnectedShuttleConnector.ConnectedToConnector?.RelatedMove?.NetworkedMatrixMove == null)
				{
					continue;
				}

				ConnectedShuttleConnector.ConnectedToConnector.RelatedMove.NetworkedMatrixMove
				                         .GetAllNetworkedMatrixMove(ToUse, RespectConsuls, OriginMove, Visited);
			}

			return ToUse;
		}

		public Vector3 GetAllCentreOfMass(NetworkedMatrixMove movement, HashSet<NetworkedMatrixMove> ToUseMatrixMove)
		{
			float   TotalMass = 0;
			Vector3 Positions = Vector3.zero;
			foreach (NetworkedMatrixMove MatrixMove in ToUseMatrixMove)
			{
				Positions += MatrixMove.CentreOfMass.ToWorld(MatrixMove.MetaTileMap.matrix) * MatrixMove.Mass;
				TotalMass += MatrixMove.Mass;
			}

			return Positions / TotalMass;
		}

		public float GetAllMass(NetworkedMatrixMove movement, HashSet<NetworkedMatrixMove> ToUseMatrixMove)
		{
			float mass = 0;
			foreach (NetworkedMatrixMove MatrixMove in ToUseMatrixMove)
			{
				mass += MatrixMove.Mass;
			}

			return mass;
		}

		public List<Thruster> GetThrusters(NetworkedMatrixMove movement, HashSet<NetworkedMatrixMove> ToUseMatrixMove,
		                                   List<Thruster> thrusters)
		{
			foreach (NetworkedMatrixMove MatrixMove in ToUseMatrixMove)
			{
				thrusters.AddRange(MatrixMove.ConnectedThrusters);
			}

			return thrusters;
		}

		public void AddConnector(NetworkedMatrixMove movement, ShuttleConnector ShuttleConnector)
		{
			if (!movement.ConnectedShuttleConnectors.Contains(ShuttleConnector))
			{
				movement.ConnectedShuttleConnectors.Add(ShuttleConnector);
			}
		}

		public void RemoveConnector(NetworkedMatrixMove movement, ShuttleConnector ShuttleConnector)
		{
			if (movement.ConnectedShuttleConnectors.Contains(ShuttleConnector))
			{
				movement.ConnectedShuttleConnectors.Remove(ShuttleConnector);
			}
		}
	}
}