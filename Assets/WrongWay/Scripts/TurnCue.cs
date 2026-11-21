using TMPro;
using UnityEngine;

namespace WrongWay
{
    public class TurnCue : MonoBehaviour
    {
        public RaceSession race;
        public RectTransform banner;
        public TMP_Text distanceLabel;
        public float warningDistance = 110;
        public bool IsVisible { get; private set; }
        private float reveal;
        private bool passed;
        private void Update()
        {
            if (race.path == null) return;
            if (race.Travelled > race.path.TurnEnd + 12) passed = true;
            IsVisible = !passed && race.State == RaceState.Running && race.Travelled >= race.path.TurnStart - warningDistance;
            // Freeze the animation while paused, together with the race.
            if (race.State == RaceState.Paused) return;
            reveal = Mathf.MoveTowards(reveal, IsVisible ? 1 : 0, Time.deltaTime * 3.5f);
            float smooth = Mathf.SmoothStep(0, 1, reveal);
            banner.anchoredPosition = new Vector2(0, Mathf.Lerp(120, -170, smooth));
            float metres = Mathf.Max(0, race.path.TurnStart - race.Travelled);
            distanceLabel.text = metres > 1 ? "IN " + (Mathf.CeilToInt(metres / 5) * 5) + " M" : "LEFT NOW";
        }
    }
}
