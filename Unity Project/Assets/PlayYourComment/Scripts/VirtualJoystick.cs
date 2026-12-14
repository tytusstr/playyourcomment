using UnityEngine;
using UnityEngine.EventSystems;

namespace PlayYourComment
{
    /// <summary>
    /// Floating on-screen joystick. Touching anywhere in its area moves the base there; dragging
    /// moves the knob. Value is inside the unit circle.
    /// </summary>
    public class VirtualJoystick : MonoBehaviour, IPointerDownHandler, IDragHandler, IPointerUpHandler
    {
        public RectTransform baseRect;
        public RectTransform knob;
        public float radius = 110f;

        RectTransform m_Zone;
        Vector2 m_RestPosition;
        int m_PointerId = int.MinValue;

        public Vector2 Value { get; private set; }
        /// <summary>True while a finger is on the joystick.</summary>
        public bool Held => m_PointerId != int.MinValue;

        void Start()
        {
            m_Zone = (RectTransform)transform;
            if (m_RestPosition == Vector2.zero) m_RestPosition = baseRect.anchoredPosition;
            SetAlpha(RestAlpha);
        }

        void OnDisable() => Release();

        /// <summary>Moves where it rests when not being touched.</summary>
        public void SetRest(Vector2 position)
        {
            m_RestPosition = position;
            if (!Held && baseRect != null) baseRect.anchoredPosition = position;
        }

        public void OnPointerDown(PointerEventData eventData)
        {
            if (m_PointerId != int.MinValue) return;
            m_PointerId = eventData.pointerId;
            if (RectTransformUtility.ScreenPointToLocalPointInRectangle(m_Zone, eventData.position, eventData.pressEventCamera, out var local))
                baseRect.anchoredPosition = local - m_Zone.rect.min;
            SetAlpha(1f);
            UpdateKnob(eventData);
        }

        public void OnDrag(PointerEventData eventData)
        {
            if (eventData.pointerId == m_PointerId) UpdateKnob(eventData);
        }

        public void OnPointerUp(PointerEventData eventData)
        {
            if (eventData.pointerId == m_PointerId) Release();
        }

        void UpdateKnob(PointerEventData eventData)
        {
            if (!RectTransformUtility.ScreenPointToLocalPointInRectangle(baseRect, eventData.position, eventData.pressEventCamera, out var local))
                return;
            Vector2 offset = Vector2.ClampMagnitude(local, radius);
            knob.anchoredPosition = offset;
            Value = offset / radius;
        }

        void Release()
        {
            m_PointerId = int.MinValue;
            Value = Vector2.zero;
            if (knob != null) knob.anchoredPosition = Vector2.zero;
            if (baseRect != null && m_Zone != null) baseRect.anchoredPosition = m_RestPosition;
            SetAlpha(RestAlpha);
        }

        // Not being touched: a faint circle shows where it is.
        const float RestAlpha = 0.6f;

        void SetAlpha(float a)
        {
            var group = baseRect != null ? baseRect.GetComponent<CanvasGroup>() : null;
            if (group != null) group.alpha = a;
        }
    }
}
