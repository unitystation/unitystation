using System;
using System.Collections.Generic;
using Mirror;
using NaughtyAttributes;
using UnityEngine;
using US13.Core.Addressables.Types;
using US13.Core.Chat;
using US13.Core.Input_System.InteractionV2;
using US13.Core.Input_System.InteractionV2.Interactions;
using US13.Core.Input_System.InteractionV2.Interfaces;
using US13.Core.Lifecycle;
using US13.Core.Sprite_Handler;
using US13.Core.Utils;
using US13.Items;
using US13.Items.Traits;
using US13.Managers;
using US13.Managers.UpdateManager;
using US13.Systems.Construction;
using US13.Systems.Electricity.Electrical_processes;
using US13.Systems.Electricity.Interfaces;
using US13.Systems.Electricity.NodeModules;
using US13.Systems.Inventory;
using US13.Tilemaps.Behaviours.Objects;

namespace US13.Objects.Engineering
{
	public class PowerGenerator : NetworkBehaviour, ICheckedInteractable<HandApply>, INodeControl, IExaminable, IServerSpawn
	{
		[Tooltip("Whether this generator should start running when spawned.")]
		[SerializeField]
		private bool startAsOn = false;

		[Tooltip("The rate of fuel this generator should consume.")]
		[Range(0.01f, 0.1f)]
		[SerializeField]
		private float fuelConsumptionRate = 0.02f;

		public float Maxcurrent = 0.08f;

		[Tooltip("The types of fuel this generator can consume (traits).")]
		[SerializeField]
		private List<ItemTrait> fuelTypes = null;

		private RegisterTile registerTile;
		private ItemSlot itemSlot;
		private WrenchSecurable securable;
		private SpriteHandler baseSpriteHandler;
		private ElectricalNodeControl electricalNodeControl;

		[SerializeField]
		private AddressableAudioSource generatorRunSfx = null;
		[SerializeField]
		private AddressableAudioSource generatorEndSfx = null;
		[SerializeField]
		private ParticleSystem smokeParticles = default;

		[SyncVar(hook = nameof(OnSyncState))]
		private bool isOn;
		private float fuelAmount;
		private float fuelPerSheet = 10f;

		private string runLoopGUID = "";

		public float frequency = 0.01666666f;

		private float RandomFloatOffset = 0;

		public float VoltageFluctuationPercentage = 0.25f;

		public float NormalVoltage = 760000f;

		public ItemStorage itemStorage;

		private ModuleSupplyingDevice ModuleSupplyingDevice;

		public bool IsOn => isOn;

		public event Action<PowerState, PowerState> OnStateChangeEvent;
		private PowerState currentPowerState = PowerState.Off;

		private enum SpriteState
		{
			Unsecured = 0,
			Off = 1,
			On = 2
		}

		public float FuelAmount => fuelAmount;

		#region Lifecycle

		void Awake()
		{
			registerTile = GetComponent<RegisterTile>();
			securable = GetComponent<WrenchSecurable>();
			baseSpriteHandler = GetComponentInChildren<SpriteHandler>();
			electricalNodeControl = GetComponent<ElectricalNodeControl>();
			ModuleSupplyingDevice = GetComponent<ModuleSupplyingDevice>();
			itemSlot = itemStorage.GetIndexedItemSlot(0);
			securable.OnAnchoredChange.AddListener(OnSecuredChanged);
			RandomFloatOffset = RNG.GetRandomNumber(0, 10);
		}

		public void OnSpawnServer(SpawnInfo info)
		{
			if (startAsOn)
			{
				securable.objectBehaviour.SetIsNotPushable(true);
				fuelAmount = fuelPerSheet;
				TryToggleOn();
			}
		}


		private void OnDisable()
		{
			if (isOn)
			{
				ToggleOff();
			}
		}

		#endregion Lifecycle

		public void PowerNetworkUpdate()
		{
			SetPowerStateFromVoltage();
		}

		public PowerState SetPowerStateFromVoltage()
		{
			PowerState newState = currentPowerState;

			if (isOn == false) newState = PowerState.Off;
			else newState = PowerState.On;

			if (newState == currentPowerState) return currentPowerState;
			OnStateChangeEvent?.Invoke(currentPowerState, newState);
			currentPowerState = newState;
			return currentPowerState;
		}

		private void OnSecuredChanged()
		{
			if (securable.IsAnchored)
			{
				baseSpriteHandler.SetCatalogueIndexSprite((int)SpriteState.Off);
			}
			else
			{
				ToggleOff();
				baseSpriteHandler.SetCatalogueIndexSprite((int)SpriteState.Unsecured);
			}

			ElectricalManager.Instance.electricalSync.StructureChange = true;
		}

		public float GetNormalizedSin()
		{
			return ((Mathf.Sin((Time.time + RandomFloatOffset) * frequency * Mathf.PI * 2f) + 1f) * 0.5f) -0.5f;
		}

