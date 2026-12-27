using Mirror;
using UnityEngine;
using US13.Core.Physics;
using US13.HealthV2.Living;
using US13.Player.MovementV2;
using Util;

namespace US13.Items.Implants.Organs
{
	[System.Serializable]
	public class BodyPartCustomMovement : BodyPartBehavior
	{
		public override ObjectData NetworkedData
		{
			get => (ObjectData) CurrentNetworkState;
			set => CurrentNetworkState = (NetworkState) value;
		}

		public NetworkState CurrentNetworkState;

		public override void ReadState(NetworkReader reader) => CurrentNetworkState.Read(reader);
		public override void WriteState(NetworkWriter writer) => CurrentNetworkState.Write(writer);

		[System.Serializable]
		public class NetworkState : ObjectData
		{
			public uint RelatedHealth;

			public override void Write(NetworkWriter writer)
			{
				writer.WriteUInt(RelatedHealth);
			}

			public override void Read(NetworkReader reader)
			{
				RelatedHealth = reader.ReadUInt();
			}
		}

		public uint RelatedHealth
		{
			get => CurrentNetworkState.RelatedHealth;
		}


		public ICustomTilePassable ICustomTilePassable;

		public override void OnAddedToBody(LivingHealthMasterBase livingHealth)
		{
			SyncBody(RelatedHealth, livingHealth.netId);
			base.OnAddedToBody(livingHealth);
		}

		public override void OnRemovedFromBody(LivingHealthMasterBase livingHealth, GameObject source = null)
		{
			SyncBody(RelatedHealth, NetId.Empty);
			base.OnRemovedFromBody(livingHealth, source);
		}

		public void SyncBody(uint oldv, uint newv)
		{
			if (CurrentNetworkState.RelatedHealth != newv)
			{
				Owner.MarkDirty(this);
			}

			CurrentNetworkState.RelatedHealth = newv;

			if (oldv != NetId.Empty)
			{
				var Object = oldv.NetIdToGameObject().GetComponent<MovementSynchronisation>();
				Object.ICustomTilePassable = null;
			}


			if (newv != NetId.Empty)
			{
				var Object = newv.NetIdToGameObject().GetComponent<MovementSynchronisation>();
				Object.ICustomTilePassable = ICustomTilePassable;
			}
		}

		public override void OnInitialize()
		{
			base.OnInitialize();
			ICustomTilePassable = GetComponent<ICustomTilePassable>();
		}

		public override void ApplyNetworkState( ObjectData OldData)
		{
			if (isClient) SyncBody(((NetworkState)OldData).RelatedHealth, CurrentNetworkState.RelatedHealth);
		}
	}
}