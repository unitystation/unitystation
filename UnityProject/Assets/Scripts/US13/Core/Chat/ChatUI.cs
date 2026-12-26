using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using System.Text.RegularExpressions;
using Logs;
using SecureStuff;
using Shared.Managers;
using UnityEngine;
using UnityEngine.UIElements;
using US13.Core.Addressables;
using US13.Core.Chat.ChatContext;
using US13.Core.Input_System;
using US13.Items;
using US13.Managers;
using US13.Messages.Client.Admin;
using US13.Player;
using US13.Player.Language;
using US13.PlayerPrefs;
using US13.UI.Core.OptionsMenu.ThemeOptions;
using US13.UI.Systems;
using US13.UI.Systems.IngameMenu;
using Util;
using whisper;
using Event = US13.Managers.Event;
using PointerType = UnityEngine.UIElements.PointerType;

namespace US13.Core.Chat
{
	public class ChatUI : SingletonManager<ChatUI>
	{
		private                                VisualElement                    root, chat, composer, channels, dialog;
		private                                ScrollView                       feed, dialogLog;
		private                                List<VisualElement>              feedHitTargets;
		private                                IVisualElementScheduledItem      followLatest;
		private                                TextField                        message, reply;
		private                                Label                            chatInputLabel;
		private                                VisualElement                    channelTooltip;
		private                                Toggle                           channelTooltipTarget;
		private                                string                           dialogName;
		private readonly                       Dictionary<string, List<string>> histories = new();
		private readonly                       Dictionary<ChatChannel, Toggle>  toggles   = new();
		private                                ChatChannel                      selectedChannels, availableChannelCache;
		private readonly                       ChatInputContext                 chatContext = new();
		private                                ParsedChatInput                  parsedInput;
		private                                ChatFilter                       chatFilter;
		private                                int                              selectedVoiceLevel;
		private                                bool                             windowCoolDown;
		private                                bool                             hoverOpened;
		private                                IVisualElementScheduledItem      pendingInputFocus;
		public                                 bool                             Showing { get; private set; }
		public static                          int                              maxLogLength           = 90;

		[SerializeField, Range(0, 6)]
		private int duplicateLookbackDepth = 1;

		public ChatChannel SelectedChannels
		{
			get => selectedChannels & GetAvailableChannels();
			set => selectedChannels = value;
		}

		public event Action<string, ChatChannel> OnChatInputChanged;
		public event Action                      OnChatWindowClosed;
		public static float                      ChatMinimumBackgroundAlpha = 0.5f;
		public static float                      ChatContentMinimumAlpha;
		public static bool                       AnimateNewChatEntries = true;
		public static float                      FontSize              = 15;
		public static bool                       EntryBackground;

		/// <summary>
		///     The main channels which shouldn't be active together.
		///     Local, Ghost and OOC.
		///     Order determines default selection priority so DON'T CHANGE THE ORDER!
		/// </summary>
		private static readonly List<ChatChannel> MainChannels = new()
		{
			ChatChannel.Local,

			//Blob only has access to blob so can be default
			ChatChannel.Blob,
			//Alien only has access to Alien so can be default
			ChatChannel.Alien,

			ChatChannel.Ghost,
			ChatChannel.OOC
		};

		/// <summary>
		///     Radio channels which should also broadcast to local
		/// </summary>
		private static readonly List<ChatChannel> RadioChannels = new()
		{
			ChatChannel.Common,
			ChatChannel.Supply,
			ChatChannel.CentComm,
			ChatChannel.Command,
			ChatChannel.Engineering,
			ChatChannel.Medical,
			ChatChannel.Science,
			ChatChannel.Security,
			ChatChannel.Service,
			ChatChannel.Syndicate
		};

		/// <summary>
		///     OtherChannels which don't broadcast to local
		/// </summary>
		private static readonly List<ChatChannel> OtherChannels = new()
		{
			ChatChannel.Binary,
			ChatChannel.Blob,
			ChatChannel.Alien
		};


		public static void SetFontSize(float value)
		{
			FontSize = 14 + Mathf.Clamp(Mathf.RoundToInt(value), 1, 32);
			Instance?.RefreshChatSettings();
		}

		public static void SetFont(string value)
		{
			if (ChatManager.Instance != null)
			{
				ChatManager.Instance.FontIndexToUse = value;
			}

			Instance?.RefreshChatSettings();
		}

		public static void SetLogLength(float value)
		{
			maxLogLength = Mathf.Max(1, Mathf.RoundToInt(value));
			Instance?.RefreshChatSettings();
		}

		public static void SetEntryBackground(bool value)
		{
			EntryBackground = value;
			Instance?.RefreshChatSettings();
		}

		public static void SetBackgroundAlpha(float value)
		{
			ChatMinimumBackgroundAlpha = Mathf.Clamp01(value);
			Instance?.RefreshChatSettings();
		}

