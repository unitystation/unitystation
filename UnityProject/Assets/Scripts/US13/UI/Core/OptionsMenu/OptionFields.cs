using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UIElements;
using US13.UI.Systems;

namespace US13.UI.Core.OptionsMenu
{
	internal static class OptionFields
	{
		public static void Bind(VisualElement row, OptionData data, Action changed)
		{
			var control = row.Q("control");
			var error = row.Q<Label>("validation");
			bool dragging = false;
			bool clickedDuringDrag = false;

			void Commit(object value)
			{
				var message = data.OnChangeAction(value);
				error.text = message;
				error.style.display = string.IsNullOrEmpty(message) ? DisplayStyle.None : DisplayStyle.Flex;
				if (!string.IsNullOrEmpty(message)) return;
				if (data.OptionType != OptionType.AButton) OptionPreferences.Write(data, value);
				if (!dragging || !clickedDuringDrag) OptionsMenu.PlayClick();
				clickedDuringDrag = dragging;
				changed();
			}

			if (data.OptionType == OptionType.AButton)
			{
				control.Add(new Button(() => Commit(string.Empty)) { text = "Run" });
				return;
			}

			var saved = OptionPreferences.Read(data);
			switch (data.OptionType)
			{
				case OptionType.Abool:
					var toggle = new Toggle { value = (bool)saved };
					toggle.RegisterValueChangedCallback(evt => Commit(evt.newValue));
					control.Add(toggle);
					break;
				case OptionType.Afloat:
					var number = NumberField((float)saved);
					number.RegisterValueChangedCallback(evt => Commit(evt.newValue));
					control.Add(number);
					break;
				case OptionType.AVector2:
					var size = (Vector2)saved;
					var width = NumberField(size.x);
					var height = NumberField(size.y);
					width.AddToClassList("dimension");
					height.AddToClassList("dimension");
					width.RegisterValueChangedCallback(evt => Commit(new Vector2(evt.newValue, height.value)));
					height.RegisterValueChangedCallback(evt => Commit(new Vector2(width.value, evt.newValue)));
					control.Add(width);
					control.Add(new Label("×") { name = "separator" });
					control.Add(height);
					break;
				case OptionType.Aslider:
					// Give feedback once per drag while still applying every intermediate value.
					control.RegisterCallback<PointerDownEvent>(_ =>
					{
						dragging = true;
						clickedDuringDrag = false;
					}, TrickleDown.TrickleDown);
					control.RegisterCallback<PointerUpEvent>(_ => dragging = false, TrickleDown.TrickleDown);
					control.RegisterCallback<PointerCaptureOutEvent>(_ => dragging = false, TrickleDown.TrickleDown);
					var (range, whole) = ((Vector2, bool))data.UIParameters();
					var readout = new Label();
					readout.AddToClassList("value");
					control.Add(readout);
					void UpdateValue(float value)
					{
						readout.text = value.ToString("0.###");
						Commit(value);
					}
					readout.text = ((float)saved).ToString("0.###");
					if (whole)
					{
						var slider = new SliderInt((int)range.x, (int)range.y) { value = (int)(float)saved };
						slider.RegisterValueChangedCallback(evt => UpdateValue(evt.newValue));
						control.Add(slider);
					}
					else
					{
						var slider = new Slider(range.x, range.y) { value = (float)saved };
						slider.RegisterValueChangedCallback(evt => UpdateValue(evt.newValue));
						control.Add(slider);
					}
					break;
				case OptionType.ADropDown:
					var choices = (List<string>)data.UIParameters();
					var dropdown = new DropdownField { choices = choices, value = (string)saved };
					dropdown.SetEnabled(choices.Count > 0);
					dropdown.RegisterValueChangedCallback(evt => Commit(evt.newValue));
					control.Add(dropdown);
					break;
			}
		}

		private static FloatField NumberField(float value)
		{
			var field = new FloatField { isDelayed = true, value = value };
			field.RegisterCallback<FocusInEvent>(_ => UIManager.IsInputFocus = true);
			field.RegisterCallback<FocusOutEvent>(_ => UIManager.IsInputFocus = false);
			return field;
		}
	}
}
