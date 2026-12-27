using System;
using System.Collections.Generic;
using Chemistry;
using Cysharp.Threading.Tasks;
using Logs;
using Mirror;
using UnityEngine;
using US13.Core.Camera;
using US13.Core.Camera.Effects;
using US13.Core.Transform;
using US13.Core.Utils;
using US13.HealthV2;
using US13.HealthV2.Living;
using US13.Objects.Directionals;
using US13.Systems.Inventory;
using US13.Tilemaps.Behaviours.Objects;
using Util;
using Random = UnityEngine.Random;

namespace US13.Items.Implants.Organs
{
	[System.Serializable]
	public class Eye : BodyPartBehavior, IItemInOutMovedPlayer, IClientSynchronisedEffect
	{
		//TODO
		//Probably should make it so the shader has Multi-interest bool /  Think of a system to We never have this issue with Things overlap with what they control
		//X-ray, colourblindness, Blindness have issues currentlyZ

		public Pickupable Pickupable;
		public int BaseBlurryVision = 0;

		public RegisterPlayer CurrentlyOn { get; set; }
		bool IItemInOutMovedPlayer.PreviousSetValid { get; set; }

		public Color DimLightColour = new Color(255, 255, 255, 1);

		public Reagent EyeIrritant;

		public float EyeIrritantAmount = 0.25f;

		private int _secondsUntilBlink;


		public bool Blinks = true;

		public override void ReadState(NetworkReader reader) => CurrentNetworkState.Read(reader);
		public override void WriteState(NetworkWriter writer) => CurrentNetworkState.Write(writer);

		public override ObjectData NetworkedData
		{
			get => (ObjectData) CurrentNetworkState;
			set => CurrentNetworkState = (NetworkState) value;
		}

		public NetworkState CurrentNetworkState;



		[Header("Blink Duration (seconds)")]
		public float blinkDurationMin = 0.10f;
		public float blinkDurationMax = 0.15f;

		public override void OnBehaviorEnabled()
		{
			_secondsUntilBlink = SampleInterval();
		}



		private async UniTaskVoid DoBlink()
		{
			float duration = Random.Range(blinkDurationMin, blinkDurationMax);

			foreach (var Sprite in RelatedPart.RelatedPresentSprites)
			{
				Sprite.baseSpriteHandler.PushClear();
			}


			await UniTask.Delay(TimeSpan.FromSeconds(duration), cancellationToken: destroyCancellationToken);
			await UniTask.SwitchToMainThread();
			foreach (var Sprite in RelatedPart.RelatedPresentSprites)
			{
				Sprite.baseSpriteHandler.PushTexture();
			}
		}

		private int SampleInterval()
		{
			return Random.Range(3, 6); // 3–5 seconds, different each time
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
			return true;
		}

		void IItemInOutMovedPlayer.ChangingPlayer(RegisterPlayer HideForPlayer, RegisterPlayer ShowForPlayer)
		{
			OnBodyID = ShowForPlayer != null ? ShowForPlayer.netId : NetId.Empty;
		}




		public override void ImplantPeriodicUpdate()
		{
			if (RelatedPart.HealthMaster.IsCrit  == false &&  RelatedPart.HealthMaster.IsDead == false && Blinks)
			{
				if (--_secondsUntilBlink <= 0)
				{
					DoBlink().Forget();
					_secondsUntilBlink = SampleInterval();
				}
			}

			//TODO eye Protection
			if (EyeIrritant == null) return;
			if (GameObjectExtensions.OrNull<LivingHealthMasterBase>(RelatedPart?.HealthMaster)?.SurfaceReagents == null) return;

			if (RelatedPart.HealthMaster.SurfaceReagents.TryGetValue(BodyPartType.Head, out var mix) == false)
				//TODO Dynamically work out depending on which body part implanted in,  Instead of assuming it's in the head
			//Simplest way to do it traverse to the highest body part, that it stored in and then work out its category, In the health doll
			{
				 return;
			};


			if (mix.reagents.Contains(EyeIrritant) == false) return;
			float AmountOnHead = mix[EyeIrritant];

			if (AmountOnHead > EyeIrritantAmount)
			{
				if (RelatedPart.ClothingArmors.Count > 0) return;
				var RegisterPlayer = RelatedPart.HealthMaster.GetComponent<RegisterPlayer>();
				if (RegisterPlayer.IsSlippingServer == false)
				{
					RegisterPlayer.ServerStun(AmountOnHead * 5f, true, false);
				}
			}
		}


