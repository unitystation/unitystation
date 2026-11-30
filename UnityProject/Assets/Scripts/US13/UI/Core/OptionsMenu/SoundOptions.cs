using TMPro;
using UnityEngine;
using UnityEngine.AddressableAssets;
using UnityEngine.UI;
using US13.Managers;
using US13.Managers.AddressableManager;
using US13.PlayerPrefs;
using US13.UI.Systems;
using US13.UI.Systems.IngameMenu;
using Util;

namespace US13.UI.Core.OptionsMenu
{
	public class SoundOptions : MonoBehaviour
	{
		[SerializeField]
		private Slider ambientSlider = null;

		[SerializeField]
		private Toggle ttsToggle = null;

		[SerializeField]
		private Toggle audioReflectionsToggle = null;

		[SerializeField]
		private Slider masterSlider = null;

		[SerializeField]
		private Slider soundFXSlider = null;

		[SerializeField]
		private Slider musicSlider = null;

		[SerializeField]
		private Slider TTSSlider = null;

		[SerializeField]
		private Slider RadioSlider = null;

		[SerializeField]
		private Toggle CommonRadioToggle = null;

		[SerializeField]
		private Toggle VoiceChatToggle = null;

		[SerializeField]
		private Toggle PushToTalkToggle = null;

		[SerializeField] private TMP_Text cacheVersionText;

		void OnEnable()
		{
			Refresh();
		}

		public void OnMasterVolumeChange()
		{
			AudioManager.MasterVolume(masterSlider.value);
		}

		public void OnSoundFXVolumeChange()
		{
			AudioManager.SoundFXVolume(soundFXSlider.value);
		}

		public void OnMusicVolumeChange()
		{
			AudioManager.MusicVolume(musicSlider.value);
		}

		public void OnAmbientVolumeChange()
		{
			AudioManager.AmbientVolume(ambientSlider.value);
		}


		public void OnRadioChatterChange()
		{
			AudioManager.RadioChatterVolume(RadioSlider.value);
		}

		public void OnCommonRadioChatterChange()
		{
			AudioManager.CommonRadioChatter(CommonRadioToggle.isOn);
		}

		public void TTSToggle()
		{
			UIManager.ToggleTTS(ttsToggle.isOn);
			TTSSlider.transform.parent.SetActive(ttsToggle.isOn);
		}

		public void AudioReflectionsToggle()
		{
			AudioManager.Instance.EnableAudioReflections = audioReflectionsToggle.isOn;
			SecureStuff.PlayerPreferences.SetInt(PlayerPrefKeys.AudioReflectionsToggleKey, audioReflectionsToggle.isOn ? 1 : 0);
			SecureStuff.PlayerPreferences.Save();
		}

		public void OnTtsVolumeChange()
		{
			AudioManager.TtsVolume(TTSSlider.value);
		}


		public void OnPushToTalkChange()
		{
			VoiceChatManager.ClientPushToTalk = PushToTalkToggle.isOn;
			SecureStuff.PlayerPreferences.SetInt(PlayerPrefKeys.PushToTalkToggle, PushToTalkToggle.isOn ? 1 : 0);
			SecureStuff.PlayerPreferences.Save();
		}

		public void OnVoiceChatToggle()
		{
			VoiceChatManager.ClientEnabled = VoiceChatToggle.isOn;
			SecureStuff.PlayerPreferences.SetInt(PlayerPrefKeys.VoiceChatToggle, VoiceChatToggle.isOn ? 1 : 0);
			SecureStuff.PlayerPreferences.Save();
		}

		void Refresh()
		{
			musicSlider.value = SecureStuff.PlayerPreferences.GetFloat(PlayerPrefKeys.MusicVolumeKey, 0.75f);
			soundFXSlider.value = SecureStuff.PlayerPreferences.GetFloat(PlayerPrefKeys.SoundFXVolumeKey, 1f);
			ambientSlider.value = SecureStuff.PlayerPreferences.GetFloat(PlayerPrefKeys.AmbientVolumeKey, 0.35f);
			TTSSlider.value = SecureStuff.PlayerPreferences.GetFloat(PlayerPrefKeys.TtsVolumeKey);
			ttsToggle.isOn = SecureStuff.PlayerPreferences.GetInt(PlayerPrefKeys.TTSToggleKey) == 1;
			audioReflectionsToggle.isOn = !SecureStuff.PlayerPreferences.HasKey(PlayerPrefKeys.AudioReflectionsToggleKey) || SecureStuff.PlayerPreferences.GetInt(PlayerPrefKeys.AudioReflectionsToggleKey) == 1;
			masterSlider.value = SecureStuff.PlayerPreferences.GetFloat(PlayerPrefKeys.MasterVolumeKey);
			TTSSlider.transform.parent.SetActive(ttsToggle.isOn);

			CommonRadioToggle.isOn = SecureStuff.PlayerPreferences.GetInt(PlayerPrefKeys.CommonRadioToggleKey) == 1;
			RadioSlider.value = SecureStuff.PlayerPreferences.GetFloat(PlayerPrefKeys.RadioVolumeKey);


			VoiceChatToggle.isOn = SecureStuff.PlayerPreferences.GetInt(PlayerPrefKeys.VoiceChatToggle, 1) == 1;
			PushToTalkToggle.isOn = SecureStuff.PlayerPreferences.GetInt(PlayerPrefKeys.PushToTalkToggle, 1) == 1;
			cacheVersionText.text = "";
		}

		public void OnClearSoundCacheOption()
		{
			Addressables.CleanBundleCache();
			Caching.ClearCache();
			AddressableCatalogueManager.LoadHostCatalogues();
			cacheVersionText.text = "<color=green>Cache cleared. Please restart the game.</color>";
		}


		public void ResetDefaults()
		{
			ModalPanelManager.Instance.Confirm(
				"Are you sure?",
				() =>
				{
					UIManager.ToggleTTS(false);
					AudioManager.AmbientVolume(0.2f);
					AudioManager.SoundFXVolume(0.2f);
					AudioManager.MusicVolume(0.2f);
					AudioManager.TtsVolume(0.2f);
					AudioListener.volume = 1;
					AudioManager.CommonRadioChatter(false);
					AudioManager.RadioChatterVolume(0.2f);
					Refresh();
				},
				"Reset"
			);
		}
	}
}
