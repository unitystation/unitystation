using System;
using System.Collections.Generic;
using System.Linq;
using Logs;
using Standard_Assets.HSVPicker.UI;
using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.Tilemaps;
using UnityEngine.UI;
using US13.Core.Chat;
using US13.Core.Input_System;
using US13.Core.Transform;
using US13.Managers;
using US13.Managers.MatrixManager;
using US13.Player;
using US13.ScriptableObjects;
using US13.Tilemaps.Behaviours.Layers;
using US13.Tilemaps.Utils;
using Util;
using US13.Core.GameGizmos;

namespace US13.UI.Systems.AdminTools.DevTools
{
	public class GUI_DevTileChanger : MonoBehaviour
	{
		[SerializeField]
		[Tooltip("Prefab that should be used for each category item")]
		private GameObject categoryButtonPrefab = null;
		[SerializeField]
		[Tooltip("content panel into which the list category items should be placed")]
		private GameObject categoryContentPanel = null;

		[Tooltip("Prefab that should be used for each tile item")]
		[SerializeField]
		private GameObject tileButtonPrefab = null;
		[SerializeField]
		[Tooltip("content panel into which the list items should be placed")]
		private GameObject tileContentPanel = null;

		[SerializeField]
		private InputField tileSearchBox = null;

		[SerializeField]
		private TMP_Dropdown matrixDropdown = null;

		[SerializeField]
		private TMP_Text modeText = null;

		[SerializeField]
		private TMP_Dropdown directionDropdown = null;

		[SerializeField]
		private Toggle colourToggle = null;

		[SerializeField]
		private ColorPicker colourPicker = null;

		[SerializeField]
		private TMP_Text selectedTileText = null;

		private bool isFocused;
		private LayerType categoryType;
		private int categoryIndex = 0;
		private int tileIndex = -1;
		private int? matrixIndex = null;
		private int directionIndex = 0;

		private Image selectedButton;

		private const int MinCharactersForSearch = 1;

		private ActionType currentAction = ActionType.None;

		private Vector3Int dragStartPos;
		private Vector3Int dragEndPos;
		private GameGizmoSquare dragGizmo;

		private List<Button> activeButtons = new List<Button>();

		private bool FirstTimeOpen = false;

		private const float UnselectedMatrixAlpha = 0.3f;

		private void Awake()
		{

			SetUpDirections();
		}

		private void OnEnable()
		{

			SetUpMatrix();
			HighlightSelectedMatrix();
			SetUpCategories();

			modeText.text = currentAction.ToString();
			UIManager.IsMouseInteractionDisabled = true;
		}

		private void OnDisable()
		{
			ClearDragGizmo();
			ClearMatrixHighlight();
			Cursor.SetCursor(null, Vector2.zero, CursorMode.Auto);
			//Clean up
			foreach (Transform child in categoryContentPanel.transform)
			{
				Destroy(child.gameObject);
			}

			foreach (Transform child in tileContentPanel.transform)
			{
				Destroy(child.gameObject);
			}

			UIManager.IsMouseInteractionDisabled = false;
		}

		public void Open()
		{
			gameObject.SetActive(true);
		}

		public void Close()
		{
			gameObject.SetActive(false);
		}

		/// <summary>
		/// There is no event for focusing input, so we must check for it manually in Update
		/// </summary>
		void LateUpdate()
		{
			//Clear any leftover box, but keep it on the release frame so OnDrag can check it
			if (CommonInput.GetMouseButton(0) == false && CommonInput.GetMouseButtonUp(0) == false)
			{
				ClearDragGizmo();
			}

			CaptureTile();
			if (tileSearchBox.isFocused && isFocused == false)
			{
				InputFocus();
			}
			else if (tileSearchBox.isFocused == false && isFocused)
			{
				InputUnfocus();
			}

			//Right click to stop placing
			if (CommonInput.GetMouseButtonDown(1))
			{
				ClearDragGizmo();
				OnActionButtonClick((int)ActionType.None);
				return;
			}


			//Single click
			if(OnClick()) return;

			OnDrag();
		}



		private void InputFocus()
		{
			//disable keyboard commands while input is focused
			isFocused = true;
			UIManager.IsInputFocus = true;
		}