		public static void SetContentAlpha(float value)
		{
			ChatContentMinimumAlpha = Mathf.Clamp01(value);
			Instance?.RefreshChatSettings();
		}

		public void RefreshChatSettings()
		{
			if (feed == null)
			{
				return;
			}

			while (feed.childCount > maxLogLength)
			{
				feed.RemoveAt(0);
			}

			Font font = ChatManager.Instance?.GetToolkitFont();
			foreach (FeedEntry entry in feed.Children())
			{
				entry.ApplySettings(font);
			}

			foreach (Label label in dialogLog.Query<Label>().ToList())
			{
				label.style.fontSize = FontSize;
				label.style.unityFontStyleAndWeight = ChatManager.Instance != null
					? ChatManager.Instance.ToolkitFontStyle
					: FontStyle.Normal;
				label.style.unityFontDefinition = font != null
					? FontDefinition.FromFont(font)
					: new StyleFontDefinition(StyleKeyword.Null);
			}

			SetBackdropOpacity(Showing ? 0.95f : ChatMinimumBackgroundAlpha);
		}

		public void SetPreferenceChatContent(float preference)
		{
			SetContentAlpha(preference);
			PlayerPreferences.SetFloat("MinimumChatContentFadeOption", preference);
			PlayerPreferences.SetFloat(PlayerPrefKeys.ChatContentMinimumAlpha, preference);
			PlayerPreferences.Save();
		}

		public float GetPreferenceChatContent()
		{
			if (PlayerPreferences.HasKey("MinimumChatContentFadeOption") ||
			    PlayerPreferences.HasKey(PlayerPrefKeys.ChatContentMinimumAlpha))
			{
				return PlayerPreferences.GetFloat("MinimumChatContentFadeOption",
				                                  PlayerPreferences.GetFloat(PlayerPrefKeys.ChatContentMinimumAlpha));
			}

			PlayerPreferences.SetFloat(PlayerPrefKeys.ChatContentMinimumAlpha, 0);
			PlayerPreferences.Save();
			return 0f;
		}

		public void SetPreferenceChatBackground(float preference)
		{
			SetBackgroundAlpha(preference);
			PlayerPreferences.SetFloat("MinimumChatFadeOption", preference);
			PlayerPreferences.SetFloat(PlayerPrefKeys.ChatBackgroundMinimumAlpha, preference);
			PlayerPreferences.Save();
		}

		public float GetPreferenceChatBackground()
		{
			if (PlayerPreferences.HasKey("MinimumChatFadeOption") ||
			    PlayerPreferences.HasKey(PlayerPrefKeys.ChatBackgroundMinimumAlpha))
			{
				return PlayerPreferences.GetFloat("MinimumChatFadeOption",
				                                  PlayerPreferences.GetFloat(PlayerPrefKeys
					                                                             .ChatBackgroundMinimumAlpha));
			}

			PlayerPreferences.SetFloat(PlayerPrefKeys.ChatBackgroundMinimumAlpha, 0);
			PlayerPreferences.Save();
			return 0f;
		}


		public override void Awake()
		{
			base.Awake();
			ChatMinimumBackgroundAlpha = GetPreferenceChatBackground();
			ChatContentMinimumAlpha    = GetPreferenceChatContent();
			// Preserve values saved by the earlier options panel when the current menu first opens.
			if (!PlayerPreferences.HasKey("MinimumChatFadeOption"))
			{
				PlayerPreferences.SetFloat("MinimumChatFadeOption", ChatMinimumBackgroundAlpha);
			}

			if (!PlayerPreferences.HasKey("MinimumChatContentFadeOption"))
			{
				PlayerPreferences.SetFloat("MinimumChatContentFadeOption", ChatContentMinimumAlpha);
			}

			if (!PlayerPreferences.HasKey("ChatFontTheme"))
			{
				PlayerPreferences.SetString("ChatFontTheme",
				                            PlayerPreferences.GetString("fontPref", "LiberationSans SDF"));
			}

			if (!PlayerPreferences.HasKey("ChatLogSizeOption"))
			{
				PlayerPreferences.SetFloat("ChatLogSizeOption",
				                           PlayerPreferences.GetInt(PlayerPrefKeys.ChatLogSize, 90));
			}

			if (!bool.TryParse(PlayerPreferences.GetString(PlayerPrefKeys.CHAT_BACKGROUND_ALLWAYS_ENABLED), out _))
			{
				PlayerPreferences.SetString(PlayerPrefKeys.CHAT_BACKGROUND_ALLWAYS_ENABLED,
				                            (PlayerPreferences.GetInt(PlayerPrefKeys.CHAT_BACKGROUND_ALLWAYS_ENABLED) ==
				                             1).ToString());
			}
		}

