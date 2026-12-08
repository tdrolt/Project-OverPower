using UnityEngine;
using UnityEngine.EventSystems;

namespace Overpower.UI
{
    /// <summary>Sits on the minimap's window: a click there while an aim runs goes to MinimapView.ClickAt.</summary>
    public sealed class MinimapClickCatcher : MonoBehaviour, IPointerClickHandler
    {
        public MinimapView View;

        public void OnPointerClick(PointerEventData eventData)
        {
            if (View != null && eventData.button == PointerEventData.InputButton.Left)
                View.ClickAt(eventData.position, eventData.pressEventCamera);
        }
    }
}
