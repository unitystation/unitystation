using System;
using System.Collections.Generic;
using US13.Managers.MatrixManager;

namespace US13.Shuttles
{
	[Serializable]
	public class MatrixMovementCollisionSafety : IMatrixMovementCollisionSafety
	{
		public void CheckCollisions(NetworkedMatrixMove movement)
		{
			if (!movement.SpinneyMode)
			{
				return;
			}

			if (!movement.Safety)
			{
				return;
			}

			//Basically the air movement
			BetterBounds thisBigBound = movement.MetaTileMap.matrix.MatrixInfo.WorldBounds.ExpandAllDirectionsBy(10);
			foreach (KeyValuePair<int, MatrixInfo> Matrix in MatrixManager.Instance.ActiveMatrices)
			{
				if ((Matrix.Value.WorldBounds.center - movement.CentreOfAIMovementWorld).magnitude > 1000)
				{
					continue;
				}

				if (Matrix.Value == MatrixManager.Instance.spaceMatrix.MatrixInfo)
				{
					continue;
				}

				if (Matrix.Value == movement.MetaTileMap.matrix.MatrixInfo)
				{
					continue;
				}

				if (movement.TheReusingSet.Contains(Matrix.Value.MatrixMove.NetworkedMatrixMove))
				{
					continue;
				}

				BetterBounds OtherBigBound = Matrix.Value.WorldBounds.ExpandAllDirectionsBy(10);
				if (thisBigBound.Intersects(OtherBigBound, out BetterBounds Overlap))
				{
					movement.WorldCurrentVelocity =
						movement.WorldCurrentVelocity.normalized * (movement.SpinneyThreshold - 1);
				}
			}
		}
	}
}