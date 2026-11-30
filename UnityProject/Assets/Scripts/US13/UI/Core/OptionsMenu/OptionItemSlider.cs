using TMPro;
using UnityEngine;
using UnityEngine.UI;
using US13.Core.Lifecycle;

namespace DynamicOptions
{
	public class OptionItemSlider : OptionItem
	{
		public Slider Slider;

		public override void Populate()
		{
			var (minAndMax, IntScale) = ((Vector2, bool)) OptionData.UIParameters.Invoke();

			Slider.wholeNumbers = IntScale;
			Slider.minValue = minAndMax.x;
			Slider.maxValue = minAndMax.y;

			Slider.value = SecureStuff.PlayerPreferences.GetFloat(OptionData.PreferenceKey);
			_ = OptionData.OnChangeAction.Invoke(Slider.value);
			Slider.onValueChanged.AddListener(ValueChange);
		}

		public override void ResetPreference()
		{
			SecureStuff.PlayerPreferences.SetFloat(OptionData.PreferenceKey, (float) OptionData.Default.Invoke());
			SecureStuff.PlayerPreferences.Save();
		}

		public void ValueChange(float value)
		{
			var Return = OptionData.OnChangeAction.Invoke(value);
			FailedValidation.text = Return;
			if (string.IsNullOrEmpty(Return))
			{
				SecureStuff.PlayerPreferences.SetFloat(OptionData.PreferenceKey, value);
			}

			this.AssociatedCollection.OnValChange();
			SecureStuff.PlayerPreferences.Save();
		}
	}
}