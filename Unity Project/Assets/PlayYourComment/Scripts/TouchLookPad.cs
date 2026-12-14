using UnityEngine;
using UnityEngine.EventSystems;

namespace PlayYourComment
{
    /// <summary>Screen area that turns finger drags into looking around.</summary>
    public class TouchLookPad : MonoBehaviour, IPointerDownHandler, IDragHandler, IPointerUpHandler
    {
        int m_PointerId = int.MinValue;
        Vector2 m_Delta;

        /// <summary>Returns the drag since the last call, in screen pixels.</summary>
        public Vector2 ConsumeDelta()
        {
            Vector2 d = m_Delta;
            m_Delta = Vector2.zero;
            return d;
        }

        void OnDisable()
        {
            m_PointerId = int.MinValue;
            m_Delta = Vector2.zero;
        }

        public void OnPointerDown(PointerEventData eventData)
        {
            if (m_PointerId == int.MinValue) m_PointerId = eventData.pointerId;
        }

        public void OnDrag(PointerEventData eventData)
        {
            if (eventData.pointerId == m_PointerId) m_Delta += eventData.delta;
        }

        public void OnPointerUp(PointerEventData eventData)
        {
            if (eventData.pointerId == m_PointerId) m_PointerId = int.MinValue;
        }
    }
}
