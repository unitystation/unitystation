using System;
using System.Collections.Generic;
using Logs;
using Mirror;
using Unity.Behavior;
using UnityEngine;
using US13.Core.Attributes;
using US13.Core.Utils;
using US13.HealthV2;
using US13.HealthV2.Living;
using US13.Items.Implants.Organs;
using US13.Managers.NetworkManagement;
using US13.Managers.UpdateManager;
using US13.Mobs.BrainAI.States.SimpleBot;
using US13.Mobs.BrainAI.ContextExtensions;
using US13.Mobs.BrainAI.SettingsExtensions;
using US13.Mobs.Traversal;

namespace US13.Mobs.BrainAI
{
	[Serializable]
	public class BrainMobAI : BodyPartBehavior, ICanBeEmaggedMob
	{
		public BehaviorGraph Graph;
		public MobBehaviorSettings Settings = new();
		[SerializeReference, SelectImplementation(typeof(IMobBehaviorSettingsExtension))]
		public List<IMobBehaviorSettingsExtension> SettingsExtensions = new();
		[SerializeReference, SelectImplementation(typeof(IMobBehaviorContextExtension))]
		public List<IMobBehaviorContextExtension> ContextExtensions = new();
		public bool DEBUGoverride;

		[NonSerialized] public Brain Brain;
		[NonSerialized] public CommonComponents Body;
		[NonSerialized] private BehaviorGraphAgent agent;
		[NonSerialized] private bool running;
		[NonSerialized] private bool registered = false;
		[NonSerialized] private bool available;
		[NonSerialized] private LivingHealthMasterBase attachedHealth;
		public MobBehaviorContext Context { get; private set; }
		public MobTraversal Traversal => Brain?.Traversal;
		public bool IsEmagged => CurrentNetworkState.IsEmagged;
		public bool IsPerformingTask => CurrentNetworkState.IsPerformingTask;
		public bool IsControlledByPlayer => !DEBUGoverride && Brain?.PossessingMind != null &&
			Brain.PossessingMind.IsActivelyControlling(Body != null ? Body.gameObject : null);
		public bool CanRun => Context != null && Context.Health != null && Context.Health == attachedHealth && CustomNetworkManager.IsServer && available && Enabled &&
			Owner != null && Owner.isActiveAndEnabled && attachedHealth != null && Body != null &&
			!attachedHealth.IsDead && !IsControlledByPlayer && Body.UniversalObjectPhysics != null &&
			Body.UniversalObjectPhysics.IsVisible && attachedHealth.RegisterTile?.Matrix?.PresentPlayers?.Count > 0;

		private bool hasSetHome = false;


		public override ObjectData NetworkedData
		{
			get => (ObjectData) CurrentNetworkState;
			set => CurrentNetworkState = (NetworkState)value;
		}

		public NetworkState CurrentNetworkState;

		public override void ReadState(NetworkReader reader) => CurrentNetworkState.Read(reader);
		public override void WriteState(NetworkWriter writer) => CurrentNetworkState.Write(writer);

		public override void OnInitialize()
		{
			Brain = GetBodyPartBehavior<Brain>();
			Context = new MobBehaviorContext(this);
		}

		public override void OnBehaviorEnabled()
		{
			available = true;
			if (registered) return;
			UpdateManager.Add(CallbackType.UPDATE, Tick);
			registered = true;
		}

		public override void OnBehaviorStarted() => OnBehaviorEnabled();
		public void SetPerformingTask(bool value)
		{
			if (CurrentNetworkState.IsPerformingTask != value)
			{
				Owner.MarkDirty(this);
			}
			CurrentNetworkState.IsPerformingTask = value;

		}

		public bool TryGetSettings<T>(out T settings) where T : class, IMobBehaviorSettingsExtension
		{
			settings = null;
			if (SettingsExtensions == null) throw new InvalidOperationException("The brain's settings extension list is missing.");
			foreach (var candidate in SettingsExtensions)
			{
				if (candidate == null) throw new InvalidOperationException("The brain has a null settings extension selection.");
				if (candidate is not T match) continue;
				if (settings != null) throw new InvalidOperationException($"Ambiguous settings extension lookup for {typeof(T).FullName}");
				settings = match;
			}
			return settings != null;
		}

		public T GetSettings<T>() where T : class, IMobBehaviorSettingsExtension =>
			TryGetSettings<T>(out var settings) ? settings : throw new InvalidOperationException($"Missing settings extension {typeof(T).FullName}");

