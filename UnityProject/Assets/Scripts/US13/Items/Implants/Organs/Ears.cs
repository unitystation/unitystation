using System.Collections;
using Mirror;
using UnityEngine;
using US13.Core.Utils;
using US13.Health.Objects;
using US13.HealthV2;
using US13.HealthV2.Living;
using US13.Items.Traits;
using US13.Managers;
using US13.Managers.UpdateManager;
using US13.Player;
using US13.Systems.Inventory;
using US13.Tilemaps.Behaviours.Layers;
using US13.Tilemaps.Behaviours.Objects;
using Util;

namespace US13.Items.Implants.Organs
{
	[System.Serializable]
	public class Ears : BodyPartBehavior, IItemInOutMovedPlayer, IClientSynchronisedEffect
	{

		[SerializeField]
		private float localChatRange = 14;

		public float DefaultHearing = 1;

		public float PressureMultiplier = 1;
		public float EfficiencyMultiplier => RelatedPart.TotalModified;
		public float MutationMultiplier = 1;

		public override void ReadState(NetworkReader reader) => CurrentNetworkState.Read(reader);
		public override void WriteState(NetworkWriter writer) => CurrentNetworkState.Write(writer);

		public override ObjectData NetworkedData
		{
			get => (ObjectData) CurrentNetworkState;
			set => CurrentNetworkState = (NetworkState) value;
		}

		public NetworkState CurrentNetworkState;


		public float TotalMultiplier //Total deafness Multiplier
		{
			get => CurrentNetworkState.TotalMultiplier;
		}

		public Pickupable Pickupable;
		public RegisterPlayer CurrentlyOn { get; set; }
		bool IItemInOutMovedPlayer.PreviousSetValid { get; set; }

		private IClientSynchronisedEffect Preimplemented => (IClientSynchronisedEffect) this;
		public ItemTrait DeafenProtection;

		private float deafenMultiplier = 1;
		private Coroutine deafenCoroutine;


		public uint OnBodyID
		{
			get => CurrentNetworkState.OnBodyID;
		}

		public uint OnPlayerID => OnBodyID;

		public void SyncOnPlayer(uint PreviouslyOn, uint CurrentlyOn)
		{
			if (CurrentNetworkState.OnBodyID != CurrentlyOn)
			{
				Owner.MarkDirty(this);
			}
			CurrentNetworkState.OnBodyID = CurrentlyOn;
			if (isClient) Preimplemented.ImplementationSyncOnPlayer(PreviouslyOn, CurrentlyOn);
		}

		public override void OnInitialize()
		{
			base.OnInitialize();
			Pickupable = this.GetComponent<Pickupable>();
			RelatedPart.ModifierChange += UpDateTotalValue;
			if (isServer) UpDateTotalValue();
		}

		public override void OnBehaviorDisabled()
		{
			// Unity kills the coroutine when the owner is disabled, so end the deafness here
			// or the ear would stay at 0 until it is deafened again
			if (deafenCoroutine == null) return;
			deafenCoroutine = null;
			deafenMultiplier = 1;
			if (isServer) UpDateTotalValue();
		}

		public override void OnBehaviorDestroyed()
		{
			if (RelatedPart != null) RelatedPart.ModifierChange -= UpDateTotalValue;
			UpdateManager.Remove(CallbackType.PERIODIC_UPDATE, CheckPressure);
		}

		public bool IsValidSetup(RegisterPlayer player)
		{
			if (player == null) return false;
			//Valid if with an organ storage?
			//yeah
			if (Pickupable.ItemSlot == null) return false;

			if (player.PlayerScript.playerHealth.BodyPartStorage !=
			    Pickupable.ItemSlot.ItemStorage.GetRootStorage()) return false;

			//Am I also in the organ storage? E.G Part of the body
			if (RelatedPart.HealthMaster == null) return false;


			//Loggy.LogError("IsValidSetup");
			return true;
		}

		/// <summary>Server only.</summary>
		public bool TryDeafen(GameObject sender, float deafenDuration, bool checkForProtectiveCloth = true)
		{
			if (RelatedPart.ItemAttributes.HasTrait(DeafenProtection))
			{
				return false;
			}

			if (checkForProtectiveCloth)
			{
				if (HasProtectiveCloth())
				{
					return false;
				}
			}

			RelatedPart.TakeDamage(sender, deafenDuration * 0.5f, AttackType.Energy, DamageType.Burn);

			Deafen(deafenDuration);
			return true;
		}

		public bool HasProtectiveCloth()
		{
			var playerStorage = RelatedPart.HealthMaster.playerScript.DynamicItemStorage;
			if (playerStorage == false) return false;

			foreach (var slots in playerStorage.ServerContents)
			{
				if (slots.Key != NamedSlot.ear && slots.Key != NamedSlot.head) continue;
				foreach (ItemSlot onSlots in slots.Value)
				{
					if (onSlots.IsEmpty) continue;
					if (onSlots.ItemAttributes.HasTrait(DeafenProtection))
					{
						return true;
					}
				}
			}
			return false;
		}

