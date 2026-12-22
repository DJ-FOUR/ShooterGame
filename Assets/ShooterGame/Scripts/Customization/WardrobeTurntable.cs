using UnityEngine;
using UnityEngine.EventSystems;

public sealed class WardrobeTurntable : MonoBehaviour, IDragHandler
{
    [SerializeField] private Transform pivot;

    public void OnDrag(PointerEventData eventData)
    {
        if (eventData.button != PointerEventData.InputButton.Left) return;
        float width = ((RectTransform)transform).rect.width * transform.lossyScale.x;
        pivot.Rotate(Vector3.up, -360f * eventData.delta.x / Mathf.Max(width, 1f));
    }
}