		public override void Start()
		{
			base.Start();
			BindDocument();

			SetFontSize(PlayerPreferences.GetFloat(ChatOptions.FONTSCALE_KEY, 1));
			SetFont(PlayerPreferences.GetString("ChatFontTheme",
			                                    PlayerPreferences.GetString("fontPref", "LiberationSans SDF")));
			SetLogLength(PlayerPreferences.GetFloat("ChatLogSizeOption",
			                                        PlayerPreferences.GetInt(PlayerPrefKeys.ChatLogSize, 90)));
			string backgroundPreference = PlayerPreferences.GetString(PlayerPrefKeys.CHAT_BACKGROUND_ALLWAYS_ENABLED);
			SetEntryBackground(bool.TryParse(backgroundPreference, out bool enabled)
				                   ? enabled
				                   : PlayerPreferences.GetInt(PlayerPrefKeys.CHAT_BACKGROUND_ALLWAYS_ENABLED) == 1);

			AnimateNewChatEntries = bool.TryParse(PlayerPreferences.GetString("AnimateNewChatEntries"), out bool animate) ? animate : true;
			chatFilter = Chat.Instance.GetComponent<ChatFilter>();
			EventManager.AddHandler(Event.UpdateChatChannels, OnUpdateChatChannels);
		}

		private void OnEnable()
		{
			if (root == null)
			{
				return;
			}

			VisualElement documentRoot = GetComponent<UIDocument>().rootVisualElement;
			if (documentRoot == null || root.parent == documentRoot)
			{
				return;
			}

			documentRoot.Clear();
			documentRoot.pickingMode = PickingMode.Ignore;
			documentRoot.Add(root);
		}

		private void OnDisable()
		{
			if (root == null)
			{
				return;
			}

			pendingInputFocus?.Pause();
			HideChannelTooltip();
			if (Showing || dialogName != null)
			{
				UIManager.IsInputFocus = false;
			}

			windowCoolDown = false;
		}

		private void BindDocument()
		{
			VisualElement documentRoot = GetComponent<UIDocument>().rootVisualElement;
			documentRoot.pickingMode = PickingMode.Ignore;
			root                     = documentRoot.Q("layout");
			chat                     = root.Q("chat");
			composer                 = root.Q("composer");
			channels                 = root.Q("channels");
			dialog                   = root.Q("dialog");
			channelTooltip           = root.Q("channel-tooltip");
			channelTooltip.RegisterCallback<GeometryChangedEvent>(_ => PositionChannelTooltip());
			dialogLog                = root.Q<ScrollView>("dialog-log");
			feed                     = root.Q<ScrollView>("feed");

			feedHitTargets = feed.Query<VisualElement>().Where(element => element.pickingMode == PickingMode.Position).ToList();
			SetChatPicking(PickingMode.Ignore);

			feed.contentContainer.RegisterCallback<GeometryChangedEvent>(_ =>
			{
				if (!IsReadingFeed)
				{
					QueueScrollToLatest();
				}
			});

			message = root.Q<TextField>("message");
			feed.verticalScroller.SetEnabled(false);
			reply = root.Q<TextField>("reply");
			EnableDragging(root.Q<Label>("title"));
			chatInputLabel = root.Q<Label>("channel-label");

			message.RegisterValueChangedCallback(e => OnInputFieldChatValueChanged(e.newValue));
			root.RegisterCallback<FocusInEvent>(e =>
			{
				if (message.Contains(e.target as VisualElement))
				{
					hoverOpened = false;
				}

				if (message.Contains(e.target as VisualElement) || reply.Contains(e.target as VisualElement))
				{
					UIManager.IsInputFocus = true;
				}
			});

			root.RegisterCallback<FocusOutEvent>(e =>
			{
				if (message.Contains(e.target as VisualElement) || reply.Contains(e.target as VisualElement))
				{
					UIManager.IsInputFocus = false;
				}

				// Wait for focus to settle so clicking another chat control keeps the window open.
				chat.schedule.Execute(() =>
				{
					if (Showing && !hoverOpened &&
					    !chat.Contains(chat.focusController?.focusedElement as VisualElement))
					{
						CloseChatWindow();
					}
				});
			});

			message.RegisterCallback<KeyDownEvent>(e =>
			{
				if (e.keyCode == KeyCode.Return || e.keyCode == KeyCode.KeypadEnter)
				{
					if (!windowCoolDown)
					{
						OnClickSend();
					}

					e.StopImmediatePropagation();
				}
			}, TrickleDown.TrickleDown);

			reply.RegisterCallback<KeyDownEvent>(e =>
			{
				if (e.keyCode == KeyCode.Return || e.keyCode == KeyCode.KeypadEnter)
				{
					SendReply();
				}
			}, TrickleDown.TrickleDown);

			root.Q("chat-edge").RegisterCallback<PointerEnterEvent>(e =>
			{
				if (e.pointerType == PointerType.mouse && !Showing && dialogName == null)
				{
					OpenChatWindow(inputFocus: false);
				}
			});

			chat.RegisterCallback<PointerLeaveEvent>(_ =>
			{
				if (Showing && hoverOpened)
				{
					CloseChatWindow(true);
				}
			});

			root.Q<Button>("pray").clicked            += OnPlayerPrayerButton;
			root.Q<Button>("send").clicked            += OnClickSend;
			root.Q<Button>("language-button").clicked += OnLanguageButton;
			root.Q<Button>("emote").clicked           += OnEmoteButton;
			root.Q<Button>("help-button").clicked     += OnHelpButton;
			root.Q<Button>("speech").clicked          += OnToggleSTT;
			root.Q<Button>("close").clicked           += HideDialog;
			root.Q<Button>("reply-send").clicked      += SendReply;

			foreach (ChatChannel channel in MainChannels.Concat(RadioChannels).Concat(OtherChannels).Distinct())
			{
				var toggle = channels.Q<Toggle>($"channel-{channel}");
				toggle.RemoveFromClassList("unavailable-channel");

				// Runtime panels need an explicit tooltip element.
				toggle.tooltip = "";
				toggle.RegisterCallback<PointerEnterEvent>(e =>
				{
					if (e.pointerType == PointerType.mouse && Showing) ShowChannelTooltip(channel, toggle);
				});

				toggle.RegisterCallback<PointerLeaveEvent>(_ => HideChannelTooltip());
				toggle.RegisterValueChangedCallback(e =>
				{
					if (e.newValue)
					{
						EnableChannel(channel);
					}
					else
					{
						DisableChannel(channel);
					}
				});
				toggles.Add(channel, toggle);
			}

			composer.style.visibility = Visibility.Hidden;
			chat.RemoveFromClassList("chat-open");
			SetBackdropOpacity(ChatMinimumBackgroundAlpha);
			Visible(dialog, false);
		}


