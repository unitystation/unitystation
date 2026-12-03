using Cysharp.Threading.Tasks;
using System;
using System.Collections.Generic;
using Logs;
using UnityEngine;
using UnityEngine.Serialization;
using US13.Systems.GameModes;
using US13.Systems.Occupations;
using US13.UI.Systems.PreRound;

namespace US13.Managers
{
	/// <summary>
	/// Represents what state the round is in: PreRound, Started or Ended
	/// </summary>
	public enum RoundState
	{
		None,
		PreRound,
		Started,
		Ended,
		Restarting,
	}

	/// <summary>
	/// Game mode related part of GameManager
	/// </summary>
	public partial class GameManager
	{
		[FormerlySerializedAs("GameModeData")]
		[Header("Game Mode Fields")]
		/// <summary>
		/// Holds all gamemodes
		/// </summary>
		[SerializeField]
		private GameModeData InstanceGameModeData = null;

		/// <summary>
		/// Is the current game mode being kept secret?
		/// </summary>
		public bool SecretGameMode = true;

		/// <summary>
		/// Array of jobs from a randomized department. Used for Rebels gamemode (ex Cargonia)
		/// </summary>
		public List<JobType> Rebels;

		/// <summary>
		/// The state of the current round
		/// </summary>
		public RoundState CurrentRoundState
		{
			get => currentRoundState;
			set
			{
				currentRoundState = value;
				Loggy.Info().Format("CurrentRoundState is now {0}!", Category.Round, value);
				OnCurrentRoundStateChange?.Invoke();
			}
		}

		private RoundState currentRoundState;

		public event Action OnCurrentRoundStateChange;

		/// <summary>
		/// The current game mode
		/// </summary>
		public GameMode GameMode { get; set; }

		private string JoinUIStructureToJson()
		{
			return JsonUtility.ToJson(new JoinUIStructureData
			{
				Structure = GameMode != null ? GameMode.JoinUIStructure : new StandardSS13GamemodeJoinStrucutre()
			});
		}

		/// <summary>
		/// Sets the current gamemode using a string to find the gamemode name
		/// </summary>
		private void SetGameMode(string gmName)
		{
			if (ForceExtendedGameMode)
			{
				SetGameMode(InstanceGameModeData.ExtendedReference);
				return;
			}
			GameMode selectedGm = InstanceGameModeData.GetGameMode(gmName, AllowExtendedGameMode);
			SetGameMode(selectedGm);
		}

		public List<string> GetAvailableGameModeNames()
		{
			return InstanceGameModeData.GetAvailableGameModeNames(AllowExtendedGameMode);
		}

		/// <summary>
		/// Sets the current gamemode
		/// </summary>
		public void SetGameMode(GameMode gm, bool copy = false)
		{
			var target = gm;
			if (copy)
			{
				target = Instantiate(gm);
			}
			Loggy.Info($"Set game mode to: {gm.Name}", Category.GameMode);
			GameMode = target;
		}

		/// <summary>
		/// Shuffles a list of game modes then iterate through by round ( If not possible skips)
		/// </summary>
		private void PickFromCarouselGameMode()
		{
			GameMode randomGm = InstanceGameModeData.PickFromCarouselGameMode(AllowExtendedGameMode);
			SetGameMode(randomGm);
		}

		private void PickFromAppleShuffleGameMode()
		{
			GameMode randomGm = InstanceGameModeData.PickFromAppleShuffleGameMode(AllowExtendedGameMode);
			SetGameMode(randomGm);
		}

		/// <summary>
		/// Sets a random gamemode which is currently possible
		/// </summary>
		private void SetRandomGameMode()
		{
			GameMode randomGm = InstanceGameModeData.ChooseGameMode(AllowExtendedGameMode);
			SetGameMode(randomGm);
		}

		/// <summary>
		/// Gets the current game mode name. Will return Secret if it is being hidden.
		/// Override secret is for getting game mode name on the server
		/// </summary>
		public string GetGameModeName(bool overrideSecret = false)
		{
			if (SecretGameMode && overrideSecret == false)
			{
				return "Secret";
			}

			if (GameMode == null)
			{
				return "null";
			}

			return GameMode.Name;
		}

		/// <summary>
		/// Waits before starting the game mode (to stop players being spawned in before everything has initialised)
		/// </summary>
		private async UniTask WaitToStartGameMode()
		{
			await UniTask.NextFrame();

			foreach (var job in GameMode.PossibleAntags)
			{
				if (job.AntagOccupation == null) continue;

				// We wait an extra frame after loading each additional scene so that MatrixInfo is ready for player spawning.
				// If MatrixInfo is not ready, players that spawn in the additional scenes (wizard ship, syndicate base)
				// will spawn on the wrong matrix and so will exhibit space exposure symptoms.

				if (job.AntagOccupation.JobType == JobType.SYNDICATE)
				{
					await SubSceneManager.SubSceneManager.Instance.LoadSyndicate();
					await UniTask.NextFrame();
					break;
				}

				if (job.AntagOccupation.JobType == JobType.WIZARD)
				{
					await SubSceneManager.SubSceneManager.Instance.LoadWizard();
					await UniTask.NextFrame();
					break;
				}
			}

			GameMode.StartRound();
		}
	}
}