		public override void OnInitialize()
		{
			CurrentNetworkState.PreventsBlindness = _networkPreventsBlindness;
			CurrentNetworkState.BadEyesight = _networkBadEyesight ;
			CurrentNetworkState.CurrentColourblindness = _networkCurrentColourblindness  ;
			CurrentNetworkState.HasXray = _networkHasXray ;

			base.OnInitialize();
			Pickupable = this.GetComponent<Pickupable>();
			RelatedPart.ModifierChange += UpdateBlurryEye;
			UpdateBlurryEye();
		}

		public override void OnBehaviorDestroyed()
		{
			if (RelatedPart != null) RelatedPart.ModifierChange -= UpdateBlurryEye;
		}

		public override void OnAddedToBody(LivingHealthMasterBase livingHealth)
		{
			base.OnAddedToBody(livingHealth);
			livingHealth.playerScript.DimPlayerLightController.lightColor = DimLightColour;
		}

		public override void OnRemovedFromBody(LivingHealthMasterBase livingHealth, GameObject source = null)
		{
			base.OnRemovedFromBody(livingHealth);
			livingHealth.playerScript.DimPlayerLightController.ResetToDefault();
		}

		public void UpdateBlurryEye()
		{
			int Calculated = 0;
			if (RelatedPart.TotalModified < 0.95f)
			{
				Calculated = Mathf.RoundToInt(30 * (1 - (RelatedPart.TotalModified / 0.95f)));
			}

			Calculated = Calculated + BaseBlurryVision;
			SyncBadEyesight(0, Calculated);
		}

		[NaughtyAttributes.Button()]
		public void GiveSite()
		{
			SyncPreventBlindness(false, true);
		}


		[NaughtyAttributes.Button()]
		public void MakeBlind()
		{
			SyncPreventBlindness(false, false);
		}


		#region Synchronise

		private IClientSynchronisedEffect Preimplemented => (IClientSynchronisedEffect) this;

		public uint OnBodyID
		{
			get => CurrentNetworkState.OnBodyID;
			set => SyncOnPlayer(CurrentNetworkState.OnBodyID, value);
		}

		public uint OnPlayerID => OnBodyID;

		[SerializeField, UnityEngine.Serialization.FormerlySerializedAs("PreventsBlindness")] private bool _networkPreventsBlindness = true;
		public bool PreventsBlindness
		{
			get => CurrentNetworkState.PreventsBlindness;
			set => SyncPreventBlindness(CurrentNetworkState.PreventsBlindness, value);
		} //TODO change to multi-interest bool, Is good enough for now, For multiple eyes
		private bool DefaultPreventsBlindness_ = false;

		[SerializeField, UnityEngine.Serialization.FormerlySerializedAs("BadEyesight")] private int _networkBadEyesight = 0;
		public int BadEyesight
		{
			get => CurrentNetworkState.BadEyesight;
			set => SyncBadEyesight(CurrentNetworkState.BadEyesight, value);
		}
		private int DefaultBadEyesight = 0;

		public MultiInterestFloat BadEyesightRecord = new MultiInterestFloat(0, InSetFloatBehaviour: MultiInterestFloat.FloatBehaviour.PickTop);

		[SerializeField, UnityEngine.Serialization.FormerlySerializedAs("CurrentColourblindness")] private ColourBlindMode _networkCurrentColourblindness = ColourBlindMode.None;
		public ColourBlindMode CurrentColourblindness
		{
			get => CurrentNetworkState.CurrentColourblindness;
			set => SyncColourBlindMode(CurrentNetworkState.CurrentColourblindness, value);
		}
		private ColourBlindMode DefaultColourblindness = ColourBlindMode.None;

		[SerializeField, UnityEngine.Serialization.FormerlySerializedAs("HasXray")] private bool _networkHasXray = false;
		public bool HasXray
		{
			get => CurrentNetworkState.HasXray;
			set => SyncXrayState(CurrentNetworkState.HasXray, value);
		}
		private bool DefaultHasXray = false;


		public void SyncOnPlayer(uint PreviouslyOn, uint CurrentlyOn)
		{
			if (CurrentNetworkState.OnBodyID != CurrentlyOn)
			{
				Owner.MarkDirty(this);
			}
			CurrentNetworkState.OnBodyID = CurrentlyOn;
			if (isClient) Preimplemented.ImplementationSyncOnPlayer(PreviouslyOn, CurrentlyOn);
		}