		void IItemInOutMovedPlayer.ChangingPlayer(RegisterPlayer HideForPlayer, RegisterPlayer ShowForPlayer)
		{
			if (ShowForPlayer != null)
			{
				if (CurrentNetworkState.OnBodyID != ShowForPlayer.netId)
				{
					Owner.MarkDirty(this);
				}
				CurrentNetworkState.OnBodyID = ShowForPlayer.netId;
			}
			else
			{
				if (CurrentNetworkState.OnBodyID != NetId.Empty)
				{
					Owner.MarkDirty(this);
				}
				CurrentNetworkState.OnBodyID = NetId.Empty;
			}
		}



		public void ApplyDefaultOrCurrentValues(bool Default)
		{
			ApplyDeafness(Default, Default ? DefaultHearing : TotalMultiplier);
		}


		public override void OnRemovedFromBody(LivingHealthMasterBase livingHealth, GameObject source = null)
		{
			UpdateManager.Remove(CallbackType.PERIODIC_UPDATE, CheckPressure);
			(livingHealth as PlayerHealthV2).OrNull()?.playerScript.PlayerStats
				.RemoveModifier(PlayerStats.Stat.LocalChatRange, gameObject.name);
			livingHealth?.HearingAbility?.RemovePosition(this);
		}

		public override void OnAddedToBody(LivingHealthMasterBase livingHealth)
		{
			UpdateManager.Add(CheckPressure, 1);
			(livingHealth as PlayerHealthV2).OrNull()?.playerScript.PlayerStats.AddModifier(PlayerStats.Stat.LocalChatRange, gameObject.name, localChatRange);
			livingHealth?.HearingAbility?.RecordPosition(this, TotalMultiplier);
		}

		private void CheckPressure()
		{
			if (RelatedPart.HealthMaster == null)
			{
				UpdateManager.Remove(CallbackType.PERIODIC_UPDATE, CheckPressure);
				return;
			}

			var localPosition = Matrix.GetLocalPositionFromRootObject(Pickupable.UniversalObjectPhysics);
			var pressure =
				SweetExtensions.RegisterTile(RelatedPart.HealthMaster.playerScript.playerMove.GetRootObject)
					.Matrix.GetMetaDataNode(localPosition)
					.GasMixLocal.Pressure;

			if (pressure > 80)
			{
				if (Mathf.Approximately(PressureMultiplier, 1)) return;
				PressureMultiplier = 1;
				UpDateTotalValue();
			}
			else
			{
				var inModifier = pressure / 80f;
				if (Mathf.Approximately(inModifier, PressureMultiplier)) return;
				PressureMultiplier = pressure / 80f;
				UpDateTotalValue();
			}
		}

		public void ApplyChangesDeafness(float Oldv, float Newv)
		{
			if (CurrentNetworkState.TotalMultiplier != Newv)
			{
				Owner.MarkDirty(this);
			}
			CurrentNetworkState.TotalMultiplier = Newv;

			var Health = RelatedPart?.HealthMaster;
			(RelatedPart?.HealthMaster as PlayerHealthV2).OrNull()?.playerScript?.PlayerStats?.UpdateModifier(PlayerStats.Stat.LocalChatRange, gameObject.name, localChatRange * Newv);
			Health?.HearingAbility?.RecordPosition(this, Newv);
			if (Preimplemented.IsOnLocalPlayer)
			{
				ApplyDeafness(false,TotalMultiplier);
			}
		}

		[NaughtyAttributes.Button()]

		public void UpDateTotalValue()
		{
			if (isServer == false) return; // clients only apply what the server sent
			ApplyChangesDeafness(TotalMultiplier, PressureMultiplier * MutationMultiplier * EfficiencyMultiplier * deafenMultiplier);
		}

		/// <summary>Server only.</summary>
		private void Deafen(float deafenLength)
		{
			if (deafenCoroutine != null) StopCoroutine(deafenCoroutine);
			deafenCoroutine = StartCoroutine(TemporaryDeafen(deafenLength));
		}

		private IEnumerator TemporaryDeafen(float deafenLength)
		{
			deafenMultiplier = 0;
			UpDateTotalValue(); // marks it dirty, so the 0 goes out with the next sync

			yield return new WaitForSeconds(deafenLength);

			deafenMultiplier = 1;
			deafenCoroutine = null;
			UpDateTotalValue();
		}

		public void ApplyDeafness(bool Default, float Value)
		{
			if (Default)
			{
				AudioManager.Instance.MultiInterestFloat.RemovePosition(this);
			}
			else
			{
				AudioManager.Instance.MultiInterestFloat.RecordPosition(this , Value);
			}

		}
		[System.Serializable]
		public class NetworkState : ObjectData
		{
			public float TotalMultiplier;
			public uint OnBodyID;

			public override void Write(NetworkWriter writer)
			{
				writer.WriteFloat(TotalMultiplier);
				writer.WriteUInt(OnBodyID);
			}

			public override void Read(NetworkReader reader)
			{
				TotalMultiplier = reader.ReadFloat();
				OnBodyID = reader.ReadUInt();
			}
		}


		public override void ApplyNetworkState(ObjectData ObjectData)
		{
			var Olddata = ObjectData as NetworkState;
			if (isClient) ApplyChangesDeafness(Olddata.TotalMultiplier, CurrentNetworkState.TotalMultiplier);
			if (isClient) SyncOnPlayer(Olddata.OnBodyID, CurrentNetworkState.OnBodyID);
		}

	}
}