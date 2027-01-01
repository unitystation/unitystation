using System;
using System.Collections.Generic;
using System.Linq;
using Shared.Managers;
using UnityEngine;
using UnityEngine.AddressableAssets;
using US13.Core.Chat;
using US13.Core.Highlight;
using US13.Core.Initialisation;
using US13.Core.Lighting_System;
using US13.Core.TranslationSystem;
using US13.Core.TTS;
using US13.Items.Implants.Organs;
using US13.Learning;
using US13.Managers;
using US13.Managers.AddressableManager;
using US13.Managers.SettingsManager;
using US13.PlayerPrefs;
using US13.UI.Core.OptionsMenu.ThemeOptions;
using US13.UI.Core.RightClick;
using US13.UI.Systems;
using US13.UI.Systems.MainHUD.UI_Bottom;

namespace US13.UI.Core.OptionsMenu
{
	public class OptionManager : SingletonManager<OptionManager>
	{
		public static Dictionary<Option,OptionData> Options = new Dictionary<Option,OptionData>()
		{
			//=========================================== Display ====================================
			{Option.Fullscreen,
				new OptionData() {DisplayName = "Fullscreen", OptionType = OptionType.Abool, PreferenceKey = "Fullscreen",
					Group = "Screen", Description = "Fill the display at its native resolution. Turn this off to play in a window.",
					OptionCategoryType = OptionCategoryType.Display,
					OnChangeAction = o => {DisplaySettings.Instance.SetFullscreen((bool)o); return ""; },
					Show = () => { return true; },
					Default = () => { return false; },
				}},
			{Option.VSync,
				new OptionData() {DisplayName = "VSync", OptionType = OptionType.Abool, PreferenceKey = "VSync",
					Group = "Screen", Description = "Synchronize frames with your monitor to reduce screen tearing. Turn this off to set a target frame rate.",
					OptionCategoryType = OptionCategoryType.Display,
					OnChangeAction = o => {DisplaySettings.Instance.VSyncEnabled =(bool)o; return ""; },
					Show = () => { return true; },
					Default = () => { return true; },
				}},
			{Option.TargetFPS,
				new OptionData() {DisplayName = "Target Frame Rate", OptionType = OptionType.Afloat, PreferenceKey = "TargetFPS",
					Group = "Screen", Description = "Limit how many frames the game tries to draw each second when VSync is off.",
					OptionCategoryType = OptionCategoryType.Display,
					OnChangeAction = o => DisplayOptions.OnFrameRateTargetEdit(Mathf.RoundToInt((float)o)),
					Show = () => { return DisplaySettings.Instance.VSyncEnabled == false; },
					Default = () => { return 60f; }
				}},
			{Option.CameraZoomSize,
				new OptionData() {DisplayName = "Camera Zoom Size", OptionType = OptionType.Aslider, PreferenceKey = "CameraZoomSize",
					Group = "Camera", Description = "Adjust how much of the station fits on screen at once.",
					OptionCategoryType = OptionCategoryType.Display,
					OnChangeAction = o => { DisplaySettings.Instance.ZoomLevel = Mathf.RoundToInt( (float)o * 8); return ""; },
					Show = () => { return true;},
					Default = () => { return 1f; },
					UIParameters = () => { return (new  Vector2(1f, 8f), true); },
				}},
			{Option.UIScale,
				new OptionData() {DisplayName = "UI Scale", OptionType = OptionType.AVector2, PreferenceKey = "UIScale",
					Group = "Screen", Description = "Set the reference width and height for the HUD. Smaller dimensions make the interface look larger.",
					OptionCategoryType = OptionCategoryType.Display,
					OnChangeAction = o =>
					{
						var size = (Vector2)o;
						if (!float.IsFinite(size.x) || !float.IsFinite(size.y) || size.x <= 0 || size.y <= 0)
							return "Both dimensions must be positive numbers.";
						UIManager.Instance.Scaler.referenceResolution = size;
						return "";
					},
					Show = () => { return true; },
					Default = () => { return DisplaySettings.UISCALE_DEFAULT; }
				}},
			{Option.ZoomUsingScrollOption,
				new OptionData() {DisplayName = "Zoom Using Scroll Wheel", OptionType = OptionType.Abool, PreferenceKey = "ZoomUsingScrollWheel",
					Group = "Camera", Description = "Use the mouse wheel to zoom the camera in and out.",
					OptionCategoryType = OptionCategoryType.Display,
					OnChangeAction = o => {  DisplaySettings.Instance.ScrollWheelZoom = (bool) o; return ""; },
					Show = () => { return true; },
					Default = () => { return true; }
				}},
			{Option.ItemLayerShadows,
				new OptionData() {DisplayName = "Item Layer Shadows", OptionType = OptionType.Abool, PreferenceKey = "ItemLayerShadows",
					Group = "Rendering", Description = "Draw shadows beneath items to help them stand out from the floor.",
					OptionCategoryType = OptionCategoryType.Display,
					OnChangeAction = o => {  LoadManager.Instance.SetMaterialStatus((bool) o);  return ""; },
					Show = () => { return true; },
					Default = () => { return true; }
				}},
			{Option.ShuttleRadarRotation,
				new OptionData() {DisplayName = "Shuttle Radar Rotation", OptionType = OptionType.Abool, PreferenceKey = "ShuttleRadarRotation",
					Group = "Camera", Description = "Rotate the radar view as the shuttle turns.",
					OptionCategoryType = OptionCategoryType.Display,
					OnChangeAction = o => {  ShuttleCameraRenderer.RotateCamera = ((bool) o);  return ""; },
					Show = () => { return true; },
					Default = () => { return true; }
				}},
			//=========================================== Audio ====================================
			{Option.MasterVolume,
				new OptionData() {DisplayName = "Master Volume", OptionType = OptionType.Aslider, PreferenceKey = "MasterVolume",
					Group = "Volume", Description = "Adjust the overall volume of the game, including music and sound effects.",
					OptionCategoryType = OptionCategoryType.Audio,
					OnChangeAction = o => { AudioManager.MasterVolume((float)o); return ""; },
					Show = () => { return true; },
					Default = () => { return 0.5f; },
					UIParameters = () => { return (new  Vector2(0.001f, 1f), false); },
				}},
			{Option.MusicVolume,
				new OptionData() {DisplayName = "Music Volume", OptionType = OptionType.Aslider, PreferenceKey = "MusicVolume",
					Group = "Volume", Description = "Adjust music volume without changing other sounds.",
					OptionCategoryType = OptionCategoryType.Audio,
					OnChangeAction = o => {  AudioManager.MusicVolume((float)o); return ""; },
					Show = () => { return true; },
					Default = () => { return 0.2f; },
					UIParameters = () => { return (new  Vector2(0.001f, 1f), false); },
				}},
			{Option.SoundFXVolume,
				new OptionData() {DisplayName = "Sound FX Volume", OptionType = OptionType.Aslider, PreferenceKey = "SoundFXVolume",
					Group = "Volume", Description = "Adjust the volume of sound effects such as tools, doors and impacts.",
					OptionCategoryType = OptionCategoryType.Audio,
					OnChangeAction = o => { AudioManager.SoundFXVolume((float)o); return ""; },
					Show = () => { return true; },
					Default = () => { return 0.2f; },
					UIParameters = () => { return (new  Vector2(0.001f, 1f), false); },
				}},
			{Option.AmbientVolume,
				new OptionData() {DisplayName = "Ambient Volume", OptionType = OptionType.Aslider, PreferenceKey = "AmbientVolume",
					Group = "Volume", Description = "Adjust background sounds from your surroundings.",
					OptionCategoryType = OptionCategoryType.Audio,
					OnChangeAction = o => { AudioManager.AmbientVolume((float)o); return ""; },
					Show = () => { return true; },
					Default = () => { return 0.2f; },
					UIParameters = () => { return (new Vector2(0.001f, 1f), false); },
				}},
			{Option.AudioReflections,
				new OptionData() {DisplayName = "Audio Reflections", OptionType = OptionType.Abool, PreferenceKey = "AudioReflections",
					Group = "Environment", Description = "Let sounds reflect off nearby surfaces.",
					OptionCategoryType = OptionCategoryType.Audio,
					OnChangeAction = o => { AudioManager.Instance.EnableAudioReflections = (bool)o; return ""; },
					Show = () => { return true; },
					Default = () => { return true; },
				}},
			{Option.TTSToggle,
				new OptionData() {DisplayName = "Text to speech", OptionType = OptionType.Abool, PreferenceKey = "TTSToggle",
					Group = "Text to speech", Description = "Read supported chat messages aloud using a synthesized voice.",
					OptionCategoryType = OptionCategoryType.Audio,
					OnChangeAction = o => { UIManager.ToggleTTS((bool)o); return ""; },
					Show = () => { return true; },
					Default = () => { return true; },
				}},
			{Option.TTSVolume,
				new OptionData() {DisplayName = "Text to speech Volume", OptionType = OptionType.Aslider, PreferenceKey = "TTSVolume",
					Group = "Text to speech", Description = "Adjust the volume of synthesized speech.",
					OptionCategoryType = OptionCategoryType.Audio,
					OnChangeAction = o => { AudioManager.TtsVolume((float)o); return ""; },
					Show = () => { return true; },
					Default = () => { return 0.2f; },
					UIParameters = () => { return (new  Vector2(0.001f, 1f), false); },
				}},
			{Option.AudioRadioNotification,
				new OptionData() {DisplayName = "Radio notification volume", OptionType = OptionType.Aslider, PreferenceKey = "AudioRadioNotification",
					Group = "Radio", Description = "Set the volume of the notification that plays when radio traffic arrives.",
					OptionCategoryType = OptionCategoryType.Audio,
					OnChangeAction = o => { AudioManager.RadioChatterVolume((float)o); return ""; },
					Show = () => { return true; },
					Default = () => { return 0.2f; },
					UIParameters = () => { return (new  Vector2(0.001f, 1f), false); },
				}},
			{Option.RadioCommonNotificationNoise,
				new OptionData() {DisplayName = "Enable Radio noise on common", OptionType = OptionType.Abool, PreferenceKey = "RadioCommonNotificationNoise",
					Group = "Radio", Description = "Play radio notifications for messages on the common channel too.",
					OptionCategoryType = OptionCategoryType.Audio,
					OnChangeAction = o => { AudioManager.CommonRadioChatter((bool)o); return ""; },
					Show = () => { return true; },
					Default = () => { return false; },
				}},
			{Option.MicVoiceChat,
				new OptionData() {DisplayName = "Microphone enabled for voice chat", OptionType = OptionType.Abool, PreferenceKey = "MicVoiceChat",
					Group = "Voice chat", Description = "Allow voice chat to transmit audio from your microphone.",
					OptionCategoryType = OptionCategoryType.Audio,
					OnChangeAction = o => {VoiceChatManager.ClientEnabled  = (bool)o; return ""; },
					Show = () => { return true; },
					Default = () => { return true; },
				}},
			{Option.MicPushToTalkVoiceChat,
				new OptionData() {DisplayName = "Microphone Push to Talk", OptionType = OptionType.Abool, PreferenceKey = "MicPushToTalkVoiceChat",
					Group = "Voice chat", Description = "Transmit your voice only while you hold the push-to-talk key.",
					OptionCategoryType = OptionCategoryType.Audio,
					OnChangeAction = o => {VoiceChatManager.ClientPushToTalk = (bool)o; return ""; },
					Show = () => { return true; },
					Default = () => { return false; },
				}},
			{Option.AddressableCatalogueClear,
				new OptionData() {DisplayName = "Clear Addressable Catalogue", OptionType = OptionType.AButton, PreferenceKey = "AddressableCatalogueClear",
					Group = "Audio resources", Description = "Clear cached bundles and reload the host catalogues. Assets may need to download again.",
					OptionCategoryType = OptionCategoryType.Audio,
					OnChangeAction = o => {
						Addressables.CleanBundleCache();
						Caching.ClearCache();
						AddressableCatalogueManager.LoadHostCatalogues(); return ""; },
					Show = () => { return true; },
				}},


			//===================================================== Themes =====================================================
			{Option.ChatBubbleTheme,
				new OptionData() {DisplayName = "Chat Bubble Theme", OptionType = OptionType.ADropDown, PreferenceKey = "ChatBubbleTheme",
					Group = "Chat bubbles", Description = "Choose the visual style of speech bubbles above characters.",
					OptionCategoryType = OptionCategoryType.Theme,
					OnChangeAction = o => { ThemeManager.SetPreferredTheme(ThemeType.ChatBubbles, (string) o); return ""; },
					Show = () => { return true; },
					Default = () => { return "Default"; },
					UIParameters = () => { return ThemeManager.GetThemeOptions(ThemeType.ChatBubbles); },
				}},
			{Option.ChatBubbleSize,
				new OptionData() {DisplayName = "Chat Bubble Size", OptionType = OptionType.Aslider, PreferenceKey = "ChatBubbleSize",
					Group = "Chat bubbles", Description = "Change the size of speech bubbles above characters.",
					OptionCategoryType = OptionCategoryType.Theme,
					OnChangeAction = o => { DisplaySettings.Instance.ChatBubbleSize = (float) o; return ""; },
					Show = () => { return true; },
					Default = () => { return 3f; },
					UIParameters = () => { return (new  Vector2(1f, 5f), true); },
				}},
			{Option.ChatBubbleCharacterSpeed,
				new OptionData() {DisplayName = "Chat Bubble Character Pop In Speed", OptionType = OptionType.Aslider, PreferenceKey = "ChatBubbleCharacterSpeed",
					Group = "Chat bubbles", Description = "Set the delay between characters as speech appears. Shorter delays reveal words faster.",
					OptionCategoryType = OptionCategoryType.Theme,
					OnChangeAction = o => { DisplaySettings.Instance.ChatBubblePopInSpeed = (float) o; return ""; },
					Show = () => { return true; },
					Default = () => { return 0.05f; },
					UIParameters = () => { return (new Vector2(0f, 1f), false);},
				}},
			{Option.ChatBubbleMaxNum,
				new OptionData() {DisplayName = "Chat Bubble Maximum Number", OptionType = OptionType.Aslider, PreferenceKey = "ChatBubbleMaxNum",
					Group = "Chat bubbles", Description = "Limit the number of speech bubbles shown together for a speaker.",
					OptionCategoryType = OptionCategoryType.Theme,
					OnChangeAction = o => { ChatBubble.ChatBubble.SetPreferenceNummberBubbles(Mathf.RoundToInt((float) o)); return ""; },
					Show = () => { return true; },
					Default = () => { return 2f; },
					UIParameters = () => { return (new  Vector2(1f, 5f), true); },
				}},
			{Option.ChatBubbleAdditionalTime,
				new OptionData() {DisplayName = "Chat Bubble Appearance Time", OptionType = OptionType.Aslider, PreferenceKey = "ChatBubbleAdditionalTime",
					Group = "Chat bubbles", Description = "Add extra reading time before a speech bubble disappears.",
					OptionCategoryType = OptionCategoryType.Theme,
					OnChangeAction = o => {DisplaySettings.Instance.ChatBubbleAdditionalTime = (float) o; return ""; },
					Show = () => { return true; },
					Default = () => { return 2f; },
					UIParameters = () => { return (new  Vector2(0f, 10f), false); },
				}},
			{Option.ChatBubbleInstant,
				new OptionData() {DisplayName = "Instant Chat Bubbles", OptionType = OptionType.Abool, PreferenceKey = "ChatBubbleInstant",
					Group = "Chat bubbles", Description = "Show the whole message immediately instead of revealing one character at a time.",
					OptionCategoryType = OptionCategoryType.Theme,
					OnChangeAction = o =>
					{
						DisplaySettings.Instance.ChatBubbleInstant = (bool) o;
						return "";
					},
					Show = () => { return true; },
					Default = () => { return false; },
				}},
			{Option.ChatBubbleClown,
				new OptionData() {DisplayName = "Colourful Clown Chat Bubbles", OptionType = OptionType.Abool, PreferenceKey = "ChatBubbleClown",
					Group = "Chat bubbles", Description = "Use colourful text for the clown's speech bubbles.",
					OptionCategoryType = OptionCategoryType.Theme,
					OnChangeAction = o =>
					{
						if ((bool) o)
						{
							DisplaySettings.Instance.ChatBubbleClownColour = 1;
						}
						else
						{
							DisplaySettings.Instance.ChatBubbleClownColour = 0;
						}
						return "";
					},
					Show = () => { return true; },
					Default = () => { return true; },
				}},
			{Option.ChatLogSizeOption,
				new OptionData() {DisplayName = "Chat Log Maximum Size", OptionType = OptionType.Aslider, PreferenceKey = "ChatLogSizeOption",
					Group = "Chat log", Description = "Set how many messages to keep in the chat history before discarding older entries.",
					OptionCategoryType = OptionCategoryType.Theme,
					OnChangeAction = o => {ChatUI.SetLogLength((float)o); return ""; },
					Show = () => { return true; },
					Default = () => { return 90f; },
					UIParameters = () => { return (new  Vector2(80f, 2500f), true); },
				}},
			{Option.ChatFontSize,
				new OptionData() {DisplayName = "Chat Font Size", OptionType = OptionType.Aslider, PreferenceKey = "fontscale",
					Group = "Chat log", Description = "Change the size of the text in the chat log.",
					OptionCategoryType = OptionCategoryType.Theme,
					OnChangeAction = o => { ChatUI.SetFontSize((float)o); return ""; },
					Show = () => { return true; },
					Default = () => { return 1f; },
					UIParameters = () => { return (new  Vector2(1, 32), true); },
				}},
			{Option.HoverDelayOption,
				new OptionData() {DisplayName = "Hover Tooltip Delay", OptionType = OptionType.Aslider, PreferenceKey = "HoverDelayOption",
					Group = "Interaction", Description = "Set how long the pointer must rest on an object before its tooltip appears.",
					OptionCategoryType = OptionCategoryType.Theme,
					OnChangeAction = o =>
					{
						if (UIManager.Instance.HoverTooltipUI == null) return "";

						UIManager.Instance.HoverTooltipUI.HoverDelay = (float)o;
						return "";
					},
					Show = () => { return true; },
					Default = () => { return 1.5f; },
					UIParameters = () => { return (new  Vector2(0.1f, 2.25f), false); },
				}},
			{Option.ChatFontTheme,
				new OptionData() {DisplayName = "Chat Font", OptionType = OptionType.ADropDown, PreferenceKey = "ChatFontTheme",
					Group = "Chat log", Description = "Select the typeface used for chat messages.",
					OptionCategoryType = OptionCategoryType.Theme,
					OnChangeAction = o => { ChatUI.SetFont((string)o); return "";  },
					Show = () => { return true; },
					Default = () => { return "LiberationSans SDF"; },
					UIParameters = () => { return ChatManager.Instance.Fonts.Select(font => font.name).ToList(); },
				}},
			{Option.RightClickStyle,
				new OptionData() {DisplayName = "Right Click Style", OptionType = OptionType.ADropDown, PreferenceKey = "RightClickStyle",
					Group = "Interaction", Description = "Choose the type right-click menu that appears when right-clicking something.",
					OptionCategoryType = OptionCategoryType.Theme,
					OnChangeAction = o => { RightClickManager.SetRightClickPreference((string)o); return "";  },
					Show = () => { return true; },
					Default = () => { return nameof(PreferenceRightClickOption.Radial); },
					UIParameters = () => { return RightClickManager.AvailableRightClickOptions.Keys.ToList(); },
				}},

			{Option.EnableChatBackground,
				new OptionData() {DisplayName = "Chat Entries Always Have a Background", OptionType = OptionType.Abool, PreferenceKey = PlayerPrefKeys.CHAT_BACKGROUND_ALLWAYS_ENABLED,
					Group = "Chat log", Description = "Keep a background behind each message to make chat easier to read.",
					OptionCategoryType = OptionCategoryType.Theme,
					OnChangeAction = o => { ChatUI.SetEntryBackground((bool)o); return ""; },
					Show = () => { return true; },
					Default = () => { return false; },
				}},


			{Option.ItemHighlight,
				new OptionData() {DisplayName = "Enable Item Highlight", OptionType = OptionType.Abool, PreferenceKey = "ItemHighlight",
					Group = "Interaction", Description = "Highlight items under the pointer to make them easier to identify.",
					OptionCategoryType = OptionCategoryType.Theme,
					OnChangeAction = o => { Highlight.SetPreference((bool)o); return "";  },
					Show = () => { return true; },
					Default = () => { return true; },
				}},

			{Option.ThrowToggle,
				new OptionData() {DisplayName = "Throw Key Hold", OptionType = OptionType.Abool, PreferenceKey = "ThrowToggle",
					Group = "Interaction", Description = "Hold the throw key to aim a throw. Turn this off to toggle throw mode with a press.",
					OptionCategoryType = OptionCategoryType.Theme,
					OnChangeAction = o => { ControlAction.SetPreferenceThrowHoldPreference((bool)o); return "";  },
					Show = () => { return true; },
					Default = () => { return false; },
				}},

			{Option.ChatNameHighlight,
				new OptionData() {DisplayName = "Highlight Character/OOC Name In Chat", OptionType = OptionType.Abool, PreferenceKey = "ChatNameHighlight",
					Group = "Mentions", Description = "Highlight mentions of your character name or out-of-character name in chat.",
					OptionCategoryType = OptionCategoryType.Theme,
					OnChangeAction = o => { ThemeManager.Instance.ChatHighlightToggle((bool)o); return "";  },
					Show = () => { return true; },
					Default = () => { return true; },
				}},

			{Option.ChatMentionSound,
				new OptionData() {DisplayName = "Play Sound When Mentioned In Chat", OptionType = OptionType.Abool, PreferenceKey = "ChatMentionSound",
					Group = "Mentions", Description = "Play a notification when a chat message mentions you.",
					OptionCategoryType = OptionCategoryType.Theme,
					OnChangeAction = o => { ThemeManager.Instance.MentionSoundToggle((bool)o); return "";  },
					Show = () => { return true; },
					Default = () => { return true; },
				}},

			{Option.MentionSoundDropDown,
				new OptionData() {DisplayName = "Mention Sound", OptionType = OptionType.ADropDown, PreferenceKey = "MentionSoundDropDown",
					Group = "Mentions", Description = "Choose the sound that plays when someone mentions your name.",
					OptionCategoryType = OptionCategoryType.Theme,
					OnChangeAction = o => { ThemeManager.Instance.MentionSoundIndexChange((string)o); return "";  },
					Show = () => { return true; },
					Default = () => { return "Assets/Prefabs/UI/Blip.prefab"; },
					UIParameters = () => { return ThemeManager.Instance.MentionSounds.Select(font => font.AssetAddress).ToList(); },
				}},

			{Option.MinimumChatFadeOption,
				new OptionData() {DisplayName = "Minimum background alpha for chat fade", OptionType = OptionType.Aslider, PreferenceKey = "MinimumChatFadeOption",
					Group = "Chat log", Description = "Set how visible the chat background remains when chat fades out.",
					OptionCategoryType = OptionCategoryType.Theme,
					OnChangeAction = o => { ChatUI.SetBackgroundAlpha((float)o); return "";  },
					Show = () => { return true; },
					Default = () => { return 0f; },
					UIParameters = () => { return (new  Vector2(0f, 1f), false); },
				}},

			{Option.MinimumChatContentFadeOption,
				new OptionData() {DisplayName = "Minimum content alpha for chat fade", OptionType = OptionType.Aslider, PreferenceKey = "MinimumChatContentFadeOption",
					Group = "Chat log", Description = "Set how visible messages remain when chat fades out.",
					OptionCategoryType = OptionCategoryType.Theme,
					OnChangeAction = o => { ChatUI.SetContentAlpha((float)o); return "";  },
					Show = () => { return true; },
					Default = () => { return 0f; },
					UIParameters = () => { return (new  Vector2(0f, 1f), false); },
				}},


			{Option.TTSDefault,
				new OptionData() {DisplayName = "System TTS Voice", OptionType = OptionType.ADropDown, PreferenceKey = "TTSDefault",
					Group = "Language and speech", Description = "Choose the default voice used for system text-to-speech messages.",
					OptionCategoryType = OptionCategoryType.Theme,
					OnChangeAction = o => { TTSVoices.SetSystemTTS((string)o); return "";  },
					Show = () => { return true; },
					Default = () => { return "Male 01"; },
					UIParameters = () => { return TTSVoices.Voices.ToList(); },
				}},

			{Option.Language,
				new OptionData() {DisplayName = "Language", OptionType = OptionType.ADropDown, PreferenceKey = PlayerPrefKeys.LanguagePreference,
					Group = "Language and speech", Description = "Choose the translation to use where available. System follows your device language.",
					OptionCategoryType = OptionCategoryType.Theme,
					OnChangeAction = o =>
					{
						// Initialise reads the preference directly.
						SecureStuff.PlayerPreferences.SetString(PlayerPrefKeys.LanguagePreference, (string)o);
						TranslationManager.Instance.Initialise();
						return "";
					},
					Show = () => { return true; },
					Default = () => { return "System"; },
					UIParameters = () => { return TranslationSystem.AvailableLanguages.ToList(); },
				}},
			{Option.ItemSwapSpeed,
				new OptionData() {DisplayName = "Item Swap Animation Speed", OptionType = OptionType.Aslider, PreferenceKey = "ItemSwapSpeed",
					Group = "Interaction", Description = "Set the duration of the animation when an item changes slots.",
					OptionCategoryType = OptionCategoryType.Theme,
					OnChangeAction = o => { UI_ItemImage.AnimationSpeed = (float)o; return "";  },
					Show = () => { return true; },
					Default = () => { return 0.15f; },
					UIParameters = () => { return (new  Vector2(0f, 1f), false); },
				}},
			{Option.AnimateNewChatEntries,
				new OptionData() {DisplayName = "Animate New Chat Entries", OptionType = OptionType.Abool, PreferenceKey = "AnimateNewChatEntries",
					Group = "Chat log", Description = "Animate messages as they appear in the chat log.",
					OptionCategoryType = OptionCategoryType.Theme,
					OnChangeAction = o => { ChatUI.AnimateNewChatEntries = (bool)o; return "";  },
					Show = () => { return true; },
					Default = () => { return true; },
				}},
			{Option.MouthAnimations,
				new OptionData() {DisplayName = "Play mouth animations when speaking", OptionType = OptionType.Abool, PreferenceKey = "MouthAnimations",
					Group = "Language and speech", Description = "Animate characters' mouths when they speak.",
					OptionCategoryType = OptionCategoryType.Theme,
					OnChangeAction = o => { Tongue.SpeechAnimationEnabled = (bool)o; return "";  },
					Show = () => { return true; },
					Default = () => { return true; },
				}},

			{Option.AmbientOcclusionAlpha,
				new OptionData() {DisplayName = "Ambient Occlusion Visibility", OptionType = OptionType.Aslider, PreferenceKey = "AmbientOcclusionAlpha",
					Group = "Lighting", Description = "Adjust the darkness of contact shadows around objects and walls.",
					OptionCategoryType = OptionCategoryType.Theme,
					OnChangeAction = o => { ShadowMaskRenderer.shadowAlpha = (float)o; return "";  },
					Show = () => { return true; },
					Default = () => { return 0.5f; },
					UIParameters = () => { return (new  Vector2(0f, 1.5f), false); },
				}},
			{Option.AmbientOcclusionSpread,
				new OptionData() {DisplayName = "Ambient Occlusion Spread", OptionType = OptionType.Aslider, PreferenceKey = "AmbientOcclusionSpread",
					Group = "Lighting", Description = "Change how far contact shadows soften and spread across nearby surfaces.",
					OptionCategoryType = OptionCategoryType.Theme,
					OnChangeAction = o => { ShadowMaskRenderer.blurSpread = (float)o; return "";  },
					Show = () => { return true; },
					Default = () => { return 12f; },
					UIParameters = () => { return (new  Vector2(2f, 15f), false); },
				}},

			// ========================================= Gameplay =========================================
			{Option.PlayerExperienceLevel,
				new OptionData() {DisplayName = "Player Experience Level", OptionType = OptionType.ADropDown, PreferenceKey = "PlayerExperienceLevel",
					Group = "Learning", Description = "Choose your familiarity with the game to tailor the tips you receive.",
					OptionCategoryType = OptionCategoryType.Gameplay,
					OnChangeAction = o =>
					{
						switch ((string)o)
						{
							case "New to SS13":
								ProtipManager.SavePreferredExperienceLevel(ProtipManager.ExperienceLevel.NewToSpaceStation);
								break;
							case "New to Unitystation":
								ProtipManager.SavePreferredExperienceLevel(ProtipManager.ExperienceLevel.NewToUnityStation);
								break;
							case "Experienced":
								ProtipManager.SavePreferredExperienceLevel(ProtipManager.ExperienceLevel.SomewhatExperienced);
								break;
							case "ROBUST":
								ProtipManager.SavePreferredExperienceLevel(ProtipManager.ExperienceLevel.Robust);
								break;
						}

						return "";
					},
					Show = () => { return true; },
					Default = () => { return "New to SS13"; },
					UIParameters = () => { return new List<string>(){ "New to SS13","New to Unitystation","Experienced","ROBUST" }; },
				}},
			{Option.A3DMode,
				new OptionData() {DisplayName = "3D Mode", OptionType = OptionType.AButton, PreferenceKey = "A3DMode",
					Group = "Experimental", Description = "Open the experimental 3D mode prompt. Switching views can briefly freeze the game.",
					OptionCategoryType = OptionCategoryType.Gameplay,
					OnChangeAction = o =>
					{
						if (Manager3D.Instance == null) return "";

						Manager3D.Instance.PromptConvertTo3D();
						return "";
					},
					Show = () => { return true; },
				}},
			// ========================================= Misc =========================================

			{Option.StreamerMode,
				new OptionData() {DisplayName = "Streamer mode", OptionType = OptionType.Abool, PreferenceKey = "StreamerMode",
					Group = "Privacy", Description = "Hide sensitive player information in the admin player list when sharing your screen.",
					OptionCategoryType = OptionCategoryType.Misc,
					OnChangeAction = o => {MiscSettings.Instance.StreamerModeEnabled = (bool)o; return "";  },
					Show = () => { return true; },
					Default = () => { return false; },
				}},
		};


