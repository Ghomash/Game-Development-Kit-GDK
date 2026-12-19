using UnityEngine;
using UnityEngine.UIElements;

namespace PeakRallyTaskManagerV6
{
    public sealed class TaskDropZone
    {
        public readonly TaskList List;
        public TaskDropZone(TaskList list) { List = list; }
    }

    public sealed class CardDragManipulator : PointerManipulator
    {
        private readonly TaskCard card;
        private readonly TaskList sourceList;
        private readonly TaskManagerWindow window;
        private VisualElement ghost;
        private VisualElement line;
        private Vector2 grabOffset;
        private bool dragging;
        private int pointerId = -1;
        private const float DragThreshold = 5f;

        public CardDragManipulator(VisualElement target, TaskCard card, TaskList sourceList, TaskManagerWindow window)
        {
            this.target = target;
            this.card = card;
            this.sourceList = sourceList;
            this.window = window;
        }

        protected override void RegisterCallbacksOnTarget()
        {
            target.RegisterCallback<PointerDownEvent>(OnPointerDown);
            target.RegisterCallback<PointerMoveEvent>(OnPointerMove);
            target.RegisterCallback<PointerUpEvent>(OnPointerUp);
            target.RegisterCallback<PointerCaptureOutEvent>(OnCaptureOut);
        }

        protected override void UnregisterCallbacksFromTarget()
        {
            target.UnregisterCallback<PointerDownEvent>(OnPointerDown);
            target.UnregisterCallback<PointerMoveEvent>(OnPointerMove);
            target.UnregisterCallback<PointerUpEvent>(OnPointerUp);
            target.UnregisterCallback<PointerCaptureOutEvent>(OnCaptureOut);
        }

        private void OnPointerDown(PointerDownEvent evt)
        {
            if (evt.button != 0 || pointerId >= 0) return;
            pointerId = evt.pointerId;
            grabOffset = (Vector2)evt.position - target.worldBound.position;
            dragging = false;
            target.CapturePointer(pointerId);
        }

        private void OnPointerMove(PointerMoveEvent evt)
        {
            if (evt.pointerId != pointerId || !target.HasPointerCapture(pointerId)) return;
            if (!dragging)
            {
                var delta = (Vector2)evt.position - (target.worldBound.position + grabOffset);
                if (delta.sqrMagnitude < DragThreshold * DragThreshold) return;
                BeginDrag();
            }
            UpdateGhost((Vector2)evt.position);
            var zone = window.FindDropZoneUnderPointer(evt.position);
            window.UpdateDragPreview(zone, evt.position, sourceList, card, line);
            evt.StopPropagation();
        }

        private void OnPointerUp(PointerUpEvent evt)
        {
            if (evt.pointerId != pointerId || !target.HasPointerCapture(pointerId)) return;
            if (dragging)
            {
                var zone = window.FindDropZoneUnderPointer(evt.position);
                window.CommitCardDrop(zone, evt.position, sourceList, card);
                Cleanup();
                evt.StopPropagation();
            }
            else
            {
                target.ReleasePointer(pointerId);
                pointerId = -1;
            }
        }

        private void OnCaptureOut(PointerCaptureOutEvent evt)
        {
            if (dragging) Cleanup();
            pointerId = -1;
        }

        private void BeginDrag()
        {
            dragging = true;
            target.style.opacity = 0.35f;

            ghost = new VisualElement();
            ghost.pickingMode = PickingMode.Ignore;
            ghost.style.position = Position.Absolute;
            ghost.style.width = target.resolvedStyle.width;
            ghost.style.height = target.resolvedStyle.height;
            ghost.style.backgroundColor = new Color(0.13f, 0.14f, 0.16f, 0.96f);
            ghost.style.borderTopLeftRadius = 8;
            ghost.style.borderTopRightRadius = 8;
            ghost.style.borderBottomLeftRadius = 8;
            ghost.style.borderBottomRightRadius = 8;
            ghost.style.borderLeftWidth = 3;
            ghost.style.borderLeftColor = window.GetPriorityColor(card.priority);
            ghost.Add(new Label(card.title) { style = { unityFontStyleAndWeight = FontStyle.Bold, marginLeft = 10, marginTop = 8 } });
            window.Root.Add(ghost);

            line = new VisualElement();
            line.pickingMode = PickingMode.Ignore;
            line.style.position = Position.Absolute;
            line.style.height = 3;
            line.style.backgroundColor = new Color(0.25f, 0.75f, 1f);
            window.Root.Add(line);
        }

        private void UpdateGhost(Vector2 pointer)
        {
            if (ghost == null) return;
            var local = window.Root.WorldToLocal(pointer);
            ghost.style.left = local.x - grabOffset.x;
            ghost.style.top = local.y - grabOffset.y;
        }

        private void Cleanup()
        {
            target.style.opacity = 1f;
            ghost?.RemoveFromHierarchy();
            line?.RemoveFromHierarchy();
            ghost = null;
            line = null;
            dragging = false;
            if (pointerId >= 0 && target.HasPointerCapture(pointerId)) target.ReleasePointer(pointerId);
            pointerId = -1;
        }
    }
}
