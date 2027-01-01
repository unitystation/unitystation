using System;
using System.Collections.Generic;
using System.Linq;
using Logs;
using SecureStuff;

namespace US13.UI.Core.OptionsMenu
{
	/// <summary>
	/// Tracks the visible options in one category without depending on a particular UI.
	/// </summary>
	public class OptionCollection
	{
		private readonly OptionCategoryType category;
		private readonly Action visibilityChanged;
		private readonly HashSet<Option> visible = new();

		public OptionCollection(OptionCategoryType category, Action visibilityChanged)
		{
			this.category = category;
			this.visibilityChanged = visibilityChanged;
			foreach (var (key, data) in OptionManager.Options)
			{
				if (data.OptionCategoryType == category && IsVisible(key, data)) visible.Add(key);
			}
		}

		public IEnumerable<IGrouping<string, Option>> Groups => visible
			.OrderBy(key => key)
			.GroupBy(key => OptionManager.Options[key].Group ?? "General");

		// Keep the current controls (including keyboard focus and slider capture) unless the list changes.
		public void OnValChange()
		{
			bool changed = false;
			foreach (var (key, data) in OptionManager.Options)
			{
				if (data.OptionCategoryType != category || IsVisible(key, data) == visible.Contains(key)) continue;
				changed = true;
				if (visible.Contains(key) || data.OptionType == OptionType.AButton) continue;

				// A newly revealed setting may have been skipped at startup, for example the FPS limit.
				OptionPreferences.ApplySaved(data);
			}

			PlayerPreferences.Save();
			if (changed) visibilityChanged();
		}

		private static bool IsVisible(Option key, OptionData data)
		{
			try
			{
				return data.Show();
			}
			catch (Exception e)
			{
				Loggy.Error($"Could not evaluate option {key}: {e}");
				return false;
			}
		}
	}
}
