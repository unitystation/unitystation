namespace US13.Shuttles
{
	/// <summary>
	///     Applies proximity safety limits while a matrix is moving at high speed.
	/// </summary>
	public interface IMatrixMovementCollisionSafety
	{
		void CheckCollisions(NetworkedMatrixMove movement);
	}
}