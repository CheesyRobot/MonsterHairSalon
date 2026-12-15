using UnityEngine;
using TMPro;
using Borodar.FarlandSkies.LowPoly;

public class DayManager : MonoBehaviour
{
    [Header("References")]
    public SkyboxCycleManager cycle;
    public ClientGenerator clientGenerator;
    public TMP_Text summaryText;

    [Header("Day")]
    public float dayLengthSeconds = 300f;
    public float morningProgress = 20f;
    public float nightStartProgress = 70f;
    public float nightEndProgress = 90f; 
    public float nightFadeSeconds = 30f;

    [Header("Next day")]
    public GameObject nextDayButton;

    public bool IsNight { get; private set; }
    public int TotalStars { get; private set; }
    public int ClientsServed { get; private set; }

    private float elapsed;
    private bool dayEnded;

    private void Start()
    {
        if (cycle == null) cycle = SkyboxCycleManager.Instance;
        if (cycle != null)
        {
            cycle.Paused = true;
            cycle.CycleProgress = morningProgress;
        }
        if (summaryText != null) summaryText.gameObject.SetActive(false);
        if (nextDayButton != null) nextDayButton.SetActive(false);
    }

    private void Update()
    {
        if (cycle == null) return;
        elapsed += Time.deltaTime;

        float progress;
        if (elapsed < dayLengthSeconds)
        {
            
            progress = Mathf.Lerp(morningProgress, nightStartProgress, elapsed / dayLengthSeconds);
        }
        else
        {
            
            if (!IsNight)
            {
                IsNight = true;
                if (clientGenerator != null) clientGenerator.OnNightFall();
            }
            
            float t = Mathf.Clamp01((elapsed - dayLengthSeconds) / Mathf.Max(nightFadeSeconds, 0.01f));
            progress = Mathf.Lerp(nightStartProgress, nightEndProgress, t);
        }

        cycle.CycleProgress = Mathf.Repeat(progress, 100f);
    }

    
    public void AddReview(int stars)
    {
        TotalStars += stars;
        ClientsServed++;
    }

    
    public void EndDay()
    {
        if (dayEnded) return;
        dayEnded = true;

        if (summaryText != null)
        {
            summaryText.gameObject.SetActive(true);
            summaryText.text = "Day over!\nClients served: " + ClientsServed +
                "\nStars collected: " + TotalStars + " / " + (ClientsServed * 5);
        }
        if (nextDayButton != null) nextDayButton.SetActive(true);

        Debug.Log("Day over, stars collected: " + TotalStars + " from " + ClientsServed + " clients");
    }

    public void StartNewDay()
    {
        if (!dayEnded) return;

        dayEnded = false;
        IsNight = false;
        elapsed = 0f;

        
        ClientsServed = 0;
        TotalStars = 0;

        if (summaryText != null) summaryText.gameObject.SetActive(false);
        if (nextDayButton != null) nextDayButton.SetActive(false);

        if (cycle != null)
        {
            cycle.CycleProgress = morningProgress;
        }

        Debug.Log("New day started");

        
        if (clientGenerator != null) clientGenerator.NextClient();
    }
}
