namespace US13.Shuttles
{
	/// <summary>
	/// Steers toward the owner's destination and plans routes around other matrices.
	/// Uses the owner's movement API so selected propulsion and dynamics implementations participate.
	/// </summary>
	public interface IMatrixMovementAutopilot
	{
		void MonitorAutopilot(NetworkedMatrixMove movement);
		void CheckMatrixRoute(NetworkedMatrixMove movement);
	}
}