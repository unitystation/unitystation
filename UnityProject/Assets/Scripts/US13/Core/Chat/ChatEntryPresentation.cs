using System;
using System.Collections.Generic;
using System.Text.RegularExpressions;

namespace US13.Core.Chat
{
	/// <summary>
	/// Converts chat layout tags into sections rendered by UI Toolkit.
	/// Use &lt;chat-entry=style-name&gt; with optional chat-header and chat-footer sections.
	/// The style name maps to .chat-entry--style-name in ChatUI.uss.
	/// Standard rich text and sprite tags stay inside each section.
	/// </summary>
	public sealed class ChatEntryPresentation
	{
		private static readonly Regex Entry = new Regex(
			@"<chat-entry=(?<style>[a-z][a-z0-9-]{0,63})>(?<body>.*?)</chat-entry>",
			RegexOptions.Singleline | RegexOptions.CultureInvariant);
		private static readonly Regex SectionTags = new Regex(
			@"<chat-(?<section>header|footer)>(?<text>.*?)</chat-\k<section>>",
			RegexOptions.Singleline | RegexOptions.CultureInvariant);
		private static readonly Regex LayoutTags = new Regex(
			@"</?chat-(?:entry|header|footer)(?:=[^>]*)?>",
			RegexOptions.CultureInvariant);

		public string Style { get; private set; }
		public List<Section> Sections { get; } = new List<Section>();

		public readonly struct Section
		{
			public readonly string Kind;
			public readonly string Text;

			public Section(string kind, string text)
			{
				Kind = kind;
				Text = text;
			}
		}

		public static ChatEntryPresentation Parse(string message)
		{
			var result = new ChatEntryPresentation();
			message ??= "";
			var entry = Entry.Match(message);
			if (!entry.Success)
			{
				result.Sections.Add(new Section("body", LayoutTags.Replace(message, "")));
				return result;
			}

			// Processing may surround an entry with channel color/italic tags.
			// Only consume the envelope when there is no additional visible content outside it.
			string outside = message.Substring(0, entry.Index) + message.Substring(entry.Index + entry.Length);
			if (!string.IsNullOrWhiteSpace(Regex.Replace(outside, @"<[^>]*>", "")))
			{
				result.Sections.Add(new Section("body", LayoutTags.Replace(message, "")));
				return result;
			}

			result.Style = entry.Groups["style"].Value;
			string body = entry.Groups["body"].Value;
			int offset = 0;
			foreach (Match section in SectionTags.Matches(body))
			{
				result.AddSection("body", body.Substring(offset, section.Index - offset));
				result.AddSection(section.Groups["section"].Value, section.Groups["text"].Value);
				offset = section.Index + section.Length;
			}
			result.AddSection("body", body.Substring(offset));
			if (result.Sections.Count == 0) result.Sections.Add(new Section("body", ""));
			return result;
		}

		private void AddSection(string kind, string text)
		{
			text = LayoutTags.Replace(text, "").Trim();
			if (text.Length > 0) Sections.Add(new Section(kind, text));
		}
	}
}
