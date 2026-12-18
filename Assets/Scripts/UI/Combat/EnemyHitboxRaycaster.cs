using System.Collections.Generic;
using UnityEngine;
using UnityEngine.EventSystems;

namespace DungeonRun.UI
{
    /// <summary>
    /// EventSystem raycaster for the combat HUD canvas that hits <see cref="EnemyTargetHitbox"/> BoxCollider2Ds
    /// instead of UI graphics. It ranks just below the canvas's GraphicRaycaster, so cards, slots and buttons drawn
    /// over an enemy still take the click; anywhere else the enemy's collider decides the target.
    /// </summary>
    [RequireComponent(typeof(Canvas))]
    public sealed class EnemyHitboxRaycaster : BaseRaycaster
    {
        private Canvas canvas;
        private Canvas Canvas => canvas ? canvas : canvas = GetComponent<Canvas>();

        public override Camera eventCamera =>
            Canvas.renderMode == RenderMode.ScreenSpaceOverlay ? null : Canvas.worldCamera;
        public override int sortOrderPriority =>
            Canvas.renderMode == RenderMode.ScreenSpaceOverlay ? Canvas.sortingOrder - 1 : base.sortOrderPriority;
        public override int renderOrderPriority =>
            Canvas.renderMode == RenderMode.ScreenSpaceOverlay ? Canvas.rootCanvas.renderOrder : base.renderOrderPriority;

        public override void Raycast(PointerEventData eventData, List<RaycastResult> resultAppendList)
        {
            Physics2D.SyncTransforms();
            var hitboxes = EnemyTargetHitbox.Active;
            for (int i = 0; i < hitboxes.Count; i++)
            {
                var hitbox = hitboxes[i];
                if (!hitbox.transform.IsChildOf(transform) || !hitbox.Contains(eventData.position)) continue;
                resultAppendList.Add(new RaycastResult
                {
                    gameObject = hitbox.gameObject, module = this,
                    distance = hitbox.Depth, // nearest enemy model first
                    index = resultAppendList.Count,
                    sortingLayer = Canvas.sortingLayerID, sortingOrder = Canvas.sortingOrder,
                    screenPosition = eventData.position, worldPosition = hitbox.transform.position
                });
            }
        }
    }
}