		private void ShowChannelTooltip(ChatChannel channel, Toggle toggle)
		{
			channelTooltipTarget = toggle;

			var title = channelTooltip.Q<Label>("channel-tooltip-title");
			title.text = channel.ToString();

			if (Chat.Instance != null && ColorUtility.TryParseHtmlString("#" + Chat.GetChannelColor(channel), out var color))
			{
				title.style.color = color;
			}

			string prefix = channel == ChatChannel.Common ? ";" : string.Join(" or ", Chat.ChannelsTags.Where(pair => pair.Value == channel).Select(pair => $".{pair.Key} or :{pair.Key}"));
			string details = string.IsNullOrEmpty(prefix) ? "Prefix: None (select this channel)" : $"Prefix: {prefix}";

			KeyAction? action = channel switch
			{
				ChatChannel.Local => KeyAction.ChatLocal,
				ChatChannel.OOC => KeyAction.ChatOOC,
				ChatChannel.Common => KeyAction.ChatRadio,
				_ => null
			};

			if (action.HasValue && KeybindManager.Instance != null
			                    &&
			    KeybindManager.Instance.userKeybinds.TryGetValue(action.Value, out var binding)
			                    &&
			    binding.PrimaryCombo.MainKey != KeyCode.None)
			{
				details += $"\nKeybind: {binding.PrimaryCombo}";
			}

			channelTooltip.Q<Label>("channel-tooltip-details").text = details;
			Visible(channelTooltip, true);
			channelTooltip.BringToFront();
			PositionChannelTooltip();
			channelTooltip.schedule.Execute(PositionChannelTooltip);
		}

		private void PositionChannelTooltip()
		{
			if (channelTooltipTarget == null) return;

			Vector2 anchor = channelTooltipTarget.ChangeCoordinatesTo(root, Vector2.zero);
			float width = channelTooltip.layout.width;
			float height = channelTooltip.layout.height;

			if (float.IsNaN(width) || float.IsNaN(height)) return;

			channelTooltip.style.left = Mathf.Clamp(anchor.x + (channelTooltipTarget.layout.width - width) / 2, 0, Mathf.Max(0, root.layout.width - width));
			float top = anchor.y - height - 6;
			if (top < 0)
			{
				top = anchor.y + channelTooltipTarget.layout.height + 6;
			}

			channelTooltip.style.top = Mathf.Clamp(top, 0, Mathf.Max(0, root.layout.height - height));
		}

		private void HideChannelTooltip()
		{
			channelTooltipTarget = null;
			if (channelTooltip != null)
			{
				Visible(channelTooltip, false);
			}
		}

