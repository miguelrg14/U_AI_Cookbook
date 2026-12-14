// Miguel Rodríguez Gallego
using UnityEngine;

namespace AICookbook.Shared
{
    /// <summary>
    ///     Icon above an agent that shows what it is doing. The agent calls <see cref="Show"/> with the sprite of its
    ///     current state; the icon is created at runtime, follows the agent without inheriting its rotation and always
    ///     faces the camera.
    /// </summary>
    public class StateIcon : MonoBehaviour
    {
        [Tooltip("Height of the icon above the agent's pivot, in world units")]
        public float height = 1.7f;

        [Tooltip("Width of the icon in world units")]
        public float size = 0.9f;

        Transform icon;
        Camera cam;
        SpriteRenderer spriteRenderer;

        /// <summary> Shows <paramref name="sprite"/> above the agent (null hides the icon) </summary>
        public void Show(Sprite sprite)
        {
            if (spriteRenderer == null) Create();
            if (spriteRenderer.sprite == sprite) return;
            spriteRenderer.sprite = sprite;
            spriteRenderer.enabled = sprite != null;
            if (sprite != null)
            {
                float width = Mathf.Max(sprite.bounds.size.x, sprite.bounds.size.y);
                icon.localScale = Vector3.one * (size / width);
            }
        }

        void Create()
        {
            // Not parented to the agent, so its rotation and scale do not affect the icon
            var go = new GameObject($"{name} state icon");
            icon = go.transform;
            spriteRenderer = go.AddComponent<SpriteRenderer>();
            spriteRenderer.sortingOrder = 10;
            go.AddComponent<FaceCamera>();
            cam = Camera.main;
            LateUpdate();
        }

        void LateUpdate()
        {
            if (icon == null) return;
            if (cam == null || !cam.isActiveAndEnabled) cam = Camera.main;
            // Pulled towards the camera, like FaceCamera does for parented icons, so walls and bodies do not cut it
            Vector3 pull = cam != null ? -cam.transform.forward * 0.5f : Vector3.zero;
            icon.position = transform.position + Vector3.up * height + pull;
        }

        void OnEnable()
        {
            if (icon != null) icon.gameObject.SetActive(true);
        }

        void OnDisable()
        {
            if (icon != null) icon.gameObject.SetActive(false);
        }

        void OnDestroy()
        {
            if (icon != null) Destroy(icon.gameObject);
        }
    }
}
