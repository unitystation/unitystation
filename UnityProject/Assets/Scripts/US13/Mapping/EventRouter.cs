using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using NaughtyAttributes;
using SecureStuff;
using UnityEditor;
using UnityEngine;
using UnityEngine.Events;
using US13.Managers;
using US13.Messages.Server;

namespace US13.Mapping
{
	/// <summary>
	/// A component designed to save and load events between components for maps,
	/// as the Map Saver/Loader is unable to currently save UnityEvents by itself.
	/// </summary>
	public class EventRouter : MonoBehaviour, INewMappedOnSpawn
	{
		//note Doesn't get populated and client due to limitation of how objects are loaded on client
		//TODO Specifying data sometime
		public List<EventConnection> EventLinks = new List<EventConnection>();


		[Button("Populate Event Router")]
		public void OnNewMappedOnSpawn()
		{
			foreach (var eventLink in EventLinks)
			{
				AllowedReflection.PopulateEventRouter(eventLink, true);
			}
		}

		/// <summary>
		/// Register an event that will be saved along side the map.
		/// </summary>
		/// <param name="sourceComponent">The component that has the event.</param>
		/// <param name="sourceEvent">the event that we'll listen to</param>
		/// <param name="targetComponent">the component that will react to the event.</param>
		/// <param name="targetFunction">the reaction.</param>
		public void RegisterEvent(MonoBehaviour sourceComponent, string sourceEvent, MonoBehaviour targetComponent, string targetFunction)
		{
			EventLinks.Add(new EventConnection()
			{
				SourceComponent = sourceComponent,
				SourceEvent = sourceEvent,
				TargetComponent = targetComponent,
				TargetFunction = targetFunction
			});
		}

		public void  SendCurrentStateTo(PlayerInfo PlayerInfo, int LinkerIndex)
		{

			int count = this.EventLinks.Count;

			// -1 = nothing selected, out of range = stale index; both get a blank reply
			if (LinkerIndex < 0 || LinkerIndex >= count)
			{
				EventUpdateRouterLinkerInfoMessage.SendTo(PlayerInfo, gameObject, count, -1,
					null, Enumerable.Empty<string>(), "None", Enumerable.Empty<string>(), "None",
					null, Enumerable.Empty<string>(), "None", Enumerable.Empty<string>(), "None");
				return;
			}

			var link = EventLinks[LinkerIndex];
			var source = BuildSide(link.SourceComponent, link.SourceEvent, AllowedReflection.GetEvents);
			var target = BuildSide(link.TargetComponent, link.TargetFunction, AllowedReflection.GetFunctions);

			EventUpdateRouterLinkerInfoMessage.SendTo(PlayerInfo, gameObject, count, LinkerIndex,
				source.go, source.classes, source.selectedClass, source.members, source.selectedMember,
				target.go, target.classes, target.selectedClass, target.members, target.selectedMember);
		}

		private static (GameObject go, IEnumerable<string> classes, string selectedClass,
			IEnumerable<string> members, string selectedMember)
			BuildSide(MonoBehaviour component, string selected, Func<MonoBehaviour, List<string>> getMembers)
		{
			if (component == null)
			{
				return (null, Enumerable.Empty<string>(), "None", Enumerable.Empty<string>(), "None");
			}

			var members = getMembers(component);
			var classes = component.GetComponents<MonoBehaviour>().Where(x => x != null).Select(x => x.GetType().Name);

			return (component.gameObject, classes, component.GetType().Name, members,
				members.Contains(selected) ? selected : "None");
		}
	}

#if UNITY_EDITOR
	[CustomEditor(typeof(EventRouter))]
	public class EventRouterEditor : Editor
	{
		public override void OnInspectorGUI()
		{
			EventRouter eventRouter = (EventRouter)target;
			eventRouter.EventLinks ??= new List<EventConnection>();

			for (int i = 0; i < eventRouter.EventLinks.Count; i++)
			{
				EditorGUILayout.BeginVertical("box");
				EditorGUILayout.LabelField($"Event Connection {i + 1}", EditorStyles.boldLabel);
				eventRouter.EventLinks[i].TargetComponent = (MonoBehaviour)EditorGUILayout.ObjectField("Target Component", eventRouter.EventLinks[i].TargetComponent, typeof(MonoBehaviour), true);
				eventRouter.EventLinks[i].TargetFunction = EditorGUILayout.TextField("Target Function String", eventRouter.EventLinks[i].TargetFunction);
				if (eventRouter.EventLinks[i].TargetComponent != null)
				{
					var methods = eventRouter.EventLinks[i].TargetComponent.GetType()
						.GetMethods(BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic)
						.Where(m => m.GetParameters().Length == 0 && m.ReturnType == typeof(void))
						.Select(m => m.Name)
						.ToArray();

					int selectedIndex = Array.IndexOf(methods, eventRouter.EventLinks[i].TargetFunction);
					selectedIndex = EditorGUILayout.Popup("Target Function", selectedIndex, methods);
					if (selectedIndex >= 0)
					{
						eventRouter.EventLinks[i].TargetFunction = methods[selectedIndex];
					}
				}
				eventRouter.EventLinks[i].SourceComponent = (MonoBehaviour)EditorGUILayout.ObjectField("Source Component", eventRouter.EventLinks[i].SourceComponent, typeof(MonoBehaviour), true);
				eventRouter.EventLinks[i].SourceEvent = EditorGUILayout.TextField("Source Event String", eventRouter.EventLinks[i].SourceEvent);

				if (eventRouter.EventLinks[i].SourceComponent != null)
				{
					var methods = eventRouter.EventLinks[i].SourceComponent.GetType()
						.GetFields(BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic)
						.Where(m => (m.FieldType == typeof(Action) || m.FieldType == typeof(UnityEvent)))
						.Select(m => m.Name)
						.ToArray();

					int selectedIndex = Array.IndexOf(methods, eventRouter.EventLinks[i].SourceEvent);
					selectedIndex = EditorGUILayout.Popup("Source Event", selectedIndex, methods);
					if (selectedIndex >= 0)
					{
						eventRouter.EventLinks[i].SourceEvent = methods[selectedIndex];
					}
				}

				if (GUILayout.Button("Remove Event Connection"))
				{
					eventRouter.EventLinks.RemoveAt(i);
				}

				EditorGUILayout.EndVertical();
			}

			if (GUILayout.Button("Add Event Connection"))
			{
				eventRouter.EventLinks.Add(new EventConnection());
			}

			if (GUI.changed)
			{
				EditorUtility.SetDirty(eventRouter);
			}
		}
	}
#endif
}