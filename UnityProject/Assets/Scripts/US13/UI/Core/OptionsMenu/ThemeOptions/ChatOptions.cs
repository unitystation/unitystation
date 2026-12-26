using UnityEngine;
using UnityEngine.Serialization;
using UnityEngine.UI;
using US13.Core.Chat;
using US13.PlayerPrefs;

namespace US13.UI.Core.OptionsMenu.ThemeOptions
{
	/// <summary>
	/// Controller for the chat options
	/// </summary>
	public class ChatOptions : MonoBehaviour
	{
		[FormerlySerializedAs("chatSlider")] [SerializeField] private Slider chatLogSlider;
		[SerializeField] private Slider chatFontSizeSlider;
        [SerializeField] private Text chatSliderValueLabel;
        [SerializeField] private Text chatFontSizeSliderValueLabel;

        public static string FONTSCALE_KEY = "fontscale";
        public static int FONTSCALE_KEY_DEFAULT = 1;

        private void OnEnable()
        {
            PresistOptions(1);
            if (chatLogSlider != null && chatSliderValueLabel)
            {
	            chatSliderValueLabel.text = chatLogSlider.value.ToString();
            }
            if (chatFontSizeSlider != null && chatFontSizeSliderValueLabel != null)
            {
	            var inty = SecureStuff.PlayerPreferences.GetFloat(FONTSCALE_KEY, FONTSCALE_KEY_DEFAULT);
	            chatFontSizeSlider.value = inty;
	            chatFontSizeSliderValueLabel.text = chatFontSizeSlider.value.ToString();
            }
        }

        private void OnDisable()
        {
            PresistOptions();
        }

        /// <summary>
        /// Saves chat settings, 0 is set and 1 is get values from SecureStuff.PlayerPreferences.
        /// </summary>
        private void PresistOptions(int GetterSetter = 0)
        {
            if(GetterSetter == 0)
            {
                 SecureStuff.PlayerPreferences.SetInt(PlayerPrefKeys.ChatLogSize, ChatUI.maxLogLength);
            }
            else
            {
                 ChatUI.SetLogLength(SecureStuff.PlayerPreferences.GetFloat("ChatLogSizeOption", SecureStuff.PlayerPreferences.GetInt(PlayerPrefKeys.ChatLogSize, 90)));
                 if (chatLogSlider != null) chatLogSlider.SetValueWithoutNotify(ChatUI.maxLogLength);
            }
        }

        public void UpdateChatLogMaximumSize()
        {
            ChatUI.SetLogLength(chatLogSlider.value);
            SecureStuff.PlayerPreferences.SetFloat("ChatLogSizeOption", ChatUI.maxLogLength);
            chatSliderValueLabel.text = chatLogSlider.value.ToString();
            PresistOptions();
        }

        public void UpdateChatFontSize()
        {
	        SecureStuff.PlayerPreferences.SetFloat(FONTSCALE_KEY, chatFontSizeSlider.value);
	        ChatUI.SetFontSize(chatFontSizeSlider.value);
	        SecureStuff.PlayerPreferences.Save();
	        chatFontSizeSliderValueLabel.text = chatFontSizeSlider.value.ToString();
        }
    }
}