		private void UpdateSelectedTileText()
		{
			if (tileIndex == -1)
			{
				selectedTileText.text = "Selected tile: None";
				return;
			}

			var tile = TileCategorySO.Instance.TileCategories[categoryIndex].CombinedTileList[tileIndex];
			selectedTileText.text = $"Selected tile: {tile.name}";
		}

		private void InputUnfocus()
		{
			//disable keyboard commands while input is focused
			isFocused = false;
			UIManager.IsInputFocus = false;
		}

		#region Categories

		private void SetUpCategories()
		{
			categoryButtonPrefab.SetActive(true);

			for (int i = 0; i < TileCategorySO.Instance.TileCategories.Count; i++)
			{
				var newCategory = Instantiate(categoryButtonPrefab, categoryContentPanel.transform);

				var i1 = i;
				newCategory.GetComponent<Button>().onClick.AddListener(() => OnClickCategory(i1));
				var categoryName = TileCategorySO.Instance.TileCategories[i].name;
				newCategory.GetComponentInChildren<TMP_Text>().text = categoryName.Replace("TileList", "");
			}

			categoryButtonPrefab.SetActive(false);
			tileIndex = -1;

			LoadTiles(categoryIndex);
		}

		private void OnClickCategory(int index)
		{

			//Clean old ones out
			foreach (Transform child in tileContentPanel.transform)
			{
				GameObject.Destroy(child.gameObject);
			}

			tileSearchBox.text = "";
			tileIndex = -1;
			UpdateSelectedTileText();

			categoryIndex = index;
			Cursor.SetCursor(null, Vector2.zero, CursorMode.Auto);
			LoadTiles(index);
		}

		#endregion

		#region Tiles

		private void LoadTiles(int categoryIndex)
		{
			activeButtons.Clear();
			//Clean up old tiles
			foreach (Transform child in tileContentPanel.transform)
			{
				Destroy(child.gameObject);
			}

			tileButtonPrefab.SetActive(true);

			if (Enum.TryParse(directionDropdown.options[directionDropdown.value].text, out OrientationEnum value) == false)
			{
				Chat.AddExamineMsgToClient("Failed to find orientation!");
				return;
			}

			var rotation = Orientation.FromEnum(value).Degrees;

			for (int i = 0; i < TileCategorySO.Instance.TileCategories[categoryIndex].CombinedTileList.Count; i++)
			{
				var newTile = Instantiate(tileButtonPrefab, tileContentPanel.transform);

				var i1 = i;
				var button = newTile.GetComponent<Button>();
				button.onClick.AddListener(() => OnTileSelect(categoryIndex, i1, newTile));
				activeButtons.Add(button);

				var tile = TileCategorySO.Instance.TileCategories[categoryIndex].CombinedTileList[i];

				var image = newTile.GetComponentInChildren<Image>();
				image.sprite = tile.PreviewSprite;
				image.color = colourToggle.isOn ? colourPicker.CurrentColor : Color.white;

				var rect = image.GetComponent<RectTransform>();
				rect.localRotation = Quaternion.Euler(0, 0, -(rotation-90)); //Orientation angles are starting from the positive x axis going anti-clockwise (Like unit circle), but unity transforms start from positive y and go clockwise.

				categoryType = TileCategorySO.Instance.TileCategories[categoryIndex].LayerType;
			}

			tileButtonPrefab.SetActive(false);
		}

		private void OnTileSelect(int newCategoryIndex, int newIndex, GameObject button)
		{
			categoryIndex = newCategoryIndex;
			tileIndex = newIndex;
			UpdateSelectedTileText();
			//remove selection from old button if possible
			if (selectedButton != null)
			{
				selectedButton.color = Color.white;
				Cursor.SetCursor(null, Vector2.zero, CursorMode.Auto);
			}

			selectedButton = button.GetComponentInChildren<Image>();
			selectedButton.color = Color.green;
			Cursor.SetCursor(selectedButton.sprite.texture, Vector2.zero, CursorMode.Auto);
			var buttonText = selectedButton.GetComponentInChildren<TMP_Text>();
			if (buttonText == null) return;
			Chat.AddExamineMsg(PlayerManager.LocalPlayerObject, $"You will paint now with a '{buttonText.text}'");
		}

		#endregion

		#region Matrix

