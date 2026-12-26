using System;
using System.Collections.Generic;
using System.Linq;
using Logs;
using Shared.Managers;
using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;
using US13.Core.GameGizmos;
using US13.Core.Input_System;
using US13.Managers.UpdateManager;
using US13.Mapping;
using US13.Messages.Client.EventRouterLinker;
using US13.UI.Core;
using Util;

namespace US13.UI.Systems.AdminTools.DevTools.InGameEventRouterLinker
{
	/// <summary>
	/// Dev tool UI for editing the EventConnections on an EventRouter in game.
	/// The client only picks objects and shows data. All reflection happens on the server,
	/// the server answers through the Receive... functions below.
	/// </summary>
	[RequireComponent(typeof(EscapeKeyTarget))]
	public class AdminEventRouterLinker : SingletonManager<AdminEventRouterLinker>
	{
		public enum LinkSide
		{
			Event, // EventConnection.SourceComponent / SourceEvent
			Function // EventConnection.TargetComponent / TargetFunction
		}

		private enum PickMode
		{
			None,
			Router,
			EventObject,
			FunctionObject
		}

		[Serializable]
		public class SideUI
		{
			public Button SelectObjButton;
			public Button StopButton;
			public TMP_Text ObjName;
			public TMP_Dropdown ClassDropdown;
			public TMP_Dropdown MemberDropdown; // events on the Event side, functions on the Function side

			[NonSerialized] public GameObject Obj;
		}


		private static readonly Color RouterColor = Color.cyan;
		private static readonly Color EventColor = new Color(1f, 0.6f, 0f, 1f);    // orange = SOURCE
		private static readonly Color FunctionColor = new Color(1f, 0f, 1f, 1f);   // magenta = TARGET
		private static readonly Color LinkColor = Color.yellow;

// Different box sizes and label heights, so it still reads when router, source and target are the same object (like your airlock)
		private static readonly Vector2 RouterBoxSize = new Vector2(1,1);
		private static readonly Vector2 FunctionBoxSize = new Vector2(1f, 1f);
		private static readonly Vector2 EventBoxSize = Vector2.one;

		private static readonly Vector3 RouterLabelOffset = new Vector3(0f, 1.3f, 0f);
		private static readonly Vector3 FunctionLabelOffset = new Vector3(0f, 1.0f, 0f);
		private static readonly Vector3 EventLabelOffset = new Vector3(0f, 0.7f, 0f);

		private GameGizmoSquare routerGizmo;
		private GameGizmoText routerText;
		private GameGizmoSquare eventGizmo;
		private GameGizmoText eventText;
		private GameGizmoSquare functionGizmo;
		private GameGizmoText functionText;
		private GameGizmoLine linkGizmo;

		[Header("Top bar")]
		public Button SelectLinkerButton;
		public Button StopLinkingButton;

		[Header("EventConnection list of the selected router")]
		public TMP_Dropdown LinkDropdown;
		public Button AddLinkButton; // the +
		public Button RemoveLinkButton; // the -

		private const string NoneOption = "None";

		[Header("Target Event panel")]
		public SideUI EventSide;

		[Header("Target Function panel")]
		public SideUI FunctionSide;

		//[Header("Applies the panels to the selected link, in place")]
		//public Button CreateLinkButton;

		/// <summary>The object that has the EventRouter on it.</summary>
		public GameObject RouterObject;

		public bool Updating = false;

		private EscapeKeyTarget escapeKeyTarget;
		private PickMode pickMode = PickMode.None;

		#region Unity

		private void OnEnable()
		{
			escapeKeyTarget = GetComponent<EscapeKeyTarget>();
			UpdateButtons();
		}

		public override void Start()
		{
			base.Start();
			WireUI();
			this.gameObject.SetActive(false);
		}

		private void OnDisable()
		{
			OnEscape();
			CleanupGizmos();
		}

