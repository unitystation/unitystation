using System;
using UnityEngine;
using UnityEngine.UI;

namespace DynamicOptions
{
	public class OptionItemBool : OptionItem
	{
		public Toggle toggle;

		public override void Populate()
		{
			toggle.isOn = bool.Parse(SecureStuff.PlayerPreferences.GetString(OptionData.PreferenceKey));
			_ = OptionData.OnChangeAction.Invoke(toggle.isOn);
			toggle.onValueChanged.AddListener(ValueChange);
		}

		public override void ResetPreference()
		{
			SecureStuff.PlayerPreferences.SetString(OptionData.PreferenceKey, OptionData.Default.Invoke().ToString());
			SecureStuff.PlayerPreferences.Save();
		}

		public void ValueChange(bool value)
		{
			var Return = OptionData.OnChangeAction.Invoke(toggle.isOn);
			FailedValidation.text = Return;
			if (string.IsNullOrEmpty(Return))
			{
				SecureStuff.PlayerPreferences.SetString(OptionData.PreferenceKey, value.ToString());
			}

			this.AssociatedCollection.OnValChange();
			SecureStuff.PlayerPreferences.Save();
		}
	}
}