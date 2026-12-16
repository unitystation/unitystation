using UnityEngine;
using US13.Shuttles;

namespace US13.Managers.MatrixManager
{
	public class CentralCommandBeacon : MonoBehaviour
	{
		public GuidanceBuoy CentCommGuidanceBuoy;
		private CentComm CentComm;

		void Start()
		{
			CentComm = GameManager.Instance.GetComponent<CentComm>();
			CentComm.GuidanceBeacon = this;
		}

		private void OnDestroy()
		{
			if (CentComm != null && CentComm.GuidanceBeacon == this)
			{
				CentComm.GuidanceBeacon = null;
			}
		}
	}
}