		private void OnSyncState(bool oldState, bool newState)
		{
			isOn = newState;
			if (isOn)
			{
				baseSpriteHandler.PushTexture();
				smokeParticles.Play();
				runLoopGUID = Guid.NewGuid().ToString();
				SoundManager.ClientPlayAtPositionAttached(generatorRunSfx, registerTile.WorldPosition, gameObject, runLoopGUID);
			}
			else
			{
				SoundManager.ClientStop(runLoopGUID, true);
				smokeParticles.Stop();
				_ = SoundManager.ClientPlayAtPosition(generatorEndSfx, registerTile.WorldPosition, gameObject);
			}
		}

		#region Interaction

		public string Examine(Vector3 worldPos = default)
		{
			var examineText = $"The generator is {(HasFuel() ? "fueled" : "unfueled")} and " +
									$"{(isOn ? "running" : "not running")}. ";
			if (itemSlot.Item)
			{
				var stackable = itemSlot.Item.GetComponent<Stackable>();
				examineText += $"There's {stackable.Amount} sheets left in the storage compartment.";
			}
			else
			{
				examineText += $"There's no more sheets left in the storage compartment.";
			}
			return examineText;
		}

		public bool WillInteract(HandApply interaction, NetworkSide side)
		{
			if (DefaultWillInteract.Default(interaction, side) == false) return false;
			if (interaction.TargetObject != gameObject) return false;
			if (interaction.HandObject == null) return true;
			if (Validations.HasAnyTrait(interaction.HandObject, fuelTypes)) return true;

			return false;
		}

		public void ServerPerformInteraction(HandApply interaction)
		{
			if (interaction.HandObject == null && securable.IsAnchored)
			{
				if (!isOn)
				{
					if (!TryToggleOn())
					{
						Chat.AddWarningMsgFromServer(interaction.Performer, $"The generator needs more fuel!");
					}
				}
				else
				{
					ToggleOff();
				}
			}
			else
			{
				foreach (ItemTrait fuelType in fuelTypes)
				{
					if (Validations.HasItemTrait(interaction.HandObject, fuelType))
					{
						int amountTransfered;
						var handStackable = interaction.HandObject.GetComponent<Stackable>();
						if (itemSlot.Item)
						{
							var stackable = itemSlot.Item.GetComponent<Stackable>();
							if (stackable.SpareCapacity == 0)
							{
								Chat.AddWarningMsgFromServer(interaction.Performer, "The generator sheet storage is full!");
								return;
							}
							amountTransfered = stackable.ServerCombine(handStackable);
						}
						else
						{
							amountTransfered = handStackable.Amount;
							Inventory.ServerTransfer(interaction.HandSlot, itemSlot, ReplacementStrategy.DropOther);
						}
						Chat.AddExamineMsgFromServer(interaction.Performer, $"You fill the generator sheet storage with {amountTransfered.ToString()} more.");
					}
				}
			}
		}


		#endregion Interaction

		private void UpdateMe()
		{
			fuelAmount -= Time.deltaTime * fuelConsumptionRate;

			var Voltage = NormalVoltage;
			if (GameConfigManager.Get(GameConfigKeys.PowerGeneratorFluctuationAllowed))
			{
				var voltageFluctuation = VoltageFluctuationPercentage * NormalVoltage * GetNormalizedSin();
				Voltage = NormalVoltage - voltageFluctuation;
			}

			ModuleSupplyingDevice.SupplyingVoltage = Voltage;

			ModuleSupplyingDevice.Maxcurrent = Maxcurrent;
			if (fuelAmount <= 0)
			{
				ConsumeSheet();
			}
		}

		private void ConsumeSheet()
		{
			if (Inventory.ServerConsume(itemSlot, 1))
			{
				fuelAmount += fuelPerSheet;
			}
			else
			{
				ToggleOff();
			}
		}

		private bool TryToggleOn()
		{
			if (fuelAmount > 0 || itemSlot.Item)
			{
				ToggleOn();
				return true;
			}
			return false;
		}

		private bool HasFuel()
		{
			if (fuelAmount > 0 || itemSlot.Item)
			{
				return true;
			}
			return false;
		}

		public void ToggleOn()
		{
			UpdateManager.Add( UpdateMe, 1);
			electricalNodeControl.TurnOnSupply();
			baseSpriteHandler.SetCatalogueIndexSprite((int)SpriteState.On);
			isOn = true;
		}

		private void ToggleOff()
		{
			UpdateManager.Remove(CallbackType.PERIODIC_UPDATE, UpdateMe);
			electricalNodeControl.TurnOffSupply();
			baseSpriteHandler.SetCatalogueIndexSprite((int)SpriteState.Off);
			isOn = false;
		}

		public void SetFuel(float amount)
		{
			fuelAmount = amount;
		}

		[Button()]
		public void DebugAddFuel()
		{
			SetFuel(fuelAmount + fuelPerSheet);
		}
	}
}
