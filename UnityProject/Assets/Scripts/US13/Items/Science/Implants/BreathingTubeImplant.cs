using Mirror;
using NaughtyAttributes;
using UnityEngine;
using US13.HealthV2.Living;
using Util;

namespace US13.Items.Science.Implants
{
	[System.Serializable]
	public class BreathingTubeImplant : BodyPartBehavior
	{
		public override ObjectData NetworkedData
		{
			get => (ObjectData) CurrentNetworkState;
			set => CurrentNetworkState = (NetworkState) value;
		}

		public override void ReadState(NetworkReader reader) => CurrentNetworkState.Read(reader);
		public override void WriteState(NetworkWriter writer) => CurrentNetworkState.Write(writer);

		public NetworkState CurrentNetworkState;

		public bool isEMPed
		{
			get => CurrentNetworkState.isEMPed;
			private set
			{
				if (CurrentNetworkState.isEMPed != value)
				{
					Owner.MarkDirty(this);
				}

				CurrentNetworkState.isEMPed = value;
			}
		}

		public bool isEMPVunerable = false;

		[ShowIf("isEMPVunerable")]
		public int EMPResistance = 2;

		public override void OnAddedToBody(LivingHealthMasterBase livingHealth)
		{
			RelatedPart.HealthMaster.RespiratorySystem.AddImplant(this);
		}

		public override void OnRemovedFromBody(LivingHealthMasterBase livingHealth, GameObject source = null)
		{
			RelatedPart.HealthMaster.RespiratorySystem.RemoveImplant(this);
		}

		public override void OnEmp(int strength)
		{
			if (isEMPVunerable == false) return;

			if (EMPResistance == 0 || DMMath.Prob(100f / EMPResistance))
			{
				isEMPed = true;
			}
		}

		[System.Serializable]
		public class NetworkState : ObjectData
		{
			public bool isEMPed;

			public override void Write(NetworkWriter writer)
			{
				writer.WriteBool(isEMPed);
			}

			public override void Read(NetworkReader reader)
			{
				isEMPed = reader.ReadBool();
			}
		}


		public override void ApplyNetworkState(ObjectData olddData)
		{

		}

	}
}
