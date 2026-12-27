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
	public class RequestEventRouterLinkerInfoMessage : ClientMessage<RequestEventRouterLinkerInfoMessage.NetMessage>
	{
		public struct NetMessage : NetworkMessage
		{
			public uint Linker;
			public int LinkerIndex;
			public string FunctionTarget;
			public string EventTarget;
			public string ClasssNameFunctions;
			public string ClasssNameEvents;
		}

		public static void Send(GameObject Linker, int LinkerIndex, string FunctionTarget, string EventTarget,
			string ClasssNameFunctions, string ClasssNameEvents)
		{
			NetMessage msg = new NetMessage
			{
				Linker = Linker.NetId(),
				LinkerIndex = LinkerIndex,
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
			router.SendCurrentStateTo(SentByPlayer, msg.LinkerIndex);
		}
	}
}