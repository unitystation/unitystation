using System.Collections;
using System.Linq;
using UnityEngine;
using UnityEngine.UIElements;
using US13.Core.Input_System;
using US13.UI.Systems;
using US13.UI.Systems.IngameMenu;
using static US13.Core.Input_System.KeybindManager;

namespace US13.UI.Core.OptionsMenu
{
	public partial class OptionsMenu
	{
		private Coroutine capture;

		private void PopulateBindings()
		{
			var manager = KeybindManager.Instance;
			var groups = manager.keyActionMetadata
				.Where(pair => pair.Value.Rebindable && manager.userKeybinds.ContainsKey(pair.Key))
				.OrderBy(pair => pair.Value.Type).ThenBy(pair => pair.Key)
				.GroupBy(pair => pair.Value.Type);

			foreach (var group in groups)
			{
				var title = group.Key + " controls";
				AddHeading(title);
				foreach (var (action, metadata) in group)
				{
					var row = AddRow(title, metadata.Name, description: null);
					row.AddToClassList("bindings");
					var control = row.Q("control");
					var keys = manager.userKeybinds[action];
					AddBinding(control, action, keys.PrimaryCombo, true);
					AddBinding(control, action, keys.SecondaryCombo, false);
				}
			}
		}

		private void AddBinding(VisualElement control, KeyAction action, KeyCombo combo, bool primary)
		{
			var binding = new Button(() =>
			{
				PlayClick();
				if (capture == null) capture = StartCoroutine(CaptureBinding(action, primary));
			}) { text = combo.ToString() };
			binding.AddToClassList("binding");
			binding.EnableInClassList("secondary", !primary);
			control.Add(binding);

			var clear = new Button(() =>
			{
				PlayClick();
				var manager = KeybindManager.Instance;
				manager.userKeybinds.Remove(action, primary);
				manager.SaveKeybinds(manager.userKeybinds);
				Populate();
			}) { text = "×" };
			clear.AddToClassList("clear");
			clear.SetEnabled(combo != KeyCombo.None);
			control.Add(clear);
		}

		private IEnumerator CaptureBinding(KeyAction action, bool primary)
		{
			var manager = KeybindManager.Instance;
			root.Q<Label>("capture-title").text = "Press a key combination for " + manager.keyActionMetadata[action].Name;
			root.Q("capture").style.display = DisplayStyle.Flex;
			root.Q("window").SetEnabled(false);
			UIManager.IsInputFocus = true;
			KeyCombo combo;
			do
			{
				yield return null;
				combo = manager.CaptureKeyCombo();
			} while (combo == KeyCombo.None);

			capture = null;
			UIManager.IsInputFocus = false;
			root.Q("window").SetEnabled(true);
			root.Q("capture").style.display = DisplayStyle.None;
			if (combo == null) yield break;

			var keys = manager.userKeybinds;
			bool otherPrimary = false;
			var conflict = keys.CheckConflict(combo, ref otherPrimary).Key;
			void Assign()
			{
				if (conflict != KeyAction.None) keys.Remove(conflict, otherPrimary);
				keys.Set(action, combo, primary);
				manager.SaveKeybinds(keys);
				Populate();
			}

			if (conflict == KeyAction.None)
			{
				PlayClick();
				Assign();
			}
			else if (conflict == action)
				ModalPanelManager.Instance.Inform($"{combo} is already assigned to this action.");
			else
				ModalPanelManager.Instance.Confirm(
					$"{combo} is assigned to {manager.keyActionMetadata[conflict].Name}. Reassign it?",
					Assign, "Reassign");
		}

		private void CancelCapture()
		{
			if (capture == null) return;
			StopCoroutine(capture);
			capture = null;
			UIManager.IsInputFocus = false;
		}

		private void OnDisable()
		{
			CancelCapture();
		}
	}
}
