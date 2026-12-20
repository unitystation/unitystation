using System.Text;
using Logs;
using Newtonsoft.Json;
using SecureStuff;
using Shared.Managers;
using US13.Managers.NetworkManagement;
using US13.Messages.Server.JoinedViewer;

namespace US13.Managers
{
	/// <summary>
	/// Config for in-game stuff
	/// </summary>
	public class GameConfigManager : SingletonManager<GameConfigManager>
	{
		private GameConfig config = new();

		public static GameConfig GameConfig => Instance.config;

		public override void Awake()
		{
			base.Awake();

			//Load in awake so other scripts can get data in their start.
			AttemptConfigLoad();
		}

		private void AttemptConfigLoad()
		{
			var path = "gameConfig.json";

			if (AccessFile.Exists(path) == false)
			{
				Loggy.Warning($"Game config file not found at {path}. Using default values.");
				return;
			}

			try
			{
				config = GameConfig.FromJson(AccessFile.Load(path));
				var loadedKeys = new StringBuilder();
				foreach (var key in config.RegisteredKeys)
				{
					loadedKeys.AppendLine($"- {key}");
				}
				Loggy.Info($"gameConfig.json loaded.\n {loadedKeys}");
			}
			catch (JsonException ex)
			{
				Loggy.Error("Game config file is not valid JSON. Using default values.\n " + ex.Message);
				config = new GameConfig();
			}
		}

		public static bool Register<T>(GameConfigKey<T> key, T defaultValue)
		{
			if (GameConfig.Register(key, defaultValue) == false) return false;
			if (Mirror.NetworkServer.active && CustomNetworkManager.IsServer)
			{
				Instance.ServerUpdateGameConfigForClients();
			}
			return true;
		}

		public static T Get<T>(GameConfigKey<T> key) => GameConfig.Get(key);

		public static T Get<T>(string name, T fallback = default) => GameConfig.Get(name, fallback);

		public void SetVariable<T>(GameConfigKey<T> key, T value) => SetVariable(key.Name, value);

		public void SetVariable(string targetVariable, object value)
		{
			if (config.TrySet(targetVariable, value) == false)
			{
				Loggy.Error($"Unknown game config variable or invalid value for '{targetVariable}'.");
				return;
			}

			Loggy.Info($"Game config variable '{targetVariable}' set to '{value}'.");
			ServerUpdateGameConfigForClients();
		}

		public void ServerUpdateGameConfigForClients()
		{
			UpdateServerGameConfigForAll.SendToAll(config.ToJson());
		}

		public void SetGameConfig(GameConfig newConfig)
		{
			config = newConfig;
		}
	}
}
