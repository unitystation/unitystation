using Shared.Managers;

namespace US13.Managers.SettingsManager
{
	public class MiscSettings: SingletonManager<MiscSettings>
	{
		private bool streamerModeEnabled = false;
		public bool StreamerModeEnabled
		{
			get => streamerModeEnabled;
			set => SetStreamerMode(value);
		}

		public override void Awake()
		{
			base.Awake();
			SetupPrefs();
		}

		private void SetStreamerMode(bool value)
		{
			streamerModeEnabled = value;
			SecureStuff.PlayerPreferences.SetInt("streamerModeEnabled", value ? 1 : 0);
		}

		private void SetupPrefs()
		{
			if (!SecureStuff.PlayerPreferences.HasKey("streamerModeEnabled"))
			{
				SecureStuff.PlayerPreferences.SetInt("streamerModeEnabled", 0);
				return;
			}

			StreamerModeEnabled = SecureStuff.PlayerPreferences.GetInt("streamerModeEnabled") == 1;
		}
	}
}