		private void EnableDragging(Label title)
		{
			Vector2 offset = default;

			title.RegisterCallback<PointerDownEvent>(e =>
			{
				offset = (Vector2)e.position - dialog.layout.position;
				title.CapturePointer(e.pointerId);
			});

			title.RegisterCallback<PointerMoveEvent>(e =>
			{
				if (!title.HasPointerCapture(e.pointerId))
				{
					return;
				}

				Vector2 position = (Vector2)e.position - offset;
				dialog.style.left = Mathf.Clamp(position.x, 0, Mathf.Max(0, root.layout.width - dialog.layout.width));
				dialog.style.top  = Mathf.Clamp(position.y, 0, Mathf.Max(0, root.layout.height - dialog.layout.height));
			});

			title.RegisterCallback<PointerUpEvent>(e => title.ReleasePointer(e.pointerId));
		}

		private void SetChatPicking(PickingMode mode)
		{
			chat.pickingMode = mode;
			feed.pickingMode = mode;
			foreach (VisualElement element in feedHitTargets)
			{
				element.pickingMode = mode;
			}
		}

		private void SetBackdropOpacity(float opacity)
		{
			chat.EnableInClassList("chat-unfocused", !Showing);
			chat.style.backgroundColor = new Color(19f / 255f, 34f / 255f, 53f / 255f, Mathf.Clamp01(opacity));
		}

		public static void Visible(VisualElement element, bool visible)
		{
			element.style.display = visible ? DisplayStyle.Flex : DisplayStyle.None;
		}

		public override void OnDestroy()
		{
			EventManager.RemoveHandler(Event.UpdateChatChannels, OnUpdateChatChannels);
			base.OnDestroy();
		}

		private void Update()
		{
			if (Showing == false) return;

			if (availableChannelCache != GetAvailableChannels())
			{
				RefreshChannelPanel();
			}

			if (KeyboardInputManager.IsEscapePressed() || (!UIManager.IsInputFocus && KeyboardInputManager.IsMovementPressed()))
			{
				CloseChatWindow();
			}

			if (CommonInput.GetKeyDown(KeyCode.F6))
			{
				OnToggleSTT();
			}
		}

		private bool IsReadingFeed =>
			Showing && (hoverOpened || chat.Contains(chat.focusController?.focusedElement as VisualElement));

		private void QueueScrollToLatest()
		{
			followLatest?.Pause();
			followLatest = feed.schedule.Execute(() => feed.verticalScroller.value = feed.verticalScroller.highValue);
		}

		public void AddChatEntry(string text, Sprite languageSprite = null)
		{
			bool   follow = !IsReadingFeed || feed.scrollOffset.y >= feed.verticalScroller.highValue - 2;
			string clean  = Regex.Replace(text, @"<size=[^>]+>|</size>", string.Empty);
			for (int i = 1; feed.childCount > 5 && i <= Mathf.Min(duplicateLookbackDepth, feed.childCount); i++)
			{
				var row = (FeedEntry)feed[feed.childCount - i];
				if (row.Language != languageSprite ||
				    !string.Equals(row.MatchText, clean, StringComparison.InvariantCultureIgnoreCase))
				{
					continue;
				}

				row.Stack();
				row.ShowMessage();
				if (!Showing)
				{
					row.StartFade(false);
				}

				if (follow)
				{
					QueueScrollToLatest();
				}

				return;
			}

			var entry = new FeedEntry(text, clean, languageSprite);
			if (AnimateNewChatEntries)
			{
				entry.AddToClassList("chat-entry-entering");
				entry.schedule.Execute(() => entry.RemoveFromClassList("chat-entry-entering")).StartingIn(20);
			}

			feed.Add(entry);
			if (feed.childCount > maxLogLength)
			{
				feed.RemoveAt(0);
			}

			if (!Showing)
			{
				entry.StartFade(false);
			}

			if (follow)
			{
				QueueScrollToLatest();
			}
		}

		public static string WrappedLabelText(string text)
		{
			// Address the chat atlas on sprite tags while ordinary text uses the panel's standard font settings.
			if (text?.IndexOf("<sprite", StringComparison.OrdinalIgnoreCase) >= 0)
			{
				text = Regex.Replace(text, @"<sprite(?=\s)", $"<sprite=\"{SweetExtensions.ChatSpriteAtlas}\"",
				                     RegexOptions.IgnoreCase);
				text = Regex.Replace(text, @"<sprite=(\d+)>",
				                     $"<sprite=\"{SweetExtensions.ChatSpriteAtlas}\" index=$1>",
				                     RegexOptions.IgnoreCase);
			}

			return text;
		}

		public static Label WrappedLabel(string text)
		{
			var label = new Label(WrappedLabelText(text)) { enableRichText = true };
			label.style.fontSize = FontSize;
			label.style.unityFontStyleAndWeight = ChatManager.Instance != null
				? ChatManager.Instance.ToolkitFontStyle
				: FontStyle.Normal;
			Font font = ChatManager.Instance?.GetToolkitFont();
			if (font != null)
			{
				label.style.unityFontDefinition = FontDefinition.FromFont(font);
			}

			label.style.whiteSpace = WhiteSpace.Normal;
			return label;
		}