		// Apply preferences even if the player never opens the document.
		public void Initialise()
		{
			OptionPreferences.ApplySavedOptions();
		}
	}
	public enum Option
	{
		Fullscreen,
		VSync,
		TargetFPS,
		CameraZoomSize,
		UIScale,
		ZoomUsingScrollOption,
		ItemLayerShadows,
		ShuttleRadarRotation,
		MasterVolume,
		MusicVolume,
		SoundFXVolume,
		AmbientVolume,
		AudioReflections,
		TTSToggle,
		TTSVolume,
		AudioRadioNotification,
		RadioCommonNotificationNoise,
		MicVoiceChat,
		MicPushToTalkVoiceChat,
		AddressableCatalogueClear,
		ChatBubbleTheme,
		ChatBubbleSize,
		ChatBubbleCharacterSpeed,
		ChatBubbleMaxNum,
		ChatBubbleAdditionalTime,
		ChatBubbleInstant,
		ChatBubbleClown,
		ChatLogSizeOption,
		ChatFontSize,
		HoverDelayOption,
		ChatFontTheme,
		RightClickStyle,
		EnableChatBackground,
		ItemHighlight,
		ThrowToggle,
		ChatNameHighlight,
		ChatMentionSound,
		MentionSoundDropDown,
		MinimumChatFadeOption,
		MinimumChatContentFadeOption,
		TTSDefault,
		Language,
		PlayerExperienceLevel,
		A3DMode,
		StreamerMode,
		ItemSwapSpeed,
		MouthAnimations,
		AnimateNewChatEntries,
		AmbientOcclusionAlpha,
		AmbientOcclusionSpread
	}

	public struct OptionData
	{
		public string DisplayName;
		public string Group;
		public string Description;
		public string PreferenceKey;
		public OptionType OptionType;
		public OptionCategoryType OptionCategoryType;
		public Func<object, string> OnChangeAction;
		public Func<bool> Show;
		public Func<object> Default;
		public Func<object> UIParameters;
	}


	public enum OptionType
	{
		Abool,
		Afloat,
		Aslider,
		AVector2,
		AButton,
		ADropDown

	}
	public enum OptionCategoryType
	{
		Display,
		Audio,
		Theme,
		Gameplay,
		Misc,
		Controls,
	}
}
