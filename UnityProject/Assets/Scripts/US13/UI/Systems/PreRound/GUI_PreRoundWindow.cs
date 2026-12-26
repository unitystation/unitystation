using System;
using System.Collections.Generic;
using Cysharp.Threading.Tasks;
using Logs;
using Shared.Managers;
using UnityEngine;
using US13.Core.Addressables;
using US13.Core.Camera;
using US13.Core.Networking.AsyncMessageQueue;
using US13.Managers;
using US13.Managers.NetworkManagement;
using US13.Managers.SubSceneManager;
using US13.Managers.UpdateManager;
using US13.Messages.Client.Admin;
using US13.Messages.Client.Lobby;
using US13.Player;
using US13.UI.Systems.Character;
using Util;

namespace US13.UI.Systems.PreRound
{
	public class GUI_PreRoundWindow : SingletonManager<GUI_PreRoundWindow>
	{
		public PreRoundLoadingWait LoadingWait = null;
		public Transform ActiveContentArea = null;
		public PreRoundLoadingArea LoadingArea = null;
		public PreRoundButtonsScreen ButtonsArea = null;
		public PreRoundCountdownDisplay CountdownArea = null;

		public GameObject characterCustomization = null;

		public Action<string, string, float> OnClientLoadUpdateStatus;

		public GameObject adminPanel = null;

		private IJoinUIStructure activeJoinUIStructure;
		private bool worldRenderingSuspended;

		private void OnEnable()
		{
			UpdateManager.Add(CallbackType.UPDATE, UpdateMe);
			SetInfoScreenOn();
			CountdownArea.OnFinishedCountingDown.AddListener(ButtonsArea.RefreshGameModeText);
			CountdownArea.OnFinishedCountingDown.AddListener(CheckForRoundStatusForTitle);

			OnClientLoadUpdateStatus += UpdateLoadingStatus;

			//Do not render the player follow camera and lighting cameras when in pre-game menu to reduce unneeded draw calls
			if (Camera2DFollow.followControl != null)
			{
				Camera2DFollow.followControl.SuspendRendering();
				worldRenderingSuspended = true;
			}

			_ = DelayedCheck();
		}

		private async UniTask DelayedCheck()
		{
			SwitchToLoadingPage();
			ButtonsArea.SetTitle("Loading..");
			// This might seem like an unnecessary delay, but it's actually required because the game likes to hang while loading; which delays the receiving of specific info from net messages
			// that update the state of the round to players.
			await UniTask.WaitForSeconds(2f);
			LoadingArea?.UpdateLoadingBar("Awaiting Client..", "Awaiting Client to finish loading scenes", 0.01f);
			await UniTask.WaitUntil(IsClientDoneLoadingScenes);
			LoadingArea?.UpdateLoadingBar("Awaiting Server..", "Preparing Player", 0.85f);
			await UniTask.WaitUntil(IsServerDonePreparingThePlayer);
			if (this == null || isActiveAndEnabled == false) return;
			LoadingArea?.UpdateLoadingBar("Awaiting Server..", "Finished Preparing Player", 2f);
			HideLoadingArea();
			ButtonsArea.RefreshGameModeText();
			CheckForRoundStatusForTitle(); // maybe find a way to make this reactive with networked events?
			await PopulateGameModeUI();
			if (this == null || isActiveAndEnabled == false) return;
			SwitchToMainPage();
		}

		private void OnDisable()
		{
			UpdateManager.Remove(CallbackType.UPDATE, UpdateMe);
			CountdownArea.OnFinishedCountingDown.RemoveListener(ButtonsArea.RefreshGameModeText);
			CountdownArea.OnFinishedCountingDown.RemoveListener(CheckForRoundStatusForTitle);
			activeJoinUIStructure?.Cleanup();
			activeJoinUIStructure = null;
			OnClientLoadUpdateStatus -= UpdateLoadingStatus;

			//Restore player follow camera and lighting when round starts
			if (worldRenderingSuspended)
			{
				Camera2DFollow.followControl?.ResumeRendering();
				worldRenderingSuspended = false;
			}
		}

		private void UpdateMe()
		{
			if (Input.GetKeyDown(KeyCode.F7))
			{
				TryShowAdminPanel();
			}

			CheckForRoundStatusForTitle();
		}

