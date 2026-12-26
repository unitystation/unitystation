using System;
using System.Collections.Generic;
using System.Linq;
using Cysharp.Threading.Tasks;
using Logs;
using Mirror;
using UnityEngine;
using US13.Core.Attributes;
using US13.Core.Networking.AsyncMessageQueue;
using US13.Core.Utils;
using US13.HealthV2.Living.BodyParts;
using US13.HealthV2.Living.PolymorphicSystems.Bodypart;
using US13.Managers.UpdateManager;
using US13.Systems;
using US13.Systems.ChemistryEffects;
using US13.Systems.Explosions;
using US13.Systems.Inventory;
using Util;

namespace US13.HealthV2.Living
{
	[DisallowMultipleComponent]
	public sealed class BodyPartBehaviors : NetworkBehaviour, IServerInventoryMove, IEmpAble
	{
		[SerializeReference] [SelectImplementation(typeof(IBodyPartBehavior))]
		public List<IBodyPartBehavior> Behaviors = new();

		public List<BodyPartBehavior> DirtyBehaviors = new();
		private readonly List<int> dirtyIndexes = new();

		[HideInInspector] public float SecondsUntilNextTick = 1f;
		private bool initialized;
		private bool systemsSetUp;
		private LivingHealthMasterBase attachedHealth;
		private readonly List<IBodyPartBehavior> attachedBehaviors = new();
		private readonly HashSet<IBodyPartBehavior> enabledBehaviors = new();

		private void Awake()
		{
			Initialize();
		}

		public void Initialize()
		{
			if (initialized) return;
			initialized = true;
			// Bind the complete graph before any behavior tries to find a sibling behavior.
			foreach (IBodyPartBehavior behavior in Behaviors) behavior?.Initialize(this);
			foreach (IBodyPartBehavior behavior in Behaviors)
			{
				if (behavior != null) InvokeBehavior(behavior, behavior.OnInitialize);
			}
		}

		private void Start()
		{
			foreach (IBodyPartBehavior behavior in Behaviors)
			{
				if (IsEnabled(behavior))
				{
					InvokeBehavior(behavior, behavior.OnBehaviorStarted);
				}
			}
		}

		private void OnEnable()
		{
			Initialize();
			foreach (IBodyPartBehavior behavior in Behaviors)
			{
				if (IsEnabled(behavior))
				{
					enabledBehaviors.Add(behavior);
					InvokeBehavior(behavior, behavior.OnBehaviorEnabled);
				}
			}
		}

		private void OnDisable()
		{
			// A flag may have changed since OnEnable; every acquired subscription still needs cleanup.
			foreach (IBodyPartBehavior behavior in enabledBehaviors)
				InvokeBehavior(behavior, behavior.OnBehaviorDisabled);
			enabledBehaviors.Clear();
		}

		private void OnDestroy()
		{
			if (!initialized) return;
			if (attachedHealth != null) OnRemovedFromBody(attachedHealth);
			var part = GetComponent<BodyPart>();
			if (part != null && part.HealthMaster != null) part.BodyPartRemoveHealthMaster();
			foreach (IBodyPartBehavior behavior in Behaviors)
			{
				if (behavior != null) InvokeBehavior(behavior, behavior.OnBehaviorDestroyed);
			}
		}

		private static void InvokeBehavior(IBodyPartBehavior behavior, Action callback)
		{
			try
			{
				callback();
			}
			catch (Exception exception)
			{
				Loggy.Error(
					$"Error on body part behavior {behavior.GetType().Name} ({callback.Method.Name}):\n{exception}");
			}
		}

		private static bool IsEnabled(IBodyPartBehavior behavior)
		{
			return behavior != null && (behavior is not BodyPartBehavior managed || managed.Enabled);
		}

		// BodyPart owns organ ticking, including contained parts. Scheduling it here as well
		// would tick implanted organs twice and run detached organs without a health master.
		public void BehaviorsTick()
		{
			if (attachedHealth == null) return;
			var health = attachedHealth;
			for (int i = attachedBehaviors.Count - 1; i >= 0 && attachedHealth == health; i--)
			{
				if (i >= attachedBehaviors.Count) continue;
				IBodyPartBehavior behavior = attachedBehaviors[i];
				if (IsEnabled(behavior)) InvokeBehavior(behavior, behavior.ImplantPeriodicUpdate);
			}
		}

		public void MarkDirty(BodyPartBehavior BodyPartBehavior)
		{
			if (BodyPartBehavior.isDirty == false)
			{
				DirtyBehaviors.Add(BodyPartBehavior);
				BodyPartBehavior.isDirty = true;
				this.netIdentity.isDirty = true;
			}
		}

		public bool IsBehaviorAttached(IBodyPartBehavior behavior)
		{
			return attachedHealth != null && IsEnabled(behavior) && attachedBehaviors.Contains(behavior);
		}

		public void OnBodyPartDamage(BodyPartDamageData data)
		{
			Initialize();
			foreach (IBodyPartBehavior behavior in Behaviors)
			{
				if (IsEnabled(behavior)) InvokeBehavior(behavior, () => behavior.OnTakeDamage(data));
			}
		}

