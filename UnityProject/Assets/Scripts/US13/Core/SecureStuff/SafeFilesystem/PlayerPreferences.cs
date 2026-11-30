using System;
using System.IO;
using Logs;
using Newtonsoft.Json;
using Newtonsoft.Json.Linq;
using UnityEngine;

namespace SecureStuff
{
	/// <summary>
	/// Runtime preferences stored in persistentDataPath/ForkName/Config/ForkName-settings.json through AccessFile.
	/// Values are cached until Save or application quit; keys and defaults follow Unity's preference API.
	/// TODO: UPDATE THIS TO USE SYSTEM.TEXT.JSON WHEN WE UPDATE TO UNITY 7. NEWTONSOFT JSON IS NOT SECURE.
	/// </summary>
	public static class PlayerPreferences
	{
		private static JObject values;
		private static bool dirty;

		private static JObject Values
		{
			get
			{
				if (values != null) return values;
				try
				{
					string fileName = FileName;
					string json = AccessFile.Exists(fileName, folderType: FolderType.Config, userPersistent: true)
						? AccessFile.Load(fileName, FolderType.Config, true)
						: null;
					values = string.IsNullOrWhiteSpace(json)
						? new JObject()
						: JsonConvert.DeserializeObject<JObject>(json, new JsonSerializerSettings
						{
							DateParseHandling = DateParseHandling.None
						}) ?? new JObject();
				}
				catch (Exception exception) when
					(exception is IOException || exception is UnauthorizedAccessException ||
					 exception is JsonException || exception is ArgumentException)
				{
					Loggy.Error($"Unable to load player preferences: {exception}");
					values = new JObject();
				}

				return values;
			}
		}

		private static string FileName
		{
			get
			{
				string forkName = AccessFile.ForkName;
				if (string.IsNullOrWhiteSpace(forkName) || forkName == "." || forkName == ".." ||
				    forkName.IndexOfAny(Path.GetInvalidFileNameChars()) >= 0 ||
				    forkName.Contains("/") || forkName.Contains("\\"))
					throw new ArgumentException("The fork name must be a valid file name.");

				return forkName + "-settings.json";
			}
		}

		[RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
		private static void Initialize()
		{
			values = null;
			dirty = false;
			Application.quitting -= Save;
			Application.quitting += Save;
		}

		public static bool HasKey(string key)
		{
			return Values.Property(key) != null;
		}

		public static int GetInt(string key, int defaultValue = 0)
		{
			JToken value = Values[key];
			if (value?.Type != JTokenType.Integer) return defaultValue;

			return int.TryParse(value.ToString(), out int result) ? result : defaultValue;
		}

		public static float GetFloat(string key, float defaultValue = 0f)
		{
			JToken value = Values[key];
			return value?.Type == JTokenType.Float || value?.Type == JTokenType.Integer
				? value.Value<float>()
				: defaultValue;
		}

		public static string GetString(string key, string defaultValue = "")
		{
			JToken value = Values[key];
			return value?.Type == JTokenType.String ? value.Value<string>() : defaultValue;
		}

		public static void SetInt(string key, int value)
		{
			SetValue(key, new JValue(value));
		}

		public static void SetFloat(string key, float value)
		{
			SetValue(key, new JValue(value));
		}

		public static void SetString(string key, string value)
		{
			SetValue(key, new JValue(value ?? ""));
		}

		private static void SetValue(string key, JValue value)
		{
			if (JToken.DeepEquals(Values[key], value)) return;

			Values[key] = value;
			dirty = true;
		}

		public static void DeleteKey(string key)
		{
			if (Values.Remove(key)) dirty = true;
		}

		public static void DeleteAll()
		{
			Values.RemoveAll();
			dirty = true;
		}

		public static void Save()
		{
			if (dirty == false) return;
			try
			{
				AccessFile.Save(FileName, Values.ToString(Formatting.Indented), FolderType.Config, true);
				dirty = false;
			}
			catch (Exception exception) when (exception is IOException or UnauthorizedAccessException or ArgumentException)
			{
				Loggy.Error($"Unable to save player preferences: {exception}");
			}
		}
	}
}