		private void OnUpdateChatChannels()
		{
			TrySelectDefaultChannel();
			RefreshChannelPanel();
		}

		public void AppendSpeech(string text)
		{
			message.value += text;
		}

		public void OnToggleSTT()
		{
			GameObject mic = WhisperMicrophoneHandler.Instance.gameObject;
			mic.SetActive(!mic.activeSelf);
			root.Q<Button>("speech").style.color = mic.activeSelf ? Color.green : Color.white;
		}

		public void OnVoiceLevelChanged(float newLevel)
		{
			selectedVoiceLevel = Mathf.RoundToInt(newLevel);
		}

		public void OnClickSend()
		{
			parsedInput = Chat.ParsePlayerInput(message.value, chatContext);
			if (Chat.IsValidToSend(parsedInput.ClearMessage))
			{
				_ = SoundManager.Play(CommonSounds.Instance.Click01);
				PlayerSendChat(parsedInput);
			}

			CloseChatWindow();
		}

		private void PlayerSendChat(ParsedChatInput parsedChat)
		{
			//.Replace("\n" is done on server too
			parsedChat.ClearMessage =
				parsedChat.ClearMessage.Replace("\n", " ")
				          .Replace("\r", " "); // We don't want users to spam chat vertically
			if (selectedVoiceLevel == -1)
			{
				parsedChat.ClearMessage = "#" + parsedChat.ClearMessage;
			}

			if (selectedVoiceLevel == 1)
			{
				parsedChat.ClearMessage = parsedChat.ClearMessage.ToUpper();
			}

			// Selected channels already masks all unavailable channels in it's get method
			chatFilter.Send(parsedChat, SelectedChannels);
			// The filter can be skipped / replaced by calling the following method instead:
			// PostToChatMessage.Send(sendMessage, SelectedChannels);
			message.value = "";
		}

		public void OnChatCancel()
		{
			_             = SoundManager.Play(CommonSounds.Instance.Click01);
			message.value = "";
			CloseChatWindow();
		}

		/// <summary>
		///     Opens the chat window to send messages
		/// </summary>
		/// <param name="newChannel">The chat channels to select when opening it</param>
		public void OpenChatWindow(ChatChannel newChannel = ChatChannel.None, bool inputFocus = true)
		{
			//Prevent input spam
			if ((windowCoolDown && !(Showing && inputFocus)) || UIManager.PreventChatInput)
			{
				return;
			}

			StartWindowCooldown();
			// Can't open chat window while main menu open
			if (GUI_IngameMenu.Instance.menuWindow.activeInHierarchy)
			{
				return;
			}

			ChatChannel availChannels = GetAvailableChannels();
			// Change the selected channel if one is passed to the function and it's available
			if (newChannel != ChatChannel.None && (availChannels & newChannel) == newChannel)
			{
				EnableChannel(newChannel);
			}
			else if (SelectedChannels == ChatChannel.None)
			{
				// Make sure the player has at least one channel selected
				TrySelectDefaultChannel();
			}
			// Otherwise use the previously selected channels again

			EventManager.Broadcast(Event.ChatFocused);

			Showing     = true;
			hoverOpened = !inputFocus;
			SetChatPicking(PickingMode.Position);
			feed.verticalScroller.SetEnabled(true);
			chat.AddToClassList("chat-open");
			composer.style.visibility = Visibility.Visible;
			if (dialogName != null)
			{
				HideDialog();
			}

			SetBackdropOpacity(0.95f);
			foreach (FeedEntry entry in feed.Children())
			{
				entry.ShowMessage();
			}

			if (inputFocus)
			{
				UIManager.IsInputFocus = true;
				var editor = (VisualElement)message.textEdition;
				// The scheduler can run before the editor inherits the composer's visibility.
				pendingInputFocus?.Pause();
				pendingInputFocus = editor.schedule.Execute(() =>
				{
					if (!editor.visible || !editor.canGrabFocus) return;

					pendingInputFocus.Pause();
					message.Focus();
				}).Every(1);
			}

			RefreshChannelPanel();
		}

		public void CloseChatWindow(bool quickClose = false)
		{
			HideChannelTooltip();
			if (composer == null)
			{
				return;
			}

			StartWindowCooldown();
			Showing     = false;
			hoverOpened = false;
			SetChatPicking(PickingMode.Ignore);
			pendingInputFocus?.Pause();
			((VisualElement)message.textEdition).Blur();
			chat.RemoveFromClassList("chat-open");
			feed.verticalScroller.SetEnabled(false);
			composer.style.visibility = Visibility.Hidden;
			SetBackdropOpacity(ChatMinimumBackgroundAlpha);
			foreach (FeedEntry entry in feed.Children())
			{
				entry.StartFade(quickClose);
			}

			UIManager.IsInputFocus     = false;
			UIManager.PreventChatInput = false;
			message.value              = "";
			EventManager.Broadcast(quickClose ? Event.ChatQuickUnfocus : Event.ChatUnfocused);
			OnChatWindowClosed?.Invoke();
		}