		public void ApplyDefaultOrCurrentValues(bool Default)
		{
			ApplyChangesBlindness(Default ? DefaultPreventsBlindness_ : PreventsBlindness);
			ApplyChangesBlurryVision(Default ? DefaultBadEyesight : BadEyesight);
			ApplyChangesColourBlindMode(Default ? DefaultColourblindness : CurrentColourblindness);
			ApplyChangesXrayState(Default ? DefaultHasXray : HasXray);
		}


		public void SyncPreventBlindness(bool oldValue, bool newState)
		{
			if (CurrentNetworkState.PreventsBlindness != newState)
			{
				Owner.MarkDirty(this);
			}
			CurrentNetworkState.PreventsBlindness = newState;

			if (Preimplemented.IsOnLocalPlayer)
			{
				ApplyChangesBlindness(PreventsBlindness);
			}
		}

		public void ApplyChangesBlindness(bool SetValue)
		{

			if (SetValue)
			{
				Camera.main.GetComponent<CameraEffectControlScript>().Blindness.RecordPosition(this, !SetValue);
			}
			else
			{
				Camera.main.GetComponent<CameraEffectControlScript>().Blindness.RemovePosition(this);
			}
		}


		public void SyncBadEyesight(int oldValue, int newState)
		{
			if (CurrentNetworkState.BadEyesight != newState)
			{
				Owner.MarkDirty(this);
			}
			CurrentNetworkState.BadEyesight = newState;

			if (Preimplemented.IsOnLocalPlayer)
			{
				ApplyChangesBlurryVision((int) BadEyesight);
			}
		}

		public void ApplyChangesBlurryVision(int BlurryStrength)
		{
			Camera.main.GetComponent<CameraEffectControlScript>().blurryVisionEffect
				.SetBlurStrength((int) BlurryStrength);
		}


		public void SyncColourBlindMode(ColourBlindMode NotSetValueServer, ColourBlindMode newState)
		{

			if (CurrentNetworkState.CurrentColourblindness != newState)
			{
				Owner.MarkDirty(this);
			}
			CurrentNetworkState.CurrentColourblindness = newState;

			if (Preimplemented.IsOnLocalPlayer)
			{
				ApplyChangesColourBlindMode(CurrentColourblindness);
			}
		}

		public void ApplyChangesColourBlindMode(ColourBlindMode newState)
		{
			Camera.main.GetComponent<CameraEffectControlScript>().colourblindEmulationEffect
				.SetColourMode(newState);
		}

		public void SyncXrayState(bool old, bool newState)
		{
			if (CurrentNetworkState.HasXray != newState)
			{
				Owner.MarkDirty(this);
			}
			CurrentNetworkState.HasXray = newState;

			if (Preimplemented.IsOnLocalPlayer)
			{
				ApplyChangesXrayState(HasXray);
			}
		}

		public void ApplyChangesXrayState(bool newState)
		{
			if (newState)
			{
				CameraEffectControlScript.Instance.Xray.RecordPosition(this.gameObject, true);
			}
			else
			{
				CameraEffectControlScript.Instance.Xray.RemovePosition(this.gameObject);
			}
		}

		#endregion
		[System.Serializable]
		public class NetworkState : ObjectData
		{
			public uint OnBodyID;
			public bool PreventsBlindness;
			public int BadEyesight;
			public ColourBlindMode CurrentColourblindness;
			public bool HasXray;

			public override void Write(NetworkWriter writer)
			{
				writer.WriteUInt(OnBodyID);
				writer.WriteBool(PreventsBlindness);
				writer.WriteInt(BadEyesight);
				writer.WriteInt((int) CurrentColourblindness);
				writer.WriteBool(HasXray);
			}

			public override void Read(NetworkReader reader)
			{
				OnBodyID = reader.ReadUInt();
				PreventsBlindness = reader.ReadBool();
				BadEyesight = reader.ReadInt();
				CurrentColourblindness = (ColourBlindMode) reader.ReadInt();
				HasXray = reader.ReadBool();
			}
		}
		public override void ApplyNetworkState(ObjectData OldData)
		{
			NetworkState TheOlddata = (NetworkState) OldData;

			if (isClient) SyncOnPlayer(TheOlddata.OnBodyID, OnBodyID);
			if (isClient) SyncPreventBlindness(TheOlddata.PreventsBlindness, PreventsBlindness);
			if (isClient) SyncBadEyesight(TheOlddata.BadEyesight, BadEyesight);
			if (isClient) SyncColourBlindMode(TheOlddata.CurrentColourblindness, CurrentColourblindness);
			if (isClient) SyncXrayState(TheOlddata.HasXray, HasXray);
		}

	}
}
