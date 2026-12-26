using System.Collections.Generic;
using System.Linq;
using Mirror;
using Newtonsoft.Json;
using UnityEngine;
using US13.Core.ObjectConnection;
using US13.Managers;
using US13.UI.Systems.AdminTools.DevTools.InGameDeviceLinker;
using US13.UI.Systems.AdminTools.DevTools.InGameEventRouterLinker;
using Util;

namespace US13.Messages.Server
{
	public class EventUpdateRouterLinkerInfoMessage : ServerMessage<EventUpdateRouterLinkerInfoMessage.NetMessage>
	{
		public struct NetMessage : NetworkMessage
		{
			public uint LinkerObject;
			public int NumberOfLinks;
			public int CurrentLink;

			public uint TargetEventObject;
			public string TargetEventClassList;
			public string TargetEventClass;
			public string TargetEvents;
			public string TargetEvent;


			public uint TargetFunctionObject;
			public string TargetFunctionClassList;
			public string TargetFunctionClass;
			public string TargetFunctions;
			public string TargetFunction;

		}

		public override void Process(NetMessage msg)
		{
			AdminEventRouterLinker.Instance.RouterObject = msg.LinkerObject.NetIdToGameObject();
			AdminEventRouterLinker.Instance.UpdateGizmos();
			AdminEventRouterLinker.Instance.UpdateButtons();
			AdminEventRouterLinker.Instance.ReceiveLinkCount(msg.NumberOfLinks,msg.CurrentLink);
			AdminEventRouterLinker.Instance.ReceiveObjectInfo(AdminEventRouterLinker.LinkSide.Event,
				msg.TargetEventObject,
				msg.TargetEventClassList.Split(",").ToList(),
				msg.TargetEventClass,
				msg.TargetEvents.Split(",").ToList(),
				msg.TargetEvent);

			AdminEventRouterLinker.Instance.ReceiveObjectInfo(AdminEventRouterLinker.LinkSide.Function,
				msg.TargetFunctionObject,
				msg.TargetFunctionClassList.Split(",").ToList(),
				msg.TargetFunctionClass,
				msg.TargetFunctions.Split(",").ToList(),
				msg.TargetFunction);
		}

		public static NetMessage SendTo(PlayerInfo recipient,
			GameObject LinkerObject, int NumberOfLinks, int CurrentLink,
			GameObject TargetEventObject,  IEnumerable<string> TargetEventClassList, string TargetEventClass, IEnumerable<string> TargetEvents, string TargetEvent,
			GameObject TargetFunctionObject,  IEnumerable<string> TargetFunctionClassList, string TargetFunctionClass, IEnumerable<string> TargetFunctions, string TargetFunction
			)
		{
			NetMessage msg = new NetMessage
			{
				LinkerObject =  LinkerObject.NetId(),
				NumberOfLinks = NumberOfLinks,
				CurrentLink = CurrentLink,

				TargetEventObject = TargetEventObject.NetId(),
				TargetEventClassList = string.Join(",", TargetEventClassList),
				TargetEventClass = TargetEventClass,
				TargetEvents =  string.Join(",", TargetEvents),
				TargetEvent =  TargetEvent,

				TargetFunctionObject = TargetFunctionObject.NetId(),
				TargetFunctionClassList = string.Join(",", TargetFunctionClassList),
				TargetFunctionClass = TargetFunctionClass,
				TargetFunctions = string.Join(",", TargetFunctions),
				TargetFunction =  TargetFunction

			};

			SendTo(recipient, msg);
			return msg;
		}



	}
}