		public void StartWindowCooldown()
		{
			if (windowCoolDown || !isActiveAndEnabled)
			{
				return;
			}

			windowCoolDown = true;
			StartCoroutine(WindowCoolDown());
		}

		private IEnumerator WindowCoolDown()
		{
			yield return WaitFor.EndOfFrame;
			windowCoolDown = false;
		}


		private void RefreshChannelPanel()
		{
			availableChannelCache = GetAvailableChannels();
			foreach (KeyValuePair<ChatChannel, Toggle> pair in toggles)
			{
				Visible(pair.Value, availableChannelCache.HasFlag(pair.Key));
				pair.Value.SetValueWithoutNotify(SelectedChannels.HasFlag(pair.Key));
			}

			if (channelTooltipTarget != null && channelTooltipTarget.style.display.value == DisplayStyle.None)
				HideChannelTooltip();
			UpdateInputLabel();
		}

		private void TrySelectDefaultChannel()
		{
			ChatChannel availChannels = GetAvailableChannels();

			// Relies on the order of the channels being Local, Ghost then OOC!
			foreach (ChatChannel channel in MainChannels)
			{
				// Check if channel is available
				if ((availChannels & channel) == channel)
				{
					EnableChannel(channel);
					return;
				}
			}
		}

		/// <summary>
		///     Turn a ChatChannel into a string of all channels within it
		/// </summary>
		/// <returns>Returns a string of all of the channel names</returns>
		private static string ListChannels(ChatChannel channels, string separator = ", ")
		{
			string listChannels = string.Join(separator, EncryptionKey.getChannelsByMask(channels));
			return listChannels == "" ? "None" : listChannels;
		}

		private void UpdateInputLabel()
		{
			string localStatus = selectedChannels.GetFlags().Any(x => RadioChannels.Contains((ChatChannel)x))
				? $"{SpeakRadioText()}"
				: "to nearby characters";
			if ((SelectedChannels & ChatChannel.OOC) == ChatChannel.OOC)
			{
				chatInputLabel.text = "Speaking Out Of Character (OOC):";
			}
			else if ((SelectedChannels & ChatChannel.Ghost) == ChatChannel.Ghost)
			{
				chatInputLabel.text = "Speaking as a Ghost:";
			}
			else
			{
				chatInputLabel.text = PlayerManager.LocalPlayerScript != null
					? $"Say as {PlayerManager.LocalPlayerScript.visibleName} {localStatus}:"
					: "Say:";
			}
		}

		private string SpeakRadioText()
		{
			if (selectedChannels.GetFlags().Count() > 3)
			{
				return "to multiple channels.";
			}

			string speakTo = "to ";
			int    count   = selectedChannels.GetFlags().Count() - 1;
			int    index   = -1;
			foreach (Enum channel in selectedChannels.GetFlags())
			{
				index++;
				if (channel.ToString() == "None")
				{
					continue;
				}

				speakTo += index != count ? $"{channel.ToString()}, " : $"and {channel.ToString()} ";
			}

			return speakTo + "channels";
		}


		public void EnableChannel(ChatChannel channel)
		{
			if (MainChannels.Contains(channel))
			{
				SelectedChannels = channel;
			}
			else
			{
				SelectedChannels = (SelectedChannels & ~ChatChannel.OOC) | channel;
				if (RadioChannels.Contains(channel))
				{
					SelectedChannels |= ChatChannel.Local;
				}
			}

			RefreshChannelPanel();
		}

		public void DisableChannel(ChatChannel channel)
		{
			SelectedChannels = MainChannels.Contains(channel) ? channel : SelectedChannels & ~channel;
			RefreshChannelPanel();
		}

		public ChatChannel GetAvailableChannels()
		{
			if (PlayerManager.LocalPlayerScript == null)
			{
				return ChatChannel.OOC;
			}

			return PlayerManager.LocalPlayerScript.GetAvailableChannelsMask();
		}