		private void HighlightSelectedMatrix()
		{
			var selectedName = matrixDropdown.options[matrixIndex.Value].text;

			foreach (var matrix in MatrixManager.Instance.ActiveMatrices)
			{
				var alpha = matrix.Value.Name == selectedName ? 1f : UnselectedMatrixAlpha;
				SetMatrixAlpha(matrix.Value, alpha);
			}
		}

		private void ClearMatrixHighlight()
		{
			foreach (var matrix in MatrixManager.Instance.ActiveMatrices)
			{
				SetMatrixAlpha(matrix.Value, 1f);
			}
		}

		private void SetMatrixAlpha(MatrixInfo matrix, float alpha)
		{
			if (matrix == null || matrix == MatrixInfo.Invalid) return;
			if (matrix.MetaTileMap == null) return;

			foreach (var layer in matrix.MetaTileMap.Layers)
			{
				if (layer.Value == null) continue;

				var tilemap = layer.Value.GetComponent<Tilemap>();
				if (tilemap != null)
				{
					//Keep the existing colour, so matrix check tints survive
					var colour = tilemap.color;
					colour.a = alpha;
					tilemap.color = colour;
				}
			}
		}

		private void SetUpMatrix()
		{
			var optionsData = new List<TMP_Dropdown.OptionData>();

			var stationId = MatrixManager.MainStationMatrix.Id;
			TMP_Dropdown.OptionData stationOption = null;

			foreach (var matrix in MatrixManager.Instance.ActiveMatrices)
			{
				var option = new TMP_Dropdown.OptionData(matrix.Value.Name);
				optionsData.Add(option);

				if(matrix.Key != stationId) continue;
				stationOption = option;
			}



			matrixDropdown.options = optionsData;
			if (matrixIndex == null)
			{
				matrixIndex = optionsData.IndexOf(stationOption);
			}
			matrixDropdown.value = matrixIndex.Value;
		}

		public void OnMatrixChange()
		{
			//Sorted dictionary so it should be correct to get index from this dropdown directly
			matrixIndex = matrixDropdown.value;
			HighlightSelectedMatrix();
		}

		#endregion

		#region ActionButtons

		public void OnActionButtonClick(int buttonType)
		{
			currentAction = (ActionType) buttonType;

			modeText.text = currentAction.ToString();
		}


		#endregion

		#region Clicking

		private void CaptureTile()
		{
			//middle click
			if (Input.GetMouseButtonDown(2) == false) return;
			var matrixId =
				MatrixManager.Instance.ActiveMatrices.Where(x =>
					x.Value.Name == matrixDropdown.options[matrixIndex.Value].text).ToList();
			if ( matrixId.Count == 0 )
			{
				return;
			}
			var matrixInfo = matrixId.First().Value;
			if (matrixInfo == null || matrixInfo == MatrixInfo.Invalid)
			{
				return;
			}
			var pos = MatrixManager.WorldToLocalInt(MouseInputController.MouseWorldPosition, matrixInfo);
			var tile = matrixInfo.MetaTileMap.GetTileAtWorldPos(MouseInputController.MouseWorldPosition, categoryType);
			if (tile == null)
			{
				Loggy.Info($"no tile at {pos} on matrix {matrixInfo.Name} with category type: {categoryType} || {MouseInputController.MouseWorldPosition} - {pos}");
				return;
			}
			foreach (var button in activeButtons)
			{
				if (button.GetComponentInChildren<TMP_Text>().text != tile.name) continue;
				button.onClick?.Invoke();
				break;
			}
		}

		private bool OnClick()
		{

			//Ignore click if pointer is hovering over GUI
			if (EventSystem.current.IsPointerOverGameObject())
			{
				return false;
			}

			if(currentAction == ActionType.None) return true;

			//Clicking once
			if (CommonInput.GetMouseButtonDown(0))
			{
				dragStartPos = MouseInputController.MouseWorldPosition.RoundToInt();
				DrawDragGizmo(dragStartPos);

				switch (currentAction)
				{
					case ActionType.Place:
						//Also remove if shift is pressed when placing for quick remove
						if (Input.GetKey(KeyCode.LeftShift) || Input.GetKey(KeyCode.RightShift))
						{
							RemoveTile();
							return true;
						}

						PlaceTile();
						return true;
					case ActionType.Remove:
						//Also place if shift is pressed when placing for quick place
						if (Input.GetKey(KeyCode.LeftShift) || Input.GetKey(KeyCode.RightShift))
						{
							PlaceTile();
							return true;
						}

						RemoveTile();
						return true;
					case ActionType.Colour:
						ChangeColour();
						return true;
					default:
						Loggy.Error($"Unknown case: {currentAction.ToString()} in switch!");
						return true;
				}
			}

			return false;
		}

