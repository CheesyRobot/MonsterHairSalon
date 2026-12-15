using TMPro;
using UnityEngine;
using UnityEngine.UI;

// Wall clock that counts down the time left of the appointment.
// The time comes from the HairReviewSystem, it is the par time of the client (the time that still gives 5 speed stars)
public class AppointmentClock : MonoBehaviour
{
    [SerializeField] private HairReviewSystem review;

    [Header("Clock face")]
    [Tooltip("Image that empties like a pie while time runs out. Image Type = Filled, Fill Method = Radial 360, Fill Origin = Top")]
    [SerializeField] private Image fill;
    [Tooltip("Optional, shows the time left as minutes:seconds")]
    [SerializeField] private TMP_Text timeText;

    [Header("Colors")]
    [SerializeField] private Color fullColor = new Color(0.3f, 0.85f, 0.35f);
    [SerializeField] private Color halfColor = new Color(1f, 0.85f, 0.2f);
    [SerializeField] private Color emptyColor = new Color(0.9f, 0.2f, 0.2f);
    [Tooltip("Shown while nobody is being served")]
    [SerializeField] private string idleText = "--:--";

    private int lastShownSecond = -2;

    void Update()
    {
        if (review == null) return;

        if (!review.Active)
        {
            if (fill != null) fill.fillAmount = 0f;
            SetText(-1);
            return;
        }

        float par = review.ParSeconds;
        float left = review.SecondsLeft;
        float t = par > 0f ? Mathf.Clamp01(left / par) : 0f;

        if (fill != null)
        {
            fill.fillAmount = t;

            Color c = t > 0.5f ? Color.Lerp(halfColor, fullColor, (t - 0.5f) * 2f)
                               : Color.Lerp(emptyColor, halfColor, t * 2f);

            // Time is up, the speed stars are dropping now, so the clock pulses
            if (left <= 0f) c.a = 0.5f + 0.5f * Mathf.Sin(Time.time * 6f);
            fill.color = c;
        }

        SetText(Mathf.CeilToInt(left));
    }

    // Only writes the text when the second changes, so no garbage is made every frame
    private void SetText(int seconds)
    {
        if (timeText == null || seconds == lastShownSecond) return;
        lastShownSecond = seconds;
        timeText.text = seconds < 0 ? idleText : (seconds / 60) + ":" + (seconds % 60).ToString("00");
    }
}
