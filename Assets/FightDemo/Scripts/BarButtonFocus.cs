using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace RhythmHunter.FightDemo
{
    public sealed class BarButtonFocus : MonoBehaviour, ISelectHandler, IDeselectHandler
    {
        public void OnSelect(BaseEventData data) => GetComponent<Outline>().enabled = true;
        public void OnDeselect(BaseEventData data) => GetComponent<Outline>().enabled = false;
    }
}
