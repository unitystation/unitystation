using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.UI;
using Util;

namespace DynamicOptions
{
	public class OptionItemDropDown : OptionItem
	{
		public TMP_Dropdown DropDown;

		public override void Populate()
		{
			var Option = (List<string>) OptionData.UIParameters.Invoke();
			DropDown.options = Option.ToOptionData();

			var Preference = SecureStuff.PlayerPreferences.GetString(OptionData.PreferenceKey);

			DropDown.value = Option.IndexOf(SecureStuff.PlayerPreferences.GetString(OptionData.PreferenceKey));
			_ = OptionData.OnChangeAction.Invoke(Preference);
			DropDown.onValueChanged.AddListener(ValueChange);
		}



		public override void ResetPreference()
		{
			SecureStuff.PlayerPreferences.SetString(OptionData.PreferenceKey, (string) OptionData.Default.Invoke());
			SecureStuff.PlayerPreferences.Save();
		}

		public void ValueChange(int value)
		{
			var TextOpption = DropDown.options[value];
			var Return = OptionData.OnChangeAction.Invoke(TextOpption.text);
			FailedValidation.text = Return;
			if (string.IsNullOrEmpty(Return))
			{
				SecureStuff.PlayerPreferences.SetString(OptionData.PreferenceKey, TextOpption.text);
			}

			this.AssociatedCollection.OnValChange();
			SecureStuff.PlayerPreferences.Save();
		}
	}
}