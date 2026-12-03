using System;
using Cysharp.Threading.Tasks;
using Logs;
using TMPro;
using UnityEngine;
using UnityEngine.UI;
using US13.Core.Chat;
using US13.Core.Networking.AsyncMessageQueue;
using US13.Managers;
using US13.Managers.SubSceneManager;
using US13.Messages.Client.Admin;
using US13.Player;
using US13.UI.Systems.IngameMenu;
using Util.Independent.FluentRichText;

namespace US13.UI.Systems.PreRound
{
	/// <summary>
	/// The standard join logic/painting of SS13 gamemodes.
	/// It only displays a button to ready up for a round, and open the character editor.
	/// </summary>
	[Serializable]
	public class StandardSS13GamemodeJoinStrucutre : IJoinUIStructure
	{
		[NonSerialized] private GUI_PreRoundWindow window;
		[NonSerialized] private Toggle joinButton;
		[NonSerialized] private Button characterButton;
		[NonSerialized] private Button adminStartButton;
		private PreRoundButtonsScreen ButtonsArea => window.ButtonsArea;
		private PreRoundCountdownDisplay CountdownArea => window.CountdownArea;


		public void Populate(GUI_PreRoundWindow win)
		{
			window = win;
			AddStartNowButtonForAdmins();
			joinButton = ButtonsArea.CreateInteractableToggle(GameManager.Instance.CurrentRoundState == RoundState.PreRound ? "Ready Up!" : "Join Round", OnJoinButton);
			characterButton = ButtonsArea.CreateInteractableButton("Character", win.OnCharacterButton);
			CountdownArea.OnFinishedCountingDown.AddListener(ChangeJoinButtonForRoundStarted);
			GameManager.Instance.OnCurrentRoundStateChange += ChangeJoinButtonForRoundStarted;
		}

		private async UniTask AskServerDirectlyForRoundState()
		{
			var status = await RpcMessageQueue.Instance.Queue(RequestHandlerConstants.REQUEST_ROUND_STATUS);
			if (joinButton == null) return;
			Loggy.Info($"Status: {status.Status}\n data: {status.ValueFromJson}");
			if (status.Status == MessageStatus.Success)
			{
				var state = status.DeserializeFromText<RoundState>();
				GameManager.Instance.CurrentRoundState = state;
				Refresh();
				AddStartNowButtonForAdmins();
			}
		}

		private void ChangeJoinButtonForRoundStarted()
		{
			var buttonTxt = joinButton.GetComponentInChildren<TMP_Text>();
			if (buttonTxt == null)
			{
				Loggy.Error($"Uhoh! Missing text component on the join button!!!");
				joinButton.interactable = true;
				return;
			}
			joinButton.interactable = false;
			buttonTxt.text = GameManager.Instance.CurrentRoundState == RoundState.PreRound ? "Ready Up!" : "Join Round";
			joinButton.interactable = true;
			Refresh();
			AddStartNowButtonForAdmins();
		}

		private void AddStartNowButtonForAdmins()
		{
			if (adminStartButton != null)
			{
				adminStartButton.gameObject.SetActive(true);
				return;
			}
			if (PlayerList.HasTAGClient(TAG.MANAGE_ROUND_START))
			{
				adminStartButton = ButtonsArea.CreateInteractableButton("[A] Start Now".Color(Color.yellow), window.StartNowButton);
			}
		}

		/// <summary>
		/// Show the job select screen
		/// </summary>
		public void OnJoinButton(bool isOn)
		{
			AddStartNowButtonForAdmins();
			_ = DefaultJoinAndReadyProcess(isOn);
		}

		private async UniTask DefaultJoinAndReadyProcess(bool isOn)
		{
			var joinButtonText = joinButton.GetComponentInChildren<TMP_Text>();
			joinButtonText.text = "Loading..";
			await AskServerDirectlyForRoundState();
			if (joinButton == null || characterButton == null) return;
			if (HasCharacters() == false) return;
			//if (NoJobWarn() == false) return;
			if (GameManager.Instance.CurrentRoundState == RoundState.PreRound)
			{
				characterButton.interactable = !isOn;
				joinButtonText.text = (!isOn) ? "Ready" : "Unready";
				PlayerManager.LocalViewerScript?.SetReady(isOn);
				if (isOn) InformWhichCharacterIsBeingUsed();
			}
			else
			{
				if (SubSceneManager.Instance.clientIsLoadingSubscene)
				{
					ModalPanelManager.Instance.Inform("The game is still loading, please wait few more seconds.");
				}
				UIManager.Display.SetScreenForJobSelect();
				InformWhichCharacterIsBeingUsed();
			}
		}

		private void InformWhichCharacterIsBeingUsed()
		{
			Chat.AddExamineMsgToClient("You will be joining in as: " + $"{PlayerManager.CharacterManager.ActiveCharacter.Name}.".Color(Color.greenYellow));
		}

		/// <summary>
		/// Warns the player when they have no job selected and default their job preference
		/// </summary>
		/// <param name="noJob"></param>
		private bool NoJobWarn()
		{
			bool hasPreferences = PlayerManager.ActiveCharacter.JobPreferences.Count != 0;
			if (hasPreferences)
			{
				return true;
			}
			ModalPanelManager.Instance.Inform("No job preferences found. Please select some in your character sheet.");
			return false;
		}

		private bool HasCharacters()
		{
			bool hasCharacters = PlayerManager.CharacterManager.ActiveCharacter != null && PlayerManager.CharacterManager.ActiveCharacter.WasRandomlyGenerated == false;
			if (hasCharacters)
			{
				return true;
			}
			window.characterCustomization.SetActive(true);
			Chat.AddExamineMsgToClient("No active character sheet detected".Color(Color.red));
			ModalPanelManager.Instance.Inform("No character sheet detected. Please create or choose one.");
			return false;
		}

		public void Refresh()
		{
			switch (GameManager.Instance.CurrentRoundState)
			{
				case RoundState.PreRound:
					ButtonsArea.SetTitle("Waiting for new round..");
					break;
				case RoundState.Started:
					ButtonsArea.SetTitle("Welcome to UnityStation.");
					break;
				case RoundState.Ended:
				case RoundState.Restarting:
					ButtonsArea.SetTitle("Shift has ended!");
					break;
				case RoundState.None:
				default:
					ButtonsArea.SetTitle("Welcome to UnityStation!");
					break;
			}
		}

		public void Cleanup()
		{
			CountdownArea.OnFinishedCountingDown.RemoveListener(ChangeJoinButtonForRoundStarted);
			GameManager.Instance.OnCurrentRoundStateChange -= ChangeJoinButtonForRoundStarted;
			joinButton = null;
			characterButton = null;
			adminStartButton = null;
		}
	}
}
