using System.Collections.Generic;
using System.Text.RegularExpressions;
using UnityEngine;
using UnityEngine.UIElements;
using VisualElement = UnityEngine.UIElements.VisualElement;

namespace US13.Core.Chat
{
	public sealed class FeedEntry : VisualElement
		{
			public readonly  string                           MatchText;
			public readonly  Sprite                           Language;
			public readonly  Label                            Message;

			private readonly Label                            badge = new() { pickingMode = PickingMode.Ignore };
			private          int                              count = 1;
			private          int                              stackGrowth;
			private          bool                             faded;
			private readonly List<(Label Label, string Text)> sections = new();
			private readonly bool                             styled;
			private          IVisualElementScheduledItem      fade, pulse;

			public FeedEntry(string text, string matchText, Sprite language)
			{
				MatchText = matchText;
				Language  = language;
				pickingMode = PickingMode.Ignore;
				AddToClassList("chat-entry");
				style.opacity       = 1;
				style.flexDirection = FlexDirection.Row;
				style.flexShrink    = 0;
				if (language != null)
				{
					var icon = new Image { sprite = language, pickingMode = PickingMode.Ignore };
					icon.style.width = icon.style.height = 18;
					Add(icon);
				}

				ChatEntryPresentation presentation = ChatEntryPresentation.Parse(text);
				styled = presentation.Style != null;
				if (styled)
				{
					AddToClassList("chat-entry-styled");
					AddToClassList($"chat-entry--{presentation.Style}");
				}

				var content = new VisualElement { pickingMode = PickingMode.Ignore };
				content.AddToClassList("chat-entry-content");
				Add(content);
				foreach (ChatEntryPresentation.Section section in presentation.Sections)
				{
					Label wrappedLabel = ChatUI.WrappedLabel(section.Text);
					wrappedLabel.AddToClassList("chat-message");
					wrappedLabel.AddToClassList($"chat-entry-{section.Kind}");
					sections.Add((wrappedLabel, section.Text));
					content.Add(wrappedLabel);
				}

				Message = sections[sections.Count - 1].Label;
				ApplySettings(ChatManager.Instance?.GetToolkitFont());
				badge.AddToClassList("stack-count");
				ChatUI.Visible(badge, false);
				Add(badge);
				Message.RegisterCallback<GeometryChangedEvent>(_ => PositionBadge());
			}

			private void PositionBadge()
			{
				if (count == 1 || Message.layout.width <= 0)
				{
					return;
				}

				if (styled)
				{
					return;
				}

				// The end caret tracks the last rendered line, including rich text and wrapping.
				ITextSelection selection = Message.selection;
				selection.isSelectable = true;
				selection.cursorIndex  = Message.text.Length;
				selection.selectIndex  = selection.cursorIndex;
				Vector2 caret = Message.ChangeCoordinatesTo(this, selection.cursorPosition);
				badge.style.left = Mathf.Clamp(caret.x + 3, 0, Mathf.Max(0, layout.width - 24));
			}

			public void Stack()
			{
				count++;
				badge.text = $"x{count}";
				ChatUI.Visible(badge, true);
				if (styled)
				{
					AddToClassList("chat-entry-stacked");
				}
				else
				{
					Message.style.marginRight = 3 + Mathf.Max(20, badge.MeasureTextSize(badge.text, 0, MeasureMode.Undefined, 0, MeasureMode.Undefined).x);
				}

				if (ChatUI.FontSize - 14 + stackGrowth <= 55)
				{
					stackGrowth += 2;
				}

				ApplySettings(ChatManager.Instance?.GetToolkitFont());
				schedule.Execute(PositionBadge);
				pulse?.Pause();

				badge.style.scale = new Scale(Vector3.one * (1 + Mathf.Min(0.1f * (count - 1), 2)));
				pulse = badge.schedule.Execute(() => badge.style.scale = new Scale(Vector3.one)).StartingIn(100);
			}

			public void ApplySettings(Font font)
			{
				foreach ((Label Label, string Text) section in sections)
				{
					section.Label.style.fontSize = ChatUI.FontSize + stackGrowth;
					section.Label.style.unityFontStyleAndWeight = ChatManager.Instance != null &&
					                                              ChatManager.Instance.ToolkitFontStyle !=
					                                              FontStyle.Normal
						? new StyleEnum<FontStyle>(ChatManager.Instance.ToolkitFontStyle)
						: new StyleEnum<FontStyle>(StyleKeyword.Null);

					section.Label.style.unityFontDefinition = font != null
						? FontDefinition.FromFont(font)
						: new StyleFontDefinition(StyleKeyword.Null);

					// Rebuild from the original text so settings and duplicate growth never compound.
					section.Label.text = ChatUI.WrappedLabelText(Regex.Replace(
						section.Text, @"<size=(\+?)(\d+)>", match =>
							$"<size={match.Groups[1].Value}{(int.TryParse(match.Groups[2].Value, out int size) ? size : 14) + (int)ChatUI.FontSize - 15 + stackGrowth}>"));
				}

				// Styled cards own their backgrounds through USS, including when the generic option is off.
				style.backgroundColor = styled
						? new StyleColor(StyleKeyword.Null)
						: new StyleColor(ChatUI.EntryBackground ? new Color(0, 0, 0, .8f) : Color.clear);

				if (faded)
				{
					style.opacity = ChatUI.ChatContentMinimumAlpha;
				}
			}

			public void ShowMessage()
			{
				foreach (var section in sections)
				{
					section.Label.pickingMode = PickingMode.Position;
				}

				fade?.Pause();
				faded         = false;
				style.opacity = 1;
			}

			public void StartFade(bool quick)
			{
				foreach (var section in sections)
				{
					section.Label.pickingMode = PickingMode.Ignore;
				}

				fade?.Pause();
				double started        = -1;
				float  initialOpacity = style.opacity.value;

				fade = schedule.Execute(() =>
				{
					if (started < 0)
					{
						started = Time.realtimeSinceStartupAsDouble;
					}

					float progress = Mathf.Clamp01((float)(Time.realtimeSinceStartupAsDouble - started) / 3f);
					faded         = true;
					style.opacity = Mathf.Lerp(initialOpacity, ChatUI.ChatContentMinimumAlpha, progress);
					if (progress >= 1)
					{
						fade.Pause();
					}
				}).Every(16).StartingIn(quick ? 0 : 5000);
			}
		}
}