		// Listeners are added once, the buttons live and die with this object
		private void WireUI()
		{
			SelectLinkerButton.onClick.AddListener(() => StartPicking(PickMode.Router));
			StopLinkingButton.onClick.AddListener(StopLinking);

			AddLinkButton.onClick.AddListener(AddLink);
			RemoveLinkButton.onClick.AddListener(RemoveLink);
			//CreateLinkButton.onClick.AddListener(ApplyLink);
			LinkDropdown.onValueChanged.AddListener(OnLinkDropdownChanged);

			EventSide.SelectObjButton.onClick.AddListener(() => StartPicking(PickMode.EventObject));
			EventSide.StopButton.onClick.AddListener(() => StopSide(LinkSide.Event));
			EventSide.ClassDropdown.onValueChanged.AddListener(i => OnClassChanged(LinkSide.Event, i));

			FunctionSide.SelectObjButton.onClick.AddListener(() => StartPicking(PickMode.FunctionObject));
			FunctionSide.StopButton.onClick.AddListener(() => StopSide(LinkSide.Function));
			FunctionSide.ClassDropdown.onValueChanged.AddListener(i => OnClassChanged(LinkSide.Function, i));

			EventSide.MemberDropdown.onValueChanged.AddListener(i => OnMemberChanged(LinkSide.Event, i));
			FunctionSide.MemberDropdown.onValueChanged.AddListener(i => OnMemberChanged(LinkSide.Function, i));
			UpdateButtons();
		}

		private SideUI GetSide(LinkSide side)
		{
			return side == LinkSide.Event ? EventSide : FunctionSide;
		}

		public void CloseButton()
		{
			this.gameObject.SetActive(false);
		}

		/// <summary>Hooked to EscapeKeyTarget, cancels picking.</summary>
		public void OnEscape()
		{
			StopPicking();
		}

		#endregion

		#region Picking

		private void StartPicking(PickMode mode)
		{
			pickMode = mode;
			UIManager.IsMouseInteractionDisabled = true;
			if (escapeKeyTarget != null) escapeKeyTarget.enabled = true;

			if (Updating == false)
			{
				UpdateManager.Add(CallbackType.UPDATE, UpdateMe);
				Updating = true;
			}

			UpdateButtons();
		}

		public void StopPicking()
		{
			pickMode = PickMode.None;

			if (Updating)
			{
				UpdateManager.Remove(CallbackType.UPDATE, UpdateMe);
				Updating = false;
			}

			UIManager.IsMouseInteractionDisabled = false;
			if (escapeKeyTarget != null) escapeKeyTarget.enabled = false;

			UpdateButtons();
		}

		private void UpdateMe()
		{
			if (CommonInput.GetMouseButtonDown(0) == false) return;

			//Ignore clicks on the GUI
			if (EventSystem.current.IsPointerOverGameObject()) return;

			var hit = MouseUtils.GetOrderedObjectsUnderMouse(InteractWithIntangible : true)?.FirstOrDefault();
			if (hit == null) return;

			switch (pickMode)
			{
				case PickMode.Router:
					TryPickRouter(hit.gameObject);
					break;
				case PickMode.EventObject:
					SetSideObject(LinkSide.Event, hit.gameObject);
					break;
				case PickMode.FunctionObject:
					SetSideObject(LinkSide.Function, hit.gameObject);
					break;
			}
		}

		private void TryPickRouter(GameObject hitObject)
		{
			var router = hitObject.GetComponentInParent<EventRouter>();
			if (router == null)
			{
				Loggy.Error($"{hitObject.name} has no EventRouter on it or its parents");
				return;
			}

			RouterObject = router.gameObject;
			StopPicking();
			SelectRouter(router.gameObject);
		}

		private void SelectRouter(GameObject routerObject)
		{
			ClearSide(LinkSide.Event);
			ClearSide(LinkSide.Function);
			ClearLinkDropdown();

			RequestInfo(RouterObject); // server answers with ReceiveLinkCount
		}

