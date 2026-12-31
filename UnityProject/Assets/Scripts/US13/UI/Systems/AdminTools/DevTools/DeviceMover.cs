using System.Linq;
using Shared.Managers;
using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;
using US13.Core.GameGizmos;
using US13.Core.Input_System;
using US13.Core.Utils;
using US13.Managers.UpdateManager;
using US13.Messages.Client.DeviceMover;
using US13.Shuttles;
using US13.UI.Core;
using Util;
using UniversalObjectPhysics = US13.Core.Physics.UniversalObjectPhysics;

namespace US13.UI.Systems.AdminTools.DevTools
{
	[RequireComponent(typeof(EscapeKeyTarget))]
	public class DeviceMover : SingletonManager<DeviceMover>
	{
		//TODO on  appear at World position  reset stuff


		public Button StopSelectingButton;

		public Toggle RoundToggle;

		// so we can escape while drawing - enabled while drawing, disabled when done
		private EscapeKeyTarget escapeKeyTarget;

		public GameObject PressedObject = null;

		public GameGizmoLine CursorLine;

		public bool Updating = false;

		public Vector3 StartPositionWorld;

		public Slider RoundSlider;

		public TMP_Text RoundText;

		public Toggle PositionToggle;
		public TMP_InputField X;
		public TMP_InputField Y;

		private void OnEnable()
		{
			escapeKeyTarget = GetComponent<EscapeKeyTarget>();
		}

		public override void Start()
		{
			base.Start();
			this.gameObject.SetActive(false);
		}

		private void OnDisable()
		{
			OnEscape();
			if (Updating)
			{
				UpdateManager.Remove(CallbackType.UPDATE, UpdateMe);
				Updating = false;
			}
		}


		private void UpdateMe()
		{
			if (CommonInput.GetMouseButtonDown(0) && PressedObject == null)
			{
				OnMouseDown();
			}

			if (CursorLine != null && PressedObject != null)
			{
				OnMousePositionUpdate();
			}

			if (CommonInput.GetMouseButtonUp(0) && PressedObject != null)
			{
				OnMouseButtonUp();
			}
		}

		public void OnMouseDown()
		{
			//Ignore spawn if pointer is hovering over GUI
			if (EventSystem.current.IsPointerOverGameObject()) return;


			PressedObject = MouseUtils
				.GetOrderedObjectsUnderMouse(useMappedItems: DevCameraControls.Instance.MappingItemState).FirstOrDefault();
			if (KeyboardInputManager.IsAltActionKeyPressed() == false &&
			    PressedObject.TryGetComponent<UniversalObjectPhysics>(out var Physics) == false)
			{
				PressedObject = null;
				return;
			}


			if (PressedObject == null) return;
			if (PositionToggle.isOn)
			{
				var ObjectPhysics = PressedObject.GetComponent<UniversalObjectPhysics>();
				if (ObjectPhysics != null)
				{
					DeviceMoverMessage.Send(PressedObject.gameObject,
						new Vector3(float.Parse(X.text), float.Parse(Y.text), 0), null, Vector3.zero);
				}
				else
				{
					DeviceMoverMessage.Send(null,
						Vector3.zero
						, PressedObject.gameObject,
						PressedObject.GetComponent<MatrixSync>().NetworkedMatrix.matrix.MatrixMove.NetworkedMatrixMove.TargetTransform.position
						-  new Vector3(float.Parse(X.text), float.Parse(Y.text), 0));
				}

				PressedObject = null;
				return;
			}


			StartPositionWorld = MouseUtils.MouseToWorldPos();
			ColorUtility.TryParseHtmlString("#1E00FF", out var Colour);
			StartPositionWorld = SnappedMousePos();
			CursorLine = GameGizmomanager.AddNewLineStaticClient(null, StartPositionWorld, null,
				StartPositionWorld, Colour);
		}

		private Vector3 SnappedMousePos()
		{
			var world = MouseUtils.MouseToWorldPos();
			if (RoundToggle.isOn == false) return world;

			var matrix = world.GetMatrixAtWorld();
			var local = world.ToLocal(matrix);
			local.x = local.x.RoundToArbitrary(GetRoundingValue());
			local.y = local.y.RoundToArbitrary(GetRoundingValue());
			return local.ToWorld(matrix);
		}

		public void OnMousePositionUpdate()
		{
			if (RoundToggle.isOn)
			{
				var WorldPosition = MouseUtils.MouseToWorldPos();
				var Matrix = WorldPosition.GetMatrixAtWorld();
				var PosToRound = (WorldPosition.ToLocal(Matrix));

				PosToRound.x = PosToRound.x.RoundToArbitrary(GetRoundingValue());
				PosToRound.y = PosToRound.y.RoundToArbitrary(GetRoundingValue());
				CursorLine.To = PosToRound.ToWorld(Matrix);
			}
			else
			{
				CursorLine.To = (MouseUtils.MouseToWorldPos());
			}

			CursorLine.UpdateMe();
		}

		public void OnMouseButtonUp()
		{
			CursorLine.OrNull()?.Remove();
			CursorLine = null;


			var ObjectPhysics = PressedObject.GetComponent<UniversalObjectPhysics>();
			if (ObjectPhysics != null)
			{

				if (ObjectPhysics != null)
				{
					var delta = SnappedMousePos() - StartPositionWorld;
					DeviceMoverMessage.Send(ObjectPhysics.gameObject,
						ObjectPhysics.transform.position + delta, null, Vector3.zero);
				}
				else
				{
					DeviceMoverMessage.Send(ObjectPhysics.gameObject, MouseUtils.MouseToWorldPos(), null, Vector3.zero);
				}
			}
			else
			{
				DeviceMoverMessage.Send(null, Vector3.zero, PressedObject,
					(MouseUtils.MouseToWorldPos().RoundToInt() - StartPositionWorld.RoundToInt()));
			}


			PressedObject = null;
		}


		public void UpdateRound()
		{
			switch (RoundSlider.value)
			{
				case 0:
					RoundText.text = "1";
					break;
				case 1:
					RoundText.text = "0.1";
					break;
				case 2:
					RoundText.text = "By Pixel"; //0.03125
					break;
				case 3:
					RoundText.text = "0.01";
					break;
			}
		}

		public float GetRoundingValue()
		{
			switch (RoundSlider.value)
			{
				case 0:
					return 1;
				case 1:
					return 0.1f;
				case 2:
					return 0.03125f;
					break;
				case 3:
					return 0.01f;
					break;
				default:
					return 1;
			}
		}


		public void CloseButton()
		{
			this.gameObject.SetActive(false);
		}

		public void OnEscape()
		{
			//stop drawing
			if (Updating)
			{
				UpdateManager.Remove(CallbackType.UPDATE, UpdateMe);
				Updating = false;
			}

			CursorLine.OrNull()?.Remove();
			CursorLine = null;
			PressedObject = null;
			UIManager.IsMouseInteractionDisabled = false;
			if (escapeKeyTarget != null)
			{
				escapeKeyTarget.enabled = false;
			}

			StopSelectingButton.interactable = false;
		}


		[NaughtyAttributes.Button]
		public void OnSelected()
		{
			StopSelectingButton.interactable = true;
			UIManager.IsMouseInteractionDisabled = true;
			escapeKeyTarget.enabled = true;
			if (Updating == false)
			{
				UpdateManager.Add(CallbackType.UPDATE, UpdateMe);
				Updating = true;
			}
		}
	}
}