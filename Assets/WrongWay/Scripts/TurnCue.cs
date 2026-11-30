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
        private TMP_Text directionLabel;
        private RectTransform arrow;

        private void Awake()
        {
            directionLabel = banner.Find("Direction").GetComponent<TMP_Text>();
            arrow = (RectTransform)banner.Find("LeftArrow");
        }
        private void Update()
        {
            if (race.path == null) return;
            float upcoming = Mathf.Min(warningDistance, 32);
            float angle = 0;
            float metres = 0;
            for (float offset = 0; offset <= upcoming; offset += 2)
            {
                float s = race.Travelled + offset;
                angle = Vector3.SignedAngle(race.path.Direction(s), race.path.Direction(s + 12), Vector3.up);
                if (Mathf.Abs(angle) < 25) continue;
                metres = offset;
                break;
            }
            IsVisible = race.State == RaceState.Running && Mathf.Abs(angle) >= 25;
            // Freeze the animation while paused, together with the race.
            if (race.State == RaceState.Paused) return;
            reveal = Mathf.MoveTowards(reveal, IsVisible ? 1 : 0, Time.deltaTime * 3.5f);
            float smooth = Mathf.SmoothStep(0, 1, reveal);
            banner.anchoredPosition = new Vector2(0, Mathf.Lerp(120, -170, smooth));
            if (!IsVisible) return;
            bool left = angle < 0;
            directionLabel.text = left ? "LEFT TURN" : "RIGHT TURN";
            arrow.localScale = new Vector3(left ? 1 : -1, 1, 1);
            distanceLabel.text = metres > 2 ? "IN " + (Mathf.CeilToInt(metres / 5) * 5) + " M" : "TURN NOW";
        }
    }
}
