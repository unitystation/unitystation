using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using Newtonsoft.Json;
using Newtonsoft.Json.Linq;

namespace US13.Managers
{
	public sealed class GameConfig
	{
		private readonly Dictionary<string, object> values = new(StringComparer.OrdinalIgnoreCase);
		public  List<string> RegisteredKeys => values.Keys.ToList();

		public GameConfig()
		{
			foreach (var entry in GameConfigKeys.Definitions)
			{
				values.Add(entry.Key, entry.Value.Default);
			}
		}

		public static GameConfig FromJson(string json)
		{
			var root = JsonConvert.DeserializeObject<JObject>(json, new JsonSerializerSettings { DateParseHandling = DateParseHandling.None });
			if (root == null)
			{
				throw new JsonSerializationException("Expected a game config object.");
			}

			var config = new GameConfig();
			config.LoadCategory(root);
			return config;
		}

		// Categories are organizational. Leaf names share a single namespace, last value wins.
		private void LoadCategory(JObject category)
		{
			foreach (var property in category.Properties())
			{
				if (property.Value is JObject nested)
				{
					LoadCategory(nested);
					continue;
				}

				object value = property.Value is JValue scalar ? scalar.Value : property.Value;
				if (GameConfigKeys.Definitions.TryGetValue(property.Name, out var definition))
				{
					// Convert once so frequent physics reads can unbox the stored value directly.
					if (TryConvert(value, definition.Type, out value) == false)
					{
						value = definition.Default;
					}
				}

				values[property.Name] = value;
			}
		}

		public bool Register<T>(GameConfigKey<T> key, T defaultValue)
		{
			if (string.IsNullOrWhiteSpace(key?.Name))
			{
				throw new ArgumentException("A config key must have a name.", nameof(key));
			}

			if (GameConfigKeys.Definitions.TryGetValue(key.Name, out var definition))
			{
				if (definition.Type != typeof(T))
				{
					throw new InvalidOperationException($"Config key '{key.Name}' already has type {definition.Type}.");
				}

				return values.TryAdd(key.Name, definition.Default);
			}

			GameConfigKeys.Define(key.Name, defaultValue);
			return values.TryAdd(key.Name, defaultValue);
		}

		public T Get<T>(GameConfigKey<T> key) => Get<T>(key.Name);

		public T Get<T>(string name, T fallback = default)
		{
			if (values.TryGetValue(name, out var value) == false) return fallback;
			if (value is T typed) return typed;
			return TryConvert(value, typeof(T), out var converted) ? (T)converted : fallback;
		}

		public bool TrySet(string name, object value)
		{
			if (string.IsNullOrEmpty(name) || values.TryGetValue(name, out var current) == false) return false;

			var type = GameConfigKeys.Definitions.TryGetValue(name, out var definition) ? definition.Type : current?.GetType();
			if (type != null && TryConvert(value, type, out value) == false) return false;

			values[name] = value;
			return true;
		}

		private static bool TryConvert(object value, Type type, out object result)
		{
			result = null;
			var underlying = Nullable.GetUnderlyingType(type);
			if (value == null) return underlying != null || !type.IsValueType;
			if (underlying != null && value is string text && text.Equals("null", StringComparison.OrdinalIgnoreCase))
				return true;

			try
			{
				result = value is JArray array ? array.ToObject(type)
					: Convert.ChangeType(value, underlying ?? type, CultureInfo.InvariantCulture);
				return true;
			}
			catch (Exception ex) when (ex is FormatException || ex is InvalidCastException ||
			                           ex is OverflowException || ex is JsonException)
			{
				return false;
			}
		}

		public string ToJson() => JsonConvert.SerializeObject(values);
	}
}