		/// <summary>Stop Linking: deselects the router object.</summary>
		public void StopLinking()
		{
			StopPicking();

			RouterObject = null;
			ClearSide(LinkSide.Event);
			ClearSide(LinkSide.Function);
			ClearLinkDropdown();

			UpdateGizmos();
			UpdateButtons();
		}

		private void SetSideObject(LinkSide side, GameObject go)
		{
			StopPicking();
			ClearSide(side);
			GetSide(side).Obj = go;

			UpdateGizmos();
			UpdateButtons();

			RequestObjectInfo(side, go); // server answers with ReceiveObjectInfo then ReceiveMembers
		}

		/// <summary>The side's Stop button: stops picking and deselects that side's object.</summary>
		private void StopSide(LinkSide side)
		{
			StopPicking();
			ClearSide(side);
			UpdateGizmos();
			UpdateButtons();
		}

		#endregion

		#region UI callbacks

		private void AddLink()
		{
			if (RouterObject == null) return;
			SendAddLink(RouterObject); // server answers with ReceiveLinkCount
		}

		private void RemoveLink()
		{
			if (RouterObject == null || LinkDropdown.options.Count == 0) return;
			SendRemoveLink(RouterObject, LinkDropdown.value); // server answers with ReceiveLinkCount
		}

		private void OnLinkDropdownChanged(int index)
		{
			if (RouterObject == null) return;

			ClearSide(LinkSide.Event);
			ClearSide(LinkSide.Function);
			UpdateGizmos();
			UpdateButtons();

			RequestLinkData(RouterObject, index);
		}


		private void OnClassChanged(LinkSide side, int classIndex)
		{
			var ui = GetSide(side);

			// reset members to just "None" until the server answers
			FillDropdown(ui.MemberDropdown, new List<string>(), null);

			if (RouterObject == null || ui.Obj == null) return;
			if (classIndex < 0 || classIndex >= ui.ClassDropdown.options.Count) return;

			// index 0 sends "None", so the server can clear it
			string className = ui.ClassDropdown.options[classIndex].text;
			RequestMembers(side, ui.Obj, className);
		}


		#endregion

		#region Incoming (call these from your client messages)

		/// <summary>
		/// Number of EventConnections on the selected router, rebuilds the top dropdown.
		/// selectedIndex is the entry to show, so after + the server can pass the new last one.
		/// Requests that link's data afterwards.
		/// </summary>
		public void ReceiveLinkCount(int count, int selectedIndex = 0)
		{
			ClearSide(LinkSide.Event);
			ClearSide(LinkSide.Function);
			ClearLinkDropdown();

			if (count > 0)
			{
				var options = new List<string>();
				for (int i = 0; i < count; i++)
				{
					options.Add($"Link {i + 1}");
				}

				LinkDropdown.AddOptions(options);
				LinkDropdown.SetValueWithoutNotify(Mathf.Clamp(selectedIndex, 0, count - 1));
				LinkDropdown.RefreshShownValue();
			}

			UpdateGizmos();
			UpdateButtons();
		}

		/// <summary>
		/// Selected object's name and its list of classes, for one side.
		/// obj is optional, pass it when the server is loading a stored link so the gizmo line can be drawn.
		/// </summary>
		public void ReceiveObjectInfo(LinkSide side, uint objectID, List<string> classNames,
			string selectedClassIndex, List<string> function_eventsNames, string selectedfunction_eventsIndex)
		{
			var ui = GetSide(side);

			ui.Obj = objectID.NetIdToGameObject();
			ui.ObjName.text = ui.Obj.ExpensiveName();

			FillDropdown(ui.ClassDropdown, classNames, selectedClassIndex);
			FillDropdown(ui.MemberDropdown, function_eventsNames, selectedfunction_eventsIndex);

			UpdateGizmos();
			UpdateButtons();
		}