		public void OnBodyPartAdded(LivingHealthMasterBase livingHealth)
		{
			Initialize();
			if (livingHealth == null || attachedHealth == livingHealth) return;
			if (attachedHealth != null) OnRemovedFromBody(attachedHealth);
			attachedHealth = livingHealth;
			attachedBehaviors.AddRange(Behaviors.Where(IsEnabled).Distinct());

			// Bind every provider before running any provider's derived initialization.
			foreach (IBodyPartBehavior behavior in attachedBehaviors)
			{
				if (behavior is IBodyPartComponentBase provider)
					InvokeBehavior(behavior, () => provider.BindSystem(livingHealth));
			}

			foreach (IBodyPartBehavior behavior in attachedBehaviors)
			{
				if (behavior is IBodyPartComponentBase)
					InvokeBehavior(behavior, () => behavior.OnAddedToBody(livingHealth));
			}

			SetUpSystems();
			foreach (IBodyPartBehavior behavior in attachedBehaviors)
			{
				if (behavior is not IBodyPartComponentBase)
					InvokeBehavior(behavior, () => behavior.OnAddedToBody(livingHealth));
			}
		}

		public void SetUpSystems()
		{
			if (attachedHealth == null || systemsSetUp) return;
			systemsSetUp = true;
			foreach (IBodyPartBehavior behavior in attachedBehaviors)
				InvokeBehavior(behavior, behavior.SetUpSystems);
		}

		public void OnRemovedFromBody(LivingHealthMasterBase livingHealth, GameObject source = null)
		{
			if (attachedHealth == null || attachedHealth != livingHealth) return;
			attachedHealth = null;
			foreach (IBodyPartBehavior behavior in attachedBehaviors)
			{
				if (behavior is not IBodyPartComponentBase)
					InvokeBehavior(behavior, () => behavior.OnRemovedFromBody(livingHealth, source));
			}

			// Consumers and systems can still use provider associations during removal.
			var part = GetComponent<BodyPart>();
			if (part != null) part.NotifySystemsRemoved(livingHealth);
			foreach (IBodyPartBehavior behavior in attachedBehaviors)
			{
				if (behavior is IBodyPartComponentBase)
					InvokeBehavior(behavior, () => behavior.OnRemovedFromBody(livingHealth, source));
			}

			attachedBehaviors.Clear();
			systemsSetUp = false;
		}

		public void OnInventoryMoveServer(InventoryMove info)
		{
			Initialize();
			foreach (IBodyPartBehavior behavior in Behaviors)
			{
				if (IsEnabled(behavior) && behavior is IServerInventoryMove moved)
				{
					InvokeBehavior(behavior, () => moved.OnInventoryMoveServer(info));
				}
			}
		}

		public void OnEmp(int strength)
		{
			Initialize();
			foreach (IBodyPartBehavior behavior in Behaviors)
			{
				if (IsEnabled(behavior) && behavior is IEmpAble emp)
					InvokeBehavior(behavior, () => emp.OnEmp(strength));
			}
		}

		public override void OnStartServer()
		{
			base.OnStartServer();
			Initialize();
		}

		public override void OnStartClient()
		{
			base.OnStartClient();
			Initialize();
			// Host clients share their behavior instances with the server.
			if (isServer)
			{
				foreach (IClientSynchronisedEffect effect in Enumerable.OfType<IClientSynchronisedEffect>(Behaviors))
				{
					effect.SyncOnPlayer(effect.OnPlayerID, effect.OnPlayerID);
				}
			}
		}

		public override void OnStopClient()
		{
			if (ClientSynchronisedEffectsManager.Instance != null)
			{
				foreach (IClientSynchronisedEffect effect in Enumerable.OfType<IClientSynchronisedEffect>(Behaviors))
				{
					effect.ImplementationSyncOnPlayer(effect.OnPlayerID, NetId.Empty);
				}
			}
			base.OnStopClient();
		}




		public override void OnSerialize(NetworkWriter writer, bool initialState) //TODO Make it not index based so we can support adding and removing
		{

			if (initialState)
			{
				for (int i = 0; i < Behaviors.Count; i++)
				{
					if (Behaviors[i] is BodyPartBehavior b && b.NetworkedData != null) dirtyIndexes.Add(i);
				}
			}
			else
			{
				foreach (var b in DirtyBehaviors)
				{
					int i = Behaviors.IndexOf(b);
					if (i >= 0 && b.NetworkedData != null) dirtyIndexes.Add(i);
					b.isDirty = false;
				}
				DirtyBehaviors.Clear();
			}

			writer.WriteUShort((ushort) dirtyIndexes.Count);
			foreach (int i in dirtyIndexes)
			{
				WriteEntry(writer, i, (BodyPartBehavior) Behaviors[i]);
			}
		}

		private static void WriteEntry(NetworkWriter writer, int index, BodyPartBehavior behavior)
		{
			writer.WriteUShort((ushort) index);

			// length prefix, patched afterwards, so a mismatched ReadState can't desync the rest
			int lengthPos = writer.Position;
			writer.WriteInt(0);
			int start = writer.Position;

			behavior.WriteState(writer);

			int end = writer.Position;
			writer.Position = lengthPos;
			writer.WriteInt(end - start);
			writer.Position = end;
		}

		public override void OnDeserialize(NetworkReader reader, bool initialState)
		{
			int count = reader.ReadUShort();

			for (int n = 0; n < count; n++)
			{
				int index = reader.ReadUShort();
				int length = reader.ReadInt();
				int end = reader.Position + length;

				if (index >= Behaviors.Count || Behaviors[index] is not BodyPartBehavior behavior)
				{
					Loggy.Error($"{name}: network state for unknown behavior index {index}");
					reader.Position = end;
					continue;
				}

				var old = behavior.NetworkedData;
				try
				{
					behavior.ReadState(reader);
					reader.Position = end; // always land exactly after this entry
					behavior.ApplyNetworkState(old);
				}
				catch (Exception exception)
				{
					// one bad behavior shouldn't stop the others, or kill the whole message
					Loggy.Error($"{name}: error applying state for {behavior.GetType().Name}:\n{exception}");
					reader.Position = end;
				}
			}
		}
	}
}