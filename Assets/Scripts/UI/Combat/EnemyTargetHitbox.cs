using System.Collections.Generic;
using DungeonRun.Enemies;
using UnityEngine;
using UnityEngine.EventSystems;

namespace DungeonRun.UI
{
    /// <summary>
    /// UI-space BoxCollider2D that covers the on-screen width/height of an enemy's model.
    /// Lives as a child of its <see cref="EnemyCombatHUD"/>, so it moves with that UI, and is refitted every frame
    /// to the projected bounds of the enemy renderers. Enemy targeting (click and card drop) is decided by this collider.
    /// </summary>
    [RequireComponent(typeof(RectTransform), typeof(BoxCollider2D))]
    public sealed class EnemyTargetHitbox : MonoBehaviour, IPointerClickHandler
    {
        private static readonly List<EnemyTargetHitbox> active = new List<EnemyTargetHitbox>();
        /// <summary>Hitboxes currently enabled in the scene.</summary>
        public static IReadOnlyList<EnemyTargetHitbox> Active => active;

        public EnemyCombatHUD Owner { get; private set; }
        public BoxCollider2D Box { get; private set; }
        public RectTransform Rect { get; private set; }
        /// <summary>True when the enemy is alive, on screen and selectable this phase.</summary>
        public bool Targetable { get; private set; }
        /// <summary>Camera distance of the enemy model; the nearest enemy wins when hitboxes overlap.</summary>
        public float Depth { get; private set; }

        private Renderer sourceAnchor;
        private Renderer[] renderers = new Renderer[0];
        private static readonly Vector3[] corners = new Vector3[8];

        public static EnemyTargetHitbox Create(EnemyCombatHUD owner)
        {
            var go = new GameObject("TargetHitbox", typeof(RectTransform), typeof(BoxCollider2D), typeof(EnemyTargetHitbox));
            go.layer = owner.gameObject.layer;
            var rect = (RectTransform)go.transform;
            rect.SetParent(owner.transform, false);
            rect.SetAsFirstSibling();
            return go.GetComponent<EnemyTargetHitbox>();
        }

        private void Awake()
        {
            Rect = (RectTransform)transform;
            Rect.anchorMin = Rect.anchorMax = Rect.pivot = new Vector2(.5f, .5f);
            Box = GetComponent<BoxCollider2D>();
            Box.isTrigger = true; // query-only: never takes part in 2D physics simulation
            Box.offset = Vector2.zero;
        }

        public void Bind(EnemyCombatHUD owner) { Owner = owner; sourceAnchor = null; SetTargetable(false); }

        private void OnEnable() { if (!active.Contains(this)) active.Add(this); }
        private void OnDisable() { active.Remove(this); }

        /// <summary>Resizes and repositions the collider to the screen-space rectangle of the enemy model.</summary>
        public void Fit(Camera worldCamera, Renderer anchor, bool selectable)
        {
            if (!worldCamera || !anchor || !anchor.gameObject.activeInHierarchy) { SetTargetable(false); return; }
            if (anchor != sourceAnchor) { sourceAnchor = anchor; renderers = CollectRenderers(anchor); }

            bool any = false; var bounds = new Bounds();
            foreach (var r in renderers)
            {
                if (!r || !r.enabled || !r.gameObject.activeInHierarchy) continue;
                if (!any) { bounds = r.bounds; any = true; } else bounds.Encapsulate(r.bounds);
            }
            if (!any) { SetTargetable(false); return; }

            Vector3 min = bounds.min, max = bounds.max;
            corners[0] = new Vector3(min.x, min.y, min.z); corners[1] = new Vector3(max.x, min.y, min.z);
            corners[2] = new Vector3(min.x, max.y, min.z); corners[3] = new Vector3(max.x, max.y, min.z);
            corners[4] = new Vector3(min.x, min.y, max.z); corners[5] = new Vector3(max.x, min.y, max.z);
            corners[6] = new Vector3(min.x, max.y, max.z); corners[7] = new Vector3(max.x, max.y, max.z);

            var parent = (RectTransform)Rect.parent;
            var canvasCamera = CanvasCamera();
            Vector2 lo = new Vector2(float.MaxValue, float.MaxValue), hi = new Vector2(float.MinValue, float.MinValue);
            foreach (var corner in corners)
            {
                Vector3 screen = worldCamera.WorldToScreenPoint(corner);
                if (screen.z <= 0) { SetTargetable(false); return; } // part of the model is behind the camera
                if (!RectTransformUtility.ScreenPointToLocalPointInRectangle(parent, screen, canvasCamera, out var local))
                { SetTargetable(false); return; }
                lo = Vector2.Min(lo, local); hi = Vector2.Max(hi, local);
            }

            Vector2 size = hi - lo;
            Rect.localPosition = (lo + hi) * .5f;
            Rect.sizeDelta = size;
            Box.size = size;
            Depth = worldCamera.WorldToScreenPoint(bounds.center).z;
            SetTargetable(selectable);
        }

        /// <summary>True when the screen point falls inside this enemy's BoxCollider2D.</summary>
        public bool Contains(Vector2 screenPosition)
        {
            if (!Targetable || !isActiveAndEnabled) return false;
            if (!RectTransformUtility.ScreenPointToWorldPointInRectangle(Rect, screenPosition, CanvasCamera(), out var world)) return false;
            return Box.OverlapPoint(world);
        }

        /// <summary>The nearest targetable enemy whose collider contains the screen point, or null.</summary>
        public static EnemyTargetHitbox FindAt(Vector2 screenPosition)
        {
            Physics2D.SyncTransforms();
            EnemyTargetHitbox best = null;
            foreach (var hitbox in active)
                if (hitbox.Contains(screenPosition) && (!best || hitbox.Depth < best.Depth)) best = hitbox;
            return best;
        }

        public void OnPointerClick(PointerEventData eventData) { if (Owner) Owner.SelectFromHitbox(); }

        private void SetTargetable(bool value)
        {
            Targetable = value;
            if (Box) Box.enabled = value;
        }

        private Camera CanvasCamera()
        {
            var canvas = GetComponentInParent<Canvas>();
            canvas = canvas ? canvas.rootCanvas : null;
            return !canvas || canvas.renderMode == RenderMode.ScreenSpaceOverlay ? null : canvas.worldCamera;
        }

        /// <summary>Whole visible model (EnemyVisualScale's visual root) when present; otherwise the anchor renderer alone.</summary>
        private static Renderer[] CollectRenderers(Renderer anchor)
        {
            var scale = anchor.GetComponentInParent<EnemyVisualScale>();
            Transform root = scale ? (scale.visualRoot ? scale.visualRoot : scale.transform) : null;
            if (!root) return new[] { anchor };
            var list = new List<Renderer>();
            foreach (var r in root.GetComponentsInChildren<Renderer>(true))
                if (r is MeshRenderer || r is SkinnedMeshRenderer || r is SpriteRenderer) list.Add(r);
            if (!list.Contains(anchor)) list.Add(anchor);
            return list.ToArray();
        }
    }
}