		private void OnInputFieldChatValueChanged(string rawInput)
		{
			// update parsed input
			parsedInput = Chat.ParsePlayerInput(rawInput, chatContext);
			ChatChannel inputChannel = parsedInput.ParsedChannel;

			// Check if player typed new channel shotrcut (for instance ';' or ':e')
			if (inputChannel != ChatChannel.None)
			{
				// check if entered channel avaliable for player
				ChatChannel availChannels = GetAvailableChannels();
				if (availChannels.HasFlag(inputChannel))
				{
					EnableChannel(inputChannel);
				}
				else
				{
					// TODO: need some addition UX indication that channel is not avaliable
					Loggy.Info($"Player trying to write message to channel {inputChannel}, but there are only {availChannels} avaliable;",
					           Category.Chat);
				}

				// delete all tags from input
				message.value = parsedInput.ClearMessage;
			}

			OnChatInputChanged?.Invoke(rawInput, selectedChannels);
		}


		private void HideDialog()
		{
			reply.Blur();
			reply.value = "";
			dialogName  = null;
			Visible(dialog, false);
		}

		private void ShowDialog(string title, bool canReply)
		{
			if (Showing)
			{
				CloseChatWindow();
			}

			dialogName                  = title;
			root.Q<Label>("title").text = title;
			dialogLog.Clear();
			reply.value = "";
			Visible(reply, canReply);
			Visible(root.Q("reply-send"), canReply);
			Visible(dialog, true);
			if (canReply)
			{
				if (histories.TryGetValue(title, out List<string> history))
				{
					foreach (string line in history)
					{
						dialogLog.Add(WrappedLabel(line));
					}
				}

				reply.Focus();
			}
		}

		public void OnHelpButton()
		{
			if (dialogName == "Help")
			{
				HideDialog();
				return;
			}

			ShowDialog("Help", false);
			dialogLog.Add(new Button(OnAdminHelpButton) { text    = "Admin help" });
			dialogLog.Add(new Button(OnMentorHelpButton) { text   = "Mentor help" });
			dialogLog.Add(new Button(OnPlayerPrayerButton) { text = "Pray" });
		}

		private void ToggleDialog(string title)
		{
			if (dialogName == title)
			{
				HideDialog();
			}
			else
			{
				ShowDialog(title, true);
			}
		}

		public void OnAdminHelpButton()
		{
			ToggleDialog("Admin help");
		}

		public void OnMentorHelpButton()
		{
			ToggleDialog("Mentor help");
		}

		public void OnPlayerPrayerButton()
		{
			ToggleDialog("Prayer");
		}

		public void AddAdminPrivEntry(string text)
		{
			ReceiveReply("Admin help", text);
		}

		public void AddMentorPrivEntry(string text)
		{
			ReceiveReply("Mentor help", text);
		}

		private void ReceiveReply(string title, string text)
		{
			if (dialogName != title)
			{
				ShowDialog(title, true);
			}

			if (!histories.TryGetValue(title, out List<string> history))
			{
				histories[title] = history = new List<string>();
			}

			history.Add(text);
			Label label = WrappedLabel(text);
			dialogLog.Add(label);
			dialogLog.schedule.Execute(() =>
			{
				if (label.parent != null)
				{
					dialogLog.ScrollTo(label);
				}
			});
		}

		private void SendReply()
		{
			string text = reply.value;
			if (string.IsNullOrWhiteSpace(text))
			{
				return;
			}

			reply.value = "";
			switch (dialogName)
			{
				case "Admin help":  AdminReplyMessage.Send(text); break;
				case "Mentor help": MentorReplyMessage.Send(text); break;
				case "Prayer":
					PrayerReplyMessage.Send(text);
					Chat.AddPrayerPrivMsg("You pray to the gods.");
					HideDialog();
					break;
			}
		}

		public void OnLanguageButton()
		{
			if (PlayerManager.LocalPlayerScript == null)
			{
				return;
			}

			ShowDialog("Language", false);
			RefreshLanguages();
		}

		public void RefreshLanguages()
		{
			if (dialogName != "Language")
			{
				return;
			}

			PlayerScript player = PlayerManager.LocalPlayerScript;
			if (player == null)
			{
				HideDialog();
				return;
			}

			MobLanguages mob = player.MobLanguages;
			dialogLog.Clear();
			dialogLog.Add(new Label($"Current language: {mob.CurrentLanguage?.LanguageName}"));
			LanguageSO[] languages = mob.OmniTongue
				? LanguageManager.Instance.AllLanguages.ToArray()
				: mob.UnderstoodLanguages.OrderByDescending(x => x.Priority).ToArray();
			foreach (LanguageSO language in languages)
			{
				var button = new Button(() => mob.CmdChangeLanguage(language.LanguageUniqueId))
				{
					text    = $"{language.LanguageName} ({language.Key})",
					tooltip = language.Desc
				};
				button.SetEnabled(mob.CanSpeakLanguage(language));
				dialogLog.Add(button);
			}
		}

		public void OnEmoteButton()
		{
			if (PlayerManager.LocalPlayerScript == null)
			{
				return;
			}

			EmoteActionManager.DisplayEmoteWindow();
			_ = SoundManager.Play(CommonSounds.Instance.Click01);
		}
	}
}
