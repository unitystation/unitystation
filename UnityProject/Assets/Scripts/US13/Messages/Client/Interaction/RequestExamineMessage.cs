using System;
using Mirror;
using UnityEngine;
using US13.Core.Chat;
using US13.Core.Input_System.InteractionV2.Interfaces;
using US13.Player;
using US13.Shuttles;
using US13.Strings;

namespace US13.Messages.Client.Interaction
{
	/// <summary>
	/// Requests for the server to perform examine interaction
	/// </summary>
	public class RequestExamineMessage : ClientMessage<RequestExamineMessage.NetMessage>
	{
		public struct NetMessage : NetworkMessage
		{
			//members
			// netid of target
			public uint examineTarget;
			public Vector3 mousePosition;
		}

		public override void Process(NetMessage netMsg)
		{
			//TODO: check break conditions
			if (SentByPlayer == null || SentByPlayer.Script == null)
			{
				return;
			}

			LoadNetworkObject(netMsg.examineTarget);

			if (NetworkObject == null) return;

			//If we are looking for matrix we use the matrix sync Id so we need to point back to the matrix
			if (NetworkObject.TryGetComponent<MatrixSync>(out var matrixSync))
			{
				NetworkObject = matrixSync.NetworkedMatrix.gameObject;
			}

			// Here we build the message to send, by looking at the target's components.
			// anyone extending IExaminable gets a say in it.
			// Look for examinables.
			IExaminable[] examinables = NetworkObject.GetComponents<IExaminable>();

			// modifying this line can make the tests fail, please update accordingly.
			Array.Sort(examinables, (first, other) => other.ExaminablePriority.CompareTo(first.ExaminablePriority));
			string msg = "";
			IExaminable examinable;

			for (int i = 0; i < examinables.Length; i++)
			{
				examinable = examinables[i];
				// don't send text message target is player - instead send PlayerExaminationMessage

				// Exception for player examine window.
				//TODO make this be based on a setting clients can turn off
				if (examinable is ExaminablePlayer examinablePlayer)
				{
					examinablePlayer.Examine(SentByPlayer.GameObject);
				}

				var examinableMsg = examinable.Examine(netMsg.mousePosition);
				if (string.IsNullOrEmpty(examinableMsg)) continue;

				msg += examinableMsg;

				if (i != examinables.Length - 1)
				{
					msg += "\n";
				}
			}

			// Send the message.
			if (msg.Length > 0)
			{
				Chat.AddExamineMsgFromServer(SentByPlayer.GameObject, ChatTemplates.StyledEntry("examine", msg));
			}
		}

		public static void Send(uint targetNetId)
		{
			var msg = new NetMessage()
			{
				examineTarget = targetNetId
			};

			Send(msg);
		}

		public static void Send(uint targetNetId, Vector3 mousePos)
		{
			var msg = new NetMessage()
			{
				examineTarget = targetNetId,
				mousePosition = mousePos
			};

			Send(msg);
		}
	}
}
