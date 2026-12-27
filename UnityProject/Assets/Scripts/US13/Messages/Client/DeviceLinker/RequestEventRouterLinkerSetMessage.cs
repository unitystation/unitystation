using System;
using System.Collections.Generic;
using System.Linq;
using Logs;
using Mirror;
using NUnit.Framework;
using SecureStuff;
using UnityEngine;
using US13.Core.Admin.Logs;
using US13.Core.ObjectConnection;
using US13.Mapping;
using US13.Messages.Client;
using US13.Messages.Client.Admin;
using US13.Messages.Client.DeviceLinker;
using US13.Messages.Server;
using US13.UI.Systems.AdminTools.DevTools.InGameDeviceLinker;
using Util;

namespace US13.Messages.Client.EventRouterLinker
{
	public class RequestEventRouterLinkerSetMessage : ClientMessage<RequestEventRouterLinkerSetMessage.NetMessage>
	{
		public struct NetMessage : NetworkMessage
		{
			public uint Linker;
			public int LinkerIndex;
			public uint ObjectFunctionTarget;
			public uint ObjectEventsTarget;
			public string FunctionTarget;
			public string EventTarget;

			public string ClasssNameFunctions;
			public string ClasssNameEvents;

			public int AddOrremoveing;
		}

		public static void Send(GameObject Linker, int LinkerIndex,
			GameObject ObjectFunctionTarget = null, string ClasssNameFunction = null, string FunctionTarget = null,
			GameObject ObjectEventsTarget = null, string ClasssNameEvents = null, string EventTarget = null,
			int AddOrremoveing = 0)
		{
			NetMessage msg = new NetMessage
			{
				Linker = Linker.NetId(),
				LinkerIndex = LinkerIndex,
				ObjectFunctionTarget = ObjectFunctionTarget.NetId(),
				ClasssNameFunctions = ClasssNameFunction,
				ClasssNameEvents = ClasssNameEvents,
				EventTarget = EventTarget,
				FunctionTarget = FunctionTarget,
				ObjectEventsTarget = ObjectEventsTarget.NetId(),
				AddOrremoveing = AddOrremoveing
			};
			Send(msg);
		}


		public override void Process(NetMessage msg)
		{
			if (HasPermission(TAG.MAP_LINK) == false) return;

			var linkerObject = msg.Linker.NetIdToGameObject();
			if (linkerObject == null) return;

			var router = linkerObject.GetCachedComponent<EventRouter>();
			if (router == null) return;

			if (msg.AddOrremoveing == 1)
			{
				router.EventLinks.Add(new EventConnection());
				msg.LinkerIndex = router.EventLinks.Count - 1;
			}
			else if (msg.AddOrremoveing == -1)
			{
				if (msg.LinkerIndex >= 0 && msg.LinkerIndex < router.EventLinks.Count)
				{
					AllowedReflection.PopulateEventRouter(router.EventLinks[msg.LinkerIndex], true);
					router.EventLinks.RemoveAt(msg.LinkerIndex); // client index is 0-based, no -1
				}

				msg.LinkerIndex = router.EventLinks.Count - 1;
			}
			else if (msg.LinkerIndex >= 0 && msg.LinkerIndex < router.EventLinks.Count)
			{
				var link = router.EventLinks[msg.LinkerIndex];

				// 1. old state still intact, so unsubscribe now
				AllowedReflection.PopulateEventRouter(link, false);

				// 2. apply whatever changed
				var eventObj = msg.ObjectEventsTarget.NetIdToGameObject();
				var funcObj = msg.ObjectFunctionTarget.NetIdToGameObject();

				if (eventObj != null)
				{
					link.SourceComponent = eventObj.GetComponent<MonoBehaviour>();
					link.SourceEvent = null; // the old name belongs to the old component
				}

				if (msg.ClasssNameEvents != null)
				{
					var go = eventObj != null ? eventObj :
						link.SourceComponent != null ? link.SourceComponent.gameObject : null;
					link.SourceComponent =
						go == null
							? null
							: go.GetComponent(msg.ClasssNameEvents) as MonoBehaviour; // "None" finds nothing, so null
					link.SourceEvent = null;
				}

				if (msg.EventTarget != null)
				{
					link.SourceEvent = msg.EventTarget == "None" ? null : msg.EventTarget;
				}

				if (funcObj != null)
				{
					link.TargetComponent = funcObj.GetComponent<MonoBehaviour>();
					link.TargetFunction = null;
				}

				if (msg.ClasssNameFunctions != null)
				{
					var go = funcObj != null ? funcObj :
						link.TargetComponent != null ? link.TargetComponent.gameObject : null;
					link.TargetComponent =
						go == null ? null : go.GetComponent(msg.ClasssNameFunctions) as MonoBehaviour;
					link.TargetFunction = null;
				}

				if (msg.FunctionTarget != null)
				{
					link.TargetFunction = msg.FunctionTarget == "None" ? null : msg.FunctionTarget;
				}

				// 3. resubscribe, does nothing until all four fields are valid
				AllowedReflection.PopulateEventRouter(link, true);
			}

			router.SendCurrentStateTo(SentByPlayer, msg.LinkerIndex);
		}
	}
}