		private void UpdateDragGizmo()
		{
			//Only if the drag started outside of the GUI
			if (dragGizmo == null) return;

			Vector3Int currentPos = MouseInputController.MouseWorldPosition.RoundToInt();
			if (currentPos == dragEndPos) return;

			DrawDragGizmo(currentPos);
		}

		private void DrawDragGizmo(Vector3Int endPos)
		{
			ClearDragGizmo();
			dragEndPos = endPos;

			Vector3 centre = (Vector3)(dragStartPos + endPos) / 2f;

			//+1 so both the start and end tiles are fully inside the box
			Vector2 size = new Vector2(
				Mathf.Abs(endPos.x - dragStartPos.x) + 1,
				Mathf.Abs(endPos.y - dragStartPos.y) + 1);

			dragGizmo = GameGizmomanager.AddNewSquareStaticClient(null, centre, Color.green, BoxSize: size);
		}

		private void ClearDragGizmo()
		{
			dragGizmo.OrNull()?.Remove();
			dragGizmo = null;
		}

		private void OnDrag()
		{
			if (currentAction == ActionType.None) return;

			//Being held down
			if (CommonInput.GetMouseButton(0))
			{
				UpdateDragGizmo();
				return;
			}

			if (CommonInput.GetMouseButtonUp(0) == false) return;

			//No box means the drag didn't start in the world, so dragStartPos is stale
			if (dragGizmo == null) return;

			ClearDragGizmo();

			if(dragStartPos == MouseInputController.MouseWorldPosition.RoundToInt()) return;


			//End drag
			switch (currentAction)
			{
				case ActionType.Place:
					//Also remove if shift is pressed when placing for quick remove
					if (Input.GetKey(KeyCode.LeftShift) || Input.GetKey(KeyCode.RightShift))
					{
						RemoveTile();
						break;
					}

					PlaceTile();
					break;
				case ActionType.Remove:
					//Also place if shift is pressed when placing for quick place
					if (Input.GetKey(KeyCode.LeftShift) || Input.GetKey(KeyCode.RightShift))
					{
						PlaceTile();
						break;
					}

					RemoveTile();
					break;
				case ActionType.Colour:
					ChangeColour();
					break;
				default:
					Loggy.Error($"Unknown case: {currentAction.ToString()} in switch!");
					break;
			}
		}

		#endregion

		#region Directions

		private void SetUpDirections()
		{
			var optionsData = new List<TMP_Dropdown.OptionData>();

			foreach (OrientationEnum orientation in Enum.GetValues(typeof(OrientationEnum)))
			{
				optionsData.Add(new TMP_Dropdown.OptionData(orientation.ToString()));
			}

			directionDropdown.options = optionsData;

			//1 index is up by 0 degrees
			directionDropdown.value = 1;
			directionIndex = directionDropdown.value;
		}

		public void OnDirectionChange()
		{
			directionIndex = directionDropdown.value;

			if (Enum.TryParse(directionDropdown.options[directionIndex].text, out OrientationEnum value) == false)
			{
				Chat.AddExamineMsgToClient("Failed to find orientation!");
				return;
			}

			var rotation = Orientation.FromEnum(value).Degrees;

			foreach (Transform child in tileContentPanel.transform)
			{
				var image = child.GetComponentInChildren<Image>();
				var rect = image.GetComponent<RectTransform>();
				rect.localRotation = Quaternion.Euler(0, 0, rotation);
			}
		}

		#endregion

		#region Colour

		public void OnColourChange()
		{
			foreach (Transform child in tileContentPanel.transform)
			{
				var image = child.GetComponentInChildren<Image>();
				image.color = colourToggle.isOn ? colourPicker.CurrentColor : Color.white;
			}
		}

		#endregion

		#region Searching

