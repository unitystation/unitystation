using System.Collections.Generic;
using System.IO;
using TMPro;
using UnityEditor;
using UnityEditor.AssetImporters;
using UnityEngine;
using UnityEngine.TextCore.Text;

namespace US13.Core.Editor.Tools.TMPTools
{
	// Import the shared atlas into TextCore so chat can lay out sprite tags inline.
	[ScriptedImporter(2, "chatemoji")]
	public sealed class ChatEmojiImporter : ScriptedImporter
	{
		public override void OnImportAsset(AssetImportContext context)
		{
			var sourceGuid = File.ReadAllText(context.assetPath).Trim();
			var sourcePath = AssetDatabase.GUIDToAssetPath(sourceGuid);
			context.DependsOnArtifact(sourcePath);
			var source = AssetDatabase.LoadAssetAtPath<TMP_SpriteAsset>(sourcePath);
			var sprites = ScriptableObject.CreateInstance<SpriteAsset>();
			sprites.name = Path.GetFileNameWithoutExtension(context.assetPath);
			sprites.material = source.material;
			using (var serialized = new SerializedObject(sprites))
			{
				serialized.FindProperty("m_SpriteAtlasTexture").objectReferenceValue = source.spriteSheet;
				serialized.FindProperty("m_FaceInfo").boxedValue = source.faceInfo;
				serialized.ApplyModifiedPropertiesWithoutUndo();
			}

			var glyphs = new Dictionary<uint, SpriteGlyph>();
			foreach (var original in source.spriteGlyphTable)
			{
				var glyph = new SpriteGlyph(original.index, original.metrics, original.glyphRect,
					original.scale, original.atlasIndex, original.sprite);
				sprites.spriteGlyphTable.Add(glyph);
				glyphs.Add(glyph.index, glyph);
			}
			var characters = sprites.spriteCharacterTable;
			foreach (var original in source.spriteCharacterTable)
			{
				characters.Add(new SpriteCharacter(original.unicode, sprites, glyphs[original.glyphIndex])
				{
					name = original.name,
					scale = original.scale
				});
			}
			sprites.UpdateLookupTables();
			context.AddObjectToAsset("sprites", sprites);
			context.SetMainObject(sprites);
		}
	}
}
