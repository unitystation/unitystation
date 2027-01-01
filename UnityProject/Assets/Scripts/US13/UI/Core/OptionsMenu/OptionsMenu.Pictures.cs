using System.Collections.Generic;
using UnityEngine.UIElements;

namespace US13.UI.Core.OptionsMenu
{
	public partial class OptionsMenu
	{
		private const int PictureIntervalMs = 5000;
		private readonly List<OptionPicture> gallery = new();
		private int pictureIndex;
		private IVisualElementScheduledItem autoAdvance;
		private bool hoveringDetails;

		private void BindGallery()
		{
			hoveringDetails = false;
			details.Q<Button>("previous-picture").clicked += () => ShowPicture(pictureIndex - 1);
			details.Q<Button>("next-picture").clicked += () => ShowPicture(pictureIndex + 1);
			details.RegisterCallback<PointerEnterEvent>(_ =>
			{
				hoveringDetails = true;
				autoAdvance?.Pause();
			});
			details.RegisterCallback<PointerLeaveEvent>(_ =>
			{
				hoveringDetails = false;
				autoAdvance?.ExecuteLater(PictureIntervalMs);
			});
		}

		private void ClearPictures()
		{
			autoAdvance?.Pause();
			autoAdvance = null;
			gallery.Clear();
			if (details == null) return;
			details.Q<Image>("picture").image = null;
			details.Q("gallery").style.display = DisplayStyle.None;
		}

		private void ShowPictures(Option? option)
		{
			ClearPictures();
			foreach (var item in pictures)
			{
				if (item.option == option && item.texture != null)
					gallery.Add(item);
			}

			if (gallery.Count == 0) return;
			details.Q("gallery").style.display = DisplayStyle.Flex;
			details.Q("picture-navigation").style.display = gallery.Count > 1 ? DisplayStyle.Flex : DisplayStyle.None;
			ShowPicture(0);
			if (gallery.Count > 1)
			{
				autoAdvance = details.schedule.Execute(() => ShowPicture(pictureIndex + 1))
					.Every(PictureIntervalMs).StartingIn(PictureIntervalMs);
				if (hoveringDetails) autoAdvance.Pause();
			}
		}

		private void ShowPicture(int index)
		{
			if (gallery.Count == 0) return;
			pictureIndex = (index + gallery.Count) % gallery.Count;
			var item = gallery[pictureIndex];
			details.Q<Label>("picture-count").text = $"{pictureIndex + 1} / {gallery.Count}";
			var caption = details.Q<Label>("picture-caption");
			caption.text = item.caption;
			caption.style.display = string.IsNullOrWhiteSpace(item.caption) ? DisplayStyle.None : DisplayStyle.Flex;

			details.Q<Image>("picture").image = item.texture;
		}
	}
}
