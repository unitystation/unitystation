using System;
using System.Collections.Generic;

namespace US13.Managers
{
	public sealed class GameConfigKey<T>
	{
		public string Name { get; }

		public GameConfigKey(string name)
		{
			Name = name;
		}
	}

	/// <summary>
	/// Built-in keys and their defaults. JSON can supply additional settings without registration.
	/// </summary>
	public static class GameConfigKeys
	{
		private static readonly Dictionary<string, (Type Type, object Default)> definitions = new(StringComparer.OrdinalIgnoreCase);
		public static IReadOnlyDictionary<string, (Type Type, object Default)> Definitions => definitions;

		public static GameConfigKey<T> Define<T>(string name, T defaultValue = default)
		{
			definitions.Add(name, (typeof(T), defaultValue));
			return new GameConfigKey<T>(name);
		}

		public static readonly GameConfigKey<bool> RandomEventsAllowed    = Define(nameof(RandomEventsAllowed), true);
		public static readonly GameConfigKey<bool> SpawnLavaLand          = Define(nameof(SpawnLavaLand), true);
		public static readonly GameConfigKey<int>  MinPlayersForCountdown = Define(nameof(MinPlayersForCountdown), 1);

		public static readonly GameConfigKey<int> MinReadyPlayersForCountdown = Define(nameof(MinReadyPlayersForCountdown), 1);

		public static readonly GameConfigKey<float>  PreRoundTime          = Define<float>(nameof(PreRoundTime));
		public static readonly GameConfigKey<float>  RoundEndTime          = Define<float>(nameof(RoundEndTime));
		public static readonly GameConfigKey<int>    RoundsPerMap          = Define<int>(nameof(RoundsPerMap));
		public static readonly GameConfigKey<string> InitialGameMode       = Define<string>(nameof(InitialGameMode));
		public static readonly GameConfigKey<bool>   AllowExtendedGameMode = Define<bool>(nameof(AllowExtendedGameMode));
		public static readonly GameConfigKey<bool>   ForceExtendedGameMode = Define<bool>(nameof(ForceExtendedGameMode));
		public static readonly GameConfigKey<bool>   RespawnAllowed        = Define<bool>(nameof(RespawnAllowed));
		public static readonly GameConfigKey<int>    ShuttleDepartTime     = Define<int>(nameof(ShuttleDepartTime));
		public static readonly GameConfigKey<bool>   GibbingAllowed        = Define(nameof(GibbingAllowed), true);
		public static readonly GameConfigKey<bool>   ShuttleGibbingAllowed = Define(nameof(ShuttleGibbingAllowed), true);

		public static readonly GameConfigKey<bool> PowerGeneratorFluctuationAllowed = Define(nameof(PowerGeneratorFluctuationAllowed), true);

		public static readonly GameConfigKey<bool> AdminOnlyHtml = Define(nameof(AdminOnlyHtml), true);

		public static readonly GameConfigKey<int> MalfAIRecieveTheirIntendedObjectiveChance = Define<int>(nameof(MalfAIRecieveTheirIntendedObjectiveChance));

		public static readonly GameConfigKey<int> CharacterNameLimit = Define(nameof(CharacterNameLimit), 35);

		public static readonly GameConfigKey<bool> ServerShutsDownOnRoundEnd = Define<bool>(nameof(ServerShutsDownOnRoundEnd));

		public static readonly GameConfigKey<int> PlayerLimit = Define(nameof(PlayerLimit), 100);
		public static readonly GameConfigKey<int> LowPopLimit = Define(nameof(LowPopLimit), 25);

		public static readonly GameConfigKey<int> LowPopCheckTimeAfterRoundStart = Define(nameof(LowPopCheckTimeAfterRoundStart), 300);

		public static readonly GameConfigKey<int> RebootOnAverageFPSOrLower = Define(nameof(RebootOnAverageFPSOrLower), 35);

		public static readonly GameConfigKey<string> AccountAPIHost = Define<string>(nameof(AccountAPIHost));

		public static readonly GameConfigKey<float> ExplosionStepTimeInSeconds = Define(nameof(ExplosionStepTimeInSeconds), 0.14f);

		public static readonly GameConfigKey<bool> AllowShuttleAutopilotFreeMovementFallback = Define(nameof(AllowShuttleAutopilotFreeMovementFallback), true);

		public static readonly GameConfigKey<float> MinimumThrustStrengthToKnockdownPlayers = Define(nameof(MinimumThrustStrengthToKnockdownPlayers), 0.85f);

		public static readonly GameConfigKey<float> MaximumKnockDownTimeFromThrusters = Define(nameof(MaximumKnockDownTimeFromThrusters), 2.5f);

		public static readonly GameConfigKey<float> ThrusterKnockdownImmunityCooldown = Define(nameof(ThrusterKnockdownImmunityCooldown), 5f);

		public static readonly GameConfigKey<bool> EnableReactionsGuide = Define(nameof(EnableReactionsGuide), true);

		public static readonly GameConfigKey<float> ObjectBouncynessMultiplier = Define(nameof(ObjectBouncynessMultiplier), 1f);

		public static readonly GameConfigKey<float> FrictionMultiplier = Define(nameof(FrictionMultiplier), 1f);

		public static readonly GameConfigKey<float> SlideFrictionMultiplier = Define(nameof(SlideFrictionMultiplier), 1f);

		public static readonly GameConfigKey<float> MaximumTimeSpentFlying = Define(nameof(MaximumTimeSpentFlying), 90f);

		// Null keeps 100 logs. -1 disables deletion.
		public static readonly GameConfigKey<int?> NumberOfLogsToStore = Define<int?>(nameof(NumberOfLogsToStore));
	}
}