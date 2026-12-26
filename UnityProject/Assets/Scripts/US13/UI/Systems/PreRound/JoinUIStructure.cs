namespace US13.UI.Systems.PreRound
{
	[System.Serializable]
	public class JoinUIStructureData
	{
		[UnityEngine.SerializeReference] public IJoinUIStructure Structure;
	}

	/// <summary>
	/// Used to declare what happens on the lobby screen when a game-mode is selected.
	/// Allows for different join structures and UI to be displayed without modifying the vanilla/standard SS13 join logic
	/// that is heavily used by upstream, as forks and other alternative game-modes can instead use their own custom IJoinUIStructure
	/// to paint different join processes on the pre-round lobby screen without worrying about conflicts or spegatti code.
	/// </summary>
	public interface IJoinUIStructure
	{
		void Populate(GUI_PreRoundWindow win);
		void Refresh();
		void Cleanup();
	}
}