		private static void FillDropdown(TMP_Dropdown dropdown, List<string> names, string selected)
		{
			var options = new List<string>(names.Count + 1) { NoneOption };
			options.AddRange(names);

			// IndexOf gives -1 when not found, +1 makes that 0 = None
			int index = string.IsNullOrEmpty(selected) ? 0 : names.IndexOf(selected) + 1;

			dropdown.ClearOptions();
			dropdown.AddOptions(options);
			dropdown.SetValueWithoutNotify(index);
			dropdown.RefreshShownValue();
		}

		#endregion

		#region Outgoing (hook these up to your messages)

		//Server replies are the Receive... functions above.

		/// <summary>Reply: ReceiveLinkCount</summary>
		private void RequestInfo(GameObject router)
		{
			RequestEventRouterLinkerInfoMessage.Send(router, -1,"None", "None","None","None");
		}

		/// <summary>
		/// Reply: ReceiveObjectInfo + ReceiveMembers for each side that is set on that link
		/// (selected indexes = the stored values).
		/// </summary>
		private void RequestLinkData(GameObject router, int linkIndex)
		{
			RequestEventRouterLinkerInfoMessage.Send(router, linkIndex,"None", "None","None","None");
		}


		private void RequestObjectInfo(LinkSide side, GameObject obj)
		{
			if (side == LinkSide.Event)
			{
				RequestEventRouterLinkerSetMessage.Send(RouterObject, LinkDropdown.value, ObjectEventsTarget:obj);
			}
			else
			{
				RequestEventRouterLinkerSetMessage.Send(RouterObject, LinkDropdown.value, ObjectFunctionTarget:obj);
			}
		}

		/// <summary>Reply: ReceiveMembers</summary>
		private void RequestMembers(LinkSide side, GameObject obj, string classname)
		{
			if (side == LinkSide.Event)
			{
				RequestEventRouterLinkerSetMessage.Send(RouterObject, LinkDropdown.value, ObjectEventsTarget:obj ,  ClasssNameEvents:classname);
			}
			else
			{
				RequestEventRouterLinkerSetMessage.Send(RouterObject, LinkDropdown.value, ObjectFunctionTarget:obj , ClasssNameFunction:classname);
			}
		}

		/// <summary>Adds an empty EventConnection. Reply: ReceiveLinkCount (selectedIndex = the new one)</summary>
		private void SendAddLink(GameObject router)
		{
			RequestEventRouterLinkerSetMessage.Send(RouterObject, LinkDropdown.value, AddOrremoveing:1);
		}

		/// <summary>Unsubscribes and removes the link. Reply: ReceiveLinkCount</summary>
		private void SendRemoveLink(GameObject router, int linkIndex)
		{
			RequestEventRouterLinkerSetMessage.Send(RouterObject, linkIndex, AddOrremoveing:-1);
		}


		private void OnMemberChanged(LinkSide side, int index)
		{
			var ui = GetSide(side);
			if (RouterObject == null || ui.Obj == null || LinkDropdown.options.Count == 0) return;
			if (index < 0 || index >= ui.MemberDropdown.options.Count) return;

			string memberName = ui.MemberDropdown.options[index].text; // "None" at 0

			if (side == LinkSide.Event)
			{
				RequestEventRouterLinkerSetMessage.Send(RouterObject, LinkDropdown.value, EventTarget: memberName);
			}
			else
			{
				RequestEventRouterLinkerSetMessage.Send(RouterObject, LinkDropdown.value, FunctionTarget: memberName);
			}
		}

		#endregion

		#region Helpers

		private void ClearLinkDropdown()
		{
			LinkDropdown.ClearOptions();
			LinkDropdown.RefreshShownValue();
		}

