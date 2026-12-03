using System.Linq;
using UnityEngine;
using UnityEngine.Serialization;
using US13.Core.Physics;
using US13.Core.Transform;
using US13.Managers;
using US13.Managers.NetworkManagement;
using US13.Shuttles;
using US13.Tilemaps.Behaviours.Objects;
using Util;

namespace US13.Objects
{
	/// <summary>
	/// Client side component. Keeps object's sprites upright no matter the orientation of their parent matrix.
	/// Allows defining what should happen to the sprites during a matrix rotation,
	/// </summary>
	public class UprightSprites : MonoBehaviour, IMatrixRotation, IMatrixRotation90, IMatrixRotationSettings
	{
		[Tooltip("Defines how this object's sprites should behave during a matrix rotation")]
		[SerializeField, FormerlySerializedAs("spriteMatrixRotationBehavior")]
		[NaughtyAttributes.OnValueChanged(nameof(RefreshRotationHooks))]
		private SpriteMatrixRotationBehavior matrixRotationBehavior =
			SpriteMatrixRotationBehavior.RotateUprightAtEndOfMatrixRotation;

		public SpriteMatrixRotationBehavior spriteMatrixRotationBehavior
		{
			get => matrixRotationBehavior;
			set
			{
				if (matrixRotationBehavior == value) return;
				matrixRotationBehavior = value;
				RefreshRotationHooks();
			}
		}

		private void RefreshRotationHooks()
		{
			if (registerTile == null) registerTile = GetComponent<RegisterTile>();
			if (registerTile == null) return;
			registerTile.RefreshMatrixRotationHooks();
			if (registerTile.Matrix != null) OnMatrixRotate();
		}

		public bool RequiresContinuousRotation =>
			matrixRotationBehavior == SpriteMatrixRotationBehavior.RemainUpright;


		[Tooltip("Ignore additional rotation (for example, when object is knocked down)")]
		public SpriteRenderer[] ignoreExtraRotation = new SpriteRenderer[0];


		public GameObject RotateParent = null;


		private Quaternion extraRotation = Quaternion.identity;

		private SpriteRenderer[] spriteRenderers;
		private RegisterTile registerTile;
		private UniversalObjectPhysics uop;

		private void Awake()
		{
			registerTile = GetComponent<RegisterTile>();
			if (RotateParent == null)
			{
				spriteRenderers = GetComponentsInChildren<SpriteRenderer>().Except(ignoreExtraRotation).ToArray();
			}

			uop = GetComponent<UniversalObjectPhysics>();
			registerTile.OnParentChangeComplete.AddListener(OnAppearOrChangeMatrix);
			registerTile.OnAppearClient.AddListener(OnAppearOrChangeMatrix);
		}

		public void Start()
		{
			OnMatrixRotate();
		}

		private void OnAppearOrChangeMatrix()
		{
			//if our parent changed, our local rotation might've changed so make sure our sprites are still upright
			OnMatrixRotate();
		}

		[NaughtyAttributes.Button]
		private void SetSpritesUpright()
		{
			if (Manager3D.Is3D) return;
			var Rotation = transform.rotation.eulerAngles;
			Rotation.z = 0;
			transform.rotation = Quaternion.Euler(Rotation);
		}

		public void OnMatrixRotate90(OrientationEnum orientation)
		{
			OnMatrixRotate();
		}

		public void OnMatrixRotate()
		{
			if (CustomNetworkManager.IsHeadless) return;
			if (spriteMatrixRotationBehavior == SpriteMatrixRotationBehavior.RotateUprightAtEndOfMatrixRotation)
			{
				// Rotation events run before MetaTileMap refreshes its cached transform.
				// Use the live layer transform so a cardinal event is sufficient to update the sprite.
				var matrix = registerTile.Matrix;
				var up = matrix != null
					? matrix.MetaTileMap.ObjectLayer.transform.localToWorldMatrix.MultiplyVector(Vector3.up).ToOrientationEnum()
					: OrientationEnum.Up_By0;

				var zSet = 0f;
				switch (up)
				{
					case OrientationEnum.Up_By0:
						zSet = 0;
						break;
					case OrientationEnum.Right_By270:
						zSet = -270f;
						break;
					case OrientationEnum.Down_By180:
						zSet = -180f;
						break;
					case OrientationEnum.Left_By90:
						zSet = -90f;
						break;
				}


				var currentRotation = transform.localRotation;
				var elu = currentRotation.eulerAngles;
				elu.z = zSet;
				var rotation = Quaternion.Euler(elu);
				if (currentRotation != rotation) transform.localRotation = rotation;
				return;
			}
			else
			{
				SetSpritesUpright();
			}
		}
	}


	/// <summary>
	/// Enum describing how an object's sprites should rotate when matrix rotations happen
	/// </summary>
	public enum SpriteMatrixRotationBehavior
	{
		/// <summary>
		/// Object always remains upright, top of the sprite pointing at the top of the screen
		/// </summary>
		RemainUpright = 0,

		/// <summary>
		/// Object rotates with matrix until the end of a matrix rotation, at which point
		/// it rotates so its top is pointing at the top of the screen (this is how most objects in the game behave).
		/// </summary>
		RotateUprightAtEndOfMatrixRotation = 1
	}
}