		private void TryShowAdminPanel()
		{
			if (PlayerList.HasTAGClient(TAG.MANAGE_ROUND_START))
			{
				adminPanel.SetActive(true);
			}
		}

		private bool IsClientDoneLoadingScenes()
		{
			if (CustomNetworkManager.IsServer == false)
			{
				return SubSceneManager.Instance.ClientIsFullyDoneLoadingOnSubsceneManager &&
					!SubSceneManager.Instance.SubSceneManagerNetworked.LoadingProgress.Active;
			}
			return SubSceneManager.Instance.clientIsLoadingSubscene == false;
		}

		private bool IsLoadingAreaNoLongerActive()
		{
			return LoadingArea.gameObject.activeSelf == false;
		}

		private bool IsServerDonePreparingThePlayer()
		{
			return PlayerManager.LocalViewerScript?.ServerDoneLoading == true;
		}

		private async UniTask WaitForInitialisation()
		{
			var cancellationToken = this.GetCancellationTokenOnDestroy();
			var maxWaitTime = 0;
			await UniTask.NextFrame(cancellationToken: cancellationToken);

			if (GameManager.Instance.QuickJoinLoad)
			{
				while (SubsystemMatrixQueueInit.InitializedAll == false || maxWaitTime < 150)
				{
					await UniTask.Delay(TimeSpan.FromSeconds(0.55f), cancellationToken: cancellationToken);
					maxWaitTime++;
				}
				StartNowButton();
			}
		}

		public void HideLoadingArea()
		{
			LoadingArea.SetActive(false);
		}

		public void PopulateLobbyScreenWithButtons(string gamemodeTitle, List<Tuple<string, System.Action>> buttonActions)
		{
			ButtonsArea.SetTitle(gamemodeTitle);
			foreach (var ba in buttonActions)
			{
				ButtonsArea.CreateInteractableButton(ba.Item1, ba.Item2);
			}
			WaitForInitialisation().Forget(e => Loggy.Error(e.ToString()));
		}

		public void StartNowButton()
		{
			AdminCommandsManager.Instance.CmdStartRound();
			CheckForRoundStatusForTitle();
		}

		public void OnCharacterButton()
		{
			_ = SoundManager.Play(CommonSounds.Instance.Click01);
			if (characterCustomization == null)
			{
				characterCustomization = FindAnyObjectByType<CharacterSettings>().gameObject;
			}
			characterCustomization.SetActive(true);
		}

		public async UniTask PopulateGameModeUI()
		{
			var response = await RpcMessageQueue.Instance.Queue(RequestHandlerConstants.REQUEST_JOIN_UI_STRUCTURE);
			if (this == null || isActiveAndEnabled == false)
			{
				Loggy.Error("Unable to populate gamemode UI because it doesn't exist.");
				return;
			}

			IJoinUIStructure structure = null;
			if (response.Status == MessageStatus.Success)
			{
				structure = JsonUtility.FromJson<JoinUIStructureData>(response.ValueFromJson)?.Structure;
			}
			else
			{
				Loggy.Error($"Failed to request join UI structure: {response.ValueFromJson}");
			}
			activeJoinUIStructure?.Cleanup();
			ButtonsArea.ClearAllButtons();
			// Deserialize a fresh instance so runtime UI state never lives on the gamemode asset.
			activeJoinUIStructure = structure ?? new StandardSS13GamemodeJoinStrucutre();
			activeJoinUIStructure.Populate(this);
			activeJoinUIStructure.Refresh();
		}

		private void SetInfoScreenOn()
		{
			InfoPanelMessageClient.Send();
		}

		private void CheckForRoundStatusForTitle()
		{
			activeJoinUIStructure?.Refresh();
		}
		public void SwitchToLoadingPage()
		{
			ActiveContentArea.gameObject.SetActive(false);
			LoadingWait.gameObject.SetActive(true);
		}

		public void SwitchToMainPage()
		{
			ActiveContentArea.gameObject.SetActive(true);
			LoadingWait.gameObject.SetActive(false);
		}

		public void UpdateLoadingStatus(string title, string txt, float amount)
		{
			LoadingArea?.UpdateLoadingBar(title, txt, amount);
		}
	}
}