		private void ClearSide(LinkSide side)
		{
			var ui = GetSide(side);
			ui.Obj = null;
			ui.ObjName.text = "";

			ui.ClassDropdown.ClearOptions();
			ui.ClassDropdown.RefreshShownValue();
			ui.MemberDropdown.ClearOptions();
			ui.MemberDropdown.RefreshShownValue();
		}

		public void UpdateButtons()
		{
			bool picking = pickMode != PickMode.None;
			bool hasRouter = RouterObject != null;
			bool hasLinks = hasRouter && LinkDropdown.options.Count > 0;

			StopLinkingButton.interactable = hasRouter || picking;
			AddLinkButton.interactable = hasRouter;
			RemoveLinkButton.interactable = hasLinks;

			EventSide.SelectObjButton.interactable = hasLinks;
			FunctionSide.SelectObjButton.interactable = hasLinks;
			EventSide.StopButton.interactable = EventSide.Obj != null || picking;
			FunctionSide.StopButton.interactable = FunctionSide.Obj != null || picking;

			//CreateLinkButton.interactable = hasLinks && EventSide.Obj != null && FunctionSide.Obj != null;
		}

		public void UpdateGizmos()
		{
			CleanupGizmos();

			if (RouterObject != null)
			{
				routerGizmo = GameGizmomanager.AddNewSquareStaticClient(RouterObject, Vector3.zero, RouterColor,
					BoxSize: RouterBoxSize);
				routerText = GameGizmomanager.AddNewTextStaticClient(RouterObject, RouterLabelOffset,
					"EVENT ROUTER", RouterColor);
			}

			if (EventSide.Obj != null)
			{
				eventGizmo = GameGizmomanager.AddNewSquareStaticClient(EventSide.Obj, Vector3.zero, EventColor,
					BoxSize: EventBoxSize);
				eventText = GameGizmomanager.AddNewTextStaticClient(EventSide.Obj, EventLabelOffset,
					SideLabel("SOURCE (event)", EventSide), EventColor);
			}

			if (FunctionSide.Obj != null)
			{
				functionGizmo = GameGizmomanager.AddNewSquareStaticClient(FunctionSide.Obj, Vector3.zero, FunctionColor,
					BoxSize: FunctionBoxSize);
				functionText = GameGizmomanager.AddNewTextStaticClient(FunctionSide.Obj, FunctionLabelOffset,
					SideLabel("TARGET (function)", FunctionSide), FunctionColor);
			}

			// A line from an object to itself has no length, the boxes already show that case
			if (EventSide.Obj != null && FunctionSide.Obj != null && EventSide.Obj != FunctionSide.Obj)
			{
				linkGizmo = GameGizmomanager.AddNewLineStaticClient(EventSide.Obj, Vector3.zero,
					FunctionSide.Obj, Vector3.zero, LinkColor);
			}
		}

		private static string SelectedText(TMP_Dropdown dropdown)
		{
			// 0 = None
			if (dropdown.value <= 0 || dropdown.value >= dropdown.options.Count) return null;
			return dropdown.options[dropdown.value].text;
		}

		private static string SideLabel(string prefix, SideUI ui)
		{
			var className = SelectedText(ui.ClassDropdown);
			if (className == null) return prefix;

			var member = SelectedText(ui.MemberDropdown);
			return member == null ? $"{prefix}: {className}" : $"{prefix}: {className}.{member}";
		}

		public void CleanupGizmos()
		{
			if (routerGizmo != null) routerGizmo.Remove();
		routerGizmo = null;

		if (routerText != null) routerText.Remove();
		routerText = null;

		if (eventGizmo != null) eventGizmo.Remove();
		eventGizmo = null;

		if (eventText != null) eventText.Remove();
		eventText = null;

		if (functionGizmo != null) functionGizmo.Remove();
		functionGizmo = null;

		if (functionText != null) functionText.Remove();
		functionText = null;

		if (linkGizmo != null) linkGizmo.Remove();
		linkGizmo = null;
	}

		#endregion
	}
}