		public void OnSearchBox()
		{
			var inputText = tileSearchBox.text.ToLower();

			if (inputText.Length < MinCharactersForSearch)
			{
				//Set all tiles active
				foreach (Transform child in tileContentPanel.transform)
				{
					child.SetActive(true);
				}

				return;
			}

			//Search for tile
			foreach (Transform child in tileContentPanel.transform)
			{
				var text = child.GetComponentInChildren<TMP_Text>().text.ToLower();

				child.SetActive(text.Contains(inputText));
			}
		}

		#endregion

		private void PlaceTile()
		{
			if(categoryIndex == -1 || tileIndex == -1) return;
			AdminCommandsManager.Instance.CmdPlaceTile(GetPlaceStructInfo());
		}

		private PlaceStruct GetPlaceStructInfo()
		{
			if (Enum.TryParse(directionDropdown.options[directionIndex].text, out OrientationEnum orientation) == false)
			{
				Chat.AddExamineMsgToClient("Failed to find orientation!");
				return new PlaceStruct();
			}

			var matrixId =
				MatrixManager.Instance.ActiveMatrices.Where(x =>
					x.Value.Name == matrixDropdown.options[matrixIndex.Value].text).ToList();

			if (matrixId.Any() == false)
			{
				Chat.AddExamineMsgToClient("Invalid matrix selected!");
				return new PlaceStruct();
			}

			Color? colour = colourToggle.isOn ? colourPicker.CurrentColor : null;

			var startPos = MouseInputController.MouseWorldPosition.RoundToInt();

			var data = new PlaceStruct
			{
				categoryIndex = categoryIndex,
				tileIndex = tileIndex,
				startWorldPosition = startPos,
				endWorldPosition = dragStartPos,
				matrixId = matrixId.First().Key,
				orientation = orientation,
				colour = colour
			};
			return data;
		}


		private void RemoveTile()
		{
			if(categoryIndex == -1) return;

			var matrixId =
				MatrixManager.Instance.ActiveMatrices.Where(x =>
					x.Value.Name == matrixDropdown.options[matrixIndex.Value].text).ToList();

			if (matrixId.Any() == false)
			{
				Chat.AddExamineMsgToClient("Invalid matrix selected!");
				return;
			}

			var category = TileCategorySO.Instance.TileCategories[categoryIndex];

			var startPos = MouseInputController.MouseWorldPosition.RoundToInt();

			var data = new RemoveStruct
			{
				categoryIndex = categoryIndex,
				startWorldPosition = startPos,
				endWorldPosition = dragStartPos,
				matrixId = matrixId.First().Key,
				layerType = category.LayerType,
				overlayType = category.OverlayType
			};

			AdminCommandsManager.Instance.CmdRemoveTile(data);
		}

		private void ChangeColour()
		{
			if(categoryIndex == -1) return;

			var matrixId =
				MatrixManager.Instance.ActiveMatrices.Where(x =>
					x.Value.Name == matrixDropdown.options[matrixIndex.Value].text).ToList();

			if (matrixId.Any() == false)
			{
				Chat.AddExamineMsgToClient("Invalid matrix selected!");
				return;
			}

			Color? colour = colourToggle.isOn ? colourPicker.CurrentColor : null;

			var startPos = MouseInputController.MouseWorldPosition.RoundToInt();

			var data = new ColourStruct
			{
				categoryIndex = categoryIndex,
				startWorldPosition = startPos,
				endWorldPosition = dragStartPos,
				matrixId = matrixId.First().Key,
				colour = colour
			};

			AdminCommandsManager.Instance.CmdColourTile(data);
		}

		public struct PlaceStruct
		{
			public int categoryIndex;
			public int tileIndex;
			public Vector3Int startWorldPosition;
			public Vector3Int endWorldPosition;
			public int matrixId;
			public OrientationEnum orientation;
			public Color? colour;
		}

		public struct RemoveStruct
		{
			public int categoryIndex;
			public Vector3Int startWorldPosition;
			public Vector3Int endWorldPosition;
			public int matrixId;
			public LayerType layerType;
			public OverlayType overlayType;
		}

		public struct ColourStruct
		{
			public int categoryIndex;
			public Vector3Int startWorldPosition;
			public Vector3Int endWorldPosition;
			public int matrixId;
			public Color? colour;
		}

		private enum ActionType
		{
			None,
			Place,
			Remove,
			Colour
		}
	}
}
