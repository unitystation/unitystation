using System.Collections.Generic;
using NaughtyAttributes;
using UnityEngine;
using US13.Managers.NetworkManagement;

namespace US13.Shuttles
{
	public class EscapePodGuidanceSystem : AutopilotShipMachine
	{
		public float MinLaunchDistance = 250f;
		public float MaxLaunchDistance = 400f;

		public static List<EscapePodGuidanceSystem> EscapePods = new();

		//Pods can't reverse, so only spread the heading a little either side of forward
		public float MaxLaunchAngle = 30f;

		public override void Start()
		{
			base.Start();
			EscapePods.Add(this);
		}

		public void OnDestroy()
		{
			EscapePods.Remove(this);
		}


		[Button]
		public void MoveToCentcom()
		{
			if (!CustomNetworkManager.IsServer)
			{
				return;
			}

			BeginDeparture(null);
		}

		public override void ReachedEndOfOutBuoyChain(GuidanceBuoy GuidanceBuoy)
		{
			base.ReachedEndOfOutBuoyChain(GuidanceBuoy);
			MoveToFarPosition(GuidanceBuoy.transform.position);
		}

		private void MoveToFarPosition(Vector3 origin)
		{
			Vector2 forward   = mm.transform.up;
			float   angle     = Random.Range(-MaxLaunchAngle, MaxLaunchAngle);
			var     direction = (Vector2)(Quaternion.Euler(0, 0, angle) * forward);
			float   distance  = Random.Range(MinLaunchDistance, MaxLaunchDistance);

			MoveToPosition(origin + (Vector3)(direction * distance));
		}
	}
}