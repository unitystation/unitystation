using System;
using System.Collections.Generic;
using Logs;
using UnityEngine;
using UnityEngine.UIElements;
using US13.Core.Addressables;
using US13.Core.Initialisation;
using US13.Core.Input_System;
using US13.Managers;
using US13.UI.Systems.IngameMenu;

namespace US13.UI.Core.OptionsMenu
{
	public partial class OptionsMenu : MonoBehaviour, IInitialise
	{
		[Serializable]
		private struct OptionPicture
		{
			public Option option;
			public Texture2D texture;
			[TextArea(1, 3)] public string caption;
		}

		public static OptionsMenu Instance;
		[SerializeField] private GameObject screen;
		[SerializeField] private VisualTreeAsset rowTemplate;
		[Tooltip("Repeat an option to add more pictures. They appear in list order.")]
		[SerializeField] private List<OptionPicture> pictures = new();

		private UIDocument document;
		private VisualElement root;
		private ScrollView settings;
		private ScrollView details;
		private VisualElement inspected;
		private Button categoryButton;
		private OptionCategoryType category;

		public InitialisationSystems Subsystem => InitialisationSystems.OptionsMenu;

		internal static void PlayClick()
		{
			_ = SoundManager.Play(CommonSounds.Instance.Click01);
		}

		private void Awake()
		{
			if (Instance != null)
			{
				Destroy(gameObject);
				return;
			}
			Instance = this;
			document = screen.GetComponent<UIDocument>();
		}

		void IInitialise.Initialise()
		{
			screen.SetActive(false);
			OptionManager.Instance.Initialise();
		}

		public void Open()
		{
			screen.SetActive(true);
			if (document == null)
			{
				// The separately registered OptionsScreen 1 prefab uses the original navigation.
				ToggleButtonOn(screen.GetComponentInChildren<OptionsButton>(true));
				return;
			}

			// Unity recreates the visual tree when the document is enabled.
			if (root != document.rootVisualElement)
			{
				root = document.rootVisualElement;
				settings = root.Q<ScrollView>("settings");
				details = root.Q<ScrollView>("details");
				root.Query<Button>().ForEach(button => button.clicked += PlayClick);
				BindGallery();
				root.Q<Button>("close").clicked += Close;
				root.Q<Button>("reset").clicked += Reset;
				foreach (var tab in root.Q("categories").Query<Button>().ToList())
				{
					tab.clicked += () => SelectCategory(tab);
				}
			}
			SelectCategory(root.Q<Button>("Display"));
		}

		public void Close()
		{
			CancelCapture();
			ClearPictures();
			screen.SetActive(false);
			root = null;
			settings = null;
			details = null;
			inspected = null;
			categoryButton = null;
		}

		public void ToggleButtonOn(OptionsButton button)
		{
			foreach (var tab in screen.GetComponentsInChildren<OptionsButton>(true))
				tab.Toggle(tab == button);
		}

		private void SelectCategory(Button tab)
		{
			categoryButton?.RemoveFromClassList("selected");
			categoryButton = tab;
			categoryButton.AddToClassList("selected");
			category = Enum.Parse<OptionCategoryType>(tab.name);
			settings.scrollOffset = Vector2.zero;
			Populate();
		}

		public void Reset()
		{
			// Unity also calls Reset when adding the component in the editor.
			if (root == null) return;
			if (category == OptionCategoryType.Controls)
			{
				ModalPanelManager.Instance.Confirm("Reset all key bindings to their defaults?", () =>
				{
					KeybindManager.Instance.ResetKeybinds();
					Populate();
				}, "Reset");
				return;
			}
			OptionPreferences.ApplySavedOptions(category);
			Populate();
		}

		private void Populate()
		{
			ClearPictures();
			settings.Clear();
			inspected = null;
			details.style.display = DisplayStyle.None;
			bool controls = category == OptionCategoryType.Controls;
			settings.EnableInClassList("controls", controls);
			if (controls)
			{
				PopulateBindings();
				return;
			}

			var collection = new OptionCollection(category, Populate);
			foreach (var group in collection.Groups)
			{
				AddHeading(group.Key);
				foreach (var key in group)
				{
					try
					{
						var data = OptionManager.Options[key];
						var row = AddRow(group.Key, data.DisplayName, data.Description, key);
						OptionFields.Bind(row, data, collection.OnValChange);
					}
					catch (Exception e)
					{
						Loggy.Error($"Could not display option {key}: {e}");
					}
				}
			}
		}

		private void AddHeading(string text)
		{
			var heading = new Label(text.ToUpperInvariant());
			heading.AddToClassList("group");
			settings.Add(heading);
		}

		private VisualElement AddRow(string group, string title, string description, Option? option = null)
		{
			var template = rowTemplate.Instantiate();
			var row = template.Q(className: "option-row");
			row.Q<Label>("label").text = title;
			row.Q("control").Clear();
			settings.Add(template);
			if (description == null) return row;

			void Inspect()
			{
				if (inspected == row) return;
				inspected?.RemoveFromClassList("inspected");
				inspected = row;
				row.AddToClassList("inspected");
				details.style.display = DisplayStyle.Flex;
				details.scrollOffset = Vector2.zero;
				details.Q<Label>("detail-group").text = $"{categoryButton.text}  /  {group.ToUpperInvariant()}";
				details.Q<Label>("detail-title").text = title;
				details.Q<Label>("description").text = description;
				ShowPictures(option);
			}

			row.RegisterCallback<PointerEnterEvent>(_ => Inspect());
			row.RegisterCallback<FocusInEvent>(_ => Inspect());
			if (inspected == null) Inspect();
			return row;
		}
	}
}
