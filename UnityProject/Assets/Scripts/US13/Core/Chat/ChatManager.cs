using System.Collections.Generic;
using Shared.Managers;
using TMPro;
using UnityEngine;

public class ChatManager : SingletonManager<ChatManager>
{
	[field: SerializeField] public List<TMP_FontAsset> Fonts = new List<TMP_FontAsset>();
	[SerializeField, Tooltip("Source fonts in the same order as Fonts, for UI Toolkit rendering.")]
	private List<Font> sourceFonts = new List<Font>();
	private readonly Dictionary<string, Font> systemFonts = new Dictionary<string, Font>();

	public Font GetToolkitFont()
	{
		int index = Fonts.FindIndex(font => font != null && font.name == FontIndexToUse);
		if (index < 0) return null;
		if (index < sourceFonts.Count && sourceFonts[index] != null) return sourceFonts[index];
		if (Fonts[index].sourceFontFile != null) return Fonts[index].sourceFontFile;
		if (systemFonts.TryGetValue(FontIndexToUse, out var cached)) return cached;
		string family = Fonts[index].faceInfo.familyName;
		var resolved = Font.CreateDynamicFontFromOSFont(new[] { family, "Arial", "Liberation Sans" }, 16);
		systemFonts[FontIndexToUse] = resolved;
		return resolved;
	}

	public FontStyle ToolkitFontStyle => FontIndexToUse == "arialbd SDF" ? FontStyle.Bold : FontStyle.Normal;

	public override void OnDestroy()
	{
		foreach (var font in systemFonts.Values) Destroy(font);
		base.OnDestroy();
	}

	public string FontIndexToUse = "LiberationSans SDF";
}
