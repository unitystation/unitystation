using System.Collections.Generic;
using System.IO;
using System.Linq;
using Mirror;
using Newtonsoft.Json;
using SecureStuff;
using UnityEngine;
using US13.Core.Admin;
using US13.Core.Database;
using US13.HealthV2;
using US13.Managers;
using US13.Managers.SubSceneManager;
using US13.Messages.Client.Admin;
using US13.Systems.InGameEvents;
using US13.Systems.Permissions;
using US13.UI.Systems.AdminTools;
using Util;

namespace US13.Messages.Server.AdminTools
{
	public class AdminToolRefreshMessage : ServerMessage<AdminToolRefreshMessage.NetMessage>
	{
		public struct NetMessage : NetworkMessage
		{
			public string JsonData;
			public uint Recipient;
		}

		//This is needed so the message can be discovered in NetworkManagerExtensions
		public NetMessage IgnoreMe;

		public override void Process(NetMessage msg)
		{
			LoadNetworkObject(msg.Recipient);
			var adminPageData = JsonConvert.DeserializeObject<AdminPageRefreshData>(msg.JsonData);

			var pages = UnityEngine.Object.FindObjectsByType<AdminPage>(FindObjectsSortMode.InstanceID);
			foreach (var g in pages)
			{
				g.GetComponent<AdminPage>().OnPageRefresh(adminPageData);
			}
		}

		public static NetMessage Send(GameObject recipient, string adminID, bool ShowIP =  true)
		{
			//Gather the data:
			var pageData = new AdminPageRefreshData();

			//Game Mode Information:
			pageData.availableGameModes = GameManager.Instance.GetAvailableGameModeNames();
			pageData.isSecret = GameManager.Instance.SecretGameMode;
			pageData.currentGameMode = GameManager.Instance.GetGameModeName(true);
			pageData.nextGameMode = GameManager.Instance.NextGameMode;

			//Event Manager
			pageData.randomEventsAllowed = InGameEventsManager.Instance.RandomEventsAllowed;

			//Round Manager
			pageData.nextMap = SubSceneManager.AdminForcedMainStation;
			pageData.nextAwaySite = SubSceneManager.AdminForcedAwaySite;
			pageData.allowLavaLand = SubSceneManager.AdminAllowLavaland;
			pageData.alertLevel = GameManager.Instance.CentComm.CurrentAlertLevel.ToString();

			if (GameManager.Instance.PrimaryEscapeShuttle != null)
			{
				//Centcom
				pageData.blockCall = GameManager.Instance.PrimaryEscapeShuttle.blockCall;
				pageData.blockRecall = GameManager.Instance.PrimaryEscapeShuttle.blockRecall;
			}


			//Player list info:
			pageData.players = GetAllPlayerStates(adminID, false, ShowIP);

			//Server Setting
			pageData.playerLimit = GameManager.Instance.PlayerLimit;
			pageData.maxFrameRate = Application.targetFrameRate;
			pageData.serverPassword = ServerData.ServerConfig.ConnectionPassword;

			var data = JsonConvert.SerializeObject(pageData);

			NetMessage  msg =
				new NetMessage  {Recipient = recipient.GetComponent<NetworkIdentity>().netId, JsonData = data};

			SendTo(recipient, msg);
			return msg;
		}

		public static List<AdminPlayerEntryData> GetAllPlayerStates(string adminID, bool onlineOnly = false, bool showIp = true)
		{
			var playerList = new List<AdminPlayerEntryData>();
			if (string.IsNullOrEmpty(adminID)) return playerList;

			var toSearchThrough = PlayerList.Instance.AllPlayers.ToList();

			if (onlineOnly == false)
			{
				toSearchThrough.AddRange(PlayerList.Instance.loggedOff);
			}

			foreach (var player in toSearchThrough)
			{
				if (player == null) continue;

				var entry = new AdminPlayerEntryData();
				entry.name = player.Name;
				entry.uid = player.AccountId;
				entry.currentJob = player.Job.ToString();
				entry.accountName = player.Username;

				if (showIp)
				{
					entry.ipAddress = player.ConnectionIP;
				}

				if (player.Script != null && player.Script.playerHealth != null)
				{
					entry.isAlive = player.Script.playerHealth.ConsciousState != ConsciousState.DEAD;
				}

				Rank rank = PlayerList.GetRankForAccount(player.AccountId);

				var notePath = Path.Combine(AccessFile.AdminFolder, "Notes", player.AccountId);
				if (AccessFile.Exists(notePath,true ,  FolderType.Logs))
				{
					entry.PlayerNotes = AccessFile.ReadAllLines(notePath, FolderType.Logs, false)[0];
				}
				else
				{
					entry.PlayerNotes = "";
				}

				entry.isAntag = PlayerList.Instance.AntagPlayers.Contains(player);
				entry.hasAChat = PlayerList.HasTAGServer(TAG.ADMIN_CHAT, player.AccountId);
				entry.roleSmall = rank?.Abbreviation;
				entry.roleColour = rank?.Color;

				entry.hasMentorRole = rank?.Name == "mentor";
				entry.isOnline = player.Connection.observing.Count > 0;
				entry.isOOCMuted = player.IsOOCMuted;
				if (AdminSetWatchlist.Watchlist.ContainsKey(player.AccountId))
				{
					entry.OnWatchlist = AdminSetWatchlist.Watchlist[player.AccountId];
				}

				if (AdminJail.AdminJailLocation != null && AdminJail.AdminJailLocation.JailedLocations.ContainsKey(player.AccountId))
				{
					entry.InJail = true;
				}
				else
				{
					entry.InJail = false;
				}

				if (player?.Script != null)
				{
					if (player.Script.gameObject != null) entry.playerObject = player.Script.gameObject.NetId();
				}

				playerList.Add(entry);
			}

			return playerList.OrderBy(p => p.name).ThenBy(p => p.isOnline).ToList();
		}
	}
}
