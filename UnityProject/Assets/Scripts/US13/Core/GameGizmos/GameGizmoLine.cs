using System;
using UnityEngine;
using US13.Managers.UpdateManager;

namespace US13.Core.GameGizmos
{
	[Flags]
	public enum ArrowSides
	{
		None = 0,
		Start = 1, // arrowhead at the From end
		End = 2,   // arrowhead at the To end
		Both = Start | End
	}

	public class GameGizmoLine : GameGizmo
	{
		public LineRenderer Renderer;

		public GameObject TrackingFrom;
		public Vector3 From;

		public GameObject TrackingTo;
		public Vector3 To;
		private bool callbackRegistered = false;

		// arrow state
		private float thickness;
		private ArrowSides arrows = ArrowSides.None;
		private float arrowHeadLength;
		private float arrowHeadWidth;
		private bool arrowShapeActive;
		private float lastLength = -1f;
		private readonly float[] keyTimes = new float[6];
		private readonly float[] keyWidths = new float[6];
		private readonly Vector3[] positions = new Vector3[6];
		private int keyCount;

		public void SetUp(GameObject InTrackingFrom, Vector3 InFrom, GameObject InTrackingTo, Vector3 InTo,
			Color color, float LineThickness, float time = -1)
		{
			TrackingFrom = InTrackingFrom;
			From = InFrom;

			TrackingTo = InTrackingTo;
			To = InTo;
			Renderer.startColor = color;
			Renderer.endColor = color;

			thickness = LineThickness;
			Renderer.startWidth = LineThickness;
			Renderer.endWidth = LineThickness;
			SecondsToLive = time;

			RegisterUpdateCallbacks();
			ApplyPositions();
		}

		/// <summary>
		/// Turns the line into an arrow. Call after SetUp. ArrowSides.None goes back to a plain line.
		/// headLength is along the line, headWidth is the full width of the base of the head (world units).
		/// </summary>
		public void SetArrow(ArrowSides sides, float headLength = 0.3f, float headWidth = 0.2f)
		{
			arrows = sides;
			arrowHeadLength = headLength;
			arrowHeadWidth = headWidth;
			arrowShapeActive = false; // force a rebuild
			ApplyPositions();
		}

		private void RegisterUpdateCallbacks()
		{
			if (callbackRegistered) return;
			if (TrackingFrom != null || TrackingTo != null)
			{
				UpdateManager.Add(CallbackType.UPDATE, UpdateMe);
				callbackRegistered = true;
			}
		}

		private void UnRegisterUpdateCallbacks()
		{
			if (TrackingFrom != null || TrackingTo != null)
			{
				UpdateManager.Remove(CallbackType.UPDATE, UpdateMe);
			}

			callbackRegistered = false;
		}

		public void OnEnable()
		{
			RegisterUpdateCallbacks();
		}

		public void OnDisable()
		{
			UnRegisterUpdateCallbacks();
		}

		public void UpdateMe()
		{
			ApplyPositions();
		}

		private void ApplyPositions()
		{
			Vector3 start = TrackingFrom != null ? TrackingFrom.transform.TransformPoint(From) : From;
			Vector3 end = TrackingTo != null ? TrackingTo.transform.TransformPoint(To) : To;
			float length = Vector3.Distance(start, end);

			// no arrow, or no direction to point in: plain 2 point line
			if (arrows == ArrowSides.None || length < 0.001f)
			{
				if (arrowShapeActive)
				{
					arrowShapeActive = false;
					Renderer.positionCount = 2;
					Renderer.widthMultiplier = 1f;
					Renderer.startWidth = thickness;
					Renderer.endWidth = thickness;
				}

				Renderer.SetPosition(0, start);
				Renderer.SetPosition(1, end);
				return;
			}

			// the width curve only changes when the length does, positions change every frame
			if (arrowShapeActive == false || Mathf.Abs(length - lastLength) > 0.001f)
			{
				BuildArrowShape(length);
			}

			var dir = end - start;
			for (int i = 0; i < keyCount; i++)
			{
				positions[i] = start + dir * keyTimes[i];
			}

			Renderer.SetPositions(positions);
		}

		private void BuildArrowShape(float length)
		{
			const float eps = 0.001f; // the sharp step from shaft to head needs two vertices next to each other

			// each head can use at most 45% of the line if both sides have one, 90% if only one does
			float maxFraction = arrows == ArrowSides.Both ? 0.45f : 0.9f;
			float h = Mathf.Min(arrowHeadLength / length, maxFraction);

			keyCount = 0;

			if ((arrows & ArrowSides.Start) != 0)
			{
				AddKey(0f, 0f);
				AddKey(h, arrowHeadWidth);
				AddKey(h + eps, thickness);
			}
			else
			{
				AddKey(0f, thickness);
			}

			if ((arrows & ArrowSides.End) != 0)
			{
				AddKey(1f - h - eps, thickness);
				AddKey(1f - h, arrowHeadWidth);
				AddKey(1f, 0f);
			}
			else
			{
				AddKey(1f, thickness);
			}

			var keys = new Keyframe[keyCount];
			for (int i = 0; i < keyCount; i++)
			{
				keys[i] = new Keyframe(keyTimes[i], keyWidths[i]);
			}

			Renderer.positionCount = keyCount;
			Renderer.widthMultiplier = 1f; // curve values are world widths
			Renderer.widthCurve = new AnimationCurve(keys);

			arrowShapeActive = true;
			lastLength = length;
		}

		private void AddKey(float time, float width)
		{
			keyTimes[keyCount] = time;
			keyWidths[keyCount] = width;
			keyCount++;
		}
	}
}