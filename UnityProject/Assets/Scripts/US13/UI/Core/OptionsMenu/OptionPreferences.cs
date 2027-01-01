using System;
using Logs;
using SecureStuff;
using UnityEngine;
using Util;

namespace US13.UI.Core.OptionsMenu
{
	/// <summary>
	/// Reads the existing preference formats independently of the lifetime of a UIDocument.
	/// </summary>
	public static class OptionPreferences
	{
		public static void ApplySavedOptions(OptionCategoryType? resetCategory = null)
		{
			foreach (var pair in OptionManager.Options)
			{
				OptionData data = pair.Value;
				if (data.OptionType == OptionType.AButton) continue;
				if (resetCategory.HasValue && data.OptionCategoryType != resetCategory) continue;

				try
				{
					if (resetCategory.HasValue) Write(data, data.Default());
					if (data.Show()) ApplySaved(data);
				}
				catch (Exception e)
				{
					Loggy.Error($"Could not apply option {pair.Key}: {e}");
				}
			}

			PlayerPreferences.Save();
		}

		public static void ApplySaved(OptionData data)
		{
			var value = Read(data);
			if (string.IsNullOrEmpty(data.OnChangeAction(value)) == false)
			{
				value = data.Default();
				data.OnChangeAction(value);
			}
			Write(data, value);
		}

		public static object Read(OptionData data)
		{
			string key = data.PreferenceKey;
			if (PlayerPreferences.HasKey(key) == false) return data.Default();

			switch (data.OptionType)
			{
				case OptionType.Abool:
					return bool.TryParse(PlayerPreferences.GetString(key), out var flag) ? flag : data.Default();

				case OptionType.Afloat:
					return PlayerPreferences.GetFloat(key, (float)data.Default());

				case OptionType.Aslider:
					var (range, whole) = ((Vector2, bool))data.UIParameters();
					var value = Mathf.Clamp(PlayerPreferences.GetFloat(key, (float)data.Default()), range.x, range.y);
					return whole ? Mathf.Round(value) : value;

				case OptionType.AVector2:
					var parts = PlayerPreferences.GetString(key).Split(',');
					if (parts.Length == 2 && float.TryParse(parts[0], out var x) && float.TryParse(parts[1], out var y)
					    && float.IsFinite(x) && float.IsFinite(y))
					{
						return new Vector2(x, y);
					}

					return data.Default();

				case OptionType.ADropDown:
					return PlayerPreferences.GetString(key, (string)data.Default());

				default:
					throw new ArgumentOutOfRangeException(nameof(data.OptionType));
			}
		}

		public static void Write(OptionData data, object value)
		{
			if (value is float number)
			{
				PlayerPreferences.SetFloat(data.PreferenceKey, number);
			}
			else
			{
				PlayerPreferences.SetString(data.PreferenceKey, value is Vector2 size ? size.Serialise() : value.ToString());
			}
		}
	}
}