		public bool TryGetInterval(int intervalId, out float seconds)
		{
			if (Settings == null || SettingsExtensions == null) throw new InvalidOperationException("The brain's behavior settings are missing.");
			switch (intervalId)
			{
				case 0: seconds = Settings.WanderInterval; return true;
				case 1: seconds = Settings.SearchInterval; return true;
				case 2: seconds = Settings.FollowInterval; return true;
			}
			bool found = false;
			seconds = 0;
			foreach (var selection in SettingsExtensions)
			{
				if (selection is not IMobBehaviorIntervalSettings provider || provider.IntervalId != intervalId) continue;
				if (found) throw new InvalidOperationException($"Multiple settings extensions provide graph interval {intervalId}");
				seconds = provider.IntervalSeconds;
				found = true;
			}
			return found;
		}

		public override void OnAddedToBody(LivingHealthMasterBase livingHealth)
		{
			if (attachedHealth == livingHealth) return;
			if (attachedHealth != null) OnRemovedFromBody(attachedHealth);
			attachedHealth = livingHealth;
			Body = livingHealth.GetComponent<CommonComponents>();
			Brain ??= GetBodyPartBehavior<Brain>();
			Context ??= new MobBehaviorContext(this);
			Context.Bind(livingHealth);
			livingHealth.OnTakeDamageType += OnDamage;
			livingHealth.OnDeath += Stop;
		}

		public override void OnRemovedFromBody(LivingHealthMasterBase livingHealth, GameObject source = null)
		{
			if (attachedHealth != livingHealth) return;
			Stop();
			livingHealth.OnTakeDamageType -= OnDamage;
			livingHealth.OnDeath -= Stop;
			try { Context?.Unbind(); }
			finally { attachedHealth = null; Body = null; }
		}

		private void OnDamage(DamageType type, GameObject source, float damage)
		{
			if (CustomNetworkManager.IsServer && Context != null) Context.RecentDamage += Mathf.Max(0, damage);
		}

		private void Tick()
		{
			if (!CanRun || Graph == null) { Stop(); return; }

			if (hasSetHome == false)
			{
				Context.HomeCell = LivingHealthMaster.RegisterTile.LocalPosition;
				hasSetHome = true;
			}
			if (agent == null)
			{
				// Init clones the asset. The organ owns ticking, so Unity's automatic Start/Update stay disabled.
				agent = gameObject.AddComponent<BehaviorGraphAgent>();
				agent.enabled = false;
				agent.Graph = Graph;
				agent.Init();
				if (agent.Graph == null)
				{
					Loggy.Error($"Invalid mob behavior graph on {name}", Category.Mobs);
					OnBehaviorDisabled();
					return;
				}
			}
			if (!running)
			{
				Context.BeginRun();
				running = true;
				agent.Graph.Start();
			}
			agent.Graph.Tick();
		}

		private void Stop()
		{
			if (!running) return;
			running = false;
			try { Context.EndRun(); }
			finally
			{
				try { if (agent != null) agent.Graph?.End(); }
				finally { SetPerformingTask(false); }
			}
		}

		public override void OnBehaviorDisabled()
		{
			available = false;
			Stop();
			if (!registered) return;
			UpdateManager.Remove(CallbackType.UPDATE, Tick);
			registered = false;
		}

		public override void OnBehaviorDestroyed()
		{
			OnBehaviorDisabled();
			if (attachedHealth != null) OnRemovedFromBody(attachedHealth);
			if (agent != null)
			{
				var instance = agent.Graph;
				agent.Graph = null; // Release nodes and callbacks before destroying the runtime clone.
				if (instance != null) UnityEngine.Object.Destroy(instance);
				UnityEngine.Object.Destroy(agent);
			}
			agent = null;
		}

		public void EmagMob()
		{
			if (!CustomNetworkManager.IsServer) return;
			Stop();
			Owner.MarkDirty(this);
			CurrentNetworkState.IsEmagged = true;

		}

		[Serializable]
		public class NetworkState : ObjectData
		{
			public bool IsEmagged;
			public bool IsPerformingTask;

			public override void Write(NetworkWriter writer)
			{
				writer.WriteBool(IsEmagged);
				writer.WriteBool(IsPerformingTask);
			}

			public override void Read(NetworkReader reader)
			{
				IsEmagged = reader.ReadBool();
				IsPerformingTask = reader.ReadBool();
			}
		}
		public override void ApplyNetworkState( ObjectData OldData)
		{

		}
	}
}
