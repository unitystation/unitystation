using System;
using System.Collections;
using Logs;
using UnityEngine;
using US13.Core.Addressables;
using US13.Core.Chat;
using US13.Objects;
using US13.Shuttles;
using US13.Strings;

namespace US13.Managers
{
	/// <summary>
	/// Escape-related part of GameManager
	/// </summary>
	public partial class GameManager
	{
		public EscapeShuttle PrimaryEscapeShuttle => primaryEscapeShuttle;
		[SerializeField]
		private EscapeShuttle primaryEscapeShuttle;

		private Coroutine departCoroutine;
		private bool shuttleSent;

		public bool ShuttleSent => shuttleSent;

		public int GiveUpTime { get; private set; } = 200;

		private bool beenToStation;

		public void SetEscapeShuttle(EscapeShuttle EscapeShuttle)
		{
			primaryEscapeShuttle = EscapeShuttle;
		}

		/// <summary>
		/// Called after MatrixManager is initialized
		/// </summary>
		private void InitEscapeStuff()
		{
			shuttleSent = false;
			beenToStation = false;

			// Primary escape shuttle lookup
			if (PrimaryEscapeShuttle == null)
			{
				var shuttles = FindObjectsByType<EscapeShuttle>(FindObjectsSortMode.InstanceID);
				if (shuttles.Length < 1)
				{
					Loggy.Warning("Primary escape shuttle is missing from GameManager!", Category.Round);
					return;
				}
				Loggy.Warning("Primary escape shuttle is missing from GameManager, but one was found on scene", Category.Round);
				primaryEscapeShuttle = shuttles[0];
			}

			// later, maybe: keep a list of all computers and call the shuttle automatically with a 25 min timer if they are deleted

			if (primaryEscapeShuttle.MatrixInfo == null)
			{
				Loggy.Error("Primary escape shuttle has no associated matrix!", Category.Round);
				return;
			}

			// Starting up at Centcom coordinates
			if (Instance.QuickLoad)
			{
				if (primaryEscapeShuttle.MatrixInfo == null) return;
				if (primaryEscapeShuttle.MatrixInfo.IsMovable == false) return;
			}



		}

		public void OnShuttleUpdate(EscapeShuttleStatus status)
		{
			if (status == EscapeShuttleStatus.DockedCentcom && beenToStation)
			{
				Loggy.Info("Shuttle arrived at Centcom", Category.Round);
				Chat.AddSystemMsgToChat(string.Format(ChatTemplates.PriorityAnnouncement, $"<color=white>Escape shuttle has docked at Centcomm! Round will restart in {TimeSpan.FromSeconds(RoundEndTime).Minutes} minute.</color>"), MatrixManager.MatrixManager.MainStationMatrix);
				if (PrimaryEscapeShuttle == null)
				{
					//Panic
					//?? Presumably it's a scenario where it's still living across around so it should be a new round by now hopefully this is ok
					Loggy.Error(
						"Was thinking about panic round ending but could have caused a bug with double round ends so no round end then for now if this is wrong update the code ");
					//EndRound(GameManager.RoundID);
				}
				else
				{
					EndRound(PrimaryEscapeShuttle.loadedOnRoundID);
				}

				beenToStation = false;
			}

			if (status == EscapeShuttleStatus.DockedStation && !primaryEscapeShuttle.hostileEnvironment)
			{
				beenToStation = true;
				_ = SoundManager.PlayNetworked(CommonSounds.Instance.ShuttleDocked);
				Chat.AddSystemMsgToChat(string.Format(ChatTemplates.PriorityAnnouncement, $"<color=white>Escape shuttle has arrived! Crew has {TimeSpan.FromSeconds(ShuttleDepartTime).Minutes} minutes to get on it.</color>"), MatrixManager.MatrixManager.MainStationMatrix, LanguageManager.Common);
				// should be changed to manual send later
				departCoroutine = StartCoroutine( SendEscapeShuttle( ShuttleDepartTime ) );
			}
			else if (status == EscapeShuttleStatus.DockedStation && primaryEscapeShuttle.hostileEnvironment)
			{
				beenToStation = true;
				_ = SoundManager.PlayNetworked(CommonSounds.Instance.ShuttleDocked);
				Chat.AddSystemMsgToChat(string.Format(ChatTemplates.PriorityAnnouncement, $"<color=white>Escape shuttle has arrived! The shuttle <color=#FF151F>cannot</color> leave the station due to the hostile environment!</color>"), MatrixManager.MatrixManager.MainStationMatrix, LanguageManager.Common);
			}
		}



		public void ForceSendEscapeShuttleFromStation(int departTime)
		{
			if (shuttleSent || PrimaryEscapeShuttle.Status != EscapeShuttleStatus.DockedStation) return;

			if (departCoroutine != null)
			{
				StopCoroutine(departCoroutine);
			}

			departCoroutine = StartCoroutine( SendEscapeShuttle(departTime));
		}

		private void TrackETA(int eta)
		{

		}

		private IEnumerator SendEscapeShuttle(int seconds)
		{
			int RoundID = GameManager.RoundID;
			if (CurrentRoundState != RoundState.Started)
			{
				yield break;
			}

			// departure countdown
			for (int i = seconds; i >= 0; i--)
			{
				CentComm.UpdateStatusDisplay( StatusDisplayChannel.EscapeShuttle, StatusDisplay.FormatTime(i, "Depart\nETA: ") );
				yield return WaitFor.Seconds(1);
			}

			shuttleSent = true;
			PrimaryEscapeShuttle.SendShuttle();

			// centcom round end countdown
			int timeToCentcom = ShuttleDepartTime * 2 - 2;
			for (int i = timeToCentcom - 1; i >= 0; i--)
			{
				CentComm.UpdateStatusDisplay( StatusDisplayChannel.EscapeShuttle, StatusDisplay.FormatTime(i, "CENTCOM\nETA: ") );
				yield return WaitFor.Seconds(1);
			}
			CentComm.UpdateStatusDisplay( StatusDisplayChannel.EscapeShuttle, string.Empty);

			GiveUpTime = 200;
			while (GiveUpTime > 0)
			{
				GiveUpTime--;
				yield return WaitFor.Seconds(1);
			}

			Loggy.Error("[GameManager.Escape/SendEscapeShuttle()] -  OH SHITTTT Shuttle got stuck on the Way to Centralcommand AAAAAAAAAAAAAAAAAAAAAAAAAAAA emergency end round");
			EndRound(RoundID);
		}

		private IEnumerator WaitToInitEscape()
		{
			while (MatrixManager.MatrixManager.IsInitialized == false)
			{
				yield return WaitFor.EndOfFrame;
			}

			InitEscapeStuff();